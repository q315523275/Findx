using System.Collections.Generic;

namespace Findx.Playwright.Models;

/// <summary>
///     页面抓取结果
/// </summary>
public class PlaywrightScrapeResult
{
    /// <summary>
    ///     页面最终地址
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    ///     页面标题
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    ///     页面 HTML
    /// </summary>
    public string Html { get; set; }

    /// <summary>
    ///     页面正文文本
    /// </summary>
    public string Text { get; set; }

    /// <summary>
    ///     按选择器提取的文本，Key 为选择器（兼容字段；失败为 null，请结合 SelectorResults 判断失败类型）
    /// </summary>
    public Dictionary<string, string> SelectorTexts { get; set; } = new();

    /// <summary>
    ///     按选择器提取的结构化结果（Value / Found / ErrorCode / ErrorType / Required）
    /// </summary>
    public Dictionary<string, PlaywrightSelectorReadResult> SelectorResults { get; set; } = new();

    /// <summary>
    ///     列表提取结果（配置 ListOptions 时有值）
    /// </summary>
    public PlaywrightListResult ListResult { get; set; }

    /// <summary>
    ///     显式等待的目标响应（配置 WaitForResponse 时有值）
    /// </summary>
    public PlaywrightCapturedResponse WaitedResponse { get; set; }

    /// <summary>
    ///     抓取过程中的可回查告警（非必填字段失败、捕获超限/失败/超时等）
    /// </summary>
    public IReadOnlyList<PlaywrightScrapeWarning> Warnings { get; set; } = new List<PlaywrightScrapeWarning>();

    /// <summary>
    ///     响应捕获统计摘要
    /// </summary>
    public PlaywrightCaptureSummary CaptureSummary { get; set; } = new();

    /// <summary>
    ///     页面截图（IncludeScreenshot=true 时有值）
    /// </summary>
    public byte[] Screenshot { get; set; }

    /// <summary>
    ///     捕获的网络响应
    /// </summary>
    public IReadOnlyList<PlaywrightCapturedResponse> Responses { get; set; } = new List<PlaywrightCapturedResponse>();
}