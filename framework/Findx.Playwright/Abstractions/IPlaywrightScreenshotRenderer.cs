using System.IO;
using System.Threading.Tasks;
using System.Threading;
using Findx.Playwright.Options;

namespace Findx.Playwright.Abstractions;

/// <summary>
///     Playwright 截图渲染器：支持 HTML / URL 转 PNG / JPEG，整页或元素截图
/// </summary>
public interface IPlaywrightScreenshotRenderer
{
    /// <summary>
    ///     HTML 字符串渲染为图片
    /// </summary>
    Task<byte[]> RenderHtmlAsync(string htmlString, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     HTML 字符串渲染为图片并原子写入目标文件
    /// </summary>
    Task RenderHtmlToFileAsync(string htmlString, string outputPath, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     URL 渲染为图片
    /// </summary>
    Task<byte[]> RenderUrlAsync(string url, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     URL 渲染为图片并原子写入目标文件
    /// </summary>
    Task RenderUrlToFileAsync(string url, string outputPath, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     HTML 字符串渲染为图片并写入目标流
    /// </summary>
    Task RenderHtmlToStreamAsync(string htmlString, Stream destination, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     URL 渲染为图片并写入目标流
    /// </summary>
    Task RenderUrlToStreamAsync(string url, Stream destination, PlaywrightScreenshotOptions options = null, CancellationToken cancellationToken = default);
}
