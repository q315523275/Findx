namespace Findx.Playwright.Models;

/// <summary>
///     响应捕获统计摘要
/// </summary>
public class PlaywrightCaptureSummary
{
    /// <summary>
    ///     匹配捕获条件（资源类型/URL）的响应数量
    /// </summary>
    public int MatchedCount { get; set; }

    /// <summary>
    ///     成功捕获的响应数量（含失败项元数据）
    /// </summary>
    public int CapturedCount { get; set; }

    /// <summary>
    ///     因数量上限/总字节上限/取消而跳过的响应数量
    /// </summary>
    public int SkippedCount { get; set; }

    /// <summary>
    ///     正文读取/持久化失败数量
    /// </summary>
    public int FailedCount { get; set; }

    /// <summary>
    ///     已读取的响应正文总字节数（尝试读取的原始字节累计）
    /// </summary>
    public long TotalBytesRead { get; set; }

    /// <summary>
    ///     是否达到 MaxResponses 上限
    /// </summary>
    public bool ResponseLimitReached { get; set; }

    /// <summary>
    ///     是否达到 MaxTotalResponseBytes 上限
    /// </summary>
    public bool TotalBytesLimitReached { get; set; }

    /// <summary>
    ///     捕获等待是否超时（CaptureTotalTimeoutMs）
    /// </summary>
    public bool TimedOut { get; set; }

    /// <summary>
    ///     捕获流程是否完整结束（没有超时/跳过/未完成）
    /// </summary>
    public bool Complete { get; set; } = true;
}
