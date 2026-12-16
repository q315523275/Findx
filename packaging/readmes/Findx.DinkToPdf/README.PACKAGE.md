# Findx.DinkToPdf

Html 转 Pdf 组件：基于 `wkhtmltopdf` 原生库封装，实现核心包的 `IPdfConverter` 抽象；包内自带 Linux x86-64 版 `libwkhtmltox.so`。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 平台支持：Linux x86-64 开箱即用；Windows / macOS / ARM64 需自行提供对应原生库
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.DinkToPdf
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 DinkToPdfModule

public async Task<IActionResult> PdfAsync([FromServices] IPdfConverter converter, string html)
{
    var bytes = await converter.ConvertAsync(html);
    return File(bytes, "application/pdf");
}
```

## 主要能力

- `IPdfConverter.ConvertAsync(html)` → `byte[]`，固定 A4 / 纵向 / 彩色
- 模块自动注册 `IConverter` 与 `IPdfConverter`
- Linux 部署无需额外安装 wkhtmltopdf

> 缺少对应平台原生库时会在 `PdfTools.Load()` 抛 `DllNotFoundException`。

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.DinkToPdf.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
