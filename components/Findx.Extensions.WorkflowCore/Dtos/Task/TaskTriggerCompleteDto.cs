using System.ComponentModel.DataAnnotations;
using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Task;

/// <summary>
///     触发器任务完成参数
/// </summary>
public class TaskTriggerCompleteDto: IRequest
{
    /// <summary>
    ///     任务ID
    /// </summary>
    [Required]
    public long TaskId { get; set; }

    /// <summary>
    ///     回调说明
    /// </summary>
    public string Comment { get; set; }
}
