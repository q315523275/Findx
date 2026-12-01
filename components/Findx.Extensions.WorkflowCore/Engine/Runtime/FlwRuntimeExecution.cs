using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Models;
using Microsoft.Extensions.Logging;

namespace Findx.Extensions.WorkflowCore.Engine.Runtime;

/// <summary>
///     节点办理/流转的统一结果
///     <para>把原来两套枚举（<c>FlwApproveOutcome</c> 的 Advance/Wait/NextSequence 与
///     <c>FlwAdvanceTarget</c> 的 Node/WaitJoin/Complete）收敛成一个词表：
///     前三个描述"当前节点是否办结"，后两个描述"办结后的是否需要等待/结束"，
///     避免同名概念在不同类里换名字</para>
/// </summary>
public enum FlwNodeOutcome
{
    /// <summary>
    ///     节点已办结，继续流转（目标节点由 <see cref="FlwAdvance" /> 携带）
    /// </summary>
    Advance = 0,

    /// <summary>
    ///     会签尚有他人未办完，停在当前节点等待
    /// </summary>
    Wait = 1,

    /// <summary>
    ///     顺签：放行下一位办理人，节点继续等待
    /// </summary>
    NextSequence = 2,

    /// <summary>
    ///     并行/包容分支尚未全部到达，停在汇聚点等待
    /// </summary>
    WaitJoin = 3,

    /// <summary>
    ///     已到流程末端，结束实例
    /// </summary>
    Complete = 4
}

/// <summary>
///     引擎执行上下文
/// </summary>
public class FlwExecution
{
    /// <summary>
    ///     流程实例
    /// </summary>
    public FlwInstanceInfo Instance { get; set; }

    /// <summary>
    ///     流程模型
    /// </summary>
    public FlwModel Model { get; set; }

    /// <summary>
    ///     流程变量
    /// </summary>
    public Dictionary<string, object> Variables { get; set; } = new();

    /// <summary>
    ///     当前操作人
    /// </summary>
    public FlwCreator Operator { get; set; }

    /// <summary>
    ///     本次动作的审批意见：终态回调时透传给业务适配器，写入单据操作记录
    /// </summary>
    public string LastComment { get; set; }
}

/// <summary>
///     节点流转判定的结果：统一携带「结果类型 + 目标节点」
///     <para>合并原 <c>FlwAdvanceDecision</c>（结果对象）与 <c>FlwAdvanceTarget</c>（结果枚举）：
///     两者本来就成对出现，拆成两个类型只会让调用方多记一个名字</para>
/// </summary>
public sealed class FlwAdvance
{
    private FlwAdvance(FlwNodeOutcome outcome, FlwNodeModel node)
    {
        Outcome = outcome;
        Node = node;
    }

    /// <summary>
    ///     结果类型
    /// </summary>
    public FlwNodeOutcome Outcome { get; }

    /// <summary>
    ///     目标节点（仅 <see cref="FlwNodeOutcome.Advance" /> 时有值）
    /// </summary>
    public FlwNodeModel Node { get; }

    /// <summary>
    ///     流转到指定节点
    /// </summary>
    /// <param name="node">目标节点</param>
    public static FlwAdvance ToNode(FlwNodeModel node)
    {
        return new FlwAdvance(FlwNodeOutcome.Advance, node);
    }

    /// <summary>
    ///     等待其它分支汇聚
    /// </summary>
    public static FlwAdvance WaitJoin()
    {
        return new FlwAdvance(FlwNodeOutcome.WaitJoin, null);
    }

    /// <summary>
    ///     结束实例
    /// </summary>
    public static FlwAdvance Complete()
    {
        return new FlwAdvance(FlwNodeOutcome.Complete, null);
    }
}

/// <summary>
///     任务处理上下文：一次审批动作开始前载入的任务、实例、参与者与执行上下文
/// </summary>
public class FlwEngineContext
{
    /// <summary>
    ///     要处理的活动任务
    /// </summary>
    public FlwTaskInfo Task { get; set; }

    /// <summary>
    ///     任务所属实例
    /// </summary>
    public FlwInstanceInfo Instance { get; set; }

    /// <summary>
    ///     任务参与者（含角色/部门参与者，用于权限判定）
    /// </summary>
    public List<FlwTaskActorInfo> Actors { get; set; }

    /// <summary>
    ///     引擎执行上下文
    /// </summary>
    public FlwExecution Execution { get; set; }
}

/// <summary>
///     顺签减签后的名单重排结果
/// </summary>
/// <remarks>
///     顺签是「依次审批」：当前只有一人持有任务，其余人按顺序排在同一任务的队列里。
///     减签对顺签而言不是「删参与者行」，而是「从有序名单里移除几人后重排」，
///     因此需要单独表达「谁被提为当前办理人」与「剩余队列」，而不是复用会签的删除语义。
/// </remarks>
public sealed class FlwSequenceReorder
{
    /// <summary>
    ///     需要提为当前办理人的人；null 表示当前办理人未变
    /// </summary>
    public FlwTaskActorInfo PromotedActor { get; init; }

    /// <summary>
    ///     重排后仍在排队的人（不含当前办理人）
    /// </summary>
    public List<FlwTaskActorInfo> Queue { get; init; } = new();
}

/// <summary>
///     提交后回调队列：事务提交成功后统一执行，单个回调失败只记日志、不影响其它回调
///     <para>注意：外层已有工作单元（宿主自建事务）时，引擎的提交是嵌套提交（只弹栈不落库），
///     此时队列会在引擎方法返回时执行，可能早于宿主外层提交。需要严格"提交后"语义的场景，
///     业务回写请用 IFlwBusinessAdapter 的同步回调，不要依赖本队列</para>
/// </summary>
internal sealed class FlwPostCommitQueue
{
    private readonly List<Func<CancellationToken, Task>> _actions = [];

    /// <summary>
    ///     入队
    /// </summary>
    public void Add(Func<CancellationToken, Task> action)
    {
        if (action != null) _actions.Add(action);
    }

    /// <summary>
    ///     执行并清空
    /// </summary>
    public async Task FlushAsync(ILogger logger, CancellationToken cancellationToken = default)
    {
        if (_actions.Count == 0) return;
        var actions = _actions.ToList();
        _actions.Clear();
        foreach (var action in actions)
        {
            try
            {
                await action(cancellationToken);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "工作流提交后回调执行失败");
            }
        }
    }
}
