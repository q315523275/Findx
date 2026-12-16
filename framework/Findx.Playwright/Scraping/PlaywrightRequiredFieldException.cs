using System.Collections.Generic;
using System.Linq;
using System;
using Findx.Playwright.Models;

namespace Findx.Playwright.Scraping;

/// <summary>
///     必填选择器/字段读取失败异常：阻止不完整数据进入下游映射
/// </summary>
public class PlaywrightRequiredFieldException : Exception
{
    /// <summary>
    ///     失败的字段读取结果集合
    /// </summary>
    public IReadOnlyList<PlaywrightSelectorReadResult> Failures { get; }

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="failures"></param>
    public PlaywrightRequiredFieldException(IEnumerable<PlaywrightSelectorReadResult> failures)
        : base(BuildMessage(failures))
    {
        Failures = failures?.ToList() ?? new List<PlaywrightSelectorReadResult>();
    }

    private static string BuildMessage(IEnumerable<PlaywrightSelectorReadResult> failures)
    {
        var list = failures?.ToList() ?? new List<PlaywrightSelectorReadResult>();
        var detail = string.Join("; ", list.Select(x => $"{x.Selector}[{x.ErrorCode ?? "ERROR"}]"));
        return $"必填字段读取失败：{detail}";
    }
}
