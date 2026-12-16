using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System;
using Findx.Playwright.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace Findx.Playwright.Scraping;

/// <summary>
///     请求拦截：按资源类型与 URL 通配模式阻断请求
/// </summary>
internal static class PlaywrightResourceBlocker
{
    /// <summary>
    ///     是否需要注册请求拦截
    /// </summary>
    /// <param name="options"></param>
    /// <returns></returns>
    public static bool HasRules(PlaywrightPageOptions options)
    {
        return (options.BlockResources != null && options.BlockResources.Length > 0) || (options.BlockUrlPatterns != null && options.BlockUrlPatterns.Length > 0);
    }

    /// <summary>
    ///     为上下文注册请求拦截
    /// </summary>
    /// <param name="context"></param>
    /// <param name="options"></param>
    /// <param name="logger"></param>
    /// <returns></returns>
    public static async Task ApplyAsync(IBrowserContext context, PlaywrightPageOptions options, ILogger logger = null, Action<Exception, string> onError = null)
    {
        if (!HasRules(options))
            return;

        var resourceTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (options.BlockResources != null)
        {
            foreach (var item in options.BlockResources)
            {
                if (!string.IsNullOrWhiteSpace(item))
                    resourceTypes.Add(item.Trim());
            }
        }

        var urlPatterns = new List<Regex>();
        if (options.BlockUrlPatterns != null)
        {
            foreach (var pattern in options.BlockUrlPatterns)
            {
                if (!string.IsNullOrWhiteSpace(pattern))
                    urlPatterns.Add(GlobToRegex(pattern.Trim()));
            }
        }

        await context.RouteAsync("**/*", async route =>
        {
            try
            {
                var request = route.Request;
                // 不阻断主文档，避免页面直接空白
                if (request.ResourceType != "document")
                {
                    if (resourceTypes.Contains(request.ResourceType ?? string.Empty))
                    {
                        await route.AbortAsync().ConfigureAwait(false);
                        return;
                    }

                    foreach (var regex in urlPatterns)
                    {
                        if (regex.IsMatch(request.Url))
                        {
                            await route.AbortAsync().ConfigureAwait(false);
                            return;
                        }
                    }
                }

                await route.ContinueAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                var url = string.Empty;
                try { url = route.Request?.Url; } catch { }
                logger?.LogWarning(ex, "Playwright route handling failed");
                onError?.Invoke(ex, url);
            }
        }).ConfigureAwait(false);
    }

    private static Regex GlobToRegex(string pattern)
    {
        var escaped = Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".");
        return new Regex("^" + escaped + "$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }
}