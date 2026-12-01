namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     业务单据字段值（审批详情只读表单）
/// </summary>
public class FlwBusinessFieldValueDto
{
    /// <summary>
    ///     字段标识
    /// </summary>
    public string Prop { get; set; }

    /// <summary>
    ///     字段名称
    /// </summary>
    public string Label { get; set; }

    /// <summary>
    ///     值类型：number / string / date / bool
    /// </summary>
    public string Type { get; set; }

    /// <summary>
    ///     字段值（日期已格式化为 yyyy-MM-dd）
    /// </summary>
    public string Value { get; set; }
}
