namespace Findx.Extensions.WorkflowCore.Engine;

/// <summary>
///     业务单据字段（供条件分支设计器选择，以及发起审批时写入流程变量）
/// </summary>
public class FlwBusinessField
{
    /// <summary>
    ///     字段标识：写入流程变量时使用的 key（小驼峰，与前端表单字段口径一致）
    /// </summary>
    public string Prop { get; set; }

    /// <summary>
    ///     字段名称（设计器下拉展示）
    /// </summary>
    public string Label { get; set; }

    /// <summary>
    ///     值类型：number / string / date / bool，设计器可据此推荐运算符
    /// </summary>
    public string Type { get; set; }
}
