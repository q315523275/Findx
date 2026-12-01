namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     可发起的流程（发起审批页的磁贴）
/// </summary>
public class FlwProcessOptionDto
{
    /// <summary>
    ///     流程ID
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    ///     流程编码
    /// </summary>
    public string Code { get; set; }

    /// <summary>
    ///     流程名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     图标
    /// </summary>
    public string Icon { get; set; }

    /// <summary>
    ///     说明
    /// </summary>
    public string Comments { get; set; }

    /// <summary>
    ///     绑定的业务类型；为空表示可直接在审批中心发起（无业务单据）
    /// </summary>
    public string BusinessType { get; set; }
}
