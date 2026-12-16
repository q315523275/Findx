namespace Findx.Playwright.Options;

/// <summary>
///     PDF 输出配置
/// </summary>
public class PlaywrightPdfOptions
{
    /// <summary>
    ///     纸张格式，如 A4 / A3 / Letter，空值使用浏览器默认
    /// </summary>
    public string Format { get; set; } = "A4";

    /// <summary>
    ///     是否横向
    /// </summary>
    public bool Landscape { get; set; }

    /// <summary>
    ///     是否打印背景（背景色、背景图）
    /// </summary>
    public bool PrintBackground { get; set; } = true;

    /// <summary>
    ///     页面缩放比例（0.1 - 2）
    /// </summary>
    public float Scale { get; set; } = 1;

    /// <summary>
    ///     是否优先使用页面 CSS @page 定义的尺寸
    /// </summary>
    public bool PreferCssPageSize { get; set; }

    /// <summary>
    ///     是否显示页眉页脚
    /// </summary>
    public bool DisplayHeaderFooter { get; set; }

    /// <summary>
    ///     页眉 HTML 模板
    /// </summary>
    public string HeaderTemplate { get; set; }

    /// <summary>
    ///     页脚 HTML 模板
    /// </summary>
    public string FooterTemplate { get; set; }

    /// <summary>
    ///     页码范围，如 1-3 / 1,3,5，空值输出全部
    /// </summary>
    public string PageRanges { get; set; }

    /// <summary>
    ///     上边距，如 10mm / 0.5in / 10px
    /// </summary>
    public string MarginTop { get; set; } = "0";

    /// <summary>
    ///     右边距
    /// </summary>
    public string MarginRight { get; set; } = "0";

    /// <summary>
    ///     下边距
    /// </summary>
    public string MarginBottom { get; set; } = "0";

    /// <summary>
    ///     左边距
    /// </summary>
    public string MarginLeft { get; set; } = "0";

    /// <summary>
    ///     内容加载完成判定：Load（默认）/ DOMContentLoaded / NetworkIdle / Commit
    /// </summary>
    public string WaitUntil { get; set; } = "Load";

    /// <summary>
    ///     在 WaitUntil 之后是否再等待网络空闲
    /// </summary>
    public bool WaitForNetworkIdle { get; set; }
}