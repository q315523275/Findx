using System.Collections.Generic;

namespace Findx.Playwright.Models;

/// <summary>
///     列表提取结果
/// </summary>
public class PlaywrightListResult
{
    /// <summary>
    ///     行容器选择器
    /// </summary>
    public string RowSelector { get; set; }

    /// <summary>
    ///     行记录集合（按 DOM 顺序）
    /// </summary>
    public IReadOnlyList<PlaywrightListItem> Items { get; set; } = new List<PlaywrightListItem>();

    /// <summary>
    ///     行数
    /// </summary>
    public int Count => Items?.Count ?? 0;
}

/// <summary>
///     列表单行提取结果
/// </summary>
public class PlaywrightListItem
{
    /// <summary>
    ///     行索引（从 0 开始，按 DOM 顺序）
    /// </summary>
    public int Index { get; set; }

    /// <summary>
    ///     整行文本（IncludeRowText=true 时）
    /// </summary>
    public string Text { get; set; }

    /// <summary>
    ///     整行 HTML（IncludeRowHtml=true 时）
    /// </summary>
    public string Html { get; set; }

    /// <summary>
    ///     字段值（字段名 → 值；失败为 null）
    /// </summary>
    public Dictionary<string, string> Fields { get; set; } = new();

    /// <summary>
    ///     字段结构化读取结果（字段名 → 结果）
    /// </summary>
    public Dictionary<string, PlaywrightSelectorReadResult> FieldResults { get; set; } = new();

    /// <summary>
    ///     行内警告（非必填字段失败等）
    /// </summary>
    public List<PlaywrightScrapeWarning> Warnings { get; set; } = new();
}
