using System;

namespace Findx.Playwright.Options;

/// <summary>
///     显式等待目标响应选项
/// </summary>
public class PlaywrightResponseWaitOptions
{
    /// <summary>
    ///     目标 URL 包含该子串（大小写不敏感）
    /// </summary>
    public string UrlContains { get; set; }

    /// <summary>
    ///     自定义 URL 判定谓词（IResponse.Url 传入），与 UrlContains 同时设置时两者都需满足
    /// </summary>
    public Func<string, bool> UrlPredicate { get; set; }

    /// <summary>
    ///     期望的 HTTP 状态码，为空不限制
    /// </summary>
    public int? StatusCode { get; set; }

    /// <summary>
    ///     期望的资源类型（如 xhr / fetch / document），为空不限制
    /// </summary>
    public string ResourceType { get; set; }

    /// <summary>
    ///     本次等待超时时间（毫秒），为空使用会话默认超时
    /// </summary>
    public int? TimeoutMs { get; set; }
}
