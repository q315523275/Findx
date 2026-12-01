using System.ComponentModel.DataAnnotations;
using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Task;

/// <summary>
///     任务同意参数
/// </summary>
public class TaskApproveDto: IRequest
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
    ///     提交的流程变量（合并到实例变量，供后续条件分支使用）
    /// </summary>
    public Dictionary<string, object> Variables { get; set; }
}
