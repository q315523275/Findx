namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     催办请求
/// </summary>
public class ComponentUrgeDto
{
    /// <summary>
    ///     流程实例ID
    /// </summary>
    public long InstanceId { get; set; }

    /// <summary>
    ///     催办留言
    /// </summary>
    public string Comment { get; set; }
}
