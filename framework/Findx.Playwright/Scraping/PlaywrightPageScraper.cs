using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Internal;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Findx.Playwright.Screenshot;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace Findx.Playwright.Scraping;

/// <summary>
///     Playwright 页面抓取器实现：列表提取、结构化选择器结果、有界响应捕获与完整性校验
/// </summary>
public sealed class PlaywrightPageScraper : IPlaywrightPageScraper
{
    private readonly IPlaywrightPageSessionFactory _sessionFactory;
    private readonly PlaywrightTelemetry _telemetry;
    private readonly ILogger<PlaywrightPageScraper> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="sessionFactory"></param>
    /// <param name="telemetry"></param>
    /// <param name="logger"></param>
    public PlaywrightPageScraper(IPlaywrightPageSessionFactory sessionFactory, PlaywrightTelemetry telemetry = null, ILogger<PlaywrightPageScraper> logger = null)
    {
        _sessionFactory = sessionFactory;
        _telemetry = telemetry;
        _logger = logger;
    }

    /// <summary>
    ///     抓取 URL 页面
    /// </summary>
    public Task<PlaywrightScrapeResult> ScrapeUrlAsync(string url, PlaywrightScrapeOptions options = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL 不能为空", nameof(url));

        return ScrapeInternalAsync(null, url, options ?? new PlaywrightScrapeOptions(), cancellationToken);
    }

    /// <summary>
    ///     抓取 HTML 内容
    /// </summary>
    public Task<PlaywrightScrapeResult> ScrapeHtmlAsync(string htmlString, PlaywrightScrapeOptions options = null, CancellationToken cancellationToken = default)
    {
        if (htmlString == null)
            throw new ArgumentNullException(nameof(htmlString));

        return ScrapeInternalAsync(htmlString, null, options ?? new PlaywrightScrapeOptions(), cancellationToken);
    }

    private async Task<PlaywrightScrapeResult> ScrapeInternalAsync(string htmlString, string url, PlaywrightScrapeOptions options, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var success = false;
        try
        {
            var result = await _sessionFactory.ExecuteAsync(async session =>
            {
                var timeout = session.DefaultTimeoutMs;
                var page = session.Page;
                var warnings = new ConcurrentQueue<PlaywrightScrapeWarning>();
                var summary = new PlaywrightCaptureSummary();
                var capturedResponses = new ConcurrentQueue<PlaywrightCapturedResponse>();
                var captureTasks = new ConcurrentQueue<Task>();
                var matchedCount = 0;
                var capturedCount = 0;
                var skippedCount = 0;
                var failedCount = 0;
                var responseLimitWarned = 0;
                var totalBytesLimitWarned = 0;
                var captureCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                PlaywrightResponseCaptureContext captureContext = null;
                SemaphoreSlim captureSemaphore = null;
                var captureEnabled = options.CaptureResponses;

                async Task CaptureTaskAsync(IResponse response, int sequence, DateTimeOffset receivedAt)
                {
                    try
                    {
                        await captureSemaphore.WaitAsync(captureCts.Token).ConfigureAwait(false);
                        try
                        {
                            var item = await captureContext.CaptureAsync(response, sequence, receivedAt).ConfigureAwait(false);
                            capturedResponses.Enqueue(item);
                            Interlocked.Increment(ref capturedCount);

                            if (item.BodyReadFailed)
                            {
                                Interlocked.Increment(ref failedCount);
                                summary.Complete = false;
                                warnings.Enqueue(new PlaywrightScrapeWarning
                                {
                                    Code = item.BodyReadError ?? "BODY_READ_FAILED",
                                    Message = item.BodyReadErrorMessage ?? "响应正文读取失败",
                                    Target = item.Url,
                                    ErrorType = item.BodyReadError
                                });
                            }

                            if (string.Equals(item.BodyReadError, "TotalResponseBytesExceeded", StringComparison.Ordinal))
                            {
                                summary.TotalBytesLimitReached = true;
                                summary.Complete = false;
                                if (Interlocked.Exchange(ref totalBytesLimitWarned, 1) == 0)
                                {
                                    warnings.Enqueue(new PlaywrightScrapeWarning
                                    {
                                        Code = "TOTAL_RESPONSE_BYTES_EXCEEDED",
                                        Message = item.BodyReadErrorMessage ?? "响应正文总字节超过上限",
                                        Target = item.Url,
                                        ErrorType = "TotalResponseBytesExceeded"
                                    });
                                }
                            }
                        }
                        finally
                        {
                            if (captureSemaphore != null)
                                captureSemaphore.Release();
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        Interlocked.Increment(ref skippedCount);
                        summary.Complete = false;
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref failedCount);
                        summary.Complete = false;
                        var item = captureContext?.CreateItem(response, sequence, receivedAt) ?? new PlaywrightCapturedResponse { Url = response.Url, Sequence = sequence, ReceivedAt = receivedAt };
                        item.BodyReadFailed = true;
                        item.BodyReadError = "ResponseCaptureHandlerError";
                        item.BodyReadErrorMessage = ex.Message;
                        capturedResponses.Enqueue(item);
                        warnings.Enqueue(new PlaywrightScrapeWarning
                        {
                            Code = "ResponseCaptureHandlerError",
                            Message = ex.Message,
                            Target = item.Url,
                            ErrorType = ex.GetType().Name
                        });
                        _telemetry?.RecordCaptureFailed("handler");
                    }
                }

                async Task WaitCaptureTasksAsync()
                {
                    var tasks = captureTasks.ToArray();
                    if (tasks.Length == 0)
                        return;

                    var allTask = Task.WhenAll(tasks);
                    PlaywrightTaskHelper.Observe(allTask);
                    var totalTimeoutMs = options.CaptureTotalTimeoutMs;
                    try
                    {
                        if (totalTimeoutMs > 0)
                        {
                            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                            timeoutCts.CancelAfter(totalTimeoutMs);
                            var completed = await Task.WhenAny(allTask, Task.Delay(Timeout.Infinite, timeoutCts.Token)).ConfigureAwait(false);
                            if (completed != allTask)
                            {
                                cancellationToken.ThrowIfCancellationRequested();
                                summary.TimedOut = true;
                                summary.Complete = false;
                                warnings.Enqueue(new PlaywrightScrapeWarning
                                {
                                    Code = "CAPTURE_TIMEOUT",
                                    Message = $"响应捕获超过总等待超时 {totalTimeoutMs} ms，未完成任务已取消",
                                    ErrorType = "CaptureTimeout"
                                });
                                _telemetry?.RecordCaptureFailed("capture_timeout");
                                captureCts.Cancel();
                                await Task.WhenAny(allTask, Task.Delay(1500)).ConfigureAwait(false);
                                return;
                            }
                        }
                        else
                        {
                            await allTask.WaitAsync(cancellationToken).ConfigureAwait(false);
                        }

                        try
                        {
                            await allTask.ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            // 单个捕获任务取消已计入 skipped
                        }
                        catch
                        {
                            // 单个任务异常已汇总到 warning/summary
                        }
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (OperationCanceledException)
                    {
                        summary.TimedOut = true;
                        summary.Complete = false;
                    }
                }

                try
                {
                    if (captureEnabled)
                    {
                        captureContext = new PlaywrightResponseCaptureContext(options, captureCts.Token, _telemetry, _logger);
                        captureSemaphore = new SemaphoreSlim(options.CaptureMaxConcurrency > 0 ? options.CaptureMaxConcurrency : 4);

                        var captureTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        if (options.CaptureResourceTypes != null && options.CaptureResourceTypes.Length > 0)
                        {
                            foreach (var type in options.CaptureResourceTypes)
                            {
                                if (!string.IsNullOrWhiteSpace(type))
                                    captureTypes.Add(type.Trim());
                            }
                        }
                        else
                        {
                            captureTypes.Add("xhr");
                            captureTypes.Add("fetch");
                        }

                        var maxResponses = options.MaxResponses > 0 ? options.MaxResponses : int.MaxValue;
                        var sequenceCounter = 0;
                        page.Response += (_, response) =>
                        {
                            try
                            {
                                var requestType = response.Request?.ResourceType ?? string.Empty;
                                if (!captureTypes.Contains(requestType))
                                    return;

                                if (!string.IsNullOrWhiteSpace(options.CaptureResponseUrlContains)
                                    && response.Url.IndexOf(options.CaptureResponseUrlContains, StringComparison.OrdinalIgnoreCase) < 0)
                                    return;

                                var matched = Interlocked.Increment(ref matchedCount);
                                if (matched > maxResponses)
                                {
                                    Interlocked.Increment(ref skippedCount);
                                    summary.ResponseLimitReached = true;
                                    summary.Complete = false;
                                    if (Interlocked.Exchange(ref responseLimitWarned, 1) == 0)
                                    {
                                        warnings.Enqueue(new PlaywrightScrapeWarning
                                        {
                                            Code = "MAX_RESPONSES",
                                            Message = $"匹配响应数量超过上限 {maxResponses}，超出部分已停止捕获",
                                            Target = response.Url,
                                            ErrorType = "MaxResponses"
                                        });
                                        _telemetry?.RecordCaptureFailed("max_responses");
                                    }
                                    return;
                                }

                                if (captureContext.TotalBytesLimitReached || captureCts.IsCancellationRequested)
                                {
                                    Interlocked.Increment(ref skippedCount);
                                    summary.Complete = false;
                                    return;
                                }

                                var sequence = Interlocked.Increment(ref sequenceCounter);
                                var receivedAt = DateTimeOffset.UtcNow;
                                var task = CaptureTaskAsync(response, sequence, receivedAt);
                                captureTasks.Enqueue(task);
                            }
                            catch (Exception ex)
                            {
                                Interlocked.Increment(ref failedCount);
                                summary.Complete = false;
                                warnings.Enqueue(new PlaywrightScrapeWarning
                                {
                                    Code = "ResponseHandlerError",
                                    Message = ex.Message,
                                    Target = response?.Url,
                                    ErrorType = ex.GetType().Name
                                });
                                _telemetry?.RecordCaptureFailed("handler");
                            }
                        };
                    }

                    // 显式等待目标响应：在开始导航前先注册监听，避免错过加载期间到达的业务响应
                    Task<PlaywrightCapturedResponse> waitedResponseTask = null;
                    if (options.WaitForResponse != null)
                        waitedResponseTask = session.WaitForResponseAsync(options.WaitForResponse, cancellationToken);

                    var waitUntil = PlaywrightWaitUntilParser.Parse(options.WaitUntil);
                    try
                    {
                        if (url != null)
                        {
                            await page.GotoAsync(url, new PageGotoOptions { WaitUntil = waitUntil, Timeout = timeout }).ConfigureAwait(false);
                        }
                        else
                        {
                            await page.SetContentAsync(htmlString, new PageSetContentOptions { WaitUntil = waitUntil, Timeout = timeout }).ConfigureAwait(false);
                        }

                        await PlaywrightPageWaiter.WaitAfterLoadAsync(page, options, timeout).ConfigureAwait(false);
                        if (captureEnabled && waitedResponseTask == null)
                            await WaitForNetworkIdleBoundedAsync(page, timeout).ConfigureAwait(false);
                    }
                    catch
                    {
                        PlaywrightTaskHelper.Observe(waitedResponseTask);
                        throw;
                    }

                    PlaywrightCapturedResponse waitedResponse = null;
                    if (waitedResponseTask != null)
                    {
                        waitedResponse = await waitedResponseTask.ConfigureAwait(false);
                        if (captureEnabled)
                            await WaitForNetworkIdleBoundedAsync(page, timeout).ConfigureAwait(false);
                    }

                    if (captureEnabled)
                        await WaitCaptureTasksAsync().ConfigureAwait(false);

                    cancellationToken.ThrowIfCancellationRequested();

                    var pageUrl = page.Url;

                    // 页面加载稳定后并行读取各项内容（含列表提取与截图）
                    var titleTask = page.TitleAsync();
                    var htmlTask = options.IncludeHtml ? page.ContentAsync() : Task.FromResult<string>(null);
                    var bodyTextTask = options.IncludeText
                        ? PlaywrightSelectorReader.ReadTextAsync(page, "body", timeout, false, cancellationToken)
                        : Task.FromResult<PlaywrightSelectorReadResult>(null);

                    var requiredSet = new HashSet<string>(StringComparer.Ordinal);
                    if (options.RequiredSelectors != null)
                    {
                        foreach (var selector in options.RequiredSelectors)
                        {
                            if (!string.IsNullOrWhiteSpace(selector))
                                requiredSet.Add(selector);
                        }
                    }

                    var selectors = new List<string>();
                    void AddSelector(string selector)
                    {
                        if (string.IsNullOrWhiteSpace(selector))
                            return;
                        if (!selectors.Contains(selector, StringComparer.Ordinal))
                            selectors.Add(selector);
                    }

                    if (options.Selectors != null)
                    {
                        foreach (var selector in options.Selectors)
                            AddSelector(selector);
                    }
                    if (options.RequiredSelectors != null)
                    {
                        foreach (var selector in options.RequiredSelectors)
                            AddSelector(selector);
                    }

                    var selectorTasks = selectors
                        .Select(selector => PlaywrightSelectorReader.ReadTextAsync(page, selector, timeout, requiredSet.Contains(selector), cancellationToken))
                        .ToList();

                    var listTask = options.ListOptions != null
                        ? ExtractListAsync(page, options.ListOptions, warnings, timeout, cancellationToken)
                        : null;

                    var screenshotTask = options.IncludeScreenshot
                        ? PlaywrightScreenshotHelper.CaptureAsync(page, options.Screenshot ?? new PlaywrightScreenshotOptions(), timeout, cancellationToken)
                        : null;

                    var readTasks = new List<Task> { titleTask, htmlTask, bodyTextTask };
                    readTasks.AddRange(selectorTasks);
                    if (listTask != null)
                        readTasks.Add(listTask);
                    if (screenshotTask != null)
                        readTasks.Add(screenshotTask);
                    await Task.WhenAll(readTasks).ConfigureAwait(false);
                    cancellationToken.ThrowIfCancellationRequested();

                    var scrapeResult = new PlaywrightScrapeResult
                    {
                        Url = pageUrl,
                        Title = await titleTask.ConfigureAwait(false),
                        Html = await htmlTask.ConfigureAwait(false),
                        Screenshot = screenshotTask == null ? null : await screenshotTask.ConfigureAwait(false),
                        ListResult = listTask == null ? null : await listTask.ConfigureAwait(false),
                        WaitedResponse = waitedResponse
                    };

                    var bodyTextResult = await bodyTextTask.ConfigureAwait(false);
                    if (bodyTextResult != null)
                    {
                        scrapeResult.Text = bodyTextResult.Value;
                        if (!bodyTextResult.Found)
                        {
                            warnings.Enqueue(new PlaywrightScrapeWarning
                            {
                                Code = bodyTextResult.ErrorCode,
                                Message = bodyTextResult.ErrorMessage,
                                Target = "body",
                                ErrorType = bodyTextResult.ErrorType
                            });
                        }
                    }

                    var requiredFailures = new List<PlaywrightSelectorReadResult>();
                    for (var i = 0; i < selectors.Count; i++)
                    {
                        var selector = selectors[i];
                        var selectorResult = await selectorTasks[i].ConfigureAwait(false);
                        scrapeResult.SelectorResults[selector] = selectorResult;
                        scrapeResult.SelectorTexts[selector] = selectorResult.Found ? selectorResult.Value : null;
                        if (selectorResult.Found)
                            continue;

                        if (selectorResult.Required)
                        {
                            requiredFailures.Add(selectorResult);
                        }
                        else
                        {
                            warnings.Enqueue(new PlaywrightScrapeWarning
                            {
                                Code = selectorResult.ErrorCode,
                                Message = selectorResult.ErrorMessage,
                                Target = selector,
                                ErrorType = selectorResult.ErrorType
                            });
                        }
                    }

                    if (requiredFailures.Count > 0)
                        throw new PlaywrightRequiredFieldException(requiredFailures);

                    summary.MatchedCount = Volatile.Read(ref matchedCount);
                    summary.CapturedCount = capturedResponses.Count;
                    summary.SkippedCount = Volatile.Read(ref skippedCount);
                    summary.FailedCount = Volatile.Read(ref failedCount);
                    summary.TotalBytesRead = captureContext?.TotalBytesRead ?? 0;
                    summary.Complete = summary.Complete && summary.FailedCount == 0 && summary.SkippedCount == 0 && !summary.TimedOut;

                    scrapeResult.Warnings = warnings.ToArray();
                    scrapeResult.CaptureSummary = summary;
                    scrapeResult.Responses = capturedResponses.OrderBy(x => x.Sequence).ToArray();
                    return scrapeResult;
                }
                finally
                {
                    // 页面操作结束后取消所有未完成捕获任务并等待短暂收尾，避免关闭上下文后仍在读写页面
                    captureCts.Cancel();
                    var pending = captureTasks.ToArray();
                    if (pending.Length > 0)
                    {
                        try
                        {
                            await Task.WhenAny(Task.WhenAll(pending), Task.Delay(1500)).ConfigureAwait(false);
                        }
                        catch
                        {
                            // ignore
                        }
                    }

                    // 信号量不主动 Dispose：避免超时收尾时仍在执行的捕获任务 Release 触发 ObjectDisposedException
                }
            }, options, url, cancellationToken).ConfigureAwait(false);

            success = true;
            return result;
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("页面抓取已取消", ex, cancellationToken);
        }
        catch (Exception ex) when (PlaywrightErrorHelper.IsTimeout(ex))
        {
            _telemetry?.RecordTimeout("scrape");
            throw;
        }
        finally
        {
            _telemetry?.RecordOperation("scrape", stopwatch.Elapsed, success);
        }
    }

    private static async Task WaitForNetworkIdleBoundedAsync(IPage page, int timeout)
    {
        // 开启响应捕获时等待短暂网络空闲，确保 load 事件后由脚本触发的 XHR/fetch 进入捕获范围；页面持续轮询时最多额外等待 3 秒
        var idleTimeout = timeout > 0 ? Math.Min(timeout, 3000) : 3000;
        try
        {
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new PageWaitForLoadStateOptions { Timeout = idleTimeout }).ConfigureAwait(false);
        }
        catch (Exception ex) when (PlaywrightErrorHelper.IsTimeout(ex))
        {
            // 网络未在额外窗口内空闲不视为失败，后续捕获任务仍会按总超时收尾
        }
    }

    private static async Task<PlaywrightListResult> ExtractListAsync(IPage page, PlaywrightListOptions listOptions, ConcurrentQueue<PlaywrightScrapeWarning> globalWarnings, int timeout, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(listOptions.RowSelector))
            throw new InvalidOperationException("列表提取必须配置 RowSelector");

        var locator = page.Locator(listOptions.RowSelector);
        int rowCount;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            rowCount = await locator.CountAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("列表提取已取消", ex, cancellationToken);
        }
        catch (Exception ex)
        {
            var (code, type) = PlaywrightSelectorReader.ClassifyException(ex);
            throw new PlaywrightSelectorReadException(listOptions.RowSelector, code, type, $"列表行选择器读取失败：{ex.Message}", ex);
        }

        var result = new PlaywrightListResult { RowSelector = listOptions.RowSelector };
        var items = new List<PlaywrightListItem>(rowCount);
        var requiredFailures = new List<PlaywrightSelectorReadResult>();
        var fields = listOptions.Fields ?? new List<PlaywrightFieldOptions>();

        for (var i = 0; i < rowCount; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = locator.Nth(i);
            var item = new PlaywrightListItem { Index = i };
            var rowLabel = $"{listOptions.RowSelector}[{i}]";

            if (listOptions.IncludeRowText)
            {
                var rowText = await PlaywrightSelectorReader.ReadLocatorAsync(row, rowLabel, PlaywrightFieldKind.Text, null, timeout, false, cancellationToken).ConfigureAwait(false);
                if (rowText.Found)
                    item.Text = rowText.Value;
                else
                {
                    var warning = new PlaywrightScrapeWarning { Code = rowText.ErrorCode, Message = $"第 {i + 1} 行整行文本读取失败：{rowText.ErrorMessage}", Target = rowLabel, ErrorType = rowText.ErrorType };
                    item.Warnings.Add(warning);
                    globalWarnings.Enqueue(warning);
                }
            }

            if (listOptions.IncludeRowHtml)
            {
                var rowHtml = await PlaywrightSelectorReader.ReadLocatorAsync(row, rowLabel, PlaywrightFieldKind.Html, null, timeout, false, cancellationToken).ConfigureAwait(false);
                if (rowHtml.Found)
                    item.Html = rowHtml.Value;
                else
                {
                    var warning = new PlaywrightScrapeWarning { Code = rowHtml.ErrorCode, Message = $"第 {i + 1} 行 HTML 读取失败：{rowHtml.ErrorMessage}", Target = rowLabel, ErrorType = rowHtml.ErrorType };
                    item.Warnings.Add(warning);
                    globalWarnings.Enqueue(warning);
                }
            }

            for (var fieldIndex = 0; fieldIndex < fields.Count; fieldIndex++)
            {
                var field = fields[fieldIndex];
                var fieldName = !string.IsNullOrWhiteSpace(field.Name) ? field.Name : (!string.IsNullOrWhiteSpace(field.Selector) ? field.Selector : $"field_{fieldIndex}");
                var targetLocator = string.IsNullOrWhiteSpace(field.Selector) ? row : row.Locator(field.Selector);
                var fieldTarget = string.IsNullOrWhiteSpace(field.Selector) ? rowLabel : $"{rowLabel} {field.Selector}";
                var fieldResult = await PlaywrightSelectorReader.ReadLocatorAsync(targetLocator, fieldTarget, field.Kind, field.AttributeName, timeout, field.Required, cancellationToken).ConfigureAwait(false);
                item.FieldResults[fieldName] = fieldResult;
                item.Fields[fieldName] = fieldResult.Found ? fieldResult.Value : null;
                if (fieldResult.Found)
                    continue;

                var warning = new PlaywrightScrapeWarning
                {
                    Code = fieldResult.ErrorCode,
                    Message = $"第 {i + 1} 行字段 {fieldName} 读取失败：{fieldResult.ErrorMessage}",
                    Target = fieldTarget,
                    ErrorType = fieldResult.ErrorType
                };
                item.Warnings.Add(warning);
                globalWarnings.Enqueue(warning);
                if (field.Required)
                {
                    requiredFailures.Add(new PlaywrightSelectorReadResult
                    {
                        Selector = $"{rowLabel}.{fieldName}",
                        Required = true,
                        Found = false,
                        ErrorCode = fieldResult.ErrorCode,
                        ErrorType = fieldResult.ErrorType,
                        ErrorMessage = fieldResult.ErrorMessage
                    });
                }
            }

            items.Add(item);
        }

        if (requiredFailures.Count > 0)
            throw new PlaywrightRequiredFieldException(requiredFailures);

        result.Items = items;
        return result;
    }
}
