namespace Findx.Extensions.WorkflowCore.Engine;

/// <summary>
///     业务单据锚点信息
/// </summary>
public class FlwBusinessInfo
{
    /// <summary>
    ///     业务类型标识，如 pms.order
    /// </summary>
    public string BusinessType { get; set; }

    /// <summary>
    ///     业务主键
    /// </summary>
    public long BusinessId { get; set; }

    /// <summary>
    ///     业务单号
    /// </summary>
    public string BusinessCode { get; set; }

    /// <summary>
    ///     业务标题（审批组件展示用）
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    ///     业务详情地址（支持 {businessId} 占位，审批组件与待办跳转使用）
    /// </summary>
    public string Url { get; set; }
}
