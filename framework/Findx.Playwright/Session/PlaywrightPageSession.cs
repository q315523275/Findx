using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Internal;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Findx.Playwright.Pdf;
using Findx.Playwright.Scraping;
using Findx.Playwright.Screenshot;
using Findx.Playwright.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace Findx.Playwright.Session;

/// <summary>
///     Playwright 页面会话实现：统一取消作用域（取消时关闭当前 BrowserContext）、结构化读取与超时释放
/// </summary>
internal sealed class PlaywrightPageSession : IPlaywrightPageSession
{
    private readonly IBrowserContext _context;
    private readonly IAsyncDisposable _lease;
    private readonly PlaywrightTelemetry _telemetry;
    private readonly ILogger _logger;
    private readonly Stopwatch _stopwatch;
    private readonly CancellationTokenSource _lifetimeCts;
    private readonly int _closeTimeoutMs;
    private int _disposed;
    private int _aborted;

    public PlaywrightPageSession(IPage page, IBrowserContext context, IAsyncDisposable lease, int defaultTimeoutMs, CancellationToken lifetimeCancellationToken, PlaywrightTelemetry telemetry, ILogger logger, int closeTimeoutMs = 5000)
    {
        Page = page;
        _context = context;
        _lease = lease;
        DefaultTimeoutMs = defaultTimeoutMs;
        _telemetry = telemetry;
        _logger = logger;
        _closeTimeoutMs = closeTimeoutMs > 0 ? closeTimeoutMs : 5000;
        _stopwatch = Stopwatch.StartNew();
        _lifetimeCts = CancellationTokenSource.CreateLinkedTokenSource(lifetimeCancellationToken);
        _lifetimeCts.Token.Register(() => { _ = AbortContextAsync(); });
    }

    public IPage Page { get; }

    public int DefaultTimeoutMs { get; }

    public Task GotoAsync(string url, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.Load, Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task SetContentAsync(string html, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.SetContentAsync(html, new PageSetContentOptions { WaitUntil = WaitUntilState.Load, Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task<string> ContentAsync(CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.ContentAsync(), cancellationToken);
    }

    public Task<string> TitleAsync(CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.TitleAsync(), cancellationToken);
    }

    public Task<string> InnerTextAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.Locator(selector).First.InnerTextAsync(new LocatorInnerTextOptions { Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public async Task<PlaywrightSelectorReadResult> ReadTextAsync(string selector, bool required = false, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(() => PlaywrightSelectorReader.ReadTextAsync(Page, selector, ResolveTimeout(timeoutMs), required, cancellationToken), cancellationToken).ConfigureAwait(false);
        if (required && !result.Found)
            throw new PlaywrightRequiredFieldException(new[] { result });
        return result;
    }

    public Task<string[]> AllInnerTextsAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(async () =>
        {
            var result = await PlaywrightSelectorReader.ReadAllTextsAsync(Page, selector, ResolveTimeout(timeoutMs), false, cancellationToken).ConfigureAwait(false);
            if (!result.Found)
                throw new PlaywrightSelectorReadException(selector, result.ErrorCode, result.ErrorType, result.ErrorMessage);
            return result.Values != null ? System.Linq.Enumerable.ToArray(result.Values) : Array.Empty<string>();
        }, cancellationToken);
    }

    public Task<string[]> AllTextContentsAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(async () =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var locator = Page.Locator(selector);
                var count = await locator.CountAsync().ConfigureAwait(false);
                if (count <= 0)
                    return Array.Empty<string>();
                var values = await locator.AllTextContentsAsync().ConfigureAwait(false);
                return System.Linq.Enumerable.ToArray(values);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                var (code, type) = PlaywrightSelectorReader.ClassifyException(ex);
                throw new PlaywrightSelectorReadException(selector, code, type, ex.Message, ex);
            }
        }, cancellationToken);
    }

    public Task<string> GetAttributeAsync(string selector, string attributeName, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var locator = Page.Locator(selector);
            var count = await locator.CountAsync().ConfigureAwait(false);
            if (count <= 0)
                return null;
            return await locator.First.GetAttributeAsync(attributeName, new LocatorGetAttributeOptions { Timeout = ResolveTimeout(timeoutMs) }).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task<string> InnerHtmlAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.Locator(selector).First.InnerHTMLAsync(new LocatorInnerHTMLOptions { Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task FillAsync(string selector, string value, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.FillAsync(selector, value, new PageFillOptions { Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task ClickAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.ClickAsync(selector, new PageClickOptions { Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task SelectOptionAsync(string selector, string value, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.SelectOptionAsync(selector, value, new PageSelectOptionOptions { Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task PressAsync(string selector, string key, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.PressAsync(selector, key, new PagePressOptions { Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task SetInputFilesAsync(string selector, string filePath, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.SetInputFilesAsync(selector, filePath, new PageSetInputFilesOptions { Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task WaitForSelectorAsync(string selector, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions { Timeout = ResolveTimeout(timeoutMs) }), cancellationToken);
    }

    public Task<PlaywrightCapturedResponse> WaitForResponseAsync(PlaywrightResponseWaitOptions options, CancellationToken cancellationToken = default)
    {
        if (options == null)
            throw new ArgumentNullException(nameof(options));

        return RunAsync(async () =>
        {
            var timeout = ResolveTimeout(options.TimeoutMs);
            var predicate = BuildResponsePredicate(options);
            IResponse response;
            try
            {
                response = await Page.WaitForResponseAsync(predicate, new PageWaitForResponseOptions { Timeout = timeout }).ConfigureAwait(false);
            }
            catch (Exception ex) when (PlaywrightErrorHelper.IsTimeout(ex) && !cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException($"等待目标响应超时（{timeout} ms）：{DescribeResponseWait(options)}", ex);
            }

            var captureOptions = new PlaywrightScrapeOptions
            {
                MaxInlineResponseBodyBytes = 0,
                MaxResponseBodyLength = 0,
                MaxTotalResponseBytes = 0,
                ResponseBodyReadTimeoutMs = timeout
            };
            var captureContext = new PlaywrightResponseCaptureContext(captureOptions, cancellationToken, _telemetry, _logger);
            return await captureContext.CaptureAsync(response, 1, DateTimeOffset.UtcNow).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task<T> EvaluateAsync<T>(string expression, object arg = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.EvaluateAsync<T>(expression, arg), cancellationToken);
    }

    public Task<byte[]> ScreenshotAsync(PlaywrightScreenshotOptions options = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => PlaywrightScreenshotHelper.CaptureAsync(Page, options, ResolveTimeout(timeoutMs), cancellationToken), cancellationToken);
    }

    public Task<byte[]> PdfAsync(PlaywrightPdfOptions options = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(() => Page.PdfAsync(PlaywrightPdfOptionsBuilder.Build(options)), cancellationToken);
    }

    public Task<PlaywrightDownloadResult> ClickAndDownloadAsync(string selector, string outputPath = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        return RunAsync(async () =>
        {
            var timeout = ResolveTimeout(timeoutMs);
            var download = await Page.RunAndWaitForDownloadAsync(
                () => Page.ClickAsync(selector, new PageClickOptions { Timeout = timeout }),
                new PageRunAndWaitForDownloadOptions { Timeout = timeout }).ConfigureAwait(false);

            var fileName = download.SuggestedFilename;
            var url = download.Url;

            if (!string.IsNullOrWhiteSpace(outputPath))
            {
                var fullPath = Path.GetFullPath(outputPath);
                var directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                var tempPath = Path.Combine(directory ?? ".", $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
                try
                {
                    await download.SaveAsAsync(tempPath).ConfigureAwait(false);
                    File.Move(tempPath, fullPath, overwrite: true);
                }
                catch
                {
                    PlaywrightProtectedFile.TryDelete(tempPath, _logger, "download");
                    throw;
                }

                return new PlaywrightDownloadResult { FileName = fileName, Url = url, FilePath = fullPath, Persisted = true };
            }

            var tempDirectory = Path.Combine(Path.GetTempPath(), "findx-playwright-downloads");
            PlaywrightProtectedFile.EnsurePrivateDirectory(tempDirectory, _logger, "download", throwOnFailure: false);
            var retainedPath = Path.Combine(tempDirectory, $"{Guid.NewGuid():N}-{SanitizeFileName(fileName)}");
            try
            {
                await download.SaveAsAsync(retainedPath).ConfigureAwait(false);
            }
            catch
            {
                PlaywrightProtectedFile.TryDelete(retainedPath, _logger, "download");
                throw;
            }

            return new PlaywrightDownloadResult { FileName = fileName, Url = url, FilePath = retainedPath, Persisted = false };
        }, cancellationToken);
    }

    public Task<string> ExportStorageStateAsync(CancellationToken cancellationToken = default)
    {
        return RunAsync(() => _context.StorageStateAsync(), cancellationToken);
    }

    public Task SaveStorageStateAsync(string path, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("输出文件路径不能为空", nameof(path));

        return RunAsync(async () =>
        {
            var state = await _context.StorageStateAsync().ConfigureAwait(false);
            await AtomicFileWriter.WriteAllBytesAsync(path, Encoding.UTF8.GetBytes(state), cancellationToken, privateFile: true, logger: _logger, context: "storage-state").ConfigureAwait(false);
            return true;
        }, cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        try
        {
            await CloseContextWithTimeoutAsync().ConfigureAwait(false);
        }
        finally
        {
            try
            {
                _lifetimeCts.Dispose();
            }
            catch
            {
                // ignore
            }

            await _lease.DisposeAsync().ConfigureAwait(false);
            _telemetry?.RecordOperation("session", _stopwatch.Elapsed, Volatile.Read(ref _aborted) == 0);
        }
    }

    private async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _aborted) != 0)
            throw new OperationCanceledException("Playwright 会话已因取消而中止");
        cancellationToken.ThrowIfCancellationRequested();

        CancellationToken effectiveToken;
        CancellationTokenSource linkedCts = null;
        if (cancellationToken.CanBeCanceled)
        {
            linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeCts.Token, cancellationToken);
            effectiveToken = linkedCts.Token;
        }
        else
        {
            effectiveToken = _lifetimeCts.Token;
        }

        using (linkedCts)
        using (effectiveToken.Register(() => { _ = AbortContextAsync(); }))
        {
            try
            {
                return await operation().ConfigureAwait(false);
            }
            catch (Exception ex) when (effectiveToken.IsCancellationRequested)
            {
                throw new OperationCanceledException("Playwright 操作已取消", ex, effectiveToken);
            }
        }
    }

    private async Task RunAsync(Func<Task> operation, CancellationToken cancellationToken)
    {
        await RunAsync(async () =>
        {
            await operation().ConfigureAwait(false);
            return true;
        }, cancellationToken).ConfigureAwait(false);
    }

    private Task AbortContextAsync()
    {
        if (Interlocked.Exchange(ref _aborted, 1) != 0)
            return Task.CompletedTask;
        // 取消时关闭当前 BrowserContext，中止底层页面操作并尽快释放资源
        return CloseContextWithTimeoutAsync();
    }

    private async Task CloseContextWithTimeoutAsync()
    {
        Task closeTask;
        try
        {
            closeTask = _context.CloseAsync();
        }
        catch (Exception ex)
        {
            _logger?.LogDebug(ex, "Close Playwright context failed");
            return;
        }

        _ = closeTask.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        try
        {
            await closeTask.WaitAsync(TimeSpan.FromMilliseconds(_closeTimeoutMs)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _logger?.LogWarning("Close Playwright context timed out after {TimeoutMs}ms", _closeTimeoutMs);
        }
        catch (Exception ex)
        {
            _logger?.LogDebug(ex, "Close Playwright context failed");
        }
    }

    private static Func<IResponse, bool> BuildResponsePredicate(PlaywrightResponseWaitOptions options)
    {
        return response =>
        {
            if (!string.IsNullOrWhiteSpace(options.UrlContains) && response.Url.IndexOf(options.UrlContains, StringComparison.OrdinalIgnoreCase) < 0)
                return false;
            if (options.UrlPredicate != null && !options.UrlPredicate(response.Url))
                return false;
            if (options.StatusCode.HasValue && response.Status != options.StatusCode.Value)
                return false;
            if (!string.IsNullOrWhiteSpace(options.ResourceType)
                && !string.Equals(response.Request?.ResourceType, options.ResourceType.Trim(), StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        };
    }

    private static string DescribeResponseWait(PlaywrightResponseWaitOptions options)
    {
        return $"UrlContains={options.UrlContains}, StatusCode={options.StatusCode}, ResourceType={options.ResourceType}, Predicate={options.UrlPredicate != null}";
    }

    private int ResolveTimeout(int? timeoutMs)
    {
        return timeoutMs.GetValueOrDefault() > 0 ? timeoutMs.Value : DefaultTimeoutMs;
    }

    private static string SanitizeFileName(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "download";

        foreach (var invalid in Path.GetInvalidFileNameChars())
            fileName = fileName.Replace(invalid, '_');

        return string.IsNullOrWhiteSpace(fileName) ? "download" : fileName;
    }
}
