using System.ComponentModel.DataAnnotations;
using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Task;

/// <summary>
///     任务拒绝参数
/// </summary>
public class TaskRejectDto: IRequest
{
    /// <summary>
    ///     任务ID
    /// </summary>
    [Required]
    public long TaskId { get; set; }

    /// <summary>
    ///     审批意见
    /// </summary>
    public string Comment { get; set; }

    /// <summary>
    ///     回退目标节点（为空则回退上一审批节点；无上一节点时结束流程）
    /// </summary>
    public string TargetNodeKey { get; set; }

    /// <summary>
    ///     是否直接结束流程（审批拒绝）
    /// </summary>
    public bool EndProcess { get; set; }
}
