# Findx.DinkToPdf（已归档）

本目录为 **历史归档**，`Findx.DinkToPdf` 已正式退役并从主仓库 `framework/`、`docs/`、`packaging/` 中移除，不再参与构建与发版。

## 归档原因

- 底层依赖 `libwkhtmltox`，仅提供 `linux-x64` 原生库，Windows / macOS / ARM64 不可用；
- wkhtmltopdf 内核基于老旧的 Qt WebKit，对现代 CSS（Flex/Grid）、ES2020+、Web 字体与异步渲染支持不足；
- 无法覆盖网页抓取、交互自动化、截图、登录态复用等当代 AI/自动化场景。

## 迁移到 Findx.Playwright

请改用 [Findx.Playwright](../../docs/Findx.Playwright.md)，其提供：

- `IPdfConverter`（兼容命名空间与调用方式，内部由 Chromium 渲染）；
- 网页截图（`IPlaywrightScreenshotRenderer`）、页面抓取（`IPlaywrightPageScraper`）、隔离页面会话（`IPlaywrightPageSessionFactory`）；
- 单例浏览器 + 每次渲染隔离 `BrowserContext` + 信号量并发控制 + 原子写文件；
- 浏览器池、健康检查、指标与秘密保护。

### 最小迁移示例

```csharp
// 旧：Findx.DinkToPdf
services.AddDinkToPdf();

// 新：Findx.Playwright
services.AddFindxPlaywright(configuration);
```

```csharp
// 旧：IPdfConverter.Convert(html) -> byte[]
var pdf = _converter.Convert(html);

// 新：注入 Findx.Pdf.IPdfConverter（Findx.Playwright 实现）
var pdf = await _pdfConverter.ConvertAsync(html);
// 或直接使用 Playwright 渲染器
var pdf = await _playwrightPdfRenderer.RenderHtmlAsync(html, new PlaywrightPdfOptions { Format = "A4" });
```

配置项从 `Findx:DinkToPdf` 迁移到 `Findx:Playwright`；注意默认 `IgnoreHTTPSErrors` 为 `false`，如需访问自签名 HTTPS 站点请配置来源级 `IgnoreHTTPSErrorsHosts`，不要全局开启。

### 行为差异提示

- 渲染引擎由 wkhtmltopdf 变为 Chromium，排版更接近现代浏览器，但分页/字体可能与旧 PDF 存在细微差异，建议对关键模板做一次回归比对；
- 首次使用需安装 Chromium（`pwsh bin/Debug/net*/playwright.ps1 install chromium`），容器环境需安装字体与系统依赖；
- `DinkToPdf` 的 `GlobalSettings/HeaderSettings/FooterSettings` 等参数已映射为 `PlaywrightPdfOptions`（页眉页脚请使用 `DisplayHeaderFooter` + `HeaderTemplate` / `FooterTemplate`）。

## 历史源码

- `framework/Findx.DinkToPdf/`：原组件源码（含 `libwkhtmltox.so`）
- `docs/Findx.DinkToPdf.md`：原使用文档（仅存档，不再维护）
- `packaging/readmes/Findx.DinkToPdf/`：原 NuGet README
