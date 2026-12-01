namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     时间轴节点
/// </summary>
public class FlwTimelineNodeDto
{
    /// <summary>
    ///     节点 key
    /// </summary>
    public string NodeKey { get; set; }

    /// <summary>
    ///     节点名称
    /// </summary>
    public string NodeName { get; set; }

    /// <summary>
    ///     节点状态，见 FlwTimelineNodeState
    /// </summary>
    public int State { get; set; }

    /// <summary>
    ///     参与人数（会签/或签总人数）
    /// </summary>
    public int Total { get; set; }

    /// <summary>
    ///     已办理人数
    /// </summary>
    public int Done { get; set; }

    /// <summary>
    ///     办理明细
    /// </summary>
    public List<FlwTimelineActorDto> Actors { get; set; } = new();
}
