using System.Collections.Generic;

namespace Findx.Playwright.Options;

/// <summary>
///     列表行字段提取类型
/// </summary>
public enum PlaywrightFieldKind
{
    /// <summary>
    ///     innerText（默认）
    /// </summary>
    Text = 0,

    /// <summary>
    ///     textContent
    /// </summary>
    TextContent = 1,

    /// <summary>
    ///     innerHTML
    /// </summary>
    Html = 2,

    /// <summary>
    ///     元素属性（配合 AttributeName）
    /// </summary>
    Attribute = 3
}

/// <summary>
///     列表行内字段提取配置
/// </summary>
public class PlaywrightFieldOptions
{
    /// <summary>
    ///     字段名称（必填）
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     字段选择器（相对于行容器）；为空表示行容器自身
    /// </summary>
    public string Selector { get; set; }

    /// <summary>
    ///     提取类型，默认 Text
    /// </summary>
    public PlaywrightFieldKind Kind { get; set; } = PlaywrightFieldKind.Text;

    /// <summary>
    ///     属性名（Kind=Attribute 时使用，如 href / data-id）
    /// </summary>
    public string AttributeName { get; set; }

    /// <summary>
    ///     是否必填；必填字段失败时整体抓取失败
    /// </summary>
    public bool Required { get; set; }
}

/// <summary>
///     列表提取配置：行容器 + 行内字段（支持嵌套）
/// </summary>
public class PlaywrightListOptions
{
    /// <summary>
    ///     行容器选择器
    /// </summary>
    public string RowSelector { get; set; }

    /// <summary>
    ///     行内字段列表
    /// </summary>
    public List<PlaywrightFieldOptions> Fields { get; set; } = new();

    /// <summary>
    ///     是否提取每行整行文本（默认 true）
    /// </summary>
    public bool IncludeRowText { get; set; } = true;

    /// <summary>
    ///     是否提取每行整行 HTML（默认 false）
    /// </summary>
    public bool IncludeRowHtml { get; set; }
}
