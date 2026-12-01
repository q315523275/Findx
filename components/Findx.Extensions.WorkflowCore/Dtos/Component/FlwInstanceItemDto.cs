namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     流程实例条目（我的申请 / 我收到的）
/// </summary>
public class FlwInstanceItemDto
{
    /// <summary>
    ///     实例ID
    /// </summary>
    public long InstanceId { get; set; }

    /// <summary>
    ///     实例编号
    /// </summary>
    public string InstanceNo { get; set; }

    /// <summary>
    ///     流程编码
    /// </summary>
    public string ProcessKey { get; set; }

    /// <summary>
    ///     流程名称
    /// </summary>
    public string ProcessName { get; set; }

    /// <summary>
    ///     实例状态：0 审批中 1 通过 2 拒绝 3 撤销 4 超时 5 终止
    /// </summary>
    public int InstanceState { get; set; }

    /// <summary>
    ///     当前节点名称
    /// </summary>
    public string CurrentNodeName { get; set; }

    /// <summary>
    ///     业务类型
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
    ///     业务标题
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    ///     业务详情地址
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    ///     发起人
    /// </summary>
    public string Creator { get; set; }

    /// <summary>
    ///     提交时间
    /// </summary>
    public DateTime? CreatedTime { get; set; }

    /// <summary>
    ///     是否可撤销（审批中 + 本人发起）
    /// </summary>
    public bool CanRevoke { get; set; }
}
