namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     评论请求
/// </summary>
public class ComponentCommentDto
{
    /// <summary>
    ///     流程实例ID
    /// </summary>
    public long InstanceId { get; set; }

    /// <summary>
    ///     评论内容
    /// </summary>
    public string Content { get; set; }
}
