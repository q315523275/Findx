using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Internal;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Findx.Playwright.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace Findx.Playwright.Scraping;

/// <summary>
///     响应正文捕获上下文：统一处理超时、总字节预算、完整性哈希、超限 Fail/PersistToFile 策略与结构化错误
/// </summary>
internal sealed class PlaywrightResponseCaptureContext
{
    private readonly PlaywrightScrapeOptions _options;
    private readonly PlaywrightTelemetry _telemetry;
    private readonly ILogger _logger;
    private readonly CancellationToken _cancellationToken;
    private long _totalBytesRead;

    public PlaywrightResponseCaptureContext(PlaywrightScrapeOptions options, CancellationToken cancellationToken, PlaywrightTelemetry telemetry = null, ILogger logger = null)
    {
        _options = options ?? new PlaywrightScrapeOptions();
        _cancellationToken = cancellationToken;
        _telemetry = telemetry;
        _logger = logger;
    }

    /// <summary>
    ///     是否已触发总字节上限
    /// </summary>
    public bool TotalBytesLimitReached { get; private set; }

    /// <summary>
    ///     已读取总字节数
    /// </summary>
    public long TotalBytesRead => Interlocked.Read(ref _totalBytesRead);

    public PlaywrightCapturedResponse CreateItem(IResponse response, int sequence, DateTimeOffset receivedAt)
    {
        var request = response.Request;
        return new PlaywrightCapturedResponse
        {
            Url = response.Url,
            Method = request?.Method,
            ResourceType = request?.ResourceType,
            Sequence = sequence,
            ReceivedAt = receivedAt,
            Status = response.Status,
            ContentType = response.Headers.TryGetValue("content-type", out var contentType) ? contentType : null
        };
    }

    /// <summary>
    ///     捕获单个响应正文；失败不抛异常，通过结构化错误字段返回（外层取消时抛 OperationCanceledException）
    /// </summary>
    public async Task<PlaywrightCapturedResponse> CaptureAsync(IResponse response, int sequence, DateTimeOffset receivedAt)
    {
        var item = CreateItem(response, sequence, receivedAt);

        // 早期大小限制：如果响应声明了 Content-Length，在调用 BodyAsync() 将整包读入内存之前先做超限拒绝，降低超大响应瞬时内存峰值
        var declaredLength = GetDeclaredContentLength(response);
        if (declaredLength.HasValue)
        {
            var early = TryRejectByDeclaredLength(item, declaredLength.Value);
            if (early != null)
                return early;
        }

        var readTimeoutMs = _options.ResponseBodyReadTimeoutMs > 0 ? _options.ResponseBodyReadTimeoutMs : 0;

        byte[] bytes;
        using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(_cancellationToken))
        {
            if (readTimeoutMs > 0)
                timeoutCts.CancelAfter(readTimeoutMs);

            var bodyTask = response.BodyAsync();
            // 即使等待超时/取消，也要观察底层任务异常，避免未观察异常
            _ = bodyTask.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            try
            {
                bytes = await bodyTask.WaitAsync(timeoutCts.Token).ConfigureAwait(false) ?? Array.Empty<byte>();
            }
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return FailItem(item, "ResponseBodyReadTimeout", $"响应正文读取超时（{readTimeoutMs} ms）", "body_read_timeout");
            }
            catch (Exception ex)
            {
                return FailItem(item, "ResponseBodyReadFailed", ex.Message, "body_read");
            }
        }

        item.BodyByteLength = bytes.Length;
        item.ContentHash = ComputeSha256(bytes);

        // 总字节上限：超过后标记失败并阻止后续捕获
        var maxTotal = _options.MaxTotalResponseBytes;
        if (maxTotal > 0)
        {
            var total = Interlocked.Add(ref _totalBytesRead, bytes.Length);
            if (total > maxTotal)
            {
                TotalBytesLimitReached = true;
                item.OriginalBodyLength = bytes.Length;
                return FailItem(item, "TotalResponseBytesExceeded", $"响应正文累计字节 {total} 超过上限 {maxTotal}", "total_bytes_limit", alreadyLengthSet: true);
            }
        }
        else
        {
            Interlocked.Add(ref _totalBytesRead, bytes.Length);
        }

        var maxInline = _options.MaxInlineResponseBodyBytes;
        var maxChars = _options.MaxResponseBodyLength;
        var overLimit = maxInline > 0 && bytes.Length > maxInline;
        string text = null;
        if (!overLimit)
        {
            text = Encoding.UTF8.GetString(bytes);
            if (maxChars > 0 && text.Length > maxChars)
                overLimit = true;
        }

        if (!overLimit)
        {
            item.OriginalBodyLength = text.Length;
            item.Body = text;
            return item;
        }

        item.OriginalBodyLength = bytes.Length;

        if (_options.ResponseBodyOverflowStrategy == PlaywrightResponseBodyOverflowStrategy.Fail)
        {
            return FailItem(item, "ResponseBodyTooLarge", $"响应正文 {bytes.Length} 字节超过限制（内存阈值 {maxInline} 字节，字符上限 {maxChars}），策略 Fail 禁止静默截断", "body_too_large", alreadyLengthSet: true);
        }

        // PersistToFile：单文件大小上限 + 原子写入 + 超时 + 受保护目录/权限
        var maxPersist = _options.MaxPersistedResponseBodyBytes;
        if (maxPersist > 0 && bytes.Length > maxPersist)
        {
            return FailItem(item, "ResponseBodyExceedsPersistLimit", $"响应正文 {bytes.Length} 字节超过持久化上限 {maxPersist} 字节", "body_persist_limit", alreadyLengthSet: true);
        }

        var directory = string.IsNullOrWhiteSpace(_options.ResponseBodyOutputDirectory)
            ? Path.Combine(Path.GetTempPath(), "findx-playwright-responses")
            : _options.ResponseBodyOutputDirectory;
        try
        {
            // 严格模式：目录权限无法收紧为 0700 时不得继续把响应落盘为“受保护文件”
            PlaywrightProtectedFile.EnsurePrivateDirectory(directory, _logger, "response-body", throwOnFailure: true);
        }
        catch (UnauthorizedAccessException ex)
        {
            return FailItem(item, "ResponseBodyPermissionFailed", $"无法保证响应正文落盘目录权限：{ex.Message}", "body_persist_permission", alreadyLengthSet: true);
        }
        catch (Exception ex)
        {
            return FailItem(item, "ResponseBodyPersistFailed", $"创建响应正文输出目录失败：{ex.Message}", "body_persist", alreadyLengthSet: true);
        }

        var filePath = Path.Combine(directory, $"{Guid.NewGuid():N}-{sequence}.bin");
        using (var persistCts = CancellationTokenSource.CreateLinkedTokenSource(_cancellationToken))
        {
            var persistTimeoutMs = _options.ResponseBodyPersistTimeoutMs > 0 ? _options.ResponseBodyPersistTimeoutMs : 0;
            if (persistTimeoutMs > 0)
                persistCts.CancelAfter(persistTimeoutMs);
            try
            {
                await AtomicFileWriter.WriteAllBytesAsync(filePath, bytes, persistCts.Token, privateFile: true, logger: _logger, context: "response-body").ConfigureAwait(false);
                item.BodyFilePath = filePath;
                item.Body = null;
                item.IsTruncated = false;
                return item;
            }
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
                PlaywrightProtectedFile.TryDelete(filePath, _logger, "response-persist-cancel");
                throw;
            }
            catch (OperationCanceledException)
            {
                PlaywrightProtectedFile.TryDelete(filePath, _logger, "response-persist-timeout");
                return FailItem(item, "ResponseBodyPersistTimeout", $"响应正文写入文件超时（{persistTimeoutMs} ms）", "body_persist_timeout", alreadyLengthSet: true);
            }
            catch (UnauthorizedAccessException ex)
            {
                PlaywrightProtectedFile.TryDelete(filePath, _logger, "response-persist-permission");
                return FailItem(item, "ResponseBodyPermissionFailed", ex.Message, "body_persist_permission", alreadyLengthSet: true);
            }
            catch (Exception ex)
            {
                PlaywrightProtectedFile.TryDelete(filePath, _logger, "response-persist-failed");
                return FailItem(item, "ResponseBodyPersistFailed", ex.Message, "body_persist", alreadyLengthSet: true);
            }
        }
    }

    private static long? GetDeclaredContentLength(IResponse response)
    {
        if (response?.Headers == null)
            return null;

        foreach (var pair in response.Headers)
        {
            if (string.Equals(pair.Key, "content-length", StringComparison.OrdinalIgnoreCase)
                && long.TryParse(pair.Value, out var length)
                && length >= 0)
                return length;
        }

        return null;
    }

    private PlaywrightCapturedResponse TryRejectByDeclaredLength(PlaywrightCapturedResponse item, long declaredLength)
    {
        item.BodyByteLength = declaredLength;
        item.OriginalBodyLength = (int)Math.Min(int.MaxValue, declaredLength);

        if (_options.ResponseBodyOverflowStrategy == PlaywrightResponseBodyOverflowStrategy.Fail)
        {
            var maxInline = _options.MaxInlineResponseBodyBytes;
            if (maxInline > 0 && declaredLength > maxInline)
            {
                return FailItem(
                    item,
                    "ResponseBodyTooLarge",
                    $"响应 Content-Length 声明 {declaredLength} 字节，超过内存阈值 {maxInline} 字节（策略 Fail），已在读取正文前拒绝",
                    "body_too_large",
                    alreadyLengthSet: true);
            }
        }
        else
        {
            var maxPersist = _options.MaxPersistedResponseBodyBytes;
            if (maxPersist > 0 && declaredLength > maxPersist)
            {
                return FailItem(
                    item,
                    "ResponseBodyExceedsPersistLimit",
                    $"响应 Content-Length 声明 {declaredLength} 字节，超过持久化上限 {maxPersist} 字节，已在读取正文前拒绝",
                    "body_persist_limit",
                    alreadyLengthSet: true);
            }
        }

        var maxTotal = _options.MaxTotalResponseBytes;
        if (maxTotal > 0)
        {
            var current = Interlocked.Read(ref _totalBytesRead);
            if (current >= maxTotal || declaredLength > maxTotal - current)
            {
                TotalBytesLimitReached = true;
                return FailItem(
                    item,
                    "TotalResponseBytesExceeded",
                    $"响应 Content-Length 声明 {declaredLength} 字节，累计将超过总字节上限 {maxTotal} 字节（已读取 {current}），已在读取正文前拒绝",
                    "total_bytes_limit",
                    alreadyLengthSet: true);
            }
        }

        // 未命中任何限制，继续走正常读取流程
        return null;
    }

    private PlaywrightCapturedResponse FailItem(PlaywrightCapturedResponse item, string errorCode, string errorMessage, string telemetryReason, bool alreadyLengthSet = false)
    {
        item.Body = null;
        item.BodyFilePath = null;
        item.BodyReadFailed = true;
        item.BodyReadError = errorCode;
        item.BodyReadErrorMessage = errorMessage;
        if (!alreadyLengthSet && item.BodyByteLength > 0)
            item.OriginalBodyLength = (int)Math.Min(int.MaxValue, item.BodyByteLength);
        _telemetry?.RecordCaptureFailed(telemetryReason);
        return item;
    }

    private static string ComputeSha256(byte[] bytes)
    {
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
