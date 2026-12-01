using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Engine.Sign;

/// <summary>
///     节点建任务计划：把「一个审批节点该建几个任务、每个任务挂哪些人」从引擎里剥出来，
///     避免参与者类型的分支散落在 <c>ExecuteNodeAsync</c> 与 <c>ApproveAsync</c> 两处。
/// </summary>
public sealed class FlwTaskPlan
{
    /// <summary>
    ///     节点的参与类型
    /// </summary>
    public FlwPerformType PerformType { get; init; }

    /// <summary>
    ///     任务分组：一个元素代表一个任务，元素内的参与者共用一个任务
    ///     <para>会签 = N 个分组（每组 1 人）；单人/或签 = 1 个分组（多人共用一个任务）</para>
    /// </summary>
    public IReadOnlyList<IReadOnlyList<FlwTaskActorInfo>> TaskGroups { get; init; } =
        Array.Empty<IReadOnlyList<FlwTaskActorInfo>>();

    /// <summary>
    ///     顺签排队人员：当前任务办结后依次放行，存于任务变量而非单独建任务
    /// </summary>
    public IReadOnlyList<FlwTaskActorInfo> QueuedActors { get; init; } = Array.Empty<FlwTaskActorInfo>();

    /// <summary>
    ///     是否无需建任务（节点无办理人）
    /// </summary>
    public bool IsEmpty => TaskGroups.Count == 0;
}

/// <summary>
///     节点建任务计划构造器：按 <see cref="FlwPerformType" /> 决定任务拆分方式
///     <para>会签必须"每人一个任务"，引擎推进时靠"同节点是否还有活动任务"判断是否流转；
///     若把多人塞进一个任务，任一人办理就会连带归档其他人的待办，语义退化为或签</para>
/// </summary>
public static class FlwTaskPlanBuilder
{
    /// <summary>
    ///     构造计划
    /// </summary>
    /// <param name="node">审批/抄送节点</param>
    /// <param name="actors">已解析的参与者</param>
    public static FlwTaskPlan Build(FlwNodeModel node, IReadOnlyList<FlwTaskActorInfo> actors)
    {
        var performType = node?.Props?.PerformType ?? FlwPerformType.Single;
        if (actors == null || actors.Count == 0)
            return new FlwTaskPlan { PerformType = performType };

        switch (performType)
        {
            //  会签：每人一个独立任务，全部办理完才流转
            case FlwPerformType.Countersign:
                return new FlwTaskPlan
                {
                    PerformType = performType,
                    TaskGroups = actors.Select(actor => (IReadOnlyList<FlwTaskActorInfo>)new List<FlwTaskActorInfo> { actor })
                                       .ToList()
                };

            //  顺签：只为第一人建任务，其余排队等待前一人办结后放行
            case FlwPerformType.SequenceSign:
                return new FlwTaskPlan
                {
                    PerformType = performType,
                    TaskGroups = new[] { (IReadOnlyList<FlwTaskActorInfo>)new List<FlwTaskActorInfo> { actors[0] } },
                    QueuedActors = actors.Skip(1).ToList()
                };

            //  单人/或签：多人共用一个任务，任一人办理即流转
            default:
                return new FlwTaskPlan
                {
                    PerformType = performType,
                    TaskGroups = new[] { (IReadOnlyList<FlwTaskActorInfo>)actors.ToList() }
                };
        }
    }
}

/// <summary>
///     减签执行计划：按任务粒度决定「删参与者」「归档整个任务」还是「重排顺签名单」
/// </summary>
/// <remarks>
///     减签的语义是「撤销并加签」，只有来源为 <see cref="FlwActorSource.ConcurrencySign" /> 的参与者可减；
///     流程预设审批人不在此列，即使被点名也会被忽略。
///     <para>为什么必须区分三种执行方式：</para>
///     <list type="bullet">
///         <item>会签是每个办理人一条任务，只删参与者行会留下无人可办的空任务，会签的剩余计数永远减不到 0，节点就卡死了</item>
///         <item>顺签只有当前办理人挂在任务上，其余人在任务变量队列里，减签要做的是「从有序名单里移除后重排」，
///         简单删参与者行会让任务空转（当前人被减掉却没人接手）</item>
///     </list>
/// </remarks>
public sealed class FlwReduceSignPlan
{
    /// <summary>
    ///     参与者被全部减掉、需要归档的任务ID
    /// </summary>
    public List<long> TasksToArchive { get; } = new();

    /// <summary>
    ///     只需移除部分参与者的任务 → 要移除的参与者ID
    /// </summary>
    public Dictionary<long, List<string>> ActorsToRemove { get; } = new();

    /// <summary>
    ///     顺签任务的重排结果（任务ID → 重排后的人员分布）
    /// </summary>
    public Dictionary<long, FlwSequenceReorder> SequenceReorders { get; } = new();

    /// <summary>
    ///     本次被移除的参与者（用于留痕）
    /// </summary>
    public List<FlwTaskActorInfo> RemovedActors { get; } = new();

    /// <summary>
    ///     被移除的参与者数量
    /// </summary>
    public int RemovedCount => RemovedActors.Count;

    /// <summary>
    ///     按节点上的全部参与者生成执行计划
    /// </summary>
    /// <param name="nodeActors">该节点所有活动任务的参与者</param>
    /// <param name="targetActorIds">要移除的参与者ID</param>
    /// <param name="sequenceQueues">顺签任务排队中的人员（任务ID → 队列），没有顺签节点时可为 null</param>
    /// <returns>执行计划；目标不在节点上时各集合为空</returns>
    public static FlwReduceSignPlan Build(IReadOnlyCollection<FlwTaskActorInfo> nodeActors,
        IReadOnlyCollection<string> targetActorIds,
        IReadOnlyDictionary<long, List<FlwTaskActorInfo>> sequenceQueues = null)
    {
        var plan = new FlwReduceSignPlan();
        if (nodeActors == null || nodeActors.Count == 0 || targetActorIds == null || targetActorIds.Count == 0) return plan;

        var targets = new HashSet<string>(
            targetActorIds.Where(x => !string.IsNullOrWhiteSpace(x)),
            StringComparer.Ordinal);

        foreach (var group in nodeActors.GroupBy(x => x.TaskId))
        {
            var actors = group.ToList();

            List<FlwTaskActorInfo> queue = null;
            if (sequenceQueues != null && sequenceQueues.TryGetValue(group.Key, out var found)) queue = found;

            //  顺签：当前办理人 + 排队人员拼成有序名单，移除后重排
            if (queue is { Count: > 0 })
            {
                var ordered = new List<FlwTaskActorInfo>(actors);
                ordered.AddRange(queue);

                //  只有并加签人员可减；预设审批人即使被点名也不动（调用方漏过滤时仍安全）
                var removed = ordered.Where(x => IsReducible(x, targets)).ToList();
                if (removed.Count == 0) continue;

                plan.RemovedActors.AddRange(removed);

                //  用引用比较而非 HashSet<实体>：实体基类按主键判等，未入库的对象主键都是 0，
                //  放进 HashSet 会被当成同一个人，导致整份名单被误判为「全部减掉」
                var kept = ordered.Where(x => !removed.Exists(r => ReferenceEquals(r, x))).ToList();
                if (kept.Count == 0)
                {
                    plan.TasksToArchive.Add(group.Key);
                    continue;
                }

                //  当前办理人没被减则名单不变；被减掉了就把队首提上来顺延
                var current = actors.FirstOrDefault();
                var promoted = current != null && IsSameActor(kept[0], current) ? null : kept[0];
                plan.SequenceReorders[group.Key] = new FlwSequenceReorder
                {
                    PromotedActor = promoted,
                    Queue = kept.Skip(1).ToList()
                };
                continue;
            }

            var removedActors = actors.Where(x => IsReducible(x, targets)).ToList();
            if (removedActors.Count == 0) continue;

            plan.RemovedActors.AddRange(removedActors);
            if (removedActors.Count == actors.Count)
                plan.TasksToArchive.Add(group.Key);
            else
                plan.ActorsToRemove[group.Key] = removedActors.Select(x => x.ActorId).ToList();
        }

        return plan;
    }

    /// <summary>
    ///     判断参与者是否可减签：必须是加签进来的人且在本次目标内
    /// </summary>
    private static bool IsReducible(FlwTaskActorInfo actor, HashSet<string> targets)
    {
        return actor?.ActorId != null
               && actor.Source == FlwActorSource.ConcurrencySign
               && targets.Contains(actor.ActorId);
    }

    /// <summary>
    ///     判断两个参与者是否为同一账号
    /// </summary>
    private static bool IsSameActor(FlwTaskActorInfo left, FlwTaskActorInfo right)
    {
        return left?.ActorId != null && string.Equals(left.ActorId, right?.ActorId, StringComparison.Ordinal);
    }
}

/// <summary>
///     并行/包容分支的汇聚状态：记录"进入了哪几条分支"与"已到达汇聚点的是哪几条"
///     <para>这些键必须随实例变量一起落库，否则每个请求都是新上下文，
///     汇聚判定读不到已到达的分支，会退化成"第一个到达的分支直接放行"</para>
/// </summary>
public static class FlwJoinState
{
    /// <summary>
    ///     初始化分支状态：记录本次选中的分支根，并清空已到达集合
    /// </summary>
    /// <param name="variables">实例变量（就地修改，调用方负责落库）</param>
    /// <param name="nodeKey">分支节点 nodeKey</param>
    /// <param name="branchRootKeys">本次选中的分支根 nodeKey 集合</param>
    public static void Initialize(IDictionary<string, object> variables, string nodeKey, IEnumerable<string> branchRootKeys)
    {
        if (variables == null || string.IsNullOrWhiteSpace(nodeKey)) return;

        var roots = (branchRootKeys ?? Enumerable.Empty<string>())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

        variables[FlwEngineKeys.BranchesPrefix + nodeKey] = roots;
        variables[FlwEngineKeys.JoinedPrefix + nodeKey] = new List<string>();
    }

    /// <summary>
    ///     记录一条分支到达汇聚点，并判断是否所有选中分支都已到达
    /// </summary>
    /// <param name="variables">实例变量（就地修改，调用方负责落库）</param>
    /// <param name="parentNodeKey">分支节点 nodeKey</param>
    /// <param name="branchRootKey">刚到达的分支根 nodeKey</param>
    /// <returns>true 表示可以继续流转；false 表示继续等待其它分支</returns>
    /// <remarks>
    ///     未初始化（历史在途实例、或模型里该分支节点从未走到）时返回 true，
    ///     与原实现保持一致：宁可放行也不让老实例卡死在汇聚点。
    /// </remarks>
    public static bool ArriveAndCheckJoined(IDictionary<string, object> variables, string parentNodeKey, string branchRootKey)
    {
        if (variables == null || string.IsNullOrWhiteSpace(parentNodeKey)) return true;

        var expected = ReadList(variables, FlwEngineKeys.BranchesPrefix + parentNodeKey);
        if (expected.Count == 0) return true;

        var joined = ReadList(variables, FlwEngineKeys.JoinedPrefix + parentNodeKey);
        if (!string.IsNullOrWhiteSpace(branchRootKey) && !joined.Contains(branchRootKey)) joined.Add(branchRootKey);
        variables[FlwEngineKeys.JoinedPrefix + parentNodeKey] = joined;

        if (!expected.All(joined.Contains)) return false;

        //  本轮汇聚完成：清空已到达集合，分支节点被重复经过时可重新累积
        variables[FlwEngineKeys.JoinedPrefix + parentNodeKey] = new List<string>();
        return true;
    }

    private static List<string> ReadList(IDictionary<string, object> variables, string key)
    {
        if (!variables.TryGetValue(key, out var raw) || raw == null) return new List<string>();
        if (raw is List<string> strings) return strings;
        if (raw is IEnumerable<object> objects) return objects.OfType<string>().ToList();
        if (raw is IEnumerable<string> others) return others.ToList();
        return new List<string>();
    }
}

/// <summary>
///     审批办理后的流转判定
///     <para>纯函数：只看"参与类型 + 同节点剩余审批任务数 + 顺签排队人数"，
///     与会签/或签/顺签的语义一一对应，不碰存储，便于单测锁住行为</para>
/// </summary>
public static class FlwPerformDecision
{
    /// <summary>
    ///     判定流转结果
    /// </summary>
    /// <param name="performType">任务的参与类型</param>
    /// <param name="remainingApprovalTasks">同节点剩余的审批任务数（不含刚办结的那个）</param>
    /// <param name="queuedActors">顺签排队人数</param>
    public static FlwNodeOutcome Decide(FlwPerformType performType, int remainingApprovalTasks, int queuedActors)
    {
        //  顺签：只要队列里还有人，就放行下一位，节点不流转
        if (performType == FlwPerformType.SequenceSign && queuedActors > 0) return FlwNodeOutcome.NextSequence;

        //  或签：一人办理即流转，其余任务由调用方归档
        if (performType == FlwPerformType.OrSign && remainingApprovalTasks > 0) return FlwNodeOutcome.Advance;

        //  会签：还有他人未办完，停在当前节点；单人/或签在此处剩余必为 0
        return remainingApprovalTasks == 0 ? FlwNodeOutcome.Advance : FlwNodeOutcome.Wait;
    }
}
