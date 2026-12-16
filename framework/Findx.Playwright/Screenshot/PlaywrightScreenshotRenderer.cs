using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Internal;
using Findx.Playwright.Options;
using Findx.Playwright.Scraping;
using Microsoft.Playwright;

namespace Findx.Playwright.Screenshot;

/// <summary>
///     Playwright 截图渲染器实现
/// </summary>
public sealed class PlaywrightScreenshotRenderer : IPlaywrightScreenshotRenderer
{
    private readonly IPlaywrightPageSessionFactory _sessionFactory;
    private readonly PlaywrightTelemetry _telemetry;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="sessionFactory"></param>
    /// <param name="telemetry"></param>
    public PlaywrightScreenshotRenderer(IPlaywrightPageSessionFactory sessionFactory, PlaywrightTelemetry telemetry = null)
    {
        _sessionFactory = sessionFactory;
        _telemetry = telemetry;
    }

    /// <summary>
    ///     HTML 字符串渲染为图片
    /// </summary>
    /// <param name="htmlString"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> RenderHtmlAsync(string htmlString, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default)
    {
        if (htmlString == null)
            throw new ArgumentNullException(nameof(htmlString));

        return RenderInternalAsync(htmlString, null, null, options ?? new PlaywrightScreenshotOptions(), cancellationToken);
    }

    /// <summary>
    ///     HTML 字符串渲染为图片并原子写入目标文件
    /// </summary>
    /// <param name="htmlString"></param>
    /// <param name="outputPath"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RenderHtmlToFileAsync(string htmlString, string outputPath, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("输出文件路径不能为空", nameof(outputPath));

        options ??= new PlaywrightScreenshotOptions();
        var bytes = await RenderInternalAsync(htmlString, null, outputPath, options, cancellationToken).ConfigureAwait(false);
        await AtomicFileWriter.WriteAllBytesAsync(outputPath, bytes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     URL 渲染为图片
    /// </summary>
    /// <param name="url"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> RenderUrlAsync(string url, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL 不能为空", nameof(url));

        return RenderInternalAsync(null, url, null, options ?? new PlaywrightScreenshotOptions(), cancellationToken);
    }

    /// <summary>
    ///     URL 渲染为图片并原子写入目标文件
    /// </summary>
    /// <param name="url"></param>
    /// <param name="outputPath"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RenderUrlToFileAsync(string url, string outputPath, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL 不能为空", nameof(url));
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("输出文件路径不能为空", nameof(outputPath));

        options ??= new PlaywrightScreenshotOptions();
        var bytes = await RenderInternalAsync(null, url, outputPath, options, cancellationToken).ConfigureAwait(false);
        await AtomicFileWriter.WriteAllBytesAsync(outputPath, bytes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///     HTML 字符串渲染为图片并写入目标流
    /// </summary>
    /// <param name="htmlString"></param>
    /// <param name="destination"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RenderHtmlToStreamAsync(string htmlString, Stream destination, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default)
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
    ///     URL 渲染为图片并写入目标流
    /// </summary>
    /// <param name="url"></param>
    /// <param name="destination"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task RenderUrlToStreamAsync(string url, Stream destination, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default)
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

    private async Task<byte[]> RenderInternalAsync(string htmlString, string url, string outputPath, PlaywrightScreenshotOptions options, CancellationToken cancellationToken)
    {
        // 提前校验截图参数，避免无意义地占用浏览器与会话
        PlaywrightScreenshotHelper.ResolveType(options, outputPath);
        PlaywrightScreenshotHelper.ResolveAnimations(options);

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
                    return await PlaywrightScreenshotHelper.CaptureAsync(session.Page, options, timeout, cancellationToken).ConfigureAwait(false);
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
            _telemetry?.RecordTimeout("screenshot");
            throw;
        }
        finally
        {
            _telemetry?.RecordOperation("screenshot", stopwatch.Elapsed, success);
        }
    }
}