# Findx.Playwright

基于 Playwright 的网页渲染与自动化组件包，替代并已归档的 `Findx.DinkToPdf`（历史源码与文档见仓库 `archive/Findx.DinkToPdf/`）。提供 PDF 生成、网页截图、页面抓取、隔离页面会话、交互自动化、浏览器池与可观测能力。

> Nuget 包引用

```
Findx.Playwright
```

目标框架：`net6.0` / `net8.0` / `net10.0`，基于 `Microsoft.Playwright`。

## 设计思路

核心底座参考 `Soenneker.Pdfs.Html` 的思路，所有能力复用同一套约束：

| 约束 | 实现 |
|---|---|
| 单例持有浏览器实例 | `PlaywrightBrowserProvider` 单例持有浏览器池（默认 1 个实例，可配置 `BrowserPoolSize`），惰性启动、轮询分配、断连自动重建 |
| 每次操作隔离 BrowserContext | 每次渲染/截图/抓取/会话创建独立 `BrowserContext`，用完即关，Cookie / 缓存 / 存储互不干扰 |
| 全局信号量限制并发 | `PlaywrightConcurrencyGate` 单例 `SemaphoreSlim` 按 `MaxConcurrency` 限流，PDF / 截图 / 抓取 / 会话共享同一并发上限 |
| 超时可控 | 启动超时 `LaunchTimeoutMs`、默认超时 `DefaultTimeoutMs`，单次调用可通过 `TimeoutMs` / `timeoutMs` 覆盖 |
| 输出原子写入 | 文件输出统一走临时文件 + `File.Move(overwrite: true)` 替换，失败清理临时文件 |

## 装配方式

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 PlaywrightModule
```

`PlaywrightModule`（`ModuleLevel.Framework`，`Order = 130`）注册：

- `IPlaywrightBrowserProvider` / `PlaywrightBrowserProvider`：浏览器池与健康状态
- `PlaywrightConcurrencyGate`：全局并发闸门
- `PlaywrightTelemetry`：基于 `System.Diagnostics.Metrics` 的指标
- `IPlaywrightPageSessionFactory` / `PlaywrightPageSessionFactory`：隔离页面会话
- `IPdfConverter` / `IPlaywrightPdfRenderer` → `PlaywrightPdfConverter`
- `IPlaywrightScreenshotRenderer` → `PlaywrightScreenshotRenderer`
- `IPlaywrightPageScraper` → `PlaywrightPageScraper`

> 重要：需要安装浏览器

NuGet 包只包含 Playwright 驱动，不包含浏览器二进制；驱动与浏览器版本必须配套。

### Chromium 安装

```bash
# 方式一：构建产物目录下执行 Playwright 脚本（Windows 用 playwright.ps1）
#   Linux / macOS: ./playwright.sh install chromium
#   Windows:       pwsh bin/Debug/net8.0/playwright.ps1 install chromium
./playwright.sh install chromium

# 方式二：在程序入口/安装步骤中调用驱动安装（适合自包含发布或启动时检查）
Microsoft.Playwright.Program.Main(new[] { "install", "chromium" });
```

- 下载位置默认在用户目录（Linux `~/.cache/ms-playwright`，macOS `~/Library/Caches/ms-playwright`，Windows `%USERPROFILE%\AppData\Local\ms-playwright`），可用环境变量 `PLAYWRIGHT_BROWSERS_PATH` 指定共享目录（容器/CI 推荐统一到 `/ms-playwright`）。
- 离线环境可先在有网机器执行 `playwright install chromium`，将浏览器目录打包复制到目标机并设置 `PLAYWRIGHT_BROWSERS_PATH`。
- 已安装 Google Chrome / Edge 时，可配置 `"Channel": "chrome"` 或 `"msedge"` 复用系统浏览器，无需额外下载 Chromium；此时浏览器版本由系统更新决定，升级后应回归验证渲染效果。

### Linux 容器依赖

生成 PDF 要求无头 Chromium，推荐直接使用与包版本一致的官方镜像：

```dockerfile
# 镜像标签与 Microsoft.Playwright 包版本保持一致（当前包为 1.66.0）
FROM mcr.microsoft.com/playwright/dotnet:v1.66.0-noble

ENV PLAYWRIGHT_BROWSERS_PATH=/ms-playwright
# 复制发布产物后运行即可，镜像已内置 Chromium 与全部系统依赖
```

基于普通 .NET 镜像自行构建时，需要安装 Chromium 所需系统库（以 Ubuntu/Debian 为例）：

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0

# Chromium 运行时依赖（无头模式可省去字体缺失导致的方块字问题：额外安装 fonts-noto-cjk）
RUN apt-get update && apt-get install -y --no-install-recommends \
    libnss3 libatk1.0-0 libatk-bridge2.0-0 libcups2 libdrm2 libxkbcommon0 \
    libxcomposite1 libxdamage1 libxfixes3 libxrandr2 libgbm1 libasound2 \
    libpango-1.0-0 libcairo2 fonts-noto-cjk \
    && rm -rf /var/lib/apt/lists/*

# 安装与包版本匹配的浏览器及依赖（构建期执行）
RUN dotnet tool restore || true
# 可执行 ./playwright.sh install --with-deps chromium（需先有构建产物）
```

- Alpine 等 musl 镜像不受官方 Chromium 支持，建议使用 Debian/Ubuntu 基础镜像或官方 Playwright 镜像。
- 中文字体缺失会导致 PDF 中文变方块，务必在容器中安装 `fonts-noto-cjk` 或拷贝业务字体。
- 容器内运行时常见启动参数：`--no-sandbox`（部分环境需要，可通过 `Args` 配置，仅在确有需要时启用）。

### 浏览器版本与升级兼容

- 包 `Findx.Playwright` 固定引用 `Microsoft.Playwright` 的版本（当前 `1.66.0`），该版本对应同一版本号的 Chromium 构建；**升级 `Microsoft.Playwright` 后必须重新执行 `playwright install chromium`**，否则会出现驱动与浏览器协议不匹配导致启动失败。
- 建议升级步骤：升级包版本 → 重新安装匹配浏览器（或更新官方镜像标签）→ 运行单测与真实浏览器冒烟（PDF / 截图 / 抓取 / 会话）→ 发布。
- `Channel` 复用系统 Chrome 时，Chrome 自动升级可能引入行为差异；若对稳定性要求高，优先使用随包安装的 Chromium 并锁定镜像/目录版本。
- `PLAYWRIGHT_BROWSERS_PATH` 在多版本共存时按目录隔离，避免不同版本互相覆盖；滚动发布期间旧实例使用的浏览器目录不要立即清理。

## 配置项

配置节：`Findx:Playwright`，不配置时使用默认值。

| 配置项 | 默认值 | 说明 |
|---|---|---|
| `BrowserType` | `Chromium` | `Chromium` / `Firefox` / `Webkit`；生成 PDF 仅支持 Chromium |
| `Headless` | `true` | 无头模式；生成 PDF 必须为 `true` |
| `ExecutablePath` | 空 | 自定义浏览器可执行文件路径 |
| `Channel` | 空 | 浏览器渠道，如 `chrome` / `msedge`，与 `ExecutablePath` 二选一 |
| `Args` | 空 | 浏览器启动参数 |
| `PreLaunch` | `false` | 应用启动时后台预启动浏览器，消除首个请求的冷启动延迟 |
| `LaunchTimeoutMs` | `30000` | 浏览器启动超时（毫秒） |
| `DefaultTimeoutMs` | `30000` | 页面加载、截图、PDF、抓取、会话的默认超时（毫秒） |
| `MaxConcurrency` | `2` | 全局最大并发页面数（PDF / 截图 / 抓取 / 会话共享） |
| `BrowserPoolSize` | `1` | 浏览器池大小，轮询分配，断连自动重建 |
| `IgnoreHTTPSErrors` | `false` | 已废弃的全局开关：**不再生效**，仅为兼容旧配置保留读取并记录一次告警与审计；请改用来源级 `IgnoreHTTPSErrorsHosts` |
| `IgnoreHTTPSErrorsHosts` | 空 | 来源级 HTTPS 证书忽略例外主机列表（精确主机、`host:port` 或 `*.example.com` 通配），仅显式命中的主机生效并触发审计 |
| `HttpsExceptionAudit` | 空 | HTTPS 例外审计回调 `Action<PlaywrightHttpsExceptionAudit>`（Host / Operation / Rule / GlobalSwitch），用于审计与回滚 |
| `CloseTimeoutMs` | `5000` | BrowserContext / Browser 关闭超时（毫秒），超时降级并记录告警 |
| `ViewportWidth` / `ViewportHeight` | `1280` / `720` | 默认视口尺寸 |
| `UserAgent` / `Locale` / `TimezoneId` | 空 | 默认 UA、语言区域、时区 |
| `Proxy.Server` / `Bypass` / `Username` / `Password` | 空 | 代理配置 |
| `Diagnostics.LogConsoleMessages` | `false` | 是否将页面 console 输出写入日志 |
| `Diagnostics.LogFailedRequests` | `false` | 是否将失败的网络请求写入日志；URL 默认对 `token`/`password`/`sign` 等敏感查询参数值做掩码 |
| `Diagnostics.UrlRedactor` | 空 | 日志 URL 脱敏回调（`Func<string, string>`），设置后替换默认掩码逻辑 |
| `Diagnostics.ConsoleRedactor` | 空 | 控制台日志脱敏回调（`Func<string, string>`），输出前对 `message.Text` 处理 |
| `Pdf.*` | 见下文 | 默认 PDF 输出参数 |

`Pdf` 配置项：`Format`(A4)、`Landscape`、`PrintBackground`(true)、`Scale`(1)、`PreferCssPageSize`、`DisplayHeaderFooter`、`HeaderTemplate`、`FooterTemplate`、`PageRanges`、`MarginTop/Right/Bottom/Left`(0)、`WaitUntil`(Load)、`WaitForNetworkIdle`。

## 能力一：Html / Url → PDF

### 基础用法（替换 DinkToPdf）

```csharp
[HttpGet("textToPdf")]
public async Task<IActionResult> TextToPdfAsync([FromServices] IPdfConverter converter,
    [Required] string text, CancellationToken cancellationToken)
{
    var res = await converter.ConvertAsync(text, cancellationToken);
    return File(res, "application/pdf");
}
```

### IPlaywrightPdfRenderer（完整能力）

```csharp
public interface IPlaywrightPdfRenderer
{
    Task<byte[]> RenderAsync(string htmlString, int? timeoutMs = null, CancellationToken cancellationToken = default);
    Task RenderToFileAsync(string htmlString, string outputPath, int? timeoutMs = null, CancellationToken cancellationToken = default);
    Task<byte[]> RenderHtmlAsync(string htmlString, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);
    Task RenderHtmlToFileAsync(string htmlString, string outputPath, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);
    Task<byte[]> RenderUrlAsync(string url, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);
    Task RenderUrlToFileAsync(string url, string outputPath, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);
    Task RenderHtmlToStreamAsync(string htmlString, Stream destination, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);
    Task RenderUrlToStreamAsync(string url, Stream destination, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);
}
```

> 使用示例

```csharp
public class ReportExporter
{
    private readonly IPlaywrightPdfRenderer _renderer;
    public ReportExporter(IPlaywrightPdfRenderer renderer) => _renderer = renderer;

    public async Task ExportAsync(string url, string outputPath, CancellationToken ct)
    {
        // Url 渲染：等待页面数据脚本渲染完成、复用登录态、阻断图片资源加速
        await _renderer.RenderUrlToFileAsync(url, outputPath, new PlaywrightPdfRenderOptions
        {
            TimeoutMs = 60000,
            WaitUntil = "NetworkIdle",
            WaitSelector = "#report-ready",
            StorageStatePath = "auth-state.json",
            BlockResources = new[] { "image", "media" },
            Pdf = new PlaywrightPdfOptions
            {
                Format = "A4",
                Landscape = false,
                PrintBackground = true,
                DisplayHeaderFooter = true,
                FooterTemplate = "<div style='font-size:8px'>第 <span class='pageNumber'></span> 页</div>",
                MarginTop = "10mm", MarginBottom = "12mm", MarginLeft = "10mm", MarginRight = "10mm"
            }
        }, ct);
    }
}
```

> 注意事项

- 生成 PDF 仅支持无头 Chromium；`EnsureSupported` 在创建会话前校验，不满足直接抛 `InvalidOperationException`。
- 内容按 HTML 解析，纯文本建议自行包 `<html><body>...</body></html>`。
- 输出文件采用原子写入，读取方不会看到半成品；大文档优先使用 `Render*ToFileAsync` / `Render*ToStreamAsync`，避免在调用方长期持有 `byte[]`。
- 说明：Playwright .NET 驱动本身对 PDF 只提供返回 `byte[]` 的 API（`PagePdfOptions.Path` 写盘同时仍返回字节），因此文件/流重载可在应用层避免额外拷贝与常驻，但无法消除驱动内部的瞬时缓冲区。

## 能力二：网页截图

```csharp
public interface IPlaywrightScreenshotRenderer
{
    Task<byte[]> RenderHtmlAsync(string htmlString, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);
    Task RenderHtmlToFileAsync(string htmlString, string outputPath, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);
    Task<byte[]> RenderUrlAsync(string url, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);
    Task RenderUrlToFileAsync(string url, string outputPath, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);
    Task RenderHtmlToStreamAsync(string htmlString, Stream destination, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);
    Task RenderUrlToStreamAsync(string url, Stream destination, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);
}
```

`PlaywrightScreenshotOptions`（继承通用 `PlaywrightPageOptions`）：

| 属性 | 说明 |
|---|---|
| `Type` | `png`（默认）/ `jpeg`；写文件时未指定则按扩展名推断 |
| `Quality` | JPEG 质量 0 - 100，仅 jpeg 可用 |
| `FullPage` | 是否截取整页长图 |
| `Selector` | 元素选择器，仅截取该元素 |
| `OmitBackground` | 是否透明背景 |
| `Animations` | 动画处理：`disabled`（默认，停止动画并快进有限动画到结束态，输出稳定）/ `allow` |
| `WaitSelector` / `WaitForNetworkIdle` / `WaitUntil` | 渲染前等待策略 |
| `ViewportWidth` / `ViewportHeight` | 本次视口尺寸 |
| `BlockResources` / `BlockUrlPatterns` | 请求拦截 |
| `StorageStatePath` / `StorageStateJson` | 登录态复用 |
| `Headers` | 附加请求头 |

> 使用示例

```csharp
// 整页长图到文件（原子写入）
await screenshot.RenderUrlToFileAsync("https://example.com/dashboard", "dashboard.png",
    new PlaywrightScreenshotOptions { FullPage = true, WaitForNetworkIdle = true });

// 元素截图
var bytes = await screenshot.RenderHtmlAsync(html, new PlaywrightScreenshotOptions { Selector = "#chart", Type = "jpeg", Quality = 85 });
```

## 能力三：页面抓取

```csharp
public interface IPlaywrightPageScraper
{
    Task<PlaywrightScrapeResult> ScrapeUrlAsync(string url, PlaywrightScrapeOptions options = null, CancellationToken cancellationToken = default);
    Task<PlaywrightScrapeResult> ScrapeHtmlAsync(string htmlString, PlaywrightScrapeOptions options = null, CancellationToken cancellationToken = default);
}
```

`PlaywrightScrapeOptions` 在通用选项 `PlaywrightPageOptions` 基础上增加：

| 属性 | 默认值 | 说明 |
|---|---|---|
| `Selectors` | 空 | 额外提取文本的选择器列表，结果同时写入 `SelectorTexts` 与结构化 `SelectorResults` |
| `RequiredSelectors` | 空 | 必填选择器列表（可与 `Selectors` 合并）；任一失败整体抛出 `PlaywrightRequiredFieldException` |
| `ListOptions` | 空 | 列表提取配置：行容器 + 行内字段（文本 / `textContent` / HTML / 属性，支持嵌套选择器） |
| `IncludeHtml` / `IncludeText` | `true` | 是否提取 HTML / 正文文本 |
| `IncludeScreenshot` + `Screenshot` | `false` | 是否附带截图及截图参数 |
| `CaptureResponses` | `false` | 是否捕获网络响应正文（默认 `xhr` / `fetch`） |
| `CaptureResourceTypes` | `xhr` / `fetch` | 自定义捕获的资源类型 |
| `CaptureResponseUrlContains` | 空 | 仅捕获 URL 包含该子串的响应 |
| `MaxResponses` | `100` | 单次抓取最多捕获响应数；超出部分跳过并标记 `ResponseLimitReached`、产生警告与 `capture_failed`（reason=`max_responses`） |
| `MaxInlineResponseBodyBytes` | `256 KB` | 正文内存保留阈值（字节）；若 `Content-Length` 已声明超限，会在读取正文前直接拒绝，否则读取后按超限策略处理 |
| `MaxResponseBodyLength` | `200000` | 单个响应正文最大字符数；超出按超限策略处理 |
| `ResponseBodyOverflowStrategy` | `Fail` | 超限策略：`Fail` 明确失败（不静默截断），`PersistToFile` 完整正文原子落盘只返回文件引用与元数据 |
| `MaxPersistedResponseBodyBytes` | `64 MB` | `PersistToFile` 单文件最大字节数；若响应声明 `Content-Length` 已超限，会在调用 `BodyAsync()` 读取正文前直接拒绝，否则读取后复核，超出记为 `ResponseBodyExceedsPersistLimit` |
| `ResponseBodyOutputDirectory` | 系统临时目录 `findx-playwright-responses` | 落盘目录；自动收紧为受保护目录（Unix 0700，文件 0600） |
| `ResponseBodyReadTimeoutMs` | `10000` | 单个响应正文读取超时，超时记为 `ResponseBodyReadTimeout` |
| `ResponseBodyPersistTimeoutMs` | `5000` | 单文件落盘超时，超时记为 `ResponseBodyPersistTimeout` 并清理临时文件 |
| `CaptureTotalTimeoutMs` | `30000` | 整次响应捕获总等待超时，超时标记 `CaptureSummary.TimedOut` 并取消未完成任务 |
| `CaptureMaxConcurrency` | `4` | 响应正文并发读取上限（有界并发，信号量控制） |

`PlaywrightScrapeResult`：`Url`、`Title`、`Html`、`Text`、`Screenshot`、`Responses`、`SelectorTexts`（兼容，失败为 `null`）、`SelectorResults`（结构化选择器结果）、`ListResult`、`WaitedResponse`、`Warnings`、`CaptureSummary`。

`PlaywrightCapturedResponse`（响应按 `Sequence` 升序返回）：

| 属性 | 说明 |
|---|---|
| `Sequence` / `ReceivedAt` | 捕获顺序号（从 1 开始）与接收时间（UTC） |
| `Url` / `Method` / `ResourceType` | 请求地址、HTTP 方法、资源类型，便于对账定位 |
| `Status` / `ContentType` | HTTP 状态码与内容类型 |
| `Body` | 文本正文；超限 `Fail` 或读取失败时为 `null`；`PersistToFile` 时为 `null` |
| `BodyFilePath` | `PersistToFile` 策略下的完整正文文件路径（调用方负责清理） |
| `IsTruncated` | 是否截断；P0 之后禁止静默截断，正常结果恒为 `false`，失败项通过 `BodyReadFailed` / `BodyReadError` 表达 |
| `OriginalBodyLength` | 原始正文长度（文本为字符数，文件/失败项为字节数） |
| `BodyByteLength` / `ContentHash` | 原始正文字节数与小写 hex SHA-256 哈希，可用于复核完整性 |
| `BodyReadFailed` / `BodyReadError` / `BodyReadErrorMessage` | 正文读取失败标记、结构化错误码与说明（`ResponseBodyTooLarge` / `ResponseBodyReadTimeout` / `ResponseBodyReadFailed` / `ResponseBodyExceedsPersistLimit` / `ResponseBodyPersistTimeout` / `ResponseBodyPersistFailed` / `ResponseBodyPermissionFailed` / `TotalResponseBytesExceeded` 等）；早期按 `Content-Length` 拒绝时 `BodyByteLength` / `OriginalBodyLength` 为声明长度，`ContentHash` 为空，错误消息包含「在读取正文前拒绝」 |

`PlaywrightCaptureSummary`：`MatchedCount`、`CapturedCount`、`SkippedCount`、`FailedCount`、`TotalBytesRead`、`ResponseLimitReached`、`TotalBytesLimitReached`、`TimedOut`、`Complete`（无超时/跳过/失败时为 `true`）。

`PlaywrightScrapeWarning`：非必填选择器失败、捕获失败/超时、达到数量上限等不会让整次抓取失败，但会以 `Code` / `Message` / `Target` / `ErrorType` / `Timestamp` 进入 `Warnings`。

### 列表提取（多行标讯等）

```csharp
var result = await scraper.ScrapeUrlAsync(listUrl, new PlaywrightScrapeOptions
{
    Selectors = new[] { "#page-title" },
    RequiredSelectors = new[] { "#page-title" },
    ListOptions = new PlaywrightListOptions
    {
        RowSelector = "#rows li.row",
        IncludeRowText = true,
        Fields = new List<PlaywrightFieldOptions>
        {
            new() { Name = "title", Selector = "a.title", Kind = PlaywrightFieldKind.Text, Required = true },
            new() { Name = "href", Selector = "a.title", Kind = PlaywrightFieldKind.Attribute, AttributeName = "href", Required = true },
            new() { Name = "id", Selector = "", Kind = PlaywrightFieldKind.Attribute, AttributeName = "data-id", Required = true },
            new() { Name = "org", Selector = ".org", Kind = PlaywrightFieldKind.TextContent }
        }
    }
});

foreach (var item in result.ListResult.Items)
{
    Console.WriteLine($"{item.Index}: {item.Fields["title"]} -> {item.Fields["href"]}");
}
```

- `PlaywrightFieldKind`：`Text`（`InnerText`）、`TextContent`、`Html`（`InnerHTML`）、`Attribute`（配合 `AttributeName`）。
- 字段 `Selector` 为空表示读取当前行容器本身（如 `data-id`）。
- 空列表返回空集合而非 `null`；单行字段缺失写入行级 `Warnings` 与全局 `Warnings`，必填行字段任一失败整体抛出 `PlaywrightRequiredFieldException`（`Failures` 含行号/字段/错误码）。

### 结构化选择器结果与必填失败

```csharp
var result = await scraper.ScrapeUrlAsync(url, new PlaywrightScrapeOptions
{
    Selectors = new[] { "#title", "#summary" },
    RequiredSelectors = new[] { "#title" }
});

var read = result.SelectorResults["#title"];   // Value / Found / Required / ErrorCode / ErrorType / ErrorMessage
```

- 失败不会静默变空：`ErrorCode` 区分 `NOT_FOUND`、`INVALID_SELECTOR`、`TIMEOUT`、`PAGE_CLOSED`、`BROWSER_ERROR`、`CANCELLED`、`READ_ERROR`、`ATTRIBUTE_NOT_FOUND` 等。
- 非必填失败：`SelectorTexts[selector] = null`，并写入 `Warnings`。
- `Required=true` / `RequiredSelectors` 失败：整体抛出 `PlaywrightRequiredFieldException`，`Failures` 为失败的 `PlaywrightSelectorReadResult` 集合，避免不完整数据进入下游业务映射。

### 显式等待目标响应

```csharp
var result = await scraper.ScrapeUrlAsync(url, new PlaywrightScrapeOptions
{
    CaptureResponses = false,
    WaitForResponse = new PlaywrightResponseWaitOptions
    {
        UrlContains = "/api/orders",
        StatusCode = 200,
        ResourceType = "fetch",
        TimeoutMs = 10000,
        // UrlPredicate = u => u.Contains("page=2")
    }
});

var json = result.WaitedResponse.Body;   // PlaywrightCapturedResponse，与 Responses 使用同一模型
```

- 监听在开始导航前注册，避免错过页面加载期间到达的响应；等待成功后通过统一捕获逻辑返回完整正文（含 `ContentHash`）。
- 无匹配响应时按 `TimeoutMs`（默认 `DefaultTimeoutMs`）抛出明确 `TimeoutException`（消息含「等待目标响应超时」与匹配条件）。
- 等待期间取消会关闭当前 `BrowserContext` 并释放并发名额。
- PDF / 截图的 `PlaywrightPdfRenderOptions` / `PlaywrightScreenshotOptions` 继承自 `PlaywrightPageOptions`，同样支持 `WaitForResponse`：先启动监听，再导航/等待稳定，等待目标响应成功后才执行渲染。

> 抓取使用示例

```csharp
var result = await scraper.ScrapeUrlAsync("https://example.com/orders", new PlaywrightScrapeOptions
{
    WaitUntil = "Load",
    WaitSelector = "#order-list",
    Selectors = new[] { "#order-list .order-no", "#summary" },
    IncludeScreenshot = true,
    CaptureResponses = true,
    CaptureResponseUrlContains = "/api/orders",
    ResponseBodyOverflowStrategy = PlaywrightResponseBodyOverflowStrategy.Fail,
    MaxInlineResponseBodyBytes = 256 * 1024
}, ct);

Console.WriteLine($"{result.Title} | 响应数 {result.Responses.Count} | 完整={result.CaptureSummary.Complete}");
```

## 能力四：隔离页面会话与交互自动化

`IPlaywrightPageSessionFactory` 负责创建/释放会话，并统一持有并发名额：

```csharp
public interface IPlaywrightPageSessionFactory
{
    Task<IPlaywrightPageSession> CreateAsync(PlaywrightPageOptions options = null, CancellationToken cancellationToken = default);
    Task<T> ExecuteAsync<T>(Func<IPlaywrightPageSession, Task<T>> action, PlaywrightPageOptions options = null, CancellationToken cancellationToken = default);
    Task ExecuteAsync(Func<IPlaywrightPageSession, Task> action, PlaywrightPageOptions options = null, CancellationToken cancellationToken = default);
    // 带目标 URL / 来源主机，用于来源级 HTTPS 例外判定
    Task<T> ExecuteAsync<T>(Func<IPlaywrightPageSession, Task<T>> action, PlaywrightPageOptions options, string targetUrl, CancellationToken cancellationToken = default);
    Task ExecuteAsync(Func<IPlaywrightPageSession, Task> action, PlaywrightPageOptions options, string targetUrl, CancellationToken cancellationToken = default);
}
```

`IPlaywrightPageSession` 提供：

| 类别 | 方法 |
|---|---|
| 导航 | `GotoAsync`、`SetContentAsync`、`ContentAsync`、`TitleAsync` |
| 读取 | `InnerTextAsync`、`InnerHtmlAsync`、`GetAttributeAsync`、`ReadTextAsync(selector, required?)`、`AllInnerTextsAsync`、`AllTextContentsAsync` |
| 等待 | `WaitForSelectorAsync`、`WaitForResponseAsync(PlaywrightResponseWaitOptions)` |
| 交互 | `FillAsync`、`ClickAsync`、`SelectOptionAsync`、`PressAsync`、`SetInputFilesAsync` |
| 脚本 | `EvaluateAsync<T>(expression, arg)`、`Page`（直接使用 Playwright 原生 `IPage`） |
| 输出 | `ScreenshotAsync`、`PdfAsync`、`ClickAndDownloadAsync` |
| 登录态 | `ExportStorageStateAsync`、`SaveStorageStateAsync`（原子写入，Unix 下 0600） |

> 结构化读取与取消语义

- `ReadTextAsync` 返回 `PlaywrightSelectorReadResult`（`Value/Found/ErrorCode/ErrorType`）；`required: true` 且未找到时抛出 `PlaywrightRequiredFieldException`。
- `AllInnerTextsAsync` / `AllTextContentsAsync` 对空结果返回空数组，对非法选择器/页面关闭抛出 `PlaywrightSelectorReadException`（含 `Selector`、`ErrorCode`、`ErrorType`）。
- `GetAttributeAsync` 元素不存在返回 `null`，属性不存在也返回 `null`。
- **统一取消作用域**：会话持有生命周期取消令牌；任意调用传入的 `CancellationToken` 触发取消或 `ExecuteAsync` 的令牌取消时，会中止底层操作并关闭当前 `BrowserContext`（关闭带 `CloseTimeoutMs` 超时），随后在 `DisposeAsync` 中归还并发名额。被取消的调用抛出 `OperationCanceledException`。
- 页面操作超时：Playwright 抛出超时异常，`PlaywrightTelemetry` 记录 `timeouts`，`ExecuteAsync` 自动释放会话与并发名额。

> 使用示例

```csharp
public class OrderBot
{
    private readonly IPlaywrightPageSessionFactory _sessions;
    public OrderBot(IPlaywrightPageSessionFactory sessions) => _sessions = sessions;

    public async Task<string> QueryAsync(CancellationToken ct)
    {
        return await _sessions.ExecuteAsync(async session =>
        {
            await session.GotoAsync("https://example.com/login");
            await session.FillAsync("#user", "admin");
            await session.FillAsync("#pwd", "secret");
            await session.ClickAsync("#login");
            await session.WaitForSelectorAsync("#order-list");
            return await session.InnerTextAsync("#order-list .order-no");
        }, new PlaywrightPageOptions
        {
            TimeoutMs = 60000,
            ViewportWidth = 1440,
            ViewportHeight = 900,
            Locale = "zh-CN",
            Headers = new Dictionary<string, string> { ["X-Tenant"] = "demo" }
        }, ct);
    }

    public async Task DownloadAsync(IPlaywrightPageSession session, string savePath, CancellationToken ct)
    {
        await session.GotoAsync("https://example.com/report");
        var download = await session.ClickAndDownloadAsync("#export", savePath, 60000, ct);
        Console.WriteLine($"{download.FileName}: {download.FilePath}");
    }
}
```

> 登录态复用（StorageState）

```csharp
// 会话内导出并原子保存（Unix 下文件权限 0600；临时文件同样受保护）
await session.SaveStorageStateAsync("auth-state.json");

// 下次渲染 / 截图 / 抓取 / 会话直接复用
var options = new PlaywrightPageOptions { StorageStatePath = "auth-state.json" };
// 优先直接传入 JSON 内容：由 Playwright BrowserNewContextOptions.StorageState 直接接收，不落临时文件
var options2 = new PlaywrightPageOptions { StorageStateJson = jsonString };
```

- `StorageStateJson` 直接传给 Playwright，不产生临时文件；`StorageStatePath` 直接传路径。
- **权限严格校验**：`SaveStorageStateAsync` 与响应 `PersistToFile` 均要求 Unix 权限（0600/0700）。`chmod` 失败时记录明确告警，删除临时文件并失败退出（StorageState 抛 `UnauthorizedAccessException`，响应返回 `ResponseBodyPermissionFailed` 结构化失败），不会在权限无法保证时把文件当作安全文件继续使用。
- StorageState、代理密码、敏感 Header 不写入日志；代理凭据与 Header 值支持秘密引用（默认 `env:VARIABLE_NAME`），可通过 `IPlaywrightSecretResolver` 扩展（如对接 Vault/KMS）：

```csharp
services.AddSingleton<IPlaywrightSecretResolver, MyVaultSecretResolver>();
```

> 请求拦截

`PlaywrightPageOptions` 支持两种拦截方式，不阻断主文档：

- `BlockResources`：按资源类型阻断，如 `image`、`font`、`media`、`stylesheet`、`script`
- `BlockUrlPatterns`：按 URL 通配模式阻断，支持 `*` 与 `?`，如 `*analytics*`、`*.png`

## 浏览器池与健康状态

```csharp
public interface IPlaywrightBrowserProvider
{
    int PoolSize { get; }
    bool IsLaunched { get; }
    Task<IBrowser> GetBrowserAsync(CancellationToken cancellationToken = default);
    PlaywrightHealthResult GetHealth();
    Task ResetAsync();
}
```

- `GetBrowserAsync` 按池轮询分配浏览器，首次使用惰性启动，断连后下次请求自动重建。
- `GetHealth` 返回 `PlaywrightHealthResult`：`Status`、`Healthy`、`PoolSize`、`ConnectedCount`、`Description`，可接入宿主健康检查端点。`Status` 细分：

| Status | 含义 | Healthy |
|---|---|---|
| `NotStarted` | 尚未启动（未使用过） | `true` |
| `Healthy` | 正常（已启动实例全部连接） | `true` |
| `PartiallyDisconnected` | 部分断连（存在断连实例，等待下次请求重建） | `false` |
| `Rebuilding` | 正在重建（某槽位正在重新启动浏览器） | `false` |

- 需要直接操作浏览器原生 API 时注入 `IPlaywrightBrowserProvider` 即可。

## 可观测能力

`PlaywrightTelemetry` 基于 `System.Diagnostics.Metrics`，Meter 名称为 `Findx.Playwright`：

| 指标 | 类型 | 说明 |
|---|---|---|
| `findx.playwright.operations` | Counter | 操作次数，标签 `operation`（pdf / screenshot / scrape / session_create / session）、`outcome`（success / failure） |
| `findx.playwright.duration` | Histogram (ms) | 操作耗时，标签 `operation` |
| `findx.playwright.browser.launches` | Counter | 浏览器启动次数 |
| `findx.playwright.browser.disconnected` | Counter | 浏览器断连次数，标签 `slot`（槽位索引） |
| `findx.playwright.timeouts` | Counter | 超时次数，标签 `operation` |
| `findx.playwright.capture_failed` | Counter | 响应捕获失败/跳过次数，标签 `reason`（`body_read` / `body_read_timeout` / `body_too_large` / `body_persist_limit` / `body_persist` / `body_persist_timeout` / `total_bytes_limit` / `max_responses` / `capture_timeout` / `handler`） |
| `findx.playwright.route_failed` | Counter | 请求路由/拦截处理失败次数，标签 `reason`（如 `route_handler`） |
| `findx.playwright.queue_wait` | Histogram (ms) | 等待全局并发名额的排队耗时 |
| `findx.playwright.active` | ObservableGauge | 当前并发执行的页面操作数 |

诊断日志（配置启停）：`Diagnostics.LogConsoleMessages`（页面 console 输出）、`Diagnostics.LogFailedRequests`（失败请求）。日志脱敏：

- URL 日志默认对敏感查询参数值做掩码（`token`、`access_token`、`password`、`sign`、`api_key` 等 → `=***`），保留其它参数与结构；
- 可通过 `Diagnostics.UrlRedactor` 完全接管 URL 日志脱敏，通过 `Diagnostics.ConsoleRedactor` 对控制台日志文本做脱敏；
- 也可直接调用 `PlaywrightSensitiveDataRedactor.RedactUrl(url)` / `RedactSecrets(text, secrets...)` 复用默认脱敏逻辑；
- 路由处理异常不再静默吞掉：记录告警日志（URL 已脱敏）并计入 `findx.playwright.route_failed`。

```csharp
services.PostConfigure<PlaywrightOptions>(options =>
{
    options.Diagnostics.LogFailedRequests = true;
    options.Diagnostics.LogConsoleMessages = true;
    options.Diagnostics.UrlRedactor = url => url.Replace("secret=abc", "secret=***");
    options.Diagnostics.ConsoleRedactor = text => text.Replace("secret=abc", "secret=***");
});
```

## 通用页面选项（PlaywrightPageOptions）

PDF / 截图 / 抓取 / 会话共用的选项基类：

| 属性 | 说明 |
|---|---|
| `TimeoutMs` | 本次操作超时（毫秒），为空用 `DefaultTimeoutMs` |
| `WaitUntil` | 加载判定：`Load` / `DOMContentLoaded` / `NetworkIdle` / `Commit`（渲染类与抓取生效） |
| `WaitSelector` | 加载后等待选择器出现 |
| `WaitForNetworkIdle` | 加载后等待网络空闲 |
| `WaitForResponse` | 显式等待目标响应（`PlaywrightResponseWaitOptions`：URL 包含 / 谓词、状态码、资源类型、超时）；PDF / 截图 / 抓取均在导航前注册监听 |
| `StorageStatePath` / `StorageStateJson` | 登录态复用文件或 JSON（JSON 直接传递，不落盘） |
| `BlockResources` / `BlockUrlPatterns` | 请求拦截规则 |
| `Headers` | 附加请求头 |
| `ViewportWidth` / `ViewportHeight` | 覆盖视口尺寸 |
| `UserAgent` / `Locale` / `TimezoneId` | 覆盖配置默认值 |
| `IgnoreHTTPSErrors` | 操作级 HTTPS 证书忽略例外，默认 `false`；仅显式 `true` 时对本次操作生效并触发审计；推荐改用 `IgnoreHTTPSErrorsHosts` |
| `IgnoreHTTPSErrorsHosts` | 本次操作的来源级 HTTPS 例外主机列表（与全局配置合并，命中的主机生效并审计） |
| `BaseUrl` | 页面基础 URL |
| `JavaScriptEnabled` | 是否启用 JS，默认启用 |

## HTTPS 证书策略与升级行为变化

- **默认不忽略 HTTPS 证书错误**（`IgnoreHTTPSErrors = false`），证书异常会直接导致导航失败，不再提供全局“一刀切”开关。
- **来源级例外**：通过 `Findx:Playwright:IgnoreHTTPSErrorsHosts` 或页面级 `IgnoreHTTPSErrorsHosts` 显式配置需要放行的主机（支持精确主机、`host:port`、`*.example.com` 通配；`*` 仅作为明确配置的例外生效），仅匹配主机创建上下文时启用 `IgnoreHTTPSErrors = true`。
- **可审计、可回滚**：每次命中例外都会记录告警日志并调用 `HttpsExceptionAudit` 回调（`Host`、`Operation`、`Rule`、`GlobalSwitch`）；移除对应主机配置即可回滚。
- **旧配置迁移**：从旧版本升级后，若曾全局配置 `IgnoreHTTPSErrors = true`，该全局开关已不再生效（启动/首次创建上下文时记录一次告警与审计），请改为 `IgnoreHTTPSErrorsHosts` 列出具体主机；不要通过全局开关绕过站点证书问题。
- **其他默认行为变化**：
  - 响应超限默认策略由“静默截断”改为 `Fail`（明确失败，`Body=null`、`BodyReadFailed=true`、`BodyReadError=ResponseBodyTooLarge`）；需要完整原文时显式配置 `ResponseBodyOverflowStrategy = PersistToFile` 并设定落盘目录与上限。
  - 选择器失败不再静默返回 `null`：非必填进入 `SelectorResults` 与 `Warnings`（`SelectorTexts` 仍为 `null` 以兼容旧调用），必填通过 `RequiredSelectors` / `Required=true` 整体失败。
  - 取消/超时会关闭当前 `BrowserContext` 并归还并发名额；关闭与落盘均有超时。

## 从 Findx.DinkToPdf 迁移

`Findx.DinkToPdf` 已归档至 `archive/Findx.DinkToPdf/`（含原源码、原文档与归档说明），不再参与构建与发版。

| 旧（Findx.DinkToPdf） | 新（Findx.Playwright） |
|---|---|
| `services.AddDinkToPdf()` | 自动模块发现 `PlaywrightModule`，或 `services.AddFindx().AddModules()` |
| `IPdfConverter.Convert(html)` | `IPdfConverter.ConvertAsync(html, ct)`（接口兼容，内部由 Chromium 渲染） |
| `GlobalSettings` / `HeaderSettings` / `FooterSettings` | `PlaywrightPdfOptions`（页眉页脚用 `DisplayHeaderFooter` + `HeaderTemplate` / `FooterTemplate`） |
| 配置节 `Findx:DinkToPdf` | 配置节 `Findx:Playwright` |
| wkhtmltopdf（仅 linux-x64） | Chromium：需安装浏览器（`playwright install chromium`）或配置 `Channel=chrome/msedge` |

- 引擎由 wkhtmltopdf 变为 Chromium，现代 CSS/JS 支持更完整，但分页与字体渲染可能有细微差异，建议对关键模板做一次回归比对。
- 原 `Findx.DinkToPdf` 能力仅覆盖 PDF；`Findx.Playwright` 额外提供截图、页面抓取（列表 / 响应捕获 / 显式等待响应）、隔离会话与交互自动化、下载、登录态复用、请求拦截、浏览器池与健康检查、指标与脱敏。
- 完整迁移说明与行为差异见 `archive/Findx.DinkToPdf/README.md`。

## 性能特征与调优

> 实测参考（本机 Chrome，无头模式，小 HTML，单次会话平均耗时）

| 阶段 | 耗时 |
|---|---|
| 新建 BrowserContext + Page | ~97 ms |
| `SetContentAsync` | ~12 ms |
| `PdfAsync` | ~59 ms |
| `ScreenshotAsync`（整页） | ~37 ms |
| `CloseAsync` | ~5 ms |

说明与已有优化：

- **固定开销主要来自隔离上下文**：每页面约 100 ms，是「每次操作隔离 BrowserContext」的代价。同一业务流程内的多步操作应放进同一个会话（`IPlaywrightPageSessionFactory.CreateAsync` 或 `ExecuteAsync`），避免为每个小步骤重复建会话。
- **已做优化**：
  - 会话关闭只调用一次 `CloseAsync`，去掉重复的 `DisposeAsync` 协议往返；
  - 抓取阶段页面稳定后，标题 / HTML / 正文 / 多选择器文本 / 截图并行发起，减少串行往返；
  - 截图默认 `Animations = disabled`，避免无限动画干扰并保证输出稳定；
  - `PreLaunch = true` 可在应用启动时后台预启动浏览器，消除首个请求约 1–2 秒的驱动+浏览器冷启动；
  - 抓取多个选择器、响应捕获均不重复创建上下文。
- **文件/流输出**：实测 Playwright .NET 的 `PagePdfOptions.Path` / `PageScreenshotOptions.Path` 在写文件的同时仍会返回完整 `byte[]`，因此文件输出保持「渲染得字节 → 临时文件 → 原子替换」，不会重复渲染，也不额外引入浏览器端二次落盘；新增 `Render*ToStreamAsync` 供调用方直接写入响应流/文件流，避免调用方再持有副本。超大响应默认超过 256 KB 走 `Fail` 明确失败；配置 `PersistToFile` 时完整正文原子落盘（`BodyFilePath`），避免大字符串常驻内存；单响应/总字节/捕获总时长/读取并发均有上限。
- **超大响应早期拒绝与残余边界**：捕获层在调用 `response.BodyAsync()` 之前先读取响应的 `Content-Length` 做超限预检（超过 `MaxInlineResponseBodyBytes`（Fail）/ `MaxPersistedResponseBodyBytes`（PersistToFile）/ 剩余总字节预算时直接返回结构化失败，不把正文读入内存，错误消息含「在读取正文前拒绝」）。但 Playwright .NET 的 `IResponse.BodyAsync()` 不提供流式读取 API：对 **chunked 未声明长度、Content-Encoding 压缩后实际解压体积远大于声明值、或恶意慢速分块** 的响应，最终仍需由 `BodyAsync()` 完整缓冲后才能复核上限，存在瞬时内存峰值风险。生产环境若会抓取不可信站点，建议叠加独立内存隔离策略：将抓取进程/容器设置内存上限（cgroup / 容器 `--memory`），按业务调低 `MaxPersistedResponseBodyBytes` / `MaxInlineResponseBodyBytes` 与 `MaxTotalResponseBytes`，并保持 `ResponseBodyReadTimeoutMs` / `CaptureTotalTimeoutMs` 有界。
- **调优建议**：
  - `WaitUntil` 默认 `Load` 即可；`NetworkIdle` 自带约 500 ms 空闲窗口，非必要不开启；
  - 不需要图片/字体的页面可用 `BlockResources` 阻断 `image` / `media` / `font`，减少网络与解码耗时；
  - `MaxConcurrency` 结合 CPU 与内存设置（默认 2）；`BrowserPoolSize` 仅在并发较高、单浏览器上下文调度成为瓶颈时调大；
  - 大文档优先用 `RenderToFileAsync` 系列方法，并及时释放会话，降低大对象堆峰值。

## 注意事项与边界

- **平台**：Windows / Linux / macOS 均可运行，前提是安装对应平台的浏览器（见上文）。
- **PDF 限制**：仅无头 Chromium 支持；`BrowserType` 非 Chromium 或 `Headless=false` 时在启动浏览器前直接报错。
- **并发**：`MaxConcurrency` 与 `BrowserPoolSize` 在对应单例首次创建时读取，运行期间修改配置不动态生效。
- **预热**：`PreLaunch=true` 时 `PlaywrightModule.UseModule` 会后台启动浏览器，启动失败只记日志，不影响应用启动，后续请求会按需重试。
- **超时语义**：超时由 Playwright `Timeout` 选项控制，抛出的异常消息包含 `Timeout ... exceeded`，`PlaywrightTelemetry` 会记录超时计数；调用方决定重试策略。
- **会话选项**：`PlaywrightPageOptions.WaitUntil` / `WaitSelector` / `WaitForNetworkIdle` 由 PDF / 截图 / 抓取渲染器自动应用；会话场景由调用方通过 `Page` 原生方法自行控制等待。
- **下载**：`ClickAndDownloadAsync` 指定 `outputPath` 时原子写入；未指定时文件保留在系统临时目录 `findx-playwright-downloads` 下，由调用方负责清理。
- **内存**：单浏览器空闲约 200–300 MB；并发渲染每个页面约 60–150 MB，默认 `MaxConcurrency=2` 整体约 350–600 MB，大文档可按需调低并发或增大容器内存。

## 结构说明

| 文件夹 / 命名空间 | 文件 | 内容 |
|---|---|---|
| `.`（`Findx.Playwright`） | `PlaywrightModule.cs` | 模块装配 |
| `Abstractions`（`Findx.Playwright.Abstractions`） | `IPlaywrightBrowserProvider.cs` / `IPlaywrightPageSessionFactory.cs` / `IPlaywrightPageSession.cs` / `IPlaywrightPdfRenderer.cs` / `IPlaywrightScreenshotRenderer.cs` / `IPlaywrightPageScraper.cs` | 对外接口扩展点 |
| `Options`（`Findx.Playwright.Options`） | `PlaywrightOptions.cs` / `PlaywrightDiagnosticsOptions.cs` / `PlaywrightProxyOptions.cs` / `PlaywrightPdfOptions.cs` / `PlaywrightPdfRenderOptions.cs` / `PlaywrightPageOptions.cs` / `PlaywrightScreenshotOptions.cs` / `PlaywrightScrapeOptions.cs` / `PlaywrightResponseWaitOptions.cs` / `PlaywrightListOptions.cs` | 配置与请求选项模型 |
| `Models`（`Findx.Playwright.Models`） | `PlaywrightScrapeResult.cs` / `PlaywrightCapturedResponse.cs` / `PlaywrightHealthResult.cs` / `PlaywrightHealthStatus.cs` / `PlaywrightDownloadResult.cs` / `PlaywrightListResult.cs` / `PlaywrightSelectorReadResult.cs` / `PlaywrightScrapeWarning.cs` / `PlaywrightCaptureSummary.cs` / `PlaywrightHttpsExceptionAudit.cs` / `PlaywrightResponseBodyOverflowStrategy.cs` | 结果、健康状态与数据模型 |
| `Browser`（`Findx.Playwright.Browser`） | `PlaywrightBrowserProvider.cs` / `PlaywrightConcurrencyGate.cs` | 浏览器池、断连重建、健康状态、全局并发闸门 |
| `Session`（`Findx.Playwright.Session`） | `PlaywrightPageSessionFactory.cs` / `PlaywrightPageSession.cs` / `PlaywrightStorageStateResolver.cs` | 隔离会话创建与释放：导航、交互、脚本、截图、PDF、下载、登录态 |
| `Pdf`（`Findx.Playwright.Pdf`） | `PlaywrightPdfConverter.cs` / `PlaywrightPdfOptionsBuilder.cs` | PDF 渲染（Html / Url、原子写入）与参数构建 |
| `Screenshot`（`Findx.Playwright.Screenshot`） | `PlaywrightScreenshotRenderer.cs` / `PlaywrightScreenshotHelper.cs` | 截图渲染（整页 / 元素）与参数构建 |
| `Scraping`（`Findx.Playwright.Scraping`） | `PlaywrightPageScraper.cs` / `PlaywrightResponseCapture.cs` / `PlaywrightSelectorReader.cs` / `PlaywrightSelectorReadException.cs` / `PlaywrightRequiredFieldException.cs` / `PlaywrightResourceBlocker.cs` / `PlaywrightPageWaiter.cs` / `PlaywrightWaitUntilParser.cs` | 页面抓取、响应捕获、选择器读取、请求拦截与等待策略 |
| `Security`（`Findx.Playwright.Security`） | `IPlaywrightSecretResolver.cs` / `PlaywrightHttpsPolicy.cs` / `PlaywrightSensitiveDataRedactor.cs` / `PlaywrightProtectedFile.cs` | 秘密解析、HTTPS 例外判定与审计、日志脱敏、受保护文件权限 |
| `Diagnostics`（`Findx.Playwright.Diagnostics`） | `PlaywrightTelemetry.cs` | 指标埋点（含 capture_failed / browser_disconnected / queue_wait） |
| `Internal`（`Findx.Playwright.Internal`） | `AtomicFileWriter.cs` / `PlaywrightErrorHelper.cs` / `PlaywrightTaskHelper.cs` | 原子文件写入、异常/超时判定、后台任务异常观察 |

根命名空间 `Findx.Playwright` 仅保留 `PlaywrightModule`（模块装配入口）；其余类型按文件夹归入对应子命名空间，跨子命名空间引用需补对应 `using`。

## 测试与 CI

- 单元测试（不启动浏览器）：`dotnet test tests/Findx.UnitTests/Findx.UnitTests.csproj --filter "FullyQualifiedName~Playwright"`
- 真实 Chromium 集成测试：`dotnet test tests/Findx.Playwright.IntegrationTests/Findx.Playwright.IntegrationTests.csproj`
  - 使用本地 `HttpListener` 测试站与本地自签名 HTTPS 测试站（HTTPS 用例需要 PATH 中可用 `python3`/`python` 启动 ssl 服务端，macOS 不依赖 AppleCrypto 临时私钥）；不依赖公网。
  - 浏览器发现顺序：`FINX_PLAYWRIGHT_TEST_CHANNEL`（如 `chrome`）→ `FINX_PLAYWRIGHT_TEST_EXECUTABLE` → 系统已安装 Chrome → Playwright 浏览器缓存（`playwright install chromium`）；找不到时用例自动 Skip。
  - 覆盖：多行标讯列表与嵌套字段、动态 XHR JSON 完整性/哈希、指定响应等待与超时、响应截断/超限 `Fail` 与 `PersistToFile` 落盘权限/无临时残留、总字节上限、选择器缺失与非法选择器、必填失败、多元素/属性读取、取消/超时/并发名额释放、浏览器崩溃后重建、StorageState 权限与直接 JSON 复用、HTTPS 默认拒绝与来源级例外审计、PDF URL 渲染等待目标响应与原子写文件。
- CI 固定环境：执行 `pwsh bin/Debug/net*/playwright.ps1 install chromium`（或使用官方镜像 `mcr.microsoft.com/playwright/dotnet:v1.66.0-noble`），并安装 `python3`。