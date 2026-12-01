namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     审批评论
/// </summary>
public class FlwCommentDto
{
    /// <summary>
    ///     评论人
    /// </summary>
    public string Actor { get; set; }

    /// <summary>
    ///     评论内容
    /// </summary>
    public string Content { get; set; }

    /// <summary>
    ///     评论时间
    /// </summary>
    public DateTime? Time { get; set; }
}
