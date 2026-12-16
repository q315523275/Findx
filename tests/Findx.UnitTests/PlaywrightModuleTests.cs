using Findx.Pdf;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Browser;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Internal;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Findx.Playwright.Pdf;
using Findx.Playwright.Scraping;
using Findx.Playwright.Security;
using Findx.Playwright;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Findx.UnitTests;

/// <summary>
///     Playwright 模块装配与转换器参数校验测试（不启动浏览器）
/// </summary>
public class PlaywrightModuleTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string> config = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(config ?? new Dictionary<string, string>()).Build();
        services.AddSingleton<IConfiguration>(configuration);
        new PlaywrightModule().ConfigureServices(services);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Module_RegistersPdfConverterAndRendererAsSameSingleton()
    {
        using var provider = BuildProvider();

        var converter = provider.GetRequiredService<IPdfConverter>();
        var renderer = provider.GetRequiredService<IPlaywrightPdfRenderer>();

        Assert.IsType<PlaywrightPdfConverter>(converter);
        Assert.Same(converter, renderer);
    }

    [Fact]
    public void Module_BindsOptionsFromFindxPlaywrightSection()
    {
        using var provider = BuildProvider(new Dictionary<string, string>
        {
            ["Findx:Playwright:MaxConcurrency"] = "4",
            ["Findx:Playwright:Headless"] = "false",
            ["Findx:Playwright:Pdf:Format"] = "A3",
            ["Findx:Playwright:Pdf:Landscape"] = "true"
        });

        var options = provider.GetRequiredService<IOptions<PlaywrightOptions>>().Value;

        Assert.Equal(4, options.MaxConcurrency);
        Assert.False(options.Headless);
        Assert.Equal("A3", options.Pdf.Format);
        Assert.True(options.Pdf.Landscape);
    }

    [Fact]
    public void Module_WithoutConfiguration_UsesDefaultOptions()
    {
        using var provider = BuildProvider();

        var options = provider.GetRequiredService<IOptions<PlaywrightOptions>>().Value;

        Assert.Equal("Chromium", options.BrowserType);
        Assert.True(options.Headless);
        Assert.Equal(2, options.MaxConcurrency);
        Assert.Equal(30000, options.DefaultTimeoutMs);
        Assert.Equal("A4", options.Pdf.Format);
        Assert.True(options.Pdf.PrintBackground);
    }

    [Fact]
    public async Task RenderAsync_NonHeadless_ThrowsBeforeLaunchingBrowser()
    {
        using var provider = BuildProvider(new Dictionary<string, string> { ["Findx:Playwright:Headless"] = "false" });
        var renderer = provider.GetRequiredService<IPlaywrightPdfRenderer>();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderAsync("<html></html>"));

        Assert.Contains("无头模式", ex.Message);
    }

    [Fact]
    public async Task RenderAsync_NonChromiumBrowser_ThrowsBeforeLaunchingBrowser()
    {
        using var provider = BuildProvider(new Dictionary<string, string> { ["Findx:Playwright:BrowserType"] = "Firefox" });
        var renderer = provider.GetRequiredService<IPlaywrightPdfRenderer>();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderAsync("<html></html>"));

        Assert.Contains("Chromium", ex.Message);
    }

    [Fact]
    public async Task RenderAsync_NullHtml_ThrowsArgumentNullException()
    {
        using var provider = BuildProvider();
        var renderer = provider.GetRequiredService<IPlaywrightPdfRenderer>();

        await Assert.ThrowsAsync<ArgumentNullException>(() => renderer.RenderAsync(null));
    }

    [Fact]
    public async Task BrowserProvider_UnsupportedBrowserType_ThrowsWithoutLaunching()
    {
        using var provider = BuildProvider(new Dictionary<string, string> { ["Findx:Playwright:BrowserType"] = "Opera" });
        var browserProvider = provider.GetRequiredService<IPlaywrightBrowserProvider>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => browserProvider.GetBrowserAsync());
    }
}

/// <summary>
///     Playwright 扩展能力单元测试（不启动浏览器）
/// </summary>
public class PlaywrightCapabilityTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string> config = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(config ?? new Dictionary<string, string>()).Build();
        services.AddSingleton<IConfiguration>(configuration);
        new PlaywrightModule().ConfigureServices(services);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Module_RegistersCoreCapabilityServices()
    {
        using var provider = BuildProvider();

        Assert.NotNull(provider.GetRequiredService<IPlaywrightPageSessionFactory>());
        Assert.NotNull(provider.GetRequiredService<IPlaywrightScreenshotRenderer>());
        Assert.NotNull(provider.GetRequiredService<IPlaywrightPageScraper>());
        Assert.NotNull(provider.GetRequiredService<PlaywrightConcurrencyGate>());
        Assert.NotNull(provider.GetRequiredService<PlaywrightTelemetry>());
        Assert.NotNull(provider.GetRequiredService<IPlaywrightBrowserProvider>());
    }

    [Fact]
    public void BrowserProvider_PoolSizeAndInitialHealth()
    {
        using var provider = BuildProvider(new Dictionary<string, string> { ["Findx:Playwright:BrowserPoolSize"] = "3" });
        var browserProvider = provider.GetRequiredService<IPlaywrightBrowserProvider>();

        Assert.Equal(3, browserProvider.PoolSize);
        var health = browserProvider.GetHealth();
        Assert.True(health.Healthy);
        Assert.Equal(3, health.PoolSize);
        Assert.Equal(0, health.ConnectedCount);
    }

    [Fact]
    public async Task ConcurrencyGate_LimitsConcurrency()
    {
        using var provider = BuildProvider(new Dictionary<string, string> { ["Findx:Playwright:MaxConcurrency"] = "2" });
        var gate = provider.GetRequiredService<PlaywrightConcurrencyGate>();

        Assert.Equal(2, gate.MaxConcurrency);

        var lease1 = await gate.AcquireAsync();
        var lease2 = await gate.AcquireAsync();
        Assert.Equal(2, gate.ActiveCount);

        using var cts = new CancellationTokenSource(150);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await gate.AcquireAsync(cts.Token));

        await lease1.DisposeAsync();
        Assert.Equal(1, gate.ActiveCount);
        var lease3 = await gate.AcquireAsync();
        Assert.Equal(2, gate.ActiveCount);

        await lease2.DisposeAsync();
        await lease3.DisposeAsync();
        Assert.Equal(0, gate.ActiveCount);
    }

    [Fact]
    public async Task SessionFactory_WhenGateExhausted_WaitsAndHonorsCancellation()
    {
        using var provider = BuildProvider(new Dictionary<string, string> { ["Findx:Playwright:MaxConcurrency"] = "1" });
        var gate = provider.GetRequiredService<PlaywrightConcurrencyGate>();
        var factory = provider.GetRequiredService<IPlaywrightPageSessionFactory>();

        var lease = await gate.AcquireAsync();
        try
        {
            using var cts = new CancellationTokenSource(150);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => factory.CreateAsync(null, cts.Token));
        }
        finally
        {
            await lease.DisposeAsync();
        }
    }

    [Fact]
    public async Task ScreenshotRenderer_InvalidTypeOrQuality_ThrowsBeforeLaunchingBrowser()
    {
        using var provider = BuildProvider();
        var renderer = provider.GetRequiredService<IPlaywrightScreenshotRenderer>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderHtmlAsync("<html></html>", new PlaywrightScreenshotOptions { Type = "bmp" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderHtmlAsync("<html></html>", new PlaywrightScreenshotOptions { Type = "png", Quality = 80 }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderHtmlAsync("<html></html>", new PlaywrightScreenshotOptions { Type = "jpeg", Quality = 200 }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => renderer.RenderHtmlAsync("<html></html>", new PlaywrightScreenshotOptions { Animations = "none" }));
        await Assert.ThrowsAsync<ArgumentNullException>(() => renderer.RenderHtmlAsync(null));
        await Assert.ThrowsAsync<ArgumentException>(() => renderer.RenderUrlAsync(" "));
    }

    [Fact]
    public async Task PdfRenderer_UrlValidation_ThrowsWithoutLaunchingBrowser()
    {
        using var provider = BuildProvider();
        var renderer = provider.GetRequiredService<IPlaywrightPdfRenderer>();

        await Assert.ThrowsAsync<ArgumentException>(() => renderer.RenderUrlAsync(""));
        await Assert.ThrowsAsync<ArgumentException>(() => renderer.RenderUrlToFileAsync("http://x", ""));
        await Assert.ThrowsAsync<ArgumentException>(() => renderer.RenderHtmlToFileAsync("<html></html>", " "));
    }

    [Fact]
    public async Task Scraper_InputValidation_ThrowsWithoutLaunchingBrowser()
    {
        using var provider = BuildProvider();
        var scraper = provider.GetRequiredService<IPlaywrightPageScraper>();

        await Assert.ThrowsAsync<ArgumentException>(() => scraper.ScrapeUrlAsync(" "));
        await Assert.ThrowsAsync<ArgumentNullException>(() => scraper.ScrapeHtmlAsync(null));
    }

    [Fact]
    public void Options_NewDefaults()
    {
        using var provider = BuildProvider();
        var options = provider.GetRequiredService<IOptions<PlaywrightOptions>>().Value;

        Assert.Equal(1, options.BrowserPoolSize);
        Assert.False(options.IgnoreHTTPSErrors);
        Assert.Equal(1280, options.ViewportWidth);
        Assert.Equal(720, options.ViewportHeight);
        Assert.False(options.Diagnostics.LogConsoleMessages);
        Assert.False(options.PreLaunch);
    }
}

/// <summary>
///     P1 完善项测试：脱敏、健康状态细分、捕获选项与指标、流式输出参数校验
/// </summary>
public class PlaywrightP1ImprovementTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string> config = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(config ?? new Dictionary<string, string>()).Build();
        services.AddSingleton<IConfiguration>(configuration);
        new PlaywrightModule().ConfigureServices(services);
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("https://a.com/p?token=abc&page=2#top", "https://a.com/p?token=***&page=2#top")]
    [InlineData("https://a.com/p?access_token=x&password=y&sign=z", "https://a.com/p?access_token=***&password=***&sign=***")]
    [InlineData("https://a.com/p?api_key=k&q=hello", "https://a.com/p?api_key=***&q=hello")]
    [InlineData("https://a.com/p?flag&token=abc", "https://a.com/p?flag&token=***")]
    [InlineData("https://a.com/p", "https://a.com/p")]
    public void Redactor_RedactUrl_MasksSensitiveQueryParams(string input, string expected)
    {
        Assert.Equal(expected, PlaywrightSensitiveDataRedactor.RedactUrl(input));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    public void Redactor_RedactUrl_HandlesEmptyInput(string input, string expected)
    {
        Assert.Equal(expected, PlaywrightSensitiveDataRedactor.RedactUrl(input));
    }

    [Fact]
    public void BrowserProvider_InitialHealth_IsNotStartedAndHealthy()
    {
        using var provider = BuildProvider();
        var browserProvider = provider.GetRequiredService<IPlaywrightBrowserProvider>();

        var health = browserProvider.GetHealth();

        Assert.Equal(PlaywrightHealthStatus.NotStarted, health.Status);
        Assert.True(health.Healthy);
        Assert.Equal(1, health.PoolSize);
        Assert.Equal(0, health.ConnectedCount);
        Assert.Contains("not started", health.Description);
    }

    [Fact]
    public void ScrapeOptions_ResponseCaptureDefaults()
    {
        var options = new PlaywrightScrapeOptions();

        Assert.Equal(100, options.MaxResponses);
        Assert.Equal(256 * 1024, options.MaxInlineResponseBodyBytes);
        Assert.Equal(200000, options.MaxResponseBodyLength);
        Assert.Null(options.ResponseBodyOutputDirectory);
    }

    [Fact]
    public void Telemetry_CanBeResolvedFromDI_AndRecordsWithoutGateCycle()
    {
        using var provider = BuildProvider();
        var gate = provider.GetRequiredService<PlaywrightConcurrencyGate>();
        var telemetry = provider.GetRequiredService<PlaywrightTelemetry>();

        telemetry.RecordOperation("test", TimeSpan.FromMilliseconds(5), true);
        telemetry.RecordTimeout("test");
        telemetry.RecordBrowserLaunch();
        telemetry.RecordBrowserDisconnected(0);
        telemetry.RecordCaptureFailed("body_read");
        telemetry.RecordQueueWait(TimeSpan.FromMilliseconds(12));

        Assert.Equal(0, gate.ActiveCount);
    }

    [Fact]
    public async Task StreamOverloads_ValidateArgumentsBeforeLaunchingBrowser()
    {
        using var provider = BuildProvider();
        var pdf = provider.GetRequiredService<IPlaywrightPdfRenderer>();
        var screenshot = provider.GetRequiredService<IPlaywrightScreenshotRenderer>();

        await Assert.ThrowsAsync<ArgumentNullException>(() => pdf.RenderHtmlToStreamAsync("<html></html>", null));
        await Assert.ThrowsAsync<ArgumentException>(() => pdf.RenderUrlToStreamAsync(" ", new MemoryStream()));
        await Assert.ThrowsAsync<ArgumentNullException>(() => screenshot.RenderHtmlToStreamAsync("<html></html>", null));
        await Assert.ThrowsAsync<ArgumentException>(() => screenshot.RenderUrlToStreamAsync("", new MemoryStream()));
    }
}

/// <summary>
///     Playwright P0 升级整改单元测试（不启动浏览器）
/// </summary>
public class PlaywrightP0UnitTests
{
    private static ServiceProvider BuildProvider(Dictionary<string, string> config = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(config ?? new Dictionary<string, string>()).Build();
        services.AddSingleton<IConfiguration>(configuration);
        new PlaywrightModule().ConfigureServices(services);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Options_HttpsAndCloseDefaults_AreSecure()
    {
        using var provider = BuildProvider();
        var options = provider.GetRequiredService<IOptions<PlaywrightOptions>>().Value;

        Assert.False(options.IgnoreHTTPSErrors);
        Assert.Null(options.IgnoreHTTPSErrorsHosts);
        Assert.Equal(5000, options.CloseTimeoutMs);
    }

    [Fact]
    public void ScrapeOptions_P0CaptureDefaults_AreBoundedAndFailFast()
    {
        var options = new PlaywrightScrapeOptions();

        Assert.Equal(PlaywrightResponseBodyOverflowStrategy.Fail, options.ResponseBodyOverflowStrategy);
        Assert.Equal(64L * 1024 * 1024, options.MaxPersistedResponseBodyBytes);
        Assert.Equal(5000, options.ResponseBodyPersistTimeoutMs);
        Assert.Equal(32L * 1024 * 1024, options.MaxTotalResponseBytes);
        Assert.Equal(10000, options.ResponseBodyReadTimeoutMs);
        Assert.Equal(30000, options.CaptureTotalTimeoutMs);
        Assert.Equal(4, options.CaptureMaxConcurrency);
        Assert.Null(options.ListOptions);
        Assert.Null(options.RequiredSelectors);
        Assert.Null(options.WaitForResponse);
    }

    [Fact]
    public void CaptureSummary_Defaults_IndicateNoInterruptedCapture()
    {
        var summary = new PlaywrightCaptureSummary();
        Assert.True(summary.Complete);
        Assert.Equal(0, summary.MatchedCount);
        Assert.Equal(0, summary.CapturedCount);
        Assert.False(summary.ResponseLimitReached);
        Assert.False(summary.TotalBytesLimitReached);
        Assert.False(summary.TimedOut);
    }

    [Fact]
    public void SelectorReadResult_Defaults_AreStructuredFailureFriendly()
    {
        var result = new PlaywrightSelectorReadResult();
        Assert.False(result.Found);
        Assert.Null(result.Value);
        Assert.Null(result.Values);

        var required = new PlaywrightRequiredFieldException(new[] { new PlaywrightSelectorReadResult { Selector = "#title", Required = true, ErrorCode = "NOT_FOUND", ErrorType = "ElementNotFound" } });
        Assert.Single(required.Failures);
        Assert.Contains("#title", required.Message);
        Assert.Contains("NOT_FOUND", required.Message);
    }

    [Fact]
    public void ListOptions_Defaults_IncludeRowTextOnly()
    {
        var options = new PlaywrightListOptions();
        Assert.True(options.IncludeRowText);
        Assert.False(options.IncludeRowHtml);
        Assert.NotNull(options.Fields);
        Assert.Empty(options.Fields);

        var result = new PlaywrightListResult();
        Assert.Empty(result.Items);
        Assert.Equal(0, result.Count);
    }

    [Fact]
    public void SecretResolver_ResolvesEnvReference_AndThrowsWhenMissing()
    {
        var resolver = new PlaywrightDefaultSecretResolver();
        var name = "FINX_TEST_SECRET_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(name, "s3cr3t-value");
        try
        {
            Assert.Equal("s3cr3t-value", resolver.Resolve("env:" + name));
            Assert.Equal("plain-value", resolver.Resolve("plain-value"));
            Assert.Null(resolver.Resolve(null));
            Assert.Throws<InvalidOperationException>(() => resolver.Resolve("env:FINX_NOT_EXISTS_" + Guid.NewGuid().ToString("N")));
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    public void SecretResolver_IsRegisteredAsSingletonExtensionPoint()
    {
        using var provider = BuildProvider();
        var resolver = provider.GetRequiredService<IPlaywrightSecretResolver>();
        Assert.IsType<PlaywrightDefaultSecretResolver>(resolver);
        Assert.Same(resolver, provider.GetRequiredService<IPlaywrightSecretResolver>());
    }

    [Fact]
    public void Redactor_RedactSecrets_MasksAllConfiguredSecrets()
    {
        var text = "proxy user=alice password=p@ss token=abc";
        var masked = PlaywrightSensitiveDataRedactor.RedactSecrets(text, "alice", "p@ss", null, "");
        Assert.DoesNotContain("alice", masked);
        Assert.DoesNotContain("p@ss", masked);
        Assert.Contains("***", masked);
        Assert.Equal(text, PlaywrightSensitiveDataRedactor.RedactSecrets(text));
    }

    [Fact]
    public void HttpsExceptionAudit_Model_RecordsHostRuleAndGlobalSwitch()
    {
        var audit = new PlaywrightHttpsExceptionAudit { Host = "internal.example.com:8443", Operation = "scrape", Rule = "IgnoreHTTPSErrorsHosts", GlobalSwitch = false };
        Assert.Equal("internal.example.com:8443", audit.Host);
        Assert.Equal("IgnoreHTTPSErrorsHosts", audit.Rule);
        Assert.False(audit.GlobalSwitch);
    }

    [Fact]
    public void ResponseWaitOptions_Defaults_AreUnrestricted()
    {
        var options = new PlaywrightResponseWaitOptions();
        Assert.Null(options.UrlContains);
        Assert.Null(options.UrlPredicate);
        Assert.Null(options.StatusCode);
        Assert.Null(options.ResourceType);
        Assert.Null(options.TimeoutMs);
    }

    [Fact]
    public void Telemetry_RecordRouteFailed_DoesNotThrow()
    {
        using var provider = BuildProvider();
        var telemetry = provider.GetRequiredService<PlaywrightTelemetry>();
        telemetry.RecordRouteFailed("route_handler");
        telemetry.RecordCaptureFailed("body_too_large");
        telemetry.RecordCaptureFailed("total_bytes_limit");
        telemetry.RecordCaptureFailed("capture_timeout");
    }

    [Fact]
    public async Task ProtectedFile_ChmodFailure_LogsWarningAndFailsStrictPrivateWriteWithoutResidue()
    {
        if (OperatingSystem.IsWindows())
            return;

        var directory = Path.Combine(Path.GetTempPath(), "findx-pw-chmod-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var previous = PlaywrightProtectedFile.ChmodOverride;
        PlaywrightProtectedFile.ChmodOverride = (_, _) => -1;
        try
        {
            var logger = new CapturingLogger();
            var target = Path.Combine(directory, "secret.json");

            var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => AtomicFileWriter.WriteAllBytesAsync(target, new byte[] { 1, 2, 3 }, default, privateFile: true, logger: logger, context: "test-secret"));

            Assert.Contains("0600", ex.Message);
            Assert.False(File.Exists(target));
            Assert.Empty(Directory.GetFiles(directory));
            Assert.Contains(logger.Messages, m => m.Contains("设置受保护文件权限失败") && m.Contains("test-secret"));

            logger.Messages.Clear();
            var dirEx = Assert.Throws<UnauthorizedAccessException>(() => PlaywrightProtectedFile.EnsurePrivateDirectory(Path.Combine(directory, "sub"), logger, "test-dir", throwOnFailure: true));
            Assert.Contains("0700", dirEx.Message);
            Assert.Contains(logger.Messages, m => m.Contains("设置受保护文件权限失败") && m.Contains("test-dir"));

            logger.Messages.Clear();
            var relaxedDir = Path.Combine(directory, "relaxed");
            Assert.False(PlaywrightProtectedFile.EnsurePrivateDirectory(relaxedDir, logger, "test-relaxed", throwOnFailure: false));
            Assert.Contains(logger.Messages, m => m.Contains("设置受保护文件权限失败"));
        }
        finally
        {
            PlaywrightProtectedFile.ChmodOverride = previous;
            try { Directory.Delete(directory, recursive: true); } catch { /* ignore */ }
        }
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Messages { get; } = new();

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}

