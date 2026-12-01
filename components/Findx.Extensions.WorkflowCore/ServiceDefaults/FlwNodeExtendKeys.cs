namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     节点 <c>props.extend</c> 里的设计态配置键
///     <para>由流程设计器写入、运行时读取，用于按节点收窄可用动作与驳回策略</para>
/// </summary>
public static class FlwNodeExtendKeys
{
    /// <summary>
    ///     节点可用动作集合
    /// </summary>
    public const string Operations = "operations";

    /// <summary>
    ///     是否允许转办
    /// </summary>
    public const string Transfer = "transfer";

    /// <summary>
    ///     是否允许加签
    /// </summary>
    public const string AddSign = "addSign";

    /// <summary>
    ///     是否允许减签
    /// </summary>
    public const string ReduceSign = "reduceSign";

    /// <summary>
    ///     是否允许驳回
    /// </summary>
    public const string RejectBack = "rejectBack";

    /// <summary>
    ///     驳回策略，取值见 <c>Models.FlwRejectPolicy</c>
    /// </summary>
    public const string RejectPolicy = "rejectPolicy";

    /// <summary>
    ///     驳回策略为指定节点时的目标 nodeKey
    /// </summary>
    public const string RejectTargetKey = "rejectTargetKey";
}
