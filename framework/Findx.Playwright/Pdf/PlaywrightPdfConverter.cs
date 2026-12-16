using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Pdf;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Internal;
using Findx.Playwright.Options;
using Findx.Playwright.Scraping;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace Findx.Playwright.Pdf;

/// <summary>
///     Playwright PDF 转换器：单例浏览器 + 每次渲染隔离 BrowserContext + 信号量限流 + 可控超时 + 原子写文件
/// </summary>
public class PlaywrightPdfConverter : IPdfConverter, IPlaywrightPdfRenderer
{
    private readonly IPlaywrightPageSessionFactory _sessionFactory;
    private readonly IOptionsMonitor<PlaywrightOptions> _optionsMonitor;
    private readonly PlaywrightTelemetry _telemetry;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="sessionFactory"></param>
    /// <param name="optionsMonitor"></param>
    /// <param name="telemetry"></param>
    public PlaywrightPdfConverter(IPlaywrightPageSessionFactory sessionFactory, IOptionsMonitor<PlaywrightOptions> optionsMonitor, PlaywrightTelemetry telemetry = null)
    {
        _sessionFactory = sessionFactory;
        _optionsMonitor = optionsMonitor;
        _telemetry = telemetry;
    }

    /// <summary>
    ///     Html字符串转换为Pdf二进制数据
    /// </summary>
    /// <param name="htmlString"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> ConvertAsync(string htmlString, CancellationToken cancellationToken = default)
    {
        return RenderAsync(htmlString, null, cancellationToken);
    }

    /// <summary>
    ///     HTML 字符串渲染为 PDF 二进制数据
    /// </summary>
    /// <param name="htmlString">HTML 内容</param>
    /// <param name="timeoutMs">本次渲染超时时间（毫秒），为空使用默认配置</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> RenderAsync(string htmlString, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RenderHtmlAsync(htmlString, timeoutMs == null ? null : new PlaywrightPdfRenderOptions { TimeoutMs = timeoutMs }, cancellationToken);
    }

    /// <summary>
    ///     HTML 字符串渲染为 PDF 并原子写入目标文件
    /// </summary>
    /// <param name="htmlString">HTML 内容</param>
    /// <param name="outputPath">输出文件路径</param>
    /// <param name="timeoutMs">本次渲染超时时间（毫秒），为空使用默认配置</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task RenderToFileAsync(string htmlString, string outputPath, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RenderHtmlToFileAsync(htmlString, outputPath, timeoutMs == null ? null : new PlaywrightPdfRenderOptions { TimeoutMs = timeoutMs }, cancellationToken);
    }

    /// <summary>
    ///     HTML 字符串渲染为 PDF 二进制数据（完整选项）
    /// </summary>
    /// <param name="htmlString"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> RenderHtmlAsync(string htmlString, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default)
    {
        if (htmlString == null)
            throw new ArgumentNullException(nameof(htmlString));

        return RenderInternalAsync(htmlString, null, options, cancellationToken);
    }

    /// <summary>
    ///     HTML 字符串渲染为 PDF 并原子写入目标文件（完整选项）
    /// </summary>
    /// <param name="htmlString"></param>
    /// <param name="outputPath"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RenderHtmlToFileAsync(string htmlString, string outputPath, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("输出文件路径不能为空", nameof(outputPath));

        var bytes = await RenderHtmlAsync(htmlString, options, cancellationToken).ConfigureAwait(false);
        await AtomicFileWriter.WriteAllBytesAsync(outputPath, bytes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     URL 渲染为 PDF 二进制数据
    /// </summary>
    /// <param name="url"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> RenderUrlAsync(string url, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL 不能为空", nameof(url));

        return RenderInternalAsync(null, url, options, cancellationToken);
    }

    /// <summary>
    ///     URL 渲染为 PDF 并原子写入目标文件
    /// </summary>
    /// <param name="url"></param>
    /// <param name="outputPath"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RenderUrlToFileAsync(string url, string outputPath, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL 不能为空", nameof(url));
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("输出文件路径不能为空", nameof(outputPath));

        var bytes = await RenderUrlAsync(url, options, cancellationToken).ConfigureAwait(false);
        await AtomicFileWriter.WriteAllBytesAsync(outputPath, bytes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     HTML 字符串渲染为 PDF 并写入目标流
    /// </summary>
    /// <param name="htmlString"></param>
    /// <param name="destination"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RenderHtmlToStreamAsync(string htmlString, Stream destination, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default)
    {
        if (htmlString == null)
            throw new ArgumentNullException(nameof(htmlString));
        if (destination == null)
            throw new ArgumentNullException(nameof(destination));
        if (!destination.CanWrite)
            throw new ArgumentException("目标流不可写", nameof(destination));

        var bytes = await RenderHtmlAsync(htmlString, options, cancellationToken).ConfigureAwait(false);
        await destination.WriteAsync(bytes, 0, bytes.Length, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     URL 渲染为 PDF 并写入目标流
    /// </summary>
    /// <param name="url"></param>
    /// <param name="destination"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RenderUrlToStreamAsync(string url, Stream destination, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL 不能为空", nameof(url));
        if (destination == null)
            throw new ArgumentNullException(nameof(destination));
        if (!destination.CanWrite)
            throw new ArgumentException("目标流不可写", nameof(destination));

        var bytes = await RenderUrlAsync(url, options, cancellationToken).ConfigureAwait(false);
        await destination.WriteAsync(bytes, 0, bytes.Length, cancellationToken).ConfigureAwait(false);
    }

    private async Task<byte[]> RenderInternalAsync(string htmlString, string url, PlaywrightPdfRenderOptions options, CancellationToken cancellationToken)
    {
        var config = _optionsMonitor.CurrentValue;
        PlaywrightPdfOptionsBuilder.EnsureSupported(config);

        options ??= new PlaywrightPdfRenderOptions();
        var pdfOptions = options.Pdf ?? config.Pdf ?? new PlaywrightPdfOptions();
        var stopwatch = Stopwatch.StartNew();
        var success = false;
        try
        {
            var result = await _sessionFactory.ExecuteAsync(async session =>
            {
                var timeout = session.DefaultTimeoutMs;
                var waitUntil = PlaywrightWaitUntilParser.Parse(options.WaitUntil);
                var waitResponseTask = options.WaitForResponse != null
                    ? session.WaitForResponseAsync(options.WaitForResponse, cancellationToken)
                    : null;

                try
                {
                    if (url != null)
                    {
                        await session.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = waitUntil, Timeout = timeout }).ConfigureAwait(false);
                    }
                    else
                    {
                        await session.Page.SetContentAsync(htmlString, new PageSetContentOptions { WaitUntil = waitUntil, Timeout = timeout }).ConfigureAwait(false);
                    }

                    await PlaywrightPageWaiter.WaitAfterLoadAsync(session.Page, options, timeout).ConfigureAwait(false);
                    if (waitResponseTask != null)
                        await waitResponseTask.ConfigureAwait(false);
                    return await session.Page.PdfAsync(PlaywrightPdfOptionsBuilder.Build(pdfOptions)).ConfigureAwait(false);
                }
                catch
                {
                    PlaywrightTaskHelper.Observe(waitResponseTask);
                    throw;
                }
            }, options, url, cancellationToken).ConfigureAwait(false);

            success = true;
            return result;
        }
        catch (Exception ex) when (PlaywrightErrorHelper.IsTimeout(ex))
        {
            _telemetry?.RecordTimeout("pdf");
            throw;
        }
        finally
        {
            _telemetry?.RecordOperation("pdf", stopwatch.Elapsed, success);
        }
    }
}