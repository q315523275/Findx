namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     待办角标
/// </summary>
public class FlwTaskCountDto
{
    /// <summary>
    ///     待办数量
    /// </summary>
    public int TodoCount { get; set; }

    /// <summary>
    ///     已办数量
    /// </summary>
    public int DoneCount { get; set; }

    /// <summary>
    ///     我发起的数量
    /// </summary>
    public int AppliedCount { get; set; }

    /// <summary>
    ///     我收到的数量（我参与但非我发起）
    /// </summary>
    public int ReceivedCount { get; set; }
}
