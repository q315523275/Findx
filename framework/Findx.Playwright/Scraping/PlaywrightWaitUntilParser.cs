using System;
using Microsoft.Playwright;

namespace Findx.Playwright.Scraping;

/// <summary>
///     WaitUntil 字符串到 Playwright 枚举的解析
/// </summary>
internal static class PlaywrightWaitUntilParser
{
    /// <summary>
    ///     解析 WaitUntil，空值返回 Load
    /// </summary>
    /// <param name="waitUntil"></param>
    /// <returns></returns>
    public static WaitUntilState Parse(string waitUntil)
    {
        if (string.IsNullOrWhiteSpace(waitUntil))
            return WaitUntilState.Load;

        return waitUntil.Trim().ToLowerInvariant() switch
        {
            "load" => WaitUntilState.Load,
            "domcontentloaded" => WaitUntilState.DOMContentLoaded,
            "networkidle" => WaitUntilState.NetworkIdle,
            "commit" => WaitUntilState.Commit,
            _ => throw new InvalidOperationException($"不支持的 WaitUntil 取值：{waitUntil}，可选值 Load / DOMContentLoaded / NetworkIdle / Commit")
        };
    }
}