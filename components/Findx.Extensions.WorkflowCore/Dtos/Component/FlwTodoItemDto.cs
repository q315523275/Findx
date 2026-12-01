namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     待办条目（带业务锚点，便于前端直接跳转业务详情）
/// </summary>
public class FlwTodoItemDto
{
    /// <summary>
    ///     任务ID
    /// </summary>
    public long TaskId { get; set; }

    /// <summary>
    ///     节点名称
    /// </summary>
    public string TaskName { get; set; }

    /// <summary>
    ///     流程实例ID
    /// </summary>
    public long InstanceId { get; set; }

    /// <summary>
    ///     流程实例编号
    /// </summary>
    public string InstanceNo { get; set; }

    /// <summary>
    ///     流程名称
    /// </summary>
    public string ProcessName { get; set; }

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
    ///     发起人（流程实例创建人）
    /// </summary>
    public string Creator { get; set; }

    /// <summary>
    ///     任务创建时间
    /// </summary>
    public DateTime? CreatedTime { get; set; }

    /// <summary>
    ///     本次处理动作（已办有值，待办为 -1）
    /// </summary>
    public int Action { get; set; } = -1;

    /// <summary>
    ///     处理意见
    /// </summary>
    public string Comment { get; set; }

    /// <summary>
    ///     处理完成时间
    /// </summary>
    public DateTime? FinishTime { get; set; }
}
