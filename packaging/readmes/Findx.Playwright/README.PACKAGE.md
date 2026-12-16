# Findx.Playwright

基于 Playwright 的网页渲染与自动化组件包，替代已归档的 `Findx.DinkToPdf`：PDF、截图、页面抓取、隔离页面会话、交互自动化、浏览器池与指标。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 设计要点：单例浏览器池、每次操作隔离 `BrowserContext`、全局信号量限流、超时可控、输出原子写入
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Playwright

# 首次部署需安装 Chromium 浏览器（包内只含驱动，不含浏览器二进制）
# 升级 Microsoft.Playwright 版本后必须重新执行，保证驱动与浏览器版本一致
# Linux / macOS: ./playwright.sh install chromium   Windows: pwsh playwright.ps1 install chromium
./playwright.sh install chromium
# 已有 Google Chrome 时可配置 "Channel": "chrome" 复用系统浏览器
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 PlaywrightModule
```

```csharp
// 1. PDF（兼容 DinkToPdf 的 IPdfConverter）
public async Task<IActionResult> PdfAsync([FromServices] IPdfConverter converter, string html)
{
    var bytes = await converter.ConvertAsync(html);
    return File(bytes, "application/pdf");
}

// 2. 原子落盘 PDF / URL 转 PDF
await pdf.RenderUrlToFileAsync("https://example.com/report", "report.pdf",
    new PlaywrightPdfRenderOptions { WaitUntil = "NetworkIdle", WaitSelector = "#ready" });

// 3. 截图（整页 / 元素、png / jpeg）
var png = await screenshot.RenderUrlAsync("https://example.com/dashboard",
    new PlaywrightScreenshotOptions { FullPage = true });

// 4. 页面抓取（列表 / 结构化选择器 / 必填校验 / 响应完整性捕获 / 显式等待响应）
var scraped = await scraper.ScrapeUrlAsync("https://example.com/orders", new PlaywrightScrapeOptions
{
    RequiredSelectors = new[] { "#page-title" },
    ListOptions = new PlaywrightListOptions
    {
        RowSelector = "#order-list li",
        Fields = new List<PlaywrightFieldOptions>
        {
            new() { Name = "no", Selector = ".order-no", Kind = PlaywrightFieldKind.Text, Required = true },
            new() { Name = "href", Selector = "a", Kind = PlaywrightFieldKind.Attribute, AttributeName = "href" }
        }
    },
    CaptureResponses = true,
    WaitForResponse = new PlaywrightResponseWaitOptions { UrlContains = "/api/orders", StatusCode = 200, TimeoutMs = 10000 },
    ResponseBodyOverflowStrategy = PlaywrightResponseBodyOverflowStrategy.Fail
});
// scraped.CaptureSummary.Complete / scraped.Warnings / scraped.SelectorResults / scraped.WaitedResponse

// 5. 隔离会话与交互（二次封装了常用交互、下载、StorageState）
var title = await sessions.ExecuteAsync(async s =>
{
    await s.GotoAsync("https://example.com/login");
    await s.FillAsync("#user", "admin");
    await s.ClickAsync("#login");
    return await s.TitleAsync();
}, new PlaywrightPageOptions { TimeoutMs = 60000 });
```

## 配置（Findx:Playwright）

```json
{
  "Findx": {
    "Playwright": {
      "BrowserType": "Chromium",
      "Headless": true,
      "BrowserPoolSize": 1,
      "MaxConcurrency": 2,
      "PreLaunch": false,
      "LaunchTimeoutMs": 30000,
      "DefaultTimeoutMs": 30000,
      "ViewportWidth": 1280,
      "ViewportHeight": 720,
      "IgnoreHTTPSErrors": false,
      "IgnoreHTTPSErrorsHosts": [],
      "CloseTimeoutMs": 5000,
      "Diagnostics": { "LogConsoleMessages": false, "LogFailedRequests": false },
      "Pdf": {
        "Format": "A4",
        "Landscape": false,
        "PrintBackground": true,
        "MarginTop": "10mm",
        "MarginBottom": "10mm",
        "MarginLeft": "10mm",
        "MarginRight": "10mm"
      }
    }
  }
}
```

## 容器与版本兼容

- 推荐使用与包版本一致的官方镜像：`mcr.microsoft.com/playwright/dotnet:v1.66.0-noble`。
- 自建 .NET 镜像需安装 Chromium 系统依赖（`libnss3`、`libgbm1`、`libasound2`、`libatk-bridge2.0-0` 等）及中文字体（`fonts-noto-cjk`），否则 PDF 中文会显示为方块。
- 升级 `Microsoft.Playwright` 后必须重新安装对应 Chromium；使用 `"Channel": "chrome"` 复用系统浏览器时，浏览器版本随系统更新，升级后请回归渲染效果。
- 详细安装、容器依赖与升级步骤见仓库文档 `docs/Findx.Playwright.md`。

## 主要能力

- **PDF**：`IPdfConverter` / `IPlaywrightPdfRenderer`，支持 Html / URL、`WaitForResponse`、等待策略、登录态、请求拦截、单次超时、原子写入
- **截图**：`IPlaywrightScreenshotRenderer`，整页长图、元素截图、PNG / JPEG、透明背景、`WaitForResponse`
- **抓取**：`IPlaywrightPageScraper`，列表提取（行容器 + 文本/textContent/HTML/属性字段）、结构化选择器结果与必填失败、显式等待目标响应、xhr·fetch 响应捕获（元数据/顺序/时间/SHA-256 哈希/完整性/超限策略 `Fail` 或 `PersistToFile`/Content-Length 超限早期拒绝/总字节上限/有界并发与超时/捕获摘要与警告）
- **会话**：`IPlaywrightPageSessionFactory`，每次独立 `BrowserContext`，提供导航、多元素读取、属性/HTML/结构化文本读取、`WaitForResponseAsync`、填表、点击、下拉、按键、上传、等待、JS 求值、截图、PDF、点击下载、StorageState 直接 JSON 复用与 0600 权限导出；取消/超时自动关闭上下文并释放并发名额
- **浏览器池与健康**：`IPlaywrightBrowserProvider`，多实例轮询、断连自动重建、`GetHealth()` 返回四种状态
- **安全与合规**：默认不忽略 HTTPS 证书错误，来源级 `IgnoreHTTPSErrorsHosts` 例外可审计（`HttpsExceptionAudit`）；代理密码/Header 支持 `env:` 秘密引用与 `IPlaywrightSecretResolver`；URL/控制台/秘密值脱敏；响应落盘/StorageState 权限（0700/0600）设置失败时记录告警、删除临时文件并失败退出
- **可观测**：`PlaywrightTelemetry`（Meter `Findx.Playwright`：操作次数、耗时、超时、浏览器启动/断连、捕获失败原因、路由失败、并发与排队耗时）
- **全局限流**：PDF / 截图 / 抓取 / 会话共享 `MaxConcurrency` 并发闸门；`BrowserPoolSize`、`MaxConcurrency` 首次创建时读取
- PDF 生成仅支持无头 Chromium
- 升级说明：默认不再忽略 HTTPS 证书错误（旧全局 `IgnoreHTTPSErrors=true` 失效）；响应超限默认 `Fail` 不再静默截断；选择器失败进入 `SelectorResults`/`Warnings`，必填失败抛 `PlaywrightRequiredFieldException`。详见 `docs/Findx.Playwright.md`。

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Playwright.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues