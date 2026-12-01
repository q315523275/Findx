namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     时间轴办理人
/// </summary>
public class FlwTimelineActorDto
{
    /// <summary>
    ///     办理人名称
    /// </summary>
    public string ActorName { get; set; }

    /// <summary>
    ///     待办理为 -1；已办理取 FlwTaskAction（0 同意 1 拒绝 2 撤销 3 转办 6 跳转 7 自动完成）
    /// </summary>
    public int Action { get; set; }

    /// <summary>
    ///     处理意见
    /// </summary>
    public string Comment { get; set; }

    /// <summary>
    ///     处理时间（待办为空）
    /// </summary>
    public DateTime? Time { get; set; }
}
