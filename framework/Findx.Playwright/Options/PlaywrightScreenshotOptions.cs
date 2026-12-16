namespace Findx.Playwright.Options;

/// <summary>
///     截图选项
/// </summary>
public class PlaywrightScreenshotOptions : PlaywrightPageOptions
{
    /// <summary>
    ///     图片类型：png（默认）/ jpeg
    /// </summary>
    public string Type { get; set; }

    /// <summary>
    ///     JPEG 质量（0 - 100），仅 jpeg 有效
    /// </summary>
    public int? Quality { get; set; }

    /// <summary>
    ///     是否截取整页（可滚动区域全部内容）
    /// </summary>
    public bool FullPage { get; set; }

    /// <summary>
    ///     元素选择器，设置后仅截取该元素
    /// </summary>
    public string Selector { get; set; }

    /// <summary>
    ///     是否省略背景（生成透明背景图）
    /// </summary>
    public bool OmitBackground { get; set; }

    /// <summary>
    ///     动画处理：disabled（默认，停止动画并将有限动画快进到结束状态，输出稳定）/ allow
    /// </summary>
    public string Animations { get; set; } = "disabled";
}