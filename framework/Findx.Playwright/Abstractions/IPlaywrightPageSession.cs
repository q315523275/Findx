using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Findx.Playwright.Scraping;
using Microsoft.Playwright;

namespace Findx.Playwright.Abstractions;

/// <summary>
///     Playwright 页面会话：持有隔离的 BrowserContext 与 Page，并占用一个并发名额
/// </summary>
public interface IPlaywrightPageSession : IAsyncDisposable
{
    /// <summary>
    ///     当前页面对象
    /// </summary>
    IPage Page { get; }

    /// <summary>
    ///     会话默认超时时间（毫秒）
    /// </summary>
    int DefaultTimeoutMs { get; }

    /// <summary>
    ///     打开地址
    /// </summary>
    Task GotoAsync(string url, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     设置页面 HTML 内容
    /// </summary>
    Task SetContentAsync(string html, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     获取页面 HTML
    /// </summary>
    Task<string> ContentAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     获取页面标题
    /// </summary>
    Task<string> TitleAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     获取匹配选择器的首个元素文本
    /// </summary>
    Task<string> InnerTextAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     结构化读取选择器文本：返回 Value / Found / ErrorCode / ErrorType；required=true 且失败时抛出 PlaywrightRequiredFieldException
    /// </summary>
    Task<PlaywrightSelectorReadResult> ReadTextAsync(string selector, bool required = false, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     获取匹配选择器的全部元素 innerText（按 DOM 顺序；空列表返回空数组）
    /// </summary>
    Task<string[]> AllInnerTextsAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     获取匹配选择器的全部元素 textContent（按 DOM 顺序；空列表返回空数组）
    /// </summary>
    Task<string[]> AllTextContentsAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     获取首个匹配元素的属性值（元素或属性不存在返回 null）
    /// </summary>
    Task<string> GetAttributeAsync(string selector, string attributeName, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     获取首个匹配元素的 innerHTML
    /// </summary>
    Task<string> InnerHtmlAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     填充输入框
    /// </summary>
    Task FillAsync(string selector, string value, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     点击元素
    /// </summary>
    Task ClickAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     选择下拉选项
    /// </summary>
    Task SelectOptionAsync(string selector, string value, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     在元素上按下按键
    /// </summary>
    Task PressAsync(string selector, string key, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     为文件上传控件设置文件
    /// </summary>
    Task SetInputFilesAsync(string selector, string filePath, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     等待元素出现
    /// </summary>
    Task WaitForSelectorAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     显式等待目标响应（URL 包含/谓词、状态码、资源类型、超时、取消），成功后可读取结构化结果
    /// </summary>
    Task<PlaywrightCapturedResponse> WaitForResponseAsync(PlaywrightResponseWaitOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    ///     执行 JavaScript 表达式并返回结果
    /// </summary>
    Task<T> EvaluateAsync<T>(string expression, object arg = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     截图
    /// </summary>
    Task<byte[]> ScreenshotAsync(PlaywrightScreenshotOptions options = null, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     将当前页面输出为 PDF（仅无头 Chromium）
    /// </summary>
    Task<byte[]> PdfAsync(PlaywrightPdfOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     点击元素并等待下载完成；指定 outputPath 时原子写入目标文件，否则保留到系统临时目录
    /// </summary>
    Task<PlaywrightDownloadResult> ClickAndDownloadAsync(string selector, string outputPath = null, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     导出当前会话的 StorageState JSON（Cookie + localStorage）
    /// </summary>
    Task<string> ExportStorageStateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     导出 StorageState 并原子写入文件（Unix 下文件权限 0600）
    /// </summary>
    Task SaveStorageStateAsync(string path, CancellationToken cancellationToken = default);
}
