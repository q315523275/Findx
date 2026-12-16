using System.Threading.Tasks;
using System.Threading;
using Findx.Playwright.Models;
using Findx.Playwright.Options;

namespace Findx.Playwright.Abstractions;

/// <summary>
///     Playwright 页面抓取器：提取标题、HTML、正文、指定选择器文本、截图与网络响应
/// </summary>
public interface IPlaywrightPageScraper
{
    /// <summary>
    ///     抓取 URL 页面
    /// </summary>
    Task<PlaywrightScrapeResult> ScrapeUrlAsync(string url, PlaywrightScrapeOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     抓取 HTML 内容
    /// </summary>
    Task<PlaywrightScrapeResult> ScrapeHtmlAsync(string htmlString, PlaywrightScrapeOptions options = null, CancellationToken cancellationToken = default);
}