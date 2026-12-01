using System.ComponentModel.DataAnnotations;
using Findx.Data;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Dtos.Task;

/// <summary>
///     任务加签参数
/// </summary>
public class TaskAddSignDto: IRequest
{
    /// <summary>
    ///     任务ID
    /// </summary>
    [Required]
    public long TaskId { get; set; }

    /// <summary>
    ///     加签人员
    /// </summary>
    [Required]
    public List<FlwActorModel> Actors { get; set; }
}
