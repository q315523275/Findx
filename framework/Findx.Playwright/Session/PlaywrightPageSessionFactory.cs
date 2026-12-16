using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Browser;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Findx.Playwright.Scraping;
using Findx.Playwright.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace Findx.Playwright.Session;

/// <summary>
///     Playwright 页面会话工厂实现
/// </summary>
public sealed class PlaywrightPageSessionFactory : IPlaywrightPageSessionFactory
{
    private readonly IPlaywrightBrowserProvider _browserProvider;
    private readonly PlaywrightConcurrencyGate _concurrencyGate;
    private readonly IOptionsMonitor<PlaywrightOptions> _optionsMonitor;
    private readonly PlaywrightTelemetry _telemetry;
    private readonly ILogger<PlaywrightPageSessionFactory> _logger;
    private readonly IPlaywrightSecretResolver _secretResolver;
    private int _globalHttpsWarningLogged;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="browserProvider"></param>
    /// <param name="concurrencyGate"></param>
    /// <param name="optionsMonitor"></param>
    /// <param name="telemetry"></param>
    /// <param name="logger"></param>
    /// <param name="secretResolver"></param>
    public PlaywrightPageSessionFactory(IPlaywrightBrowserProvider browserProvider, PlaywrightConcurrencyGate concurrencyGate, IOptionsMonitor<PlaywrightOptions> optionsMonitor, PlaywrightTelemetry telemetry = null, ILogger<PlaywrightPageSessionFactory> logger = null, IPlaywrightSecretResolver secretResolver = null)
    {
        _browserProvider = browserProvider;
        _concurrencyGate = concurrencyGate;
        _optionsMonitor = optionsMonitor;
        _telemetry = telemetry;
        _logger = logger;
        _secretResolver = secretResolver ?? new PlaywrightDefaultSecretResolver();
    }

    /// <summary>
    ///     创建页面会话，使用完毕后需调用 DisposeAsync 释放
    /// </summary>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<IPlaywrightPageSession> CreateAsync(PlaywrightPageOptions options = null, CancellationToken cancellationToken = default)
    {
        return CreateInternalAsync(options, null, cancellationToken);
    }

    /// <summary>
    ///     创建会话、执行操作并自动释放
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="action"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<T> ExecuteAsync<T>(Func<IPlaywrightPageSession, Task<T>> action, PlaywrightPageOptions options = null, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(action, options, null, cancellationToken);
    }

    /// <summary>
    ///     创建会话、执行操作并自动释放（传入目标 URL 用于来源级 HTTPS 例外判定）
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="action"></param>
    /// <param name="options"></param>
    /// <param name="targetUrl"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<T> ExecuteAsync<T>(Func<IPlaywrightPageSession, Task<T>> action, PlaywrightPageOptions options, string targetUrl, CancellationToken cancellationToken = default)
    {
        if (action == null)
            throw new ArgumentNullException(nameof(action));

        await using var session = await CreateInternalAsync(options, targetUrl, cancellationToken).ConfigureAwait(false);
        try
        {
            return await action(session).ConfigureAwait(false);
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested && ex is not OperationCanceledException)
        {
            throw new OperationCanceledException("Playwright 操作已取消", ex, cancellationToken);
        }
    }

    /// <summary>
    ///     创建会话、执行操作并自动释放
    /// </summary>
    /// <param name="action"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task ExecuteAsync(Func<IPlaywrightPageSession, Task> action, PlaywrightPageOptions options = null, CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(action, options, null, cancellationToken);
    }

    /// <summary>
    ///     创建会话、执行操作并自动释放（传入目标 URL 用于来源级 HTTPS 例外判定）
    /// </summary>
    /// <param name="action"></param>
    /// <param name="options"></param>
    /// <param name="targetUrl"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task ExecuteAsync(Func<IPlaywrightPageSession, Task> action, PlaywrightPageOptions options, string targetUrl, CancellationToken cancellationToken = default)
    {
        if (action == null)
            throw new ArgumentNullException(nameof(action));

        await using var session = await CreateInternalAsync(options, targetUrl, cancellationToken).ConfigureAwait(false);
        try
        {
            await action(session).ConfigureAwait(false);
        }
        catch (Exception ex) when (cancellationToken.IsCancellationRequested && ex is not OperationCanceledException)
        {
            throw new OperationCanceledException("Playwright 操作已取消", ex, cancellationToken);
        }
    }

    private async Task<IPlaywrightPageSession> CreateInternalAsync(PlaywrightPageOptions options, string targetUrl, CancellationToken cancellationToken)
    {
        options ??= new PlaywrightPageOptions();
        var config = _optionsMonitor.CurrentValue;
        var timeout = ResolveTimeout(options.TimeoutMs, config);
        var operation = ResolveOperation(options);
        var stopwatch = Stopwatch.StartNew();

        var queueStopwatch = Stopwatch.StartNew();
        var lease = await _concurrencyGate.AcquireAsync(cancellationToken).ConfigureAwait(false);
        queueStopwatch.Stop();
        _telemetry?.RecordQueueWait(queueStopwatch.Elapsed);
        IBrowserContext context = null;
        try
        {
            var browser = await _browserProvider.GetBrowserAsync(cancellationToken).ConfigureAwait(false);
            var contextOptions = BuildContextOptions(options, config, targetUrl, operation);

            var (stateJson, statePath) = PlaywrightStorageStateResolver.Resolve(options);
            if (!string.IsNullOrWhiteSpace(statePath))
                contextOptions.StorageStatePath = statePath;
            else if (!string.IsNullOrWhiteSpace(stateJson))
                contextOptions.StorageState = stateJson; // 直接传递 JSON，不产生普通临时文件

            context = await browser.NewContextAsync(contextOptions).ConfigureAwait(false);
            await PlaywrightResourceBlocker.ApplyAsync(context, options, _logger, (ex, url) =>
            {
                _telemetry?.RecordRouteFailed("route_handler");
                _logger?.LogWarning(ex, "Playwright route handling failed: {Url}", redactUrl(config, url));
            }).ConfigureAwait(false);

            var page = await context.NewPageAsync().ConfigureAwait(false);
            page.SetDefaultTimeout(timeout);
            AttachDiagnostics(page, config);

            _telemetry?.RecordOperation("session_create", stopwatch.Elapsed, true);
            return new PlaywrightPageSession(page, context, lease, timeout, cancellationToken, _telemetry, _logger, config.CloseTimeoutMs);
        }
        catch (Exception)
        {
            if (context != null)
            {
                try
                {
                    var closeTask = context.CloseAsync();
                    _ = closeTask.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                    await closeTask.WaitAsync(TimeSpan.FromMilliseconds(config.CloseTimeoutMs > 0 ? config.CloseTimeoutMs : 5000)).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    _logger?.LogWarning("Close Playwright context timed out during create failure cleanup");
                }
                catch
                {
                    // 忽略清理异常
                }
            }

            await lease.DisposeAsync().ConfigureAwait(false);
            _telemetry?.RecordOperation("session_create", stopwatch.Elapsed, false);
            throw;
        }
    }

    private static int ResolveTimeout(int? timeoutMs, PlaywrightOptions config)
    {
        if (timeoutMs.GetValueOrDefault() > 0)
            return timeoutMs.Value;
        return config.DefaultTimeoutMs > 0 ? config.DefaultTimeoutMs : 30000;
    }

    private BrowserNewContextOptions BuildContextOptions(PlaywrightPageOptions options, PlaywrightOptions config, string targetUrl, string operation)
    {
        var width = options.ViewportWidth.GetValueOrDefault() > 0 ? options.ViewportWidth.Value : (config.ViewportWidth > 0 ? config.ViewportWidth : 1280);
        var height = options.ViewportHeight.GetValueOrDefault() > 0 ? options.ViewportHeight.Value : (config.ViewportHeight > 0 ? config.ViewportHeight : 720);

        var ignoreHttps = PlaywrightHttpsPolicy.IsIgnored(options, config, targetUrl, out var matchedRule, out var host);
        AuditHttpsPolicy(config, ignoreHttps, matchedRule, host, operation, targetUrl ?? options.BaseUrl);

        var contextOptions = new BrowserNewContextOptions
        {
            IgnoreHTTPSErrors = ignoreHttps,
            AcceptDownloads = true,
            JavaScriptEnabled = options.JavaScriptEnabled ?? true,
            ViewportSize = new ViewportSize { Width = width, Height = height }
        };

        if (!string.IsNullOrWhiteSpace(options.BaseUrl))
            contextOptions.BaseURL = options.BaseUrl;

        var userAgent = !string.IsNullOrWhiteSpace(options.UserAgent) ? options.UserAgent : config.UserAgent;
        if (!string.IsNullOrWhiteSpace(userAgent))
            contextOptions.UserAgent = userAgent;

        var locale = !string.IsNullOrWhiteSpace(options.Locale) ? options.Locale : config.Locale;
        if (!string.IsNullOrWhiteSpace(locale))
            contextOptions.Locale = locale;

        var timezoneId = !string.IsNullOrWhiteSpace(options.TimezoneId) ? options.TimezoneId : config.TimezoneId;
        if (!string.IsNullOrWhiteSpace(timezoneId))
            contextOptions.TimezoneId = timezoneId;

        if (options.Headers != null && options.Headers.Count > 0)
        {
            var headers = new Dictionary<string, string>(options.Headers.Count);
            foreach (var pair in options.Headers)
                headers[pair.Key] = _secretResolver.Resolve(pair.Value);
            contextOptions.ExtraHTTPHeaders = headers;
        }

        return contextOptions;
    }

    private void AuditHttpsPolicy(PlaywrightOptions config, bool ignoreHttps, string matchedRule, string host, string operation, string targetUrl)
    {
        if (ignoreHttps)
        {
            _logger?.LogWarning("[Playwright HTTPS 证书忽略例外] operation={Operation} host={Host} rule={Rule}", operation, host ?? "unknown", matchedRule);
            try
            {
                config.HttpsExceptionAudit?.Invoke(new PlaywrightHttpsExceptionAudit
                {
                    Host = host ?? "unknown",
                    Operation = operation,
                    Rule = matchedRule
                });
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Playwright HTTPS 例外审计回调执行失败");
            }

            return;
        }

        // 全局 IgnoreHTTPSErrors=true 不再生效，记录一次审计告警提示迁移到来源级例外主机列表
        if (config.IgnoreHTTPSErrors && Interlocked.Exchange(ref _globalHttpsWarningLogged, 1) == 0)
        {
            _logger?.LogWarning("[Playwright HTTPS] 全局 IgnoreHTTPSErrors=true 已不再生效，请迁移为来源级 IgnoreHTTPSErrorsHosts。operation={Operation} host={Host}", operation, host ?? "unknown");
            try
            {
                config.HttpsExceptionAudit?.Invoke(new PlaywrightHttpsExceptionAudit
                {
                    Host = host ?? "unknown",
                    Operation = operation,
                    Rule = null,
                    GlobalSwitch = true
                });
            }
            catch
            {
                // ignore audit callback failure
            }
        }
    }

    private static string ResolveOperation(PlaywrightPageOptions options)
    {
        return options switch
        {
            PlaywrightScrapeOptions => "scrape",
            PlaywrightPdfRenderOptions => "pdf",
            PlaywrightScreenshotOptions => "screenshot",
            _ => "session"
        };
    }

    private static string redactUrl(PlaywrightOptions config, string url)
    {
        if (string.IsNullOrEmpty(url))
            return url;
        return config.Diagnostics?.UrlRedactor != null ? config.Diagnostics.UrlRedactor(url) : PlaywrightSensitiveDataRedactor.RedactUrl(url);
    }

    private void AttachDiagnostics(IPage page, PlaywrightOptions config)
    {
        var diagnostics = config.Diagnostics;
        if (diagnostics == null)
            return;

        if (diagnostics.LogConsoleMessages)
        {
            page.Console += (_, message) =>
            {
                var text = diagnostics.ConsoleRedactor != null ? diagnostics.ConsoleRedactor(message.Text) : message.Text;
                _logger?.LogInformation("[Playwright console:{Type}] {Text}", message.Type, text);
            };
        }

        if (diagnostics.LogFailedRequests)
        {
            page.RequestFailed += (_, request) =>
            {
                var url = diagnostics.UrlRedactor != null ? diagnostics.UrlRedactor(request.Url) : PlaywrightSensitiveDataRedactor.RedactUrl(request.Url);
                var failure = PlaywrightSensitiveDataRedactor.RedactSecrets(request.Failure, config.Proxy?.Password);
                _logger?.LogWarning("[Playwright request failed] {Url} {Failure}", url, failure);
            };
        }
    }
}
