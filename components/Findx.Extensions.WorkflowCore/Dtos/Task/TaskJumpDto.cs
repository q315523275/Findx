using System.ComponentModel.DataAnnotations;
using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Task;

/// <summary>
///     任务跳转参数
/// </summary>
public class TaskJumpDto: IRequest
{
    /// <summary>
    ///     任务ID
    /// </summary>
    [Required]
    public long TaskId { get; set; }

    /// <summary>
    ///     目标节点 key
    /// </summary>
    [Required]
    public string TargetNodeKey { get; set; }

    /// <summary>
    ///     跳转说明
    /// </summary>
    public string Comment { get; set; }
}
