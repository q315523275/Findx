using System;
using Microsoft.Playwright;

namespace Findx.Playwright.Internal;

/// <summary>
///     Playwright 异常判定
/// </summary>
internal static class PlaywrightErrorHelper
{
    /// <summary>
    ///     判断异常是否为超时
    /// </summary>
    /// <param name="exception"></param>
    /// <returns></returns>
    public static bool IsTimeout(Exception exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            if (current is TimeoutException)
                return true;

            if (current is PlaywrightException && current.Message != null && current.Message.IndexOf("Timeout", StringComparison.OrdinalIgnoreCase) >= 0 && current.Message.IndexOf("exceeded", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }
}
