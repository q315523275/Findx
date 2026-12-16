using Findx.Playwright.Models;
using Findx.Playwright.Scraping;

namespace Findx.Playwright.Options;

/// <summary>
///     页面抓取选项
/// </summary>
public class PlaywrightScrapeOptions : PlaywrightPageOptions
{
    /// <summary>
    ///     需要额外提取文本的选择器列表，结果放在 SelectorTexts 中
    /// </summary>
    public string[] Selectors { get; set; }

    /// <summary>
    ///     是否提取页面 HTML（默认 true）
    /// </summary>
    public bool IncludeHtml { get; set; } = true;

    /// <summary>
    ///     是否提取页面正文文本（默认 true）
    /// </summary>
    public bool IncludeText { get; set; } = true;

    /// <summary>
    ///     是否附带截图
    /// </summary>
    public bool IncludeScreenshot { get; set; }

    /// <summary>
    ///     附带截图时的截图参数
    /// </summary>
    public PlaywrightScreenshotOptions Screenshot { get; set; }

    /// <summary>
    ///     是否捕获页面响应内容（默认捕获 xhr / fetch，可通过 CaptureResourceTypes 调整）
    /// </summary>
    public bool CaptureResponses { get; set; }

    /// <summary>
    ///     需要捕获的响应资源类型，默认 xhr / fetch
    /// </summary>
    public string[] CaptureResourceTypes { get; set; }

    /// <summary>
    ///     仅捕获 URL 包含该子串的响应，为空不过滤
    /// </summary>
    public string CaptureResponseUrlContains { get; set; }

    /// <summary>
    ///     单个响应正文最大字符数，超出截断并标记 IsTruncated，默认 200000
    /// </summary>
    public int MaxResponseBodyLength { get; set; } = 200000;

    /// <summary>
    ///     单次抓取最多捕获的响应数量，默认 100；超出部分跳过
    /// </summary>
    public int MaxResponses { get; set; } = 100;

    /// <summary>
    ///     响应正文内存保留阈值（字节），超过时改为写入文件并只返回 BodyFilePath，默认 256 KB
    /// </summary>
    public int MaxInlineResponseBodyBytes { get; set; } = 256 * 1024;

    /// <summary>
    ///     超大响应正文落盘目录，为空时使用系统临时目录下的 findx-playwright-responses（Unix 下自动收紧目录权限）
    /// </summary>
    public string ResponseBodyOutputDirectory { get; set; }

    /// <summary>
    ///     响应正文超过内存阈值/字符上限时的处理策略，默认 Fail（明确失败，禁止静默截断）
    /// </summary>
    public PlaywrightResponseBodyOverflowStrategy ResponseBodyOverflowStrategy { get; set; } = PlaywrightResponseBodyOverflowStrategy.Fail;

    /// <summary>
    ///     PersistToFile 策略下单文件持久化最大字节数，默认 64 MB
    /// </summary>
    public long MaxPersistedResponseBodyBytes { get; set; } = 64L * 1024 * 1024;

    /// <summary>
    ///     PersistToFile 写入文件超时时间（毫秒），默认 5000
    /// </summary>
    public int ResponseBodyPersistTimeoutMs { get; set; } = 5000;

    /// <summary>
    ///     单次抓取捕获响应正文总字节上限，默认 32 MB；超过后停止捕获并标记失败
    /// </summary>
    public long MaxTotalResponseBytes { get; set; } = 32L * 1024 * 1024;

    /// <summary>
    ///     单个响应正文读取超时时间（毫秒），默认 10000
    /// </summary>
    public int ResponseBodyReadTimeoutMs { get; set; } = 10000;

    /// <summary>
    ///     整次响应捕获总等待超时时间（毫秒），默认 30000
    /// </summary>
    public int CaptureTotalTimeoutMs { get; set; } = 30000;

    /// <summary>
    ///     响应正文并发读取上限（有界并发），默认 4
    /// </summary>
    public int CaptureMaxConcurrency { get; set; } = 4;

    /// <summary>
    ///     必填选择器列表（针对 Selectors 或额外选择器）；读取失败时整体抛出 PlaywrightRequiredFieldException
    /// </summary>
    public string[] RequiredSelectors { get; set; }

    /// <summary>
    ///     列表提取配置（行容器 + 行内字段，用于标讯列表等多记录页面）
    /// </summary>
    public PlaywrightListOptions ListOptions { get; set; }
}