using System.ComponentModel.DataAnnotations;
using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Task;

/// <summary>
///     任务转办参数
/// </summary>
public class TaskTransferDto: IRequest
{
    /// <summary>
    ///     任务ID
    /// </summary>
    [Required]
    public long TaskId { get; set; }

    /// <summary>
    ///     目标用户ID
    /// </summary>
    [Required]
    public string TargetActorId { get; set; }

    /// <summary>
    ///     目标用户名称
    /// </summary>
    public string TargetActorName { get; set; }
}
