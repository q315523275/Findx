using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;
using Microsoft.Extensions.Logging;

namespace Findx.Extensions.WorkflowCore.Engine.Runtime;

/// <summary>
///     节点执行器：按节点类型创建任务或继续流转，负责实例的推进与收尾
///     <para>从 <c>FlowEngine</c> 剥离的"运行时"部分 —— 只关心节点怎么走，
///     不关心是谁触发（发起、同意、驳回、跳转、触发器回调都复用同一套推进逻辑）</para>
/// </summary>
public sealed class NodeExecutor
{
    private readonly FlwStore _store;
    private readonly IFlwActorProvider _actorProvider;
    private readonly FlwCallbackDispatcher _callbacks;
    private readonly FlwChildProcessRunner _children;
    private readonly ILogger<NodeExecutor> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    public NodeExecutor(FlwStore store, IFlwActorProvider actorProvider, FlwCallbackDispatcher callbacks,
        FlwChildProcessRunner children, ILogger<NodeExecutor> logger)
    {
        _store = store;
        _actorProvider = actorProvider;
        _callbacks = callbacks;
        _children = children;
        _logger = logger;
    }

    /// <summary>
    ///     节点驱动：按节点类型创建任务或继续流转
    /// </summary>
    public async Task ExecuteAsync(FlwSession session, FlwExecution execution, FlwNodeModel node, CancellationToken cancellationToken)
    {
        if (execution.Instance.InstanceState != FlwInstanceState.Running) return;

        if (node == null)
        {
            await CompleteInstanceAsync(session, execution, FlwInstanceState.Approved, cancellationToken);
            return;
        }

        execution.Instance.CurrentNodeName = node.NodeName;
        execution.Instance.CurrentNodeCode = node.NodeKey;

        switch (node.Type)
        {
            case FlwNodeType.Root:
                await ExecuteAsync(session, execution, node.ChildNode, cancellationToken);
                return;

            case FlwNodeType.Approval:
            {
                var actors = await ResolveActorsAsync(execution, node, cancellationToken);
                if (actors.Count == 0)
                {
                    if (node.Props?.AutoApprove == true)
                    {
                        _logger.LogDebug("节点[{Node}]未解析到办理人，按 autoApprove 自动通过", node.NodeName);
                        await ExecuteAsync(session, execution, node.ChildNode, cancellationToken);
                        return;
                    }
                    throw new FlwEngineException($"审批节点[{node.NodeName}]未解析到办理人");
                }

                //  按参与类型分派：会签每人一任务、或签/单人共用一个任务、顺签只放行第一人
                var plan = FlwTaskPlanBuilder.Build(node, actors);
                var tasks = await CreatePlanTasksAsync(session, execution, node, plan, cancellationToken);

                //  顺签：其余人员排在任务上，前一人办结后再依次放行
                if (plan.QueuedActors.Count > 0 && tasks.Count > 0)
                    await _store.SetSequenceActorsAsync(tasks[0], plan.QueuedActors.ToList(), cancellationToken);
                return;
            }

            case FlwNodeType.CarbonCopy:
            {
                var actors = await ResolveActorsAsync(execution, node, cancellationToken);
                if (actors.Count > 0)
                {
                    var ccTask = await _store.CreateTaskAsync(execution.Instance, node, actors, cancellationToken);
                    _callbacks.QueueTaskNotify(session, execution.Instance, ccTask, actors);
                }
                await ExecuteAsync(session, execution, node.ChildNode, cancellationToken);
                return;
            }

            case FlwNodeType.Condition:
            {
                var branch = SelectConditionBranch(node, FlwVariables.WithForm(execution.Variables));
                if (branch == null) throw new FlwEngineException($"条件分支[{node.NodeName}]未命中任何分支");
                await ExecuteAsync(session, execution, branch.ChildNode ?? branch, cancellationToken);
                return;
            }

            case FlwNodeType.Parallel:
            case FlwNodeType.Inclusive:
            {
                var branches = node.GetBranchNodes();
                var view = FlwVariables.WithForm(execution.Variables);
                var selected = node.Type == FlwNodeType.Parallel
                    ? branches
                    : branches.Where(x => FlwConditionEvaluator.Evaluate(x.Props?.Expression, view)).ToList();
                if (selected.Count == 0) throw new FlwEngineException($"分支节点[{node.NodeName}]未命中任何分支");

                //  汇聚状态必须立刻落库：分支上的审批发生在后续请求，内存标记活不过一个请求
                FlwJoinState.Initialize(execution.Variables, node.NodeKey, selected.Select(x => x.NodeKey));
                await SaveExecutionAsync(session, execution, cancellationToken);

                foreach (var branch in selected) await ExecuteAsync(session, execution, branch.ChildNode ?? branch, cancellationToken);
                return;
            }

            case FlwNodeType.Route:
            {
                var view = FlwVariables.WithForm(execution.Variables);
                var branch = node.GetBranchNodes().FirstOrDefault(x =>
                    !string.IsNullOrWhiteSpace(x.Props?.TargetNodeKey) && FlwConditionEvaluator.Evaluate(x.Props?.Expression, view));
                var target = branch == null ? node.ChildNode : FlwNodeNavigator.Find(execution.Model, branch.Props.TargetNodeKey);
                await ExecuteAsync(session, execution, target ?? node.ChildNode, cancellationToken);
                return;
            }

            case FlwNodeType.Trigger:
            {
                //  触发器任务由外部（定时器/HTTP 回调）完成后调用 CompleteTriggerAsync 继续
                var triggerTask = await _store.CreateTaskAsync(execution.Instance, node, new List<FlwTaskActorInfo>(), cancellationToken);
                _callbacks.QueueTaskNotify(session, execution.Instance, triggerTask, null);
                return;
            }

            case FlwNodeType.CallProcess:
                await _children.StartAsync(session, execution, node, this, cancellationToken);
                return;

            default:
                await ExecuteAsync(session, execution, node.ChildNode, cancellationToken);
                return;
        }
    }

    /// <summary>
    ///     节点流转到后继：汇聚判定与末端收尾由 <see cref="FlwNodeAdvancer" /> 决定
    /// </summary>
    public async Task AdvanceAsync(FlwSession session, FlwExecution execution, FlwNodeModel node, CancellationToken cancellationToken)
    {
        var decision = FlwNodeAdvancer.Decide(execution.Model, node, execution.Variables);
        switch (decision.Outcome)
        {
            case FlwNodeOutcome.WaitJoin:
                //  汇聚未完成：本次到达的分支必须落库，否则剩余分支到达时读不到已到达集合
                await SaveExecutionAsync(session, execution, cancellationToken);
                return;

            case FlwNodeOutcome.Advance:
                await ExecuteAsync(session, execution, decision.Node, cancellationToken);
                return;

            default:
                await CompleteInstanceAsync(session, execution, FlwInstanceState.Approved, cancellationToken);
                return;
        }
    }

    /// <summary>
    ///     结束实例：归档全部活动任务、更新实例状态、子流程结束时唤醒父流程
    /// </summary>
    public async Task CompleteInstanceAsync(FlwSession session, FlwExecution execution, FlwInstanceState state,
        CancellationToken cancellationToken)
    {
        if (execution.Instance.InstanceState != FlwInstanceState.Running) return;
        execution.Instance.LastUpdater = execution.Operator?.Name;
        execution.Instance.LastUpdaterId = long.TryParse(execution.Operator?.Id, out var operatorId) ? operatorId : execution.Instance.LastUpdaterId;

        var taskState = state switch
        {
            FlwInstanceState.Approved => FlwTaskState.Completed,
            FlwInstanceState.Rejected => FlwTaskState.Rejected,
            FlwInstanceState.Revoked => FlwTaskState.Revoked,
            FlwInstanceState.Timeout => FlwTaskState.Timeout,
            _ => FlwTaskState.Terminated
        };
        var action = state switch
        {
            FlwInstanceState.Rejected => FlwTaskAction.Reject,
            FlwInstanceState.Revoked => FlwTaskAction.Revoke,
            _ => FlwTaskAction.AutoComplete
        };

        await _store.ArchiveNodeTasksAsync(execution.Instance.Id, null, taskState, action, execution.Operator, null, cancellationToken);
        await _store.FinishInstanceAsync(execution.Instance, state, cancellationToken);

        //  业务回写走事务内同步回调（与实例落库同生共死），完结通知走提交后队列
        await _callbacks.NotifyInstanceStateChangedAsync(session, execution, state, cancellationToken);
        _callbacks.QueueInstanceFinished(session, execution, state);

        if (execution.Instance.ParentInstanceId > 0 && state == FlwInstanceState.Approved)
            await _children.AdvanceParentAsync(session, execution.Instance, this, cancellationToken);
    }

    /// <summary>
    ///     保存实例：先把执行上下文的变量回写实例列，再落库。
    ///     <para>所有保存都必须走这里 —— 引擎在并行汇聚、变量合并时会直接改
    ///     <c>execution.Variables</c>，不同步就会出现"内存里对、库里没有"，
    ///     后续请求读不到汇聚标记，分支判定随之失效。</para>
    /// </summary>
    public async Task SaveExecutionAsync(FlwSession session, FlwExecution execution, CancellationToken cancellationToken)
    {
        execution.Instance.Variable = FlwJsonHelper.Serialize(execution.Variables);
        await _store.SaveInstanceAsync(execution.Instance, cancellationToken);
    }

    /// <summary>
    ///     新建任务并发出通知（下一节点、顺签放行复用）
    /// </summary>
    public async Task<FlwTaskInfo> CreateTaskAsync(FlwSession session, FlwInstanceInfo instance, FlwNodeModel node,
        List<FlwTaskActorInfo> actors, CancellationToken cancellationToken)
    {
        var task = await _store.CreateTaskAsync(instance, node, actors, cancellationToken);
        _callbacks.QueueTaskNotify(session, instance, task, actors);
        return task;
    }

    /// <summary>
    ///     按计划建任务：一个分组一个任务，每个任务单独发通知
    /// </summary>
    private async Task<List<FlwTaskInfo>> CreatePlanTasksAsync(FlwSession session, FlwExecution execution, FlwNodeModel node,
        FlwTaskPlan plan, CancellationToken cancellationToken)
    {
        var created = new List<FlwTaskInfo>(plan.TaskGroups.Count);
        foreach (var group in plan.TaskGroups)
        {
            var groupActors = group.ToList();
            created.Add(await CreateTaskAsync(session, execution.Instance, node, groupActors, cancellationToken));
        }
        return created;
    }

    /// <summary>
    ///     条件分支选择：按 JSON 定义顺序取第一个成立的；全部不成立落到默认分支
    /// </summary>
    private static FlwNodeModel SelectConditionBranch(FlwNodeModel node, IReadOnlyDictionary<string, object> variables)
    {
        FlwNodeModel defaultBranch = null;
        foreach (var branch in node.GetBranchNodes())
        {
            if (string.IsNullOrWhiteSpace(branch.Props?.Expression))
            {
                defaultBranch ??= branch;
                continue;
            }
            if (FlwConditionEvaluator.Evaluate(branch.Props.Expression, variables)) return branch;
        }
        return defaultBranch;
    }

    /// <summary>
    ///     模型办理人转任务参与者（creator 取实例发起人；superior 依赖组织数据，未接入时跳过）
    /// </summary>
    private async Task<List<FlwTaskActorInfo>> ResolveActorsAsync(FlwExecution execution, FlwNodeModel node,
        CancellationToken cancellationToken)
    {
        var actors = await _actorProvider.ResolveAsync(new FlwActorResolveContext
        {
            Instance = execution.Instance,
            Node = node,
            Creator = execution.Operator
        }, cancellationToken);

        return actors ?? new List<FlwTaskActorInfo>();
    }
}
