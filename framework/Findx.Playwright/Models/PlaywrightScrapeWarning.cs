using System;

namespace Findx.Playwright.Models;

/// <summary>
///     抓取过程中的可回查告警（非必填字段失败、响应捕获超限/失败等）
/// </summary>
public class PlaywrightScrapeWarning
{
    /// <summary>
    ///     告警码，如 SELECTOR_NOT_FOUND / INVALID_SELECTOR / RESPONSE_BODY_TOO_LARGE 等
    /// </summary>
    public string Code { get; set; }

    /// <summary>
    ///     告警说明
    /// </summary>
    public string Message { get; set; }

    /// <summary>
    ///     目标（选择器、URL 或字段名）
    /// </summary>
    public string Target { get; set; }

    /// <summary>
    ///     错误类型/异常类型
    /// </summary>
    public string ErrorType { get; set; }

    /// <summary>
    ///     产生时间（UTC）
    /// </summary>
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}
