using Findx.Data;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;
using Microsoft.Extensions.Logging;

namespace Findx.Extensions.WorkflowCore.Engine.Sign;

/// <summary>
///     签核人员调整：加签与减签
///     <para>从 <see cref="FlowCommandService" /> 剥离的"人员编排"部分 —— 这两个动作分支最多
///     （会签每人一条任务、顺签排队、或签共用任务；减签还要区分归档/删人/顺签重排），
///     单独成类后命令服务只做入口编排</para>
/// </summary>
public sealed class FlwSignService
{
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly FlwStore _store;
    private readonly NodeExecutor _nodeExecutor;
    private readonly FlwCallbackDispatcher _callbacks;
    private readonly FlwTaskContextLoader _contexts;
    private readonly ILogger _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="unitOfWorkManager">工作单元管理器</param>
    /// <param name="store">工作流存储</param>
    /// <param name="nodeExecutor">节点执行器</param>
    /// <param name="callbacks">回调分发</param>
    /// <param name="contexts">任务上下文载入</param>
    /// <param name="logger">日志</param>
    public FlwSignService(IUnitOfWorkManager unitOfWorkManager, FlwStore store, NodeExecutor nodeExecutor,
        FlwCallbackDispatcher callbacks, FlwTaskContextLoader contexts, ILogger<FlwSignService> logger)
    {
        _unitOfWorkManager = unitOfWorkManager;
        _store = store;
        _nodeExecutor = nodeExecutor;
        _callbacks = callbacks;
        _contexts = contexts;
        _logger = logger;
    }

    /// <summary>
    ///     加签：在当前节点临时追加审批人，不改变流程预设
    /// </summary>
    /// <remarks>
    ///     必须按参与类型分派：会签每人一条任务、顺签排在队尾、或签/单人加入当前任务。
    ///     一律塞进当前任务会让会签退化成或签（任一人同意就流转）、让顺签失去顺序语义。
    /// </remarks>
    public Task AddSignAsync(long taskId, FlwCreator actor, List<FlwActorModel> actors, CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            if (actors == null || actors.Count == 0) throw new FlwEngineException("加签人员不能为空");

            var context = await _contexts.LoadAsync(taskId, actor, cancellationToken);
            var task = context.Task;
            var items = actors.Where(x => !string.IsNullOrWhiteSpace(x.Id)).Select(x =>
            {
                //  未传类型按用户处理（兼容老调用方）；传了却解析不出类型（如 superior、拼错）必须报错，
                //  否则会被静默当成普通用户加签，任务派给一个不存在的人
                var actorType = FlwActorType.User;
                if (!string.IsNullOrWhiteSpace(x.Type) && !FlwActorTypeParser.TryParse(x.Type, out actorType))
                    throw new FlwEngineException($"加签不支持参与类型[{x.Type}]，请指定具体用户、角色或部门");

                return new FlwTaskActorInfo
                {
                    TaskId = task.Id,
                    InstanceId = task.InstanceId,
                    ActorId = x.Id,
                    ActorName = x.Name,
                    ActorType = actorType,
                    Weight = x.Weight <= 0 ? 1 : x.Weight,
                    //  标记为并加签：只有并加签人员可以被减签撤销，预设审批人不在可减范围
                    Source = FlwActorSource.ConcurrencySign
                };
            }).ToList();
            if (items.Count == 0) throw new FlwEngineException("加签人员缺少标识");

            switch (task.PerformType)
            {
                //  会签：每人一条独立任务，否则会签剩余计数不增加，节点被提前放行
                case FlwPerformType.Countersign:
                {
                    var node = FlwNodeNavigator.Find(context.Execution.Model, task.TaskKey)
                               ?? throw new FlwEngineException($"任务[{taskId}]对应的节点在流程模型中不存在：{task.TaskKey}");
                    foreach (var item in items)
                    {
                        var added = await _nodeExecutor.CreateTaskAsync(session, context.Execution.Instance, node,
                            new List<FlwTaskActorInfo> { item }, cancellationToken);
                        _callbacks.QueueTaskNotify(session, context.Execution.Instance, added,
                            new List<FlwTaskActorInfo> { item });
                    }
                    break;
                }

                //  顺签：有序审批，加签只能排在队尾，不能插到当前办理人前面
                case FlwPerformType.SequenceSign:
                {
                    var queue = FlwStore.GetSequenceActors(task);
                    queue.AddRange(items);
                    await _store.SetSequenceActorsAsync(task, queue, cancellationToken);
                    break;
                }

                default:
                    await _store.AddActorsAsync(task, items, actor, FlwActorSource.ConcurrencySign, cancellationToken);
                    break;
            }

            //  加签同样不结束任务，单独留痕便于追溯"谁给这一节点加了几个人"
            await _store.TryAddOperationAsync(task, FlwTaskAction.AddSign, actor,
                string.Join(",", items.Select(x => x.ActorId)),
                string.Join(",", items.Select(x => x.ActorName)), null, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    ///     减签：移除尚未办理的参与者
    ///     <para>与加签对称，不改任务状态。三条硬约束：不能减掉本人（应走转办）、
    ///     至少保留一名审批人、只处理确实挂在该任务上的参与者</para>
    /// </summary>
    public Task ReduceSignAsync(long taskId, FlwCreator actor, List<string> actorIds, CancellationToken cancellationToken = default)
    {
        return FlwSession.RunAsync(_unitOfWorkManager, _store, _logger, async session =>
        {
            if (actorIds == null || actorIds.Count == 0) throw new FlwEngineException("减签人员不能为空");

            var context = await _contexts.LoadAsync(taskId, actor, cancellationToken);
            var task = context.Task;

            var targets = actorIds.Where(x => !string.IsNullOrWhiteSpace(x))
                                  .Distinct(StringComparer.Ordinal)
                                  .ToList();
            if (targets.Count == 0) throw new FlwEngineException("减签人员缺少标识");

            //  本人正在办理这个任务，把自己减掉等于转办；走转办才能把任务交给别人
            if (targets.Contains(actor.Id)) throw new FlwEngineException("不能将本人从参与者中移除，如需交由他人处理请使用转办");

            //  必须按「节点」而不是「当前任务」判断：会签每人一个任务，要减的人往往挂在别的任务上
            var nodeTasks = (await _store.GetNodeTasksAsync(task.InstanceId, task.TaskKey, cancellationToken))
                            .Where(x => x.TaskType == FlwTaskType.Approval)
                            .ToList();
            var nodeActors = await _store.GetActorsAsync(nodeTasks.Select(x => x.Id).ToList(), cancellationToken);

            //  顺签只有当前办理人挂在任务上，其余人在任务变量队列里；不把队列纳入全集，
            //  队列里的并加签人员既不会出现在面板的可减签列表里，也减不掉
            var sequenceQueues = nodeTasks
                                 .Select(x => new { TaskId = x.Id, Queue = FlwStore.GetSequenceActors(x) })
                                 .Where(x => x.Queue.Count > 0)
                                 .ToDictionary(x => x.TaskId, x => x.Queue);

            //  减签的语义是「撤销并加签」：只有并加签进来的人可减。
            //  流程预设审批人属于流程设计的一部分，前/后加签按主流产品约定也不提供减签，
            //  这些都必须明确拒绝，不能悄悄放过去。
            var allNodeActors = nodeActors.Concat(sequenceQueues.SelectMany(x => x.Value)).ToList();
            if (targets.Any(t => allNodeActors.Any(x => x.ActorId == t && x.Source != FlwActorSource.ConcurrencySign)))
                throw new FlwEngineException("减签只能撤销并加签进来的审批人；流程预设审批人请通过转办或调整流程处理");

            var removableQueues = sequenceQueues
                                  .Select(x => new { TaskId = x.Key, Queue = x.Value.Where(y => y.Source == FlwActorSource.ConcurrencySign).ToList() })
                                  .Where(x => x.Queue.Count > 0)
                                  .ToDictionary(x => x.TaskId, x => x.Queue);

            //  必须传「节点全量参与者」：Build 内部按可减签来源过滤，若只传可减的人，
            //  「该任务的人是否被减光」会失去对照，预设审批人也被算作已减 → 整个任务被误归档
            var plan = FlwReduceSignPlan.Build(nodeActors, targets, removableQueues);
            if (plan.RemovedCount == 0) throw new FlwEngineException("所选人员不是该节点可减签的加签人员，请刷新后重试");

            //  会签/或签/顺签都要保留至少一个人，否则节点无人可办、流程卡死；
            //  顺签排队人员不占参与者行，必须并入总数判断
            var totalActors = nodeActors.Count + sequenceQueues.Sum(x => x.Value.Count);
            if (totalActors - plan.RemovedCount <= 0) throw new FlwEngineException("减签后至少需要保留一名审批人");

            var nodeTaskMap = nodeTasks.ToDictionary(x => x.Id);

            //  整任务减掉：归档任务，避免留下无人可办的空任务把会签卡死
            foreach (var taskId in plan.TasksToArchive)
            {
                if (!nodeTaskMap.TryGetValue(taskId, out var nodeTask)) continue;
                await _store.ArchiveTaskAsync(nodeTask, FlwTaskState.Terminated, FlwTaskAction.ReduceSign, actor,
                    "减签移除", cancellationToken: cancellationToken);
            }

            //  只减部分人：删参与者行，任务继续由剩下的人办理
            foreach (var (taskId, actorIds) in plan.ActorsToRemove)
            {
                if (!nodeTaskMap.TryGetValue(taskId, out var nodeTask)) continue;
                await _store.RemoveActorsAsync(nodeTask, actorIds, cancellationToken);
            }

            //  顺签：按有序名单重排。减掉的若是当前办理人，队首顺延接手同一条任务，
            //  并单独通知新办理人（不通知的话他的待办里看不到这条任务）
            foreach (var (nodeTaskId, reorder) in plan.SequenceReorders)
            {
                if (!nodeTaskMap.TryGetValue(nodeTaskId, out var nodeTask)) continue;

                if (reorder.PromotedActor != null)
                {
                    var currentIds = nodeActors
                                     .Where(x => x.TaskId == nodeTaskId)
                                     .Select(x => x.ActorId)
                                     .Where(x => !string.IsNullOrWhiteSpace(x))
                                     .ToList();
                    if (currentIds.Count > 0) await _store.RemoveActorsAsync(nodeTask, currentIds, cancellationToken);

                    var promoted = new List<FlwTaskActorInfo> { reorder.PromotedActor };
                    //  来源随人一起继承：被提上来的若本身是并加签人员，仍然可以被继续减签
                    await _store.AddActorsAsync(nodeTask, promoted, actor, reorder.PromotedActor.Source, cancellationToken);

                    //  换了办理人，未读标记要回到新办理人身上
                    nodeTask.Viewed = 0;
                    _callbacks.QueueTaskNotify(session, context.Execution.Instance, nodeTask, promoted);
                }

                await _store.SetSequenceActorsAsync(nodeTask, reorder.Queue, cancellationToken);
            }

            await _store.TryAddOperationAsync(task, FlwTaskAction.ReduceSign, actor,
                string.Join(",", plan.RemovedActors.Select(x => x.ActorId)),
                string.Join(",", plan.RemovedActors.Select(x => x.ActorName)), null, cancellationToken);
        }, cancellationToken);
    }
}
