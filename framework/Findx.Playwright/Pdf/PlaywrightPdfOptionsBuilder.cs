using System;
using Findx.Playwright.Options;
using Microsoft.Playwright;

namespace Findx.Playwright.Pdf;

/// <summary>
///     Playwright PDF 参数构建与能力校验
/// </summary>
internal static class PlaywrightPdfOptionsBuilder
{
    /// <summary>
    ///     校验当前配置是否支持生成 PDF（仅无头 Chromium）
    /// </summary>
    /// <param name="options"></param>
    public static void EnsureSupported(PlaywrightOptions options)
    {
        var browserType = string.IsNullOrWhiteSpace(options.BrowserType) ? "Chromium" : options.BrowserType.Trim();
        if (!browserType.Equals("Chromium", StringComparison.OrdinalIgnoreCase) && !browserType.Equals("Chrome", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Playwright 生成 PDF 仅支持 Chromium，当前配置 BrowserType={options.BrowserType}");

        if (!options.Headless)
            throw new InvalidOperationException("Playwright 生成 PDF 仅支持无头模式，请设置 Findx:Playwright:Headless=true");
    }

    /// <summary>
    ///     构建 PagePdfOptions
    /// </summary>
    /// <param name="pdf"></param>
    /// <returns></returns>
    public static PagePdfOptions Build(PlaywrightPdfOptions pdf)
    {
        pdf ??= new PlaywrightPdfOptions();
        return new PagePdfOptions
        {
            Format = string.IsNullOrWhiteSpace(pdf.Format) ? null : pdf.Format,
            Landscape = pdf.Landscape,
            PrintBackground = pdf.PrintBackground,
            Scale = pdf.Scale,
            PreferCSSPageSize = pdf.PreferCssPageSize,
            DisplayHeaderFooter = pdf.DisplayHeaderFooter,
            HeaderTemplate = pdf.HeaderTemplate,
            FooterTemplate = pdf.FooterTemplate,
            PageRanges = string.IsNullOrWhiteSpace(pdf.PageRanges) ? null : pdf.PageRanges,
            Margin = new Margin
            {
                Top = pdf.MarginTop,
                Right = pdf.MarginRight,
                Bottom = pdf.MarginBottom,
                Left = pdf.MarginLeft
            }
        };
    }
}