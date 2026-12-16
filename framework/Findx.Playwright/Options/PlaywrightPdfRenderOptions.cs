namespace Findx.Playwright.Options;

/// <summary>
///     HTML / URL 渲染 PDF 的选项
/// </summary>
public class PlaywrightPdfRenderOptions : PlaywrightPageOptions
{
    /// <summary>
    ///     本次 PDF 输出参数，为空使用配置节 Findx:Playwright:Pdf
    /// </summary>
    public PlaywrightPdfOptions Pdf { get; set; }
}