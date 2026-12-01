namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     流程分组
/// </summary>
public class FlwProcessGroupDto
{
    /// <summary>
    ///     分组名称
    /// </summary>
    public string GroupName { get; set; }

    /// <summary>
    ///     分组下的流程
    /// </summary>
    public List<FlwProcessOptionDto> Processes { get; set; } = new();
}
