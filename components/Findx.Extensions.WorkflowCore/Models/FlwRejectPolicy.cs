namespace Findx.Extensions.WorkflowCore.Models;

/// <summary>
///     驳回策略取值（节点 <c>props.extend.rejectPolicy</c> 的可选值）
///     <para>该值直接下发给前端做判断，因此保持字符串契约，不做枚举序列化</para>
/// </summary>
public static class FlwRejectPolicy
{
    /// <summary>
    ///     退回上一节点（默认）
    /// </summary>
    public const string Prev = "prev";

    /// <summary>
    ///     退回发起人
    /// </summary>
    public const string Creator = "creator";

    /// <summary>
    ///     退回到指定节点
    /// </summary>
    public const string Specified = "specified";

    /// <summary>
    ///     驳回并终止流程
    /// </summary>
    public const string Terminate = "terminate";
}
