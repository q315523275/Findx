namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     审批组件发起请求
/// </summary>
public class ComponentStartDto
{
    /// <summary>
    ///     业务类型
    /// </summary>
    public string BusinessType { get; set; }

    /// <summary>
    ///     业务主键
    /// </summary>
    public long BusinessId { get; set; }

    /// <summary>
    ///     业务单号（可按业务适配器返回覆盖）
    /// </summary>
    public string BusinessCode { get; set; }

    /// <summary>
    ///     流程编码（不传则按业务类型匹配已发布流程）
    /// </summary>
    public string ProcessKey { get; set; }

    /// <summary>
    ///     流程变量（条件分支使用，通常由业务适配器补充）
    /// </summary>
    public Dictionary<string, object> Variables { get; set; }

    /// <summary>
    ///     标准审批的动态表单数据（发起时存入实例变量 __form__）
    /// </summary>
    public Dictionary<string, object> FormData { get; set; }
}
