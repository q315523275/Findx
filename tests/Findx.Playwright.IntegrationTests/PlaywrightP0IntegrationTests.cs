using System.Security.Cryptography;
using System.Text;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Browser;
using Findx.Playwright.IntegrationTests.TestSupport;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Findx.Playwright.Scraping;
using Microsoft.Extensions.DependencyInjection;

namespace Findx.Playwright.IntegrationTests;

/// <summary>
///     真实 Chromium 集成测试：覆盖 P0 整改清单中的列表提取、动态 XHR、显式等待响应、响应超限/总量限制、
///     结构化选择器失败与必填失败、取消/超时释放、浏览器崩溃重建、StorageState 权限与传递、HTTPS 默认策略。
/// </summary>
public class PlaywrightP0IntegrationTests : IAsyncLifetime
{
    private LocalHttpServer _server;
    private ServiceProvider _provider;

    public Task InitializeAsync()
    {
        _server = new LocalHttpServer();
        _provider = PlaywrightTestHost.BuildProvider();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_provider != null)
            await _provider.DisposeAsync();
        if (_server != null)
            await _server.DisposeAsync();
    }

    private IPlaywrightPageScraper Scraper => _provider.GetRequiredService<IPlaywrightPageScraper>();
    private IPlaywrightPageSessionFactory SessionFactory => _provider.GetRequiredService<IPlaywrightPageSessionFactory>();
    private IPlaywrightPdfRenderer PdfRenderer => _provider.GetRequiredService<IPlaywrightPdfRenderer>();
    private PlaywrightConcurrencyGate Gate => _provider.GetRequiredService<PlaywrightConcurrencyGate>();

    [BrowserFact]
    public async Task Scrape_ListExtraction_ExtractsRowsAndNestedFields()
    {
        var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/list", new PlaywrightScrapeOptions
        {
            Selectors = new[] { "#page-title" },
            RequiredSelectors = new[] { "#page-title" },
            ListOptions = new PlaywrightListOptions
            {
                RowSelector = "#rows li.row",
                IncludeRowText = true,
                IncludeRowHtml = false,
                Fields = new List<PlaywrightFieldOptions>
                {
                    new() { Name = "title", Selector = "a.title", Kind = PlaywrightFieldKind.Text, Required = true },
                    new() { Name = "href", Selector = "a.title", Kind = PlaywrightFieldKind.Attribute, AttributeName = "href", Required = true },
                    new() { Name = "dataId", Selector = "", Kind = PlaywrightFieldKind.Attribute, AttributeName = "data-id", Required = true },
                    new() { Name = "org", Selector = ".org", Kind = PlaywrightFieldKind.Text },
                    new() { Name = "date", Selector = ".date", Kind = PlaywrightFieldKind.TextContent },
                    new() { Name = "orgHtml", Selector = ".org", Kind = PlaywrightFieldKind.Html }
                }
            }
        });

        Assert.Equal("标讯列表", result.Title);
        Assert.Equal("标讯列表", result.SelectorResults["#page-title"].Value);
        Assert.NotNull(result.ListResult);
        Assert.Equal(3, result.ListResult.Count);
        Assert.Equal("#rows li.row", result.ListResult.RowSelector);

        var first = result.ListResult.Items[0];
        Assert.Equal(0, first.Index);
        Assert.Equal("滁州智慧园区建设项目招标公告", first.Fields["title"]);
        Assert.Equal("/detail/101", first.Fields["href"]);
        Assert.Equal("101", first.Fields["dataId"]);
        Assert.Equal("滁州市公共资源交易中心", first.Fields["org"]);
        Assert.Equal("2026-12-01", first.Fields["date"]);
        Assert.Equal("滁州市公共资源交易中心", first.Fields["orgHtml"]);
        Assert.Contains("滁州智慧园区建设项目招标公告", first.Text);
        Assert.True(first.FieldResults["title"].Found);
        Assert.Equal("明光市道路养护工程招标公告", result.ListResult.Items[2].Fields["title"]);
        Assert.Equal("103", result.ListResult.Items[2].Fields["dataId"]);
        Assert.Empty(result.Warnings);
    }

    [BrowserFact]
    public async Task Scrape_DynamicXhr_CapturesCompleteJsonWithMetadataAndHash()
    {
        var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/dynamic", new PlaywrightScrapeOptions
        {
            CaptureResponses = true,
            CaptureResponseUrlContains = "/api/items"
        });

        var response = Assert.Single(result.Responses);
        Assert.Contains("/api/items", response.Url);
        Assert.Equal("GET", response.Method);
        Assert.False(string.IsNullOrEmpty(response.ResourceType));
        Assert.Equal(1, response.Sequence);
        Assert.True(response.ReceivedAt > DateTimeOffset.UtcNow.AddMinutes(-5));
        Assert.Equal(200, response.Status);
        Assert.Contains("application/json", response.ContentType);
        Assert.False(response.IsTruncated);
        Assert.False(response.BodyReadFailed);
        Assert.Null(response.BodyReadError);
        Assert.Equal(LocalHttpServer.ItemsJson, response.Body);

        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(LocalHttpServer.ItemsJson))).ToLowerInvariant();
        Assert.Equal(expectedHash, response.ContentHash);
        Assert.Equal(Encoding.UTF8.GetByteCount(LocalHttpServer.ItemsJson), response.BodyByteLength);
        Assert.Equal(LocalHttpServer.ItemsJson.Length, response.OriginalBodyLength);

        Assert.Equal(1, result.CaptureSummary.MatchedCount);
        Assert.Equal(1, result.CaptureSummary.CapturedCount);
        Assert.Equal(0, result.CaptureSummary.SkippedCount);
        Assert.Equal(0, result.CaptureSummary.FailedCount);
        Assert.True(result.CaptureSummary.Complete);
        Assert.False(result.CaptureSummary.TimedOut);
        Assert.True(result.CaptureSummary.TotalBytesRead > 0);
        Assert.False(result.CaptureSummary.ResponseLimitReached);
        Assert.False(result.CaptureSummary.TotalBytesLimitReached);
        Assert.Contains(LocalHttpServer.ItemsJson, result.Html);
    }

    [BrowserFact]
    public async Task Scrape_WaitForResponse_ReturnsTargetResponseWithBody()
    {
        var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/dynamic", new PlaywrightScrapeOptions
        {
            CaptureResponses = false,
            WaitForResponse = new PlaywrightResponseWaitOptions
            {
                UrlContains = "/api/items",
                StatusCode = 200,
                ResourceType = "fetch",
                TimeoutMs = 10000
            }
        });

        Assert.NotNull(result.WaitedResponse);
        Assert.Contains("/api/items", result.WaitedResponse.Url);
        Assert.Equal(200, result.WaitedResponse.Status);
        Assert.False(result.WaitedResponse.BodyReadFailed);
        Assert.Equal(LocalHttpServer.ItemsJson, result.WaitedResponse.Body);
        Assert.False(string.IsNullOrEmpty(result.WaitedResponse.ContentHash));
    }

    [BrowserFact]
    public async Task Scrape_WaitForResponse_NoResponseTimesOutWithClearError()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => Scraper.ScrapeUrlAsync(_server.BaseUrl + "/list", new PlaywrightScrapeOptions
        {
            CaptureResponses = false,
            WaitForResponse = new PlaywrightResponseWaitOptions
            {
                UrlContains = "/api/never",
                TimeoutMs = 800
            }
        }));
        sw.Stop();

        Assert.Contains("等待目标响应超时", ex.Message);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"超时等待耗时过长：{sw.Elapsed}");
    }

    [BrowserFact]
    public async Task Scrape_ResponseOverflow_FailStrategyMarksFailureWithoutSilentTruncation()
    {
        var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/big-page", new PlaywrightScrapeOptions
        {
            CaptureResponses = true,
            CaptureResponseUrlContains = "/api/big",
            MaxInlineResponseBodyBytes = 1024,
            ResponseBodyOverflowStrategy = PlaywrightResponseBodyOverflowStrategy.Fail
        });

        var response = Assert.Single(result.Responses);
        Assert.True(response.BodyReadFailed);
        Assert.Equal("ResponseBodyTooLarge", response.BodyReadError);
        Assert.Contains("Fail", response.BodyReadErrorMessage);
        Assert.Null(response.Body);
        Assert.Null(response.BodyFilePath);
        Assert.True(response.BodyByteLength > 200_000);
        Assert.False(string.IsNullOrEmpty(response.ContentHash));

        Assert.Equal(1, result.CaptureSummary.FailedCount);
        Assert.False(result.CaptureSummary.Complete);
        Assert.Contains(result.Warnings, w => w.Code == "BodyTooLarge" || w.ErrorType == "ResponseBodyTooLarge");
    }

    [BrowserFact]
    public async Task Scrape_ResponseOverflow_PersistToFileWritesCompleteFileAtomicallyWithPrivatePermission()
    {
        var outputDir = Path.Combine(Path.GetTempPath(), "findx-pw-it-" + Guid.NewGuid().ToString("N"));
        try
        {
            var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/big-page", new PlaywrightScrapeOptions
            {
                CaptureResponses = true,
                CaptureResponseUrlContains = "/api/big",
                MaxInlineResponseBodyBytes = 1024,
                ResponseBodyOverflowStrategy = PlaywrightResponseBodyOverflowStrategy.PersistToFile,
                ResponseBodyOutputDirectory = outputDir,
                MaxPersistedResponseBodyBytes = 1024 * 1024
            });

            var response = Assert.Single(result.Responses);
            Assert.False(response.BodyReadFailed, response.BodyReadErrorMessage);
            Assert.Null(response.Body);
            Assert.False(response.IsTruncated);
            Assert.NotNull(response.BodyFilePath);
            Assert.StartsWith(Path.GetFullPath(outputDir), Path.GetFullPath(response.BodyFilePath));
            Assert.True(File.Exists(response.BodyFilePath));

            var expected = "{\"data\":\"" + new string('x', 200_000) + "\"}";
            var bytes = await File.ReadAllBytesAsync(response.BodyFilePath);
            Assert.Equal(Encoding.UTF8.GetBytes(expected), bytes);
            Assert.Equal(bytes.Length, response.BodyByteLength);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), response.ContentHash);
            Assert.True(result.CaptureSummary.Complete);

            // 无临时残留
            Assert.DoesNotContain(Directory.GetFiles(outputDir), f => f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));

            if (!OperatingSystem.IsWindows())
            {
                var mode = File.GetUnixFileMode(response.BodyFilePath);
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode);
                var dirMode = File.GetUnixFileMode(outputDir);
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, dirMode);
            }
        }
        finally
        {
            try { Directory.Delete(outputDir, recursive: true); } catch { /* ignore */ }
        }
    }

    [BrowserFact]
    public async Task Scrape_DeclaredOversizedResponse_PersistStrategy_FailsEarlyWithoutWaitingForBodyRead()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/huge-header-page", new PlaywrightScrapeOptions
        {
            CaptureResponses = true,
            CaptureResponseUrlContains = "/api/huge-header",
            ResponseBodyOverflowStrategy = PlaywrightResponseBodyOverflowStrategy.PersistToFile,
            MaxPersistedResponseBodyBytes = 1024 * 1024,
            MaxTotalResponseBytes = 0,
            ResponseBodyReadTimeoutMs = 15000,
            CaptureTotalTimeoutMs = 20000
        });
        sw.Stop();

        var response = Assert.Single(result.Responses);
        Assert.True(response.BodyReadFailed);
        Assert.Equal("ResponseBodyExceedsPersistLimit", response.BodyReadError);
        Assert.Contains("在读取正文前拒绝", response.BodyReadErrorMessage);
        Assert.Null(response.Body);
        Assert.Null(response.BodyFilePath);
        Assert.Null(response.ContentHash);
        Assert.Equal(500_000_000, response.BodyByteLength);
        Assert.Equal(500_000_000, response.OriginalBodyLength);
        Assert.Equal(1, result.CaptureSummary.FailedCount);
        Assert.False(result.CaptureSummary.Complete);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"Content-Length 早期拒绝未生效，耗时 {sw.Elapsed}");
    }

    [BrowserFact]
    public async Task Scrape_DeclaredOversizedResponse_FailStrategy_FailsEarlyWithoutReadingBody()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/huge-header-page", new PlaywrightScrapeOptions
        {
            CaptureResponses = true,
            CaptureResponseUrlContains = "/api/huge-header",
            ResponseBodyOverflowStrategy = PlaywrightResponseBodyOverflowStrategy.Fail,
            MaxInlineResponseBodyBytes = 1024,
            MaxTotalResponseBytes = 0,
            ResponseBodyReadTimeoutMs = 15000,
            CaptureTotalTimeoutMs = 20000
        });
        sw.Stop();

        var response = Assert.Single(result.Responses);
        Assert.True(response.BodyReadFailed);
        Assert.Equal("ResponseBodyTooLarge", response.BodyReadError);
        Assert.Contains("在读取正文前拒绝", response.BodyReadErrorMessage);
        Assert.Null(response.Body);
        Assert.Null(response.BodyFilePath);
        Assert.Equal(500_000_000, response.BodyByteLength);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"Content-Length 早期拒绝未生效，耗时 {sw.Elapsed}");
    }

    [BrowserFact]
    public async Task Scrape_PersistDirectoryUnavailable_ReturnsStructuredFailureInsteadOfContinuing()
    {
        var blockingFile = Path.Combine(Path.GetTempPath(), "findx-pw-block-" + Guid.NewGuid().ToString("N"));
        try
        {
            await File.WriteAllTextAsync(blockingFile, "not-a-directory");
            var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/big-page", new PlaywrightScrapeOptions
            {
                CaptureResponses = true,
                CaptureResponseUrlContains = "/api/big",
                MaxInlineResponseBodyBytes = 1024,
                ResponseBodyOverflowStrategy = PlaywrightResponseBodyOverflowStrategy.PersistToFile,
                ResponseBodyOutputDirectory = blockingFile,
                MaxPersistedResponseBodyBytes = 1024 * 1024
            });

            var response = Assert.Single(result.Responses);
            Assert.True(response.BodyReadFailed);
            Assert.Equal("ResponseBodyPersistFailed", response.BodyReadError);
            Assert.Null(response.Body);
            Assert.Null(response.BodyFilePath);
            Assert.False(result.CaptureSummary.Complete);
        }
        finally
        {
            try { File.Delete(blockingFile); } catch { /* ignore */ }
        }
    }

    [BrowserFact]
    public async Task Scrape_TotalBytesLimit_StopsAndMarksLimitReached()
    {
        var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/two-big-page", new PlaywrightScrapeOptions
        {
            CaptureResponses = true,
            CaptureResponseUrlContains = "/api/part-",
            MaxInlineResponseBodyBytes = 64 * 1024,
            MaxTotalResponseBytes = 10_000,
            ResponseBodyOverflowStrategy = PlaywrightResponseBodyOverflowStrategy.Fail
        });

        Assert.Equal(2, result.Responses.Count);
        Assert.Contains(result.Responses, r => !r.BodyReadFailed && r.Body != null);
        var failed = Assert.Single(result.Responses, r => r.BodyReadFailed);
        Assert.Equal("TotalResponseBytesExceeded", failed.BodyReadError);
        Assert.True(result.CaptureSummary.TotalBytesLimitReached);
        Assert.False(result.CaptureSummary.Complete);
        Assert.True(result.CaptureSummary.FailedCount >= 1);
        Assert.Contains(result.Warnings, w => w.Code == "TotalResponseBytesExceeded" || w.ErrorType == "TotalResponseBytesExceeded");
    }

    [BrowserFact]
    public async Task Scrape_SelectorMissing_ReturnsStructuredResultAndWarning_RequiredThrows()
    {
        var optional = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/html", new PlaywrightScrapeOptions
        {
            Selectors = new[] { "#title", "#missing" },
            RequiredSelectors = new[] { "#title" }
        });

        Assert.False(optional.SelectorResults["#missing"].Found);
        Assert.Equal("NOT_FOUND", optional.SelectorResults["#missing"].ErrorCode);
        Assert.Equal("ElementNotFound", optional.SelectorResults["#missing"].ErrorType);
        Assert.False(optional.SelectorResults["#missing"].Required);
        Assert.Null(optional.SelectorTexts["#missing"]);
        Assert.Equal("Hello Playwright", optional.SelectorTexts["#title"]);
        Assert.Contains(optional.Warnings, w => w.Target == "#missing" && w.Code == "NOT_FOUND");

        var ex = await Assert.ThrowsAsync<PlaywrightRequiredFieldException>(() => Scraper.ScrapeUrlAsync(_server.BaseUrl + "/html", new PlaywrightScrapeOptions
        {
            RequiredSelectors = new[] { "#title", "#missing-required" }
        }));
        var failure = Assert.Single(ex.Failures);
        Assert.Equal("#missing-required", failure.Selector);
        Assert.True(failure.Required);
        Assert.Equal("NOT_FOUND", failure.ErrorCode);
        Assert.Contains("#missing-required", ex.Message);
    }

    [BrowserFact]
    public async Task Scrape_InvalidSelector_ReturnsStructuredErrorAndRequiredFails()
    {
        var optional = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/html", new PlaywrightScrapeOptions
        {
            Selectors = new[] { "div[[" }
        });

        var result = optional.SelectorResults["div[["];
        Assert.False(result.Found);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorCode));
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorType));
        Assert.Contains(optional.Warnings, w => w.Target == "div[[" && w.Code == result.ErrorCode);

        var ex = await Assert.ThrowsAsync<PlaywrightRequiredFieldException>(() => Scraper.ScrapeUrlAsync(_server.BaseUrl + "/html", new PlaywrightScrapeOptions
        {
            RequiredSelectors = new[] { "div[[" }
        }));
        Assert.Equal("INVALID_SELECTOR", ex.Failures[0].ErrorCode);
    }

    [BrowserFact]
    public async Task Session_AllInnerTextsAndAttributes_ReturnEmptyForMissingAndValuesForMatches()
    {
        await SessionFactory.ExecuteAsync(async session =>
        {
            await session.GotoAsync(_server.BaseUrl + "/list");
            var empty = await session.AllInnerTextsAsync(".not-exist");
            Assert.Empty(empty);
            var titles = await session.AllInnerTextsAsync("#rows li.row a.title");
            Assert.Equal(3, titles.Length);
            Assert.Contains("滁州智慧园区建设项目招标公告", titles);

            var firstHref = await session.GetAttributeAsync("#rows li.row a.title", "href");
            Assert.Equal("/detail/101", firstHref);
            var missingAttr = await session.GetAttributeAsync("#rows li.row a.title", "data-not-exist");
            Assert.Null(missingAttr);

            var read = await session.ReadTextAsync("#page-title");
            Assert.True(read.Found);
            Assert.Equal("标讯列表", read.Value);

            var requiredEx = await Assert.ThrowsAsync<PlaywrightRequiredFieldException>(() => session.ReadTextAsync("#missing", required: true));
            Assert.Equal("NOT_FOUND", requiredEx.Failures[0].ErrorCode);
        }, new PlaywrightPageOptions());
    }

    [BrowserFact]
    public async Task Session_Cancellation_ClosesContextAndReleasesConcurrencySlot()
    {
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(500);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SessionFactory.ExecuteAsync(async session =>
        {
            await session.GotoAsync(_server.BaseUrl + "/slow-page", 10000, cts.Token);
        }, new PlaywrightPageOptions { TimeoutMs = 10000 }, cts.Token));
        sw.Stop();

        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(4), $"取消响应过慢：{sw.Elapsed}");
        await WaitUntilAsync(() => Gate.ActiveCount == 0, TimeSpan.FromSeconds(5));
        Assert.Equal(0, Gate.ActiveCount);
    }

    [BrowserFact]
    public async Task Session_Timeout_FailsAndReleasesConcurrencySlot()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => SessionFactory.ExecuteAsync(async session =>
        {
            await session.GotoAsync(_server.BaseUrl + "/slow-page", 800);
        }, new PlaywrightPageOptions { TimeoutMs = 800 }));

        await WaitUntilAsync(() => Gate.ActiveCount == 0, TimeSpan.FromSeconds(5));
        Assert.Equal(0, Gate.ActiveCount);
    }

    [BrowserFact]
    public async Task BrowserCrash_NextSessionRebuildsBrowser()
    {
        var browserProvider = _provider.GetRequiredService<IPlaywrightBrowserProvider>();
        var firstBrowser = await browserProvider.GetBrowserAsync();
        Assert.True(browserProvider.IsLaunched);

        // 模拟浏览器崩溃/断连：直接关闭底层浏览器进程
        await firstBrowser.CloseAsync();
        await WaitUntilAsync(() => !firstBrowser.IsConnected || !browserProvider.IsLaunched, TimeSpan.FromSeconds(5));

        var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/html", new PlaywrightScrapeOptions { Selectors = new[] { "#title" } });
        Assert.Equal("Hello Playwright", result.SelectorTexts["#title"]);

        var secondBrowser = await browserProvider.GetBrowserAsync();
        Assert.NotSame(firstBrowser, secondBrowser);
        Assert.True(secondBrowser.IsConnected);
        Assert.True(browserProvider.IsLaunched);
    }

    [BrowserFact]
    public async Task StorageState_SaveUsesPrivatePermission_AndDirectJsonRestoresCookie()
    {
        var statePath = Path.Combine(Path.GetTempPath(), $"findx-pw-state-{Guid.NewGuid():N}.json");
        string stateJson = null;
        try
        {
            await SessionFactory.ExecuteAsync(async session =>
            {
                await session.GotoAsync(_server.BaseUrl + "/cookie");
                await session.EvaluateAsync<string>("() => { document.cookie = 'sid=abc123; path=/'; return document.cookie; }");
                stateJson = await session.ExportStorageStateAsync();
                Assert.Contains("sid", stateJson);
                await session.SaveStorageStateAsync(statePath);
            }, new PlaywrightPageOptions());

            Assert.True(File.Exists(statePath));
            Assert.Contains("sid", await File.ReadAllTextAsync(statePath));
            if (!OperatingSystem.IsWindows())
            {
                var mode = File.GetUnixFileMode(statePath);
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode);
            }

            // 直接通过 StorageStateJson 传递（不落盘）
            var result = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/cookie", new PlaywrightScrapeOptions
            {
                StorageStateJson = stateJson,
                IncludeText = true,
                WaitSelector = "#c"
            });
            Assert.Contains("sid=abc123", result.Text);

            // 通过 StorageStatePath 传递
            var fromPath = await Scraper.ScrapeUrlAsync(_server.BaseUrl + "/cookie", new PlaywrightScrapeOptions
            {
                StorageStatePath = statePath,
                IncludeText = true,
                WaitSelector = "#c"
            });
            Assert.Contains("sid=abc123", fromPath.Text);
        }
        finally
        {
            try { File.Delete(statePath); } catch { /* ignore */ }
        }
    }

    [BrowserFact]
    public async Task Https_DefaultRejectsSelfSigned_AndHostExceptionAllowsWithAudit()
    {
        await using var httpsServer = await SelfSignedHttpsServer.StartAsync();
        var auditEntries = new List<PlaywrightHttpsExceptionAudit>();
        using var provider = PlaywrightTestHost.BuildProvider(configure: options => options.HttpsExceptionAudit = audit => { lock (auditEntries) auditEntries.Add(audit); });
        var scraper = provider.GetRequiredService<IPlaywrightPageScraper>();

        // 默认必须校验证书
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => scraper.ScrapeUrlAsync(httpsServer.BaseUrl + "/", new PlaywrightScrapeOptions()));
        Assert.True(ex.Message.Contains("ERR_CERT", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("certificate", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("证书"), ex.Message);
        Assert.Empty(auditEntries);

        // 来源级例外：仅命中配置主机的上下文忽略证书并记录审计
        var ok = await scraper.ScrapeUrlAsync(httpsServer.BaseUrl + "/", new PlaywrightScrapeOptions
        {
            IgnoreHTTPSErrorsHosts = new[] { "127.0.0.1" },
            Selectors = new[] { "#secure" }
        });
        Assert.Equal("HTTPS OK", ok.SelectorTexts["#secure"]);
        Assert.Contains(auditEntries, a => a.Host == $"127.0.0.1:{httpsServer.Port}" && a.Rule != null && a.GlobalSwitch == false);

        // 全局 IgnoreHTTPSErrors=true 不再生效（仅审计提示），仍应因证书失败
        using var globalProvider = PlaywrightTestHost.BuildProvider(new Dictionary<string, string> { ["Findx:Playwright:IgnoreHTTPSErrors"] = "true" }, options => options.HttpsExceptionAudit = audit => { lock (auditEntries) auditEntries.Add(audit); });
        var globalScraper = globalProvider.GetRequiredService<IPlaywrightPageScraper>();
        await Assert.ThrowsAnyAsync<Exception>(() => globalScraper.ScrapeUrlAsync(httpsServer.BaseUrl + "/", new PlaywrightScrapeOptions()));
        Assert.Contains(auditEntries, a => a.GlobalSwitch);
    }

    [BrowserFact]
    public async Task PdfRender_URLWithWaitForResponse_WaitsForTargetAndWritesPdfAtomically()
    {
        var outputPath = Path.Combine(Path.GetTempPath(), $"findx-pw-pdf-{Guid.NewGuid():N}.pdf");
        try
        {
            var bytes = await PdfRenderer.RenderUrlAsync(_server.BaseUrl + "/dynamic", new PlaywrightPdfRenderOptions
            {
                WaitForResponse = new PlaywrightResponseWaitOptions
                {
                    UrlContains = "/api/items",
                    StatusCode = 200,
                    TimeoutMs = 10000
                },
                Pdf = new PlaywrightPdfOptions { Format = "A4", PrintBackground = true }
            });
            Assert.True(bytes.Length > 1000);
            Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));

            await PdfRenderer.RenderUrlToFileAsync(_server.BaseUrl + "/dynamic", outputPath, new PlaywrightPdfRenderOptions
            {
                WaitForResponse = new PlaywrightResponseWaitOptions { UrlContains = "/api/items", TimeoutMs = 10000 }
            });
            Assert.True(File.Exists(outputPath));
            var fileBytes = await File.ReadAllBytesAsync(outputPath);
            Assert.Equal("%PDF", Encoding.ASCII.GetString(fileBytes, 0, 4));
            var dir = Path.GetDirectoryName(outputPath);
            Assert.DoesNotContain(Directory.GetFiles(dir), f => Path.GetFileName(f).StartsWith("." + Path.GetFileName(outputPath), StringComparison.Ordinal) && f.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            try { File.Delete(outputPath); } catch { /* ignore */ }
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
                return;
            await Task.Delay(100);
        }
    }
}
