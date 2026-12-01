using Findx.Extensions.WorkflowCore.Dtos.Component;
using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;
using Microsoft.Extensions.Logging;

namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     审批时间轴构建：把流程模型的审批/抄送节点，与历史任务、活动任务合并成节点维度的时间轴
/// </summary>
public sealed class FlwTimelineBuilder
{
    private readonly FlwStore _store;
    private readonly ILogger<FlwTimelineBuilder> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    public FlwTimelineBuilder(FlwStore store, ILogger<FlwTimelineBuilder> logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>
    ///     解析模型，只取审批与抄送节点（分支容器不展示）
    ///     <para>模型损坏时返回空列表让界面降级，但必须留下日志，否则前端只会看到"没有审批节点"</para>
    /// </summary>
    public List<FlwNodeModel> ParseNodes(string modelContent, string code, string name, ProcessType type)
    {
        if (string.IsNullOrWhiteSpace(modelContent)) return [];

        try
        {
            var model = FlwModelParser.Parse(modelContent, code, name, type);
            if (model?.Root == null) return [];

            return model.Root.Traverse()
                        .Where(x => x.Type is FlwNodeType.Approval or FlwNodeType.CarbonCopy)
                        .ToList();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "流程[{ProcessKey}]的模型解析失败，审批时间轴降级为空", code);
            return [];
        }
    }

    /// <summary>
    ///     构建节点维度时间轴
    /// </summary>
    /// <param name="nodes">模型里的审批/抄送节点</param>
    /// <param name="hisTasks">历史任务</param>
    /// <param name="activeTasks">活动任务</param>
    /// <param name="instanceId">流程实例ID：大于 0 时并入转办/加签留痕；预览态传 0</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<List<FlwTimelineNodeDto>> BuildAsync(List<FlwNodeModel> nodes, List<FlwHisTaskInfo> hisTasks, List<FlwTaskInfo> activeTasks, long instanceId = 0, CancellationToken cancellationToken = default)
    {
        var result = new List<FlwTimelineNodeDto>();

        //  参与者与留痕各取一次，避免按节点逐个查询（原先每个活动任务一次查库）
        var activeActors = await _store.GetActorsAsync(activeTasks.Select(x => x.Id).ToList(), cancellationToken);
        var activeActorMap = activeActors.GroupBy(x => x.TaskId).ToDictionary(x => x.Key, x => x.ToList());

        //  已办任务的办理人不能直接读 FlwHisTaskInfo.LastUpdater：那是"最后更新人"语义，
        //  且审计字段配置为 CanInsert=false 时插入恒为 NULL（历史数据整表为空），
        //  前端只能显示"未知办理人"。这里按任务取历史参与者作为可靠来源，LastUpdater 仅作优先值
        var hisActors = await _store.GetArchivedActorsAsync(hisTasks.Select(x => x.Id).ToList(), cancellationToken);
        var hisActorMap = hisActors.GroupBy(x => x.TaskId).ToDictionary(x => x.Key, x => x.ToList());

        var operations = await _store.GetOperationsAsync(instanceId, cancellationToken);

        foreach (var node in nodes)
        {
            var hisNode = hisTasks.Where(x => x.TaskKey == node.NodeKey).ToList();
            var activeNode = activeTasks.Where(x => x.TaskKey == node.NodeKey).ToList();

            var item = new FlwTimelineNodeDto
            {
                NodeKey = node.NodeKey,
                NodeName = node.NodeName,
                State = ResolveNodeState(node, hisNode, activeNode),
                Total = hisNode.Count + activeNode.Count,
                Done = hisNode.Count(x => x.TaskState == FlwTaskState.Completed)
            };

            foreach (var his in hisNode.OrderBy(x => x.FinishTime))
            {
                item.Actors.Add(new FlwTimelineActorDto
                {
                    ActorName = ResolveHisActorName(his, hisActorMap),
                    Action = (int)his.Action,
                    Comment = his.Comment,
                    Time = his.FinishTime
                });
            }

            foreach (var active in activeNode)
            {
                if (!activeActorMap.TryGetValue(active.Id, out var actors)) continue;
                foreach (var actor in actors)
                {
                    //  -1 表示待处理（0 是"同意"，不能复用）
                    item.Actors.Add(new FlwTimelineActorDto { ActorName = actor.ActorName, Action = -1 });
                }
            }

            //  转办 / 加签 / 减签不改历史任务，只在操作记录表里，必须并进时间轴才看得到；
            //  动作值 3/4/5 前端已有文案，因此这里不需要前端配合
            //  评论（Comment）除外：它单独走面板的 comments 列表，并进时间轴会重复展示
            foreach (var operation in operations.Where(x => x.Action != FlwTaskAction.Comment && x.TaskKey == node.NodeKey).OrderBy(x => x.CreatedTime))
            {
                item.Actors.Add(new FlwTimelineActorDto
                {
                    ActorName = operation.OperatorName,
                    Action = (int)operation.Action,
                    Comment = FlwOperationSummary.Describe(operation),
                    Time = operation.CreatedTime
                });
            }

            result.Add(item);
        }

        return result;

    }

    /// <summary>
    ///     解析已办任务的办理人名称
    ///     <para>优先用历史任务上的最后更新人（就是实际点下同意/拒绝的人），
    ///     为空时回落到该任务的参与者快照；两者都取不到才返回 null 交给界面降级</para>
    /// </summary>
    /// <param name="his"></param>
    /// <param name="hisActorMap"></param>
    /// <returns></returns>
    private static string ResolveHisActorName(FlwHisTaskInfo his, Dictionary<long, List<FlwHisTaskActorInfo>> hisActorMap)
    {
        if (!string.IsNullOrWhiteSpace(his.LastUpdater)) return his.LastUpdater;

        if (!hisActorMap.TryGetValue(his.Id, out var actors) || actors.Count == 0) return null;

        var names = actors.Select(x => x.ActorName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();

        //  会签节点一条任务只对应一个办理人；万一出现多参与者，按"、"拼接而不是只取第一个
        return names.Count == 0 ? null : string.Join("、", names);
    }

    /// <summary>
    ///     节点状态归一：待处理 / 处理中 / 已通过 / 已驳回 / 已跳过 / 抄送
    /// </summary>
    /// <param name="node"></param>
    /// <param name="hisTasks"></param>
    /// <param name="activeTasks"></param>
    /// <returns></returns>
    private static int ResolveNodeState(FlwNodeModel node, List<FlwHisTaskInfo> hisTasks, List<FlwTaskInfo> activeTasks)
    {
        if (node.Type == FlwNodeType.CarbonCopy) return (int)FlwTimelineNodeState.CarbonCopy;
        if (activeTasks.Count > 0) return (int)FlwTimelineNodeState.Running;
        if (hisTasks.Count == 0) return (int)FlwTimelineNodeState.Pending;
        if (hisTasks.Any(x => x.TaskState == FlwTaskState.Rejected || x.TaskState == FlwTaskState.RejectTerminated))
            return (int)FlwTimelineNodeState.Rejected;
        if (hisTasks.All(x => x.TaskState == FlwTaskState.Completed || x.TaskState == FlwTaskState.Jump))
            return (int)FlwTimelineNodeState.Approved;
        return (int)FlwTimelineNodeState.Skipped;
    }
}
