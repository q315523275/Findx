using System.ComponentModel.DataAnnotations;
using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Task;

/// <summary>
///     任务减签参数
/// </summary>
public class TaskReduceSignDto: IRequest
{
    /// <summary>
    ///     任务ID
    /// </summary>
    [Required]
    public long TaskId { get; set; }

    /// <summary>
    ///     要移除的参与者ID集合
    /// </summary>
    [Required]
    public List<string> ActorIds { get; set; }
}
