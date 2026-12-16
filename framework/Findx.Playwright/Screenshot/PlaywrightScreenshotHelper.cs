using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Options;
using Microsoft.Playwright;

namespace Findx.Playwright.Screenshot;

/// <summary>
///     截图参数校验与执行
/// </summary>
internal static class PlaywrightScreenshotHelper
{
    /// <summary>
    ///     解析截图类型（png / jpeg），并校验表单参数
    /// </summary>
    /// <param name="options"></param>
    /// <param name="outputPath"></param>
    /// <returns></returns>
    public static string ResolveType(PlaywrightScreenshotOptions options, string outputPath = null)
    {
        var type = options?.Type;
        if (string.IsNullOrWhiteSpace(type) && !string.IsNullOrWhiteSpace(outputPath))
        {
            var ext = System.IO.Path.GetExtension(outputPath).ToLowerInvariant();
            type = ext switch
            {
                ".jpg" or ".jpeg" => "jpeg",
                ".png" => "png",
                _ => null
            };
        }

        type = string.IsNullOrWhiteSpace(type) ? "png" : type.Trim().ToLowerInvariant();
        if (type is not ("png" or "jpeg"))
            throw new InvalidOperationException($"不支持的截图类型：{options?.Type}，可选值 png / jpeg");

        if (options?.Quality != null)
        {
            if (type != "jpeg")
                throw new InvalidOperationException("Quality 仅在截图类型为 jpeg 时可用");
            if (options.Quality < 0 || options.Quality > 100)
                throw new InvalidOperationException("Quality 取值范围为 0 - 100");
        }

        return type;
    }

    /// <summary>
    ///     解析动画处理模式
    /// </summary>
    /// <param name="options"></param>
    /// <returns></returns>
    public static ScreenshotAnimations ResolveAnimations(PlaywrightScreenshotOptions options)
    {
        var value = options?.Animations;
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals("disabled", System.StringComparison.OrdinalIgnoreCase))
            return ScreenshotAnimations.Disabled;
        if (value.Trim().Equals("allow", System.StringComparison.OrdinalIgnoreCase))
            return ScreenshotAnimations.Allow;
        throw new InvalidOperationException($"不支持的 Animations 取值：{options.Animations}，可选值 disabled / allow");
    }

    /// <summary>
    ///     执行截图
    /// </summary>
    /// <param name="page"></param>
    /// <param name="options"></param>
    /// <param name="timeout"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public static async Task<byte[]> CaptureAsync(IPage page, PlaywrightScreenshotOptions options, int timeout, CancellationToken cancellationToken = default)
    {
        options ??= new PlaywrightScreenshotOptions();
        var type = ResolveType(options) == "jpeg" ? ScreenshotType.Jpeg : ScreenshotType.Png;
        var animations = ResolveAnimations(options);

        if (!string.IsNullOrWhiteSpace(options.Selector))
        {
            var locator = page.Locator(options.Selector).First;
            return await locator.ScreenshotAsync(new LocatorScreenshotOptions
            {
                Type = type,
                Quality = options.Quality,
                OmitBackground = options.OmitBackground,
                Animations = animations,
                Timeout = timeout
            }).ConfigureAwait(false);
        }

        return await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Type = type,
            Quality = options.Quality,
            FullPage = options.FullPage,
            OmitBackground = options.OmitBackground,
            Animations = animations,
            Timeout = timeout
        }).ConfigureAwait(false);
    }
}