namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     发起审批页数据
/// </summary>
public class FlwStartPageDto
{
    /// <summary>
    ///     顶部统计
    /// </summary>
    public FlwTaskCountDto Counts { get; set; }

    /// <summary>
    ///     最近使用
    /// </summary>
    public List<FlwProcessOptionDto> Recent { get; set; } = new();

    /// <summary>
    ///     按分组排列的流程
    /// </summary>
    public List<FlwProcessGroupDto> Groups { get; set; } = new();
}
