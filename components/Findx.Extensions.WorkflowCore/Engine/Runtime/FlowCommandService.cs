using Findx.Data;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;
using Microsoft.Extensions.Logging;

namespace Findx.Extensions.WorkflowCore.Engine.Runtime;

/// <summary>
///     流程写操作：发起、同意、拒绝、撤销、终止、转办、加签、跳转、反审核、触发器回调
///     <para>每个入口统一走 <see cref="FlwSession.RunAsync" />：开启工作单元 → 执行业务动作 → 提交 → 提交后回调</para>
/// </summary>
public sealed class FlowCommandService
{
    private readonly FlwStore _store;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly NodeExecutor _nodeExecutor;
    private readonly FlwCallbackDispatcher _callbacks;
    private readonly FlwBusinessAdapterRegistry _adapterRegistry;
    private readonly FlwSignService _signService;
    private readonly FlwTaskContextLoader _contexts;
    private readonly ILogger<FlowCommandService> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    public FlowCommandService(FlwStore store, IUnitOfWorkManager unitOfWorkManager, NodeExecutor nodeExecutor,
        FlwCallbackDispatcher callbacks, FlwBusinessAdapterRegistry adapterRegistry, FlwSignService signService,
        FlwTaskContextLoader contexts, ILogger<FlowCommandService> logger)
    {
        _store = store;
        _unitOfWorkManager = unitOfWorkManager;
        _nodeExecutor = nodeExecutor;
        _callbacks = callbacks;
        _adapterRegistry = adapterRegistry;
        _signService = signService;
        _contexts = contexts;
        _logger = logger;
    }

    /// <summary>
    ///     发起流程
    /// </summary>
    public async Task<FlwInstanceInfo> StartAsync(FlwStartArgs args, CancellationToken cancellationToken = default)
    {
        if (args == null || string.IsNullOrWhiteSpace(args.Creator?.Id)) throw new FlwEngineException("发起人不能为空");

        var process = await _store.GetProcessAsync(args.ProcessKey, args.ProcessId, cancellationToken);
        if (process == null) throw new FlwEngineException($"流程定义不存在：{args.ProcessKey ?? args.ProcessId.ToString()}");
        if (process.Status != 1) throw new FlwEngineException($"流程[{process.Name}]未发布或已停用");

        var model = FlwModelParser.Parse(process.ModelContent, process.Code, process.Name, process.Type);

        //  业务类型显式传入优先，否则取流程定义上的
        var businessType = string.IsNullOrWhiteSpace(args.BusinessType) ? process.BusinessType : args.BusinessType;
        var adapter = _adapterRegistry.Get(businessType);
        if (adapter != null && args.BusinessId <= 0)
            throw new FlwEngineException($"流程[{process.Name}]已绑定业务类型[{businessType}]，发起时业务主键不能为空");

        return await FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            FlwBusinessInfo business = null;
            if (adapter != null)
            {
                business = await adapter.LoadAsync(args.BusinessId, cancellationToken);
                var checkContext = new FlwBusinessContext
                {
                    Business = business,
                    UnitOfWork = session.UnitOfWork,
                    Operator = args.Creator
                };
                var allowed = await adapter.OnBeforeStartAsync(checkContext, cancellationToken);
                if (!allowed) throw new FlwEngineException($"业务单据[{args.BusinessId}]不满足发起条件");
                business ??= new FlwBusinessInfo { BusinessType = businessType, BusinessId = args.BusinessId, BusinessCode = args.BusinessKey };
            }

            //  同一业务单据同时只允许一条审批中的流程：两条并行流会各自回写单据状态，
            //  审批人也会看到重复待办，业务侧无法判断以哪条为准。
            //  注意这是发起前校验，并发窗口需业务侧唯一约束兜底（引擎不持有业务表）
            if (args.BusinessId > 0 && !string.IsNullOrWhiteSpace(businessType))
            {
                var running = await _store.GetInstanceByBusinessAsync(businessType, args.BusinessId, cancellationToken);
                if (running is { InstanceState: FlwInstanceState.Running })
                    throw new FlwEngineException($"业务单据[{args.BusinessKey ?? args.BusinessId.ToString()}]已有审批中的流程，请勿重复发起");
            }

            var instance = await _store.CreateInstanceAsync(process, process.ModelContent, args, 0, cancellationToken);
            var execution = new FlwExecution
            {
                Instance = instance,
                Model = model,
                Variables = args.Variables ?? new Dictionary<string, object>(),
                Operator = args.Creator
            };

            await _nodeExecutor.ExecuteAsync(session, execution, model.Root.ChildNode, cancellationToken);
            await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);

            //  发起成功：业务侧在此把单据置为「待审核」，与实例落库同一事务
            if (adapter != null)
            {
                var context = new FlwBusinessContext
                {
                    Instance = instance,
                    Business = business,
                    UnitOfWork = session.UnitOfWork,
                    Operator = args.Creator
                };
                await adapter.OnInstanceStateChangedAsync(context, FlwInstanceState.Running, cancellationToken);
            }

            return instance;
        }, cancellationToken);
    }

    /// <summary>
    ///     同意
    /// </summary>
    public Task ApproveAsync(long taskId, FlwCreator actor, string comment = null, Dictionary<string, object> variables = null,
        CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            var context = await _contexts.LoadAsync(taskId, actor, cancellationToken);
            var execution = context.Execution;
            execution.LastComment = comment;

            if (variables is { Count: > 0 })
            {
                //  纵深防御：即使调用方绕过 Controller，也不允许外部写入引擎保留键
                foreach (var item in variables)
                    if (!FlwEngineKeys.IsReserved(item.Key) || FlwEngineKeys.IsClientVariable(item.Key))
                        execution.Variables[item.Key] = item.Value;
                execution.Instance.Variable = FlwJsonHelper.Serialize(execution.Variables);
            }

            var task = context.Task;
            var sequenceRest = FlwStore.GetSequenceActors(task);
            task.Viewed = 1;

            //  抢占任务：并发/重复提交时只有第一个请求能删到任务行，其余在此失败，
            //  不会出现"两个人都同意 → 下一节点建两条任务"
            if (!await _store.TryClaimTaskAsync(task, FlwTaskState.Completed, FlwTaskAction.Agree, actor, comment, cancellationToken))
                throw new FlwEngineException($"任务[{taskId}]已被处理，请刷新后重试");

            //  节点级回调：每办完一个人的「同意」都触发一次，此时实例可能仍在审批中
            await _callbacks.NotifyTaskCompletedAsync(session, execution, task, FlwTaskAction.Agree, cancellationToken);

            var node = FlwNodeNavigator.Find(execution.Model, task.TaskKey);
            if (node == null) throw new FlwEngineException($"任务[{taskId}]对应的节点在流程模型中不存在：{task.TaskKey}");

            var remaining = (await _store.GetNodeTasksAsync(execution.Instance.Id, task.TaskKey, cancellationToken))
                .Where(x => x.TaskType == FlwTaskType.Approval)
                .ToList();

            switch (FlwPerformDecision.Decide(task.PerformType, remaining.Count, sequenceRest.Count))
            {
                case FlwNodeOutcome.Advance:
                    //  或签：本人办理即视为节点办结，其余人的任务一并自动完成
                    //  兄弟任务按各自参与者归因，不能记成本人「同意」
                    if (task.PerformType == FlwPerformType.OrSign && remaining.Count > 0)
                        await _store.ArchiveSiblingTasksAsync(remaining, FlwTaskState.Completed, "或签-他人已处理", cancellationToken);
                    await _nodeExecutor.AdvanceAsync(session, execution, node, cancellationToken);
                    break;

                case FlwNodeOutcome.NextSequence:
                    //  顺签：给下一位办理人放行，其余继续排队；放行的人同样要收到待办通知
                    var nextTask = await _nodeExecutor.CreateTaskAsync(session, execution.Instance, node,
                        new List<FlwTaskActorInfo> { sequenceRest[0] }, cancellationToken);
                    if (sequenceRest.Count > 1) await _store.SetSequenceActorsAsync(nextTask, sequenceRest.Skip(1).ToList(), cancellationToken);
                    break;

                default:
                    //  会签：其余参与者尚未办完，停在当前节点
                    break;
            }

            await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    ///     拒绝（targetNodeKey 指定回退节点；endProcess=true 直接结束流程）
    /// </summary>
    public Task RejectAsync(long taskId, FlwCreator actor, string comment = null, string targetNodeKey = null, bool endProcess = false,
        CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            var context = await _contexts.LoadAsync(taskId, actor, cancellationToken);
            var execution = context.Execution;
            execution.LastComment = comment;
            var task = context.Task;

            //  先抢占当前任务，其余同节点任务（会签其他人）随后一并归档
            if (!await _store.TryClaimTaskAsync(task, FlwTaskState.Rejected, FlwTaskAction.Reject, actor, comment, cancellationToken))
                throw new FlwEngineException($"任务[{taskId}]已被处理，请刷新后重试");

            //  会签其余成员的任务因他人驳回而终止：按各自参与者归因，不能记成驳回人
            var siblings = await _store.GetNodeTasksAsync(execution.Instance.Id, task.TaskKey, cancellationToken);
            await _store.ArchiveSiblingTasksAsync(siblings, FlwTaskState.RejectTerminated, "会签-他人驳回", cancellationToken);

            //  节点级回调：拒绝也触发（退回上一节点时实例仍是审批中）
            await _callbacks.NotifyTaskCompletedAsync(session, execution, task, FlwTaskAction.Reject, cancellationToken);

            if (endProcess)
            {
                await _nodeExecutor.CompleteInstanceAsync(session, execution, FlwInstanceState.Rejected, cancellationToken);
                await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);
                return;
            }

            //  退回发起人：本引擎没有「发起人填写节点」，root 就是流程起点。
            //  若按普通节点处理（ExecuteAsync(root) → 第一个审批节点），结果是「同一批审批人再审一遍同样内容」，
            //  发起人既拿不到待办也改不了数据 —— 与 rejectPolicy=creator 的语义不符。
            //  正确做法是本次审批结束（Rejected），发起人修改后重新发起。
            if (!string.IsNullOrWhiteSpace(targetNodeKey) && targetNodeKey == execution.Model.Root?.NodeKey)
            {
                _logger.LogDebug("驳回至发起人：实例[{No}]结束为已拒绝，等待发起人重新发起", execution.Instance.InstanceNo);
                await _nodeExecutor.CompleteInstanceAsync(session, execution, FlwInstanceState.Rejected, cancellationToken);
                await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);
                return;
            }

            //  驳回默认回退到拓扑上的前一个审批节点；显式指定则按指定节点
            var target = string.IsNullOrWhiteSpace(targetNodeKey)
                ? FlwNodeNavigator.FindPreviousApprovalNode(execution.Model, task.TaskKey)
                : FlwNodeNavigator.Find(execution.Model, targetNodeKey);

            if (target == null)
            {
                await _nodeExecutor.CompleteInstanceAsync(session, execution, FlwInstanceState.Rejected, cancellationToken);
            }
            else
            {
                await _nodeExecutor.ExecuteAsync(session, execution, target, cancellationToken);
            }
            await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    ///     撤销（发起人撤回审批中的流程）
    /// </summary>
    public Task RevokeAsync(long instanceId, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            var instance = await _store.GetInstanceAsync(instanceId, cancellationToken);
            if (instance == null) throw new FlwEngineException($"流程实例不存在：{instanceId}");
            if (instance.InstanceState != FlwInstanceState.Running) throw new FlwEngineException("流程实例已结束，不能撤销");
            if (actor == null || instance.CreatorId?.ToString() != actor.Id) throw new FlwEngineException("仅发起人可撤销流程");

            var execution = await _contexts.BuildExecutionAsync(instance, actor, cancellationToken);
            execution.LastComment = comment;
            await _nodeExecutor.CompleteInstanceAsync(session, execution, FlwInstanceState.Revoked, cancellationToken);
            await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    ///     强制终止（管理员/业务作废场景，不校验发起人）
    /// </summary>
    public Task TerminateAsync(long instanceId, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            var instance = await _store.GetInstanceAsync(instanceId, cancellationToken);
            if (instance == null) throw new FlwEngineException($"流程实例不存在：{instanceId}");
            if (instance.InstanceState != FlwInstanceState.Running) throw new FlwEngineException("流程实例已结束，不能终止");

            //  强制终止：管理员/业务作废等场景，不要求发起人身份
            var execution = await _contexts.BuildExecutionAsync(instance, actor, cancellationToken);
            execution.LastComment = comment;
            if (actor != null) execution.Operator = actor;
            execution.Instance.LastUpdater = actor?.Name;
            await _nodeExecutor.CompleteInstanceAsync(session, execution, FlwInstanceState.Terminated, cancellationToken);
            await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    ///     转办
    /// </summary>
    public Task TransferAsync(long taskId, FlwCreator actor, FlwCreator target, CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            if (target == null || string.IsNullOrWhiteSpace(target.Id)) throw new FlwEngineException("转办目标人不能为空");

            var context = await _contexts.LoadAsync(taskId, actor, cancellationToken);
            var task = context.Task;
            var newActors = new List<FlwTaskActorInfo>
            {
                new()
                {
                    TaskId = task.Id,
                    InstanceId = task.InstanceId,
                    ActorId = target.Id,
                    ActorName = target.Name,
                    ActorType = FlwActorType.User,
                    Weight = 1
                }
            };
            await _store.ReplaceActorsAsync(task, newActors, actor, cancellationToken);

            //  转办不结束任务，只换参与者：必须单独留痕，否则追溯时看不到「谁把任务转给了谁」
            //  留痕属审计旁路，失败不应把已经生效的转办退回去（见 TryAddOperationAsync 注释）
            await _store.TryAddOperationAsync(task, FlwTaskAction.Transfer, actor, target.Id, target.Name, null, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    ///     加签：在当前节点临时追加审批人（实现见 <see cref="FlwSignService" />）
    /// </summary>
    public Task AddSignAsync(long taskId, FlwCreator actor, List<FlwActorModel> actors, CancellationToken cancellationToken = default)
    {
        return _signService.AddSignAsync(taskId, actor, actors, cancellationToken);
    }

    /// <summary>
    ///     减签：撤销并加签进来的审批人（实现见 <see cref="FlwSignService" />）
    /// </summary>
    public Task ReduceSignAsync(long taskId, FlwCreator actor, List<string> actorIds, CancellationToken cancellationToken = default)
    {
        return _signService.ReduceSignAsync(taskId, actor, actorIds, cancellationToken);
    }

    /// <summary>
    ///     跳转（任意节点跳转到目标节点）
    /// </summary>
    public Task JumpAsync(long taskId, FlwCreator actor, string targetNodeKey, string comment = null,
        CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            var context = await _contexts.LoadAsync(taskId, actor, cancellationToken);
            var execution = context.Execution;
            var target = FlwNodeNavigator.Find(execution.Model, targetNodeKey);
            if (target == null) throw new FlwEngineException($"跳转目标节点不存在：{targetNodeKey}");

            //  跳转同样要抢占：否则双击会重复跳转，目标节点建出两批任务
            if (!await _store.TryClaimTaskAsync(context.Task, FlwTaskState.Jump, FlwTaskAction.Jump, actor, comment, cancellationToken))
                throw new FlwEngineException($"任务[{taskId}]已被处理，请刷新后重试");

            //  同节点其他人的任务随跳转终止，归因给各自参与者
            var siblings = await _store.GetNodeTasksAsync(execution.Instance.Id, context.Task.TaskKey, cancellationToken);
            await _store.ArchiveSiblingTasksAsync(siblings, FlwTaskState.Terminated, "跳转-同节点任务终止", cancellationToken);

            await _nodeExecutor.ExecuteAsync(session, execution, target, cancellationToken);
            await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    ///     撤销已通过的实例（业务侧反审核用）
    /// </summary>
    public Task<bool> RevokeFinishedByBusinessAsync(string businessType, long businessId, FlwCreator actor, string comment = null,
        CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            var instance = await _store.GetInstanceByBusinessAsync(businessType, businessId, cancellationToken);
            if (instance == null) return false;
            if (instance.InstanceState == FlwInstanceState.Running)
                throw new FlwEngineException("流程仍在审批中，请使用「撤回」而不是反审核");
            if (instance.InstanceState == FlwInstanceState.Revoked) return true;
            if (instance.InstanceState != FlwInstanceState.Approved) return false;

            instance.LastUpdater = actor?.Name;
            if (long.TryParse(actor?.Id, out var operatorId)) instance.LastUpdaterId = operatorId;

            //  归档的历史实例状态一并改掉，列表里才不会继续显示「已通过」。
            //  刻意不调用 NotifyInstanceStateChangedAsync：反审核的单据回写由业务侧负责，
            //  再回调一次适配器会把单据重新推到草稿/已作废等状态
            await _store.FinishInstanceAsync(instance, FlwInstanceState.Revoked, cancellationToken);
            return true;
        }, cancellationToken);
    }

    /// <summary>
    ///     完成触发器/子流程挂起任务
    /// </summary>
    public Task CompleteTriggerAsync(long taskId, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        //  仅供框架内部 Job 调用；操作人不能为空，否则审计列与办理记录会缺失
        if (actor == null || string.IsNullOrWhiteSpace(actor.Id))
            throw new FlwEngineException("触发器完成回调的操作人不能为空");

        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            var task = await _store.GetTaskAsync(taskId, cancellationToken);
            if (task == null) throw new FlwEngineException($"任务不存在或已处理：{taskId}");
            if (task.TaskType != FlwTaskType.Trigger) throw new FlwEngineException("该任务不是触发器任务");

            var instance = await _store.GetInstanceAsync(task.InstanceId, cancellationToken);
            if (instance == null || instance.InstanceState != FlwInstanceState.Running) throw new FlwEngineException("流程实例已结束");

            var execution = await _contexts.BuildExecutionAsync(instance, actor, cancellationToken);
            if (!await _store.TryClaimTaskAsync(task, FlwTaskState.Completed, FlwTaskAction.AutoComplete, actor, comment, cancellationToken))
                throw new FlwEngineException($"触发器任务[{taskId}]已被处理，请勿重复回调");
            await _nodeExecutor.AdvanceAsync(session, execution, FlwNodeNavigator.Find(execution.Model, task.TaskKey), cancellationToken);
            await _nodeExecutor.SaveExecutionAsync(session, execution, cancellationToken);
        }, cancellationToken);
    }
}
