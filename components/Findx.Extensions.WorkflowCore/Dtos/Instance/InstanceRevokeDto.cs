using System.ComponentModel.DataAnnotations;
using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Instance;

/// <summary>
///     撤销流程参数
/// </summary>
public class InstanceRevokeDto: IRequest
{
    /// <summary>
    ///     流程实例ID
    /// </summary>
    [Required]
    public long InstanceId { get; set; }

    /// <summary>
    ///     撤销原因
    /// </summary>
    public string Comment { get; set; }
}
