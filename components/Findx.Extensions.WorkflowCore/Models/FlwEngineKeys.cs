namespace Findx.Extensions.WorkflowCore.Models;

/// <summary>
///     引擎保留的流程变量键
///     <para>这些键由引擎自己读写，业务表单字段必须避开 <see cref="ReservedPrefix" /> 前缀，
///     否则会被条件分支求值或汇聚判定误读</para>
/// </summary>
public static class FlwEngineKeys
{
    /// <summary>
    ///     保留键前缀（发起时平铺表单字段会跳过该前缀的键）
    /// </summary>
    public const string ReservedPrefix = "__";

    /// <summary>
    ///     发起人自选办理人：宿主扩展点，客户端发起时写入 <c>__assignee__{nodeKey}</c>
    ///     <para>这是唯一允许外部写入的保留前缀，过滤器必须放行，否则「发起人自选」节点取不到人</para>
    /// </summary>
    public const string AssigneePrefix = "__assignee__";

    /// <summary>
    ///     标准审批的动态表单数据（整份存一份，字段不再平铺）
    /// </summary>
    public const string Form = "__form__";

    /// <summary>
    ///     并行/包容分支进入时记录的"本次选中的分支根"，完整键为前缀 + 分支节点 nodeKey
    /// </summary>
    public const string BranchesPrefix = "__branches__";

    /// <summary>
    ///     并行/包容分支已到达汇聚点的分支根，完整键为前缀 + 分支节点 nodeKey
    /// </summary>
    public const string JoinedPrefix = "__join__";

    /// <summary>
    ///     顺签排队人员，存放在 <c>flw_task.variable</c> 里
    /// </summary>
    public const string SequenceActors = "__sequence_actors__";

    /// <summary>
    ///     子流程节点挂起父实例时，记录本次拉起的子实例ID，存放在父任务 <c>flw_task.variable</c> 里
    ///     <para>父实例可能同时有多个子流程节点（并行分支），只靠任务类型无法确定是哪一个子流程结束，
    ///     因此必须显式记下"这个挂起任务等的是哪个子实例"</para>
    /// </summary>
    public const string CallInstance = "__call_instance__";

    /// <summary>
    ///     是否引擎保留键（以 <c>__</c> 开头）
    ///     <para>保留键只允许引擎自身写入；外部提交的变量必须过滤，否则可篡改汇聚/分支状态</para>
    /// </summary>
    /// <param name="key">变量键</param>
    /// <returns></returns>
    public static bool IsReserved(string key)
    {
        return !string.IsNullOrEmpty(key) && key.StartsWith(ReservedPrefix, StringComparison.Ordinal);
    }

    /// <summary>
    ///     是否允许外部（客户端）写入的变量键
    ///     <para>仅放行发起人自选办理人 <c>__assignee__{nodeKey}</c>；其余保留键由引擎独占</para>
    /// </summary>
    /// <param name="key">变量键</param>
    /// <returns></returns>
    public static bool IsClientVariable(string key)
    {
        return !string.IsNullOrEmpty(key) && key.StartsWith(AssigneePrefix, StringComparison.Ordinal);
    }
}
