using System.IO;
using System.Threading.Tasks;
using System.Threading;
using Findx.Playwright.Options;

namespace Findx.Playwright.Abstractions;

/// <summary>
///     Playwright HTML / URL 转 PDF 渲染器
/// </summary>
public interface IPlaywrightPdfRenderer
{
    /// <summary>
    ///     HTML 字符串渲染为 PDF 二进制数据
    /// </summary>
    /// <param name="htmlString">HTML 内容</param>
    /// <param name="timeoutMs">本次渲染超时时间（毫秒），为空使用默认配置</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<byte[]> RenderAsync(string htmlString, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     HTML 字符串渲染为 PDF 并原子写入目标文件（先写临时文件再替换，避免半成品文件）
    /// </summary>
    /// <param name="htmlString">HTML 内容</param>
    /// <param name="outputPath">输出文件路径</param>
    /// <param name="timeoutMs">本次渲染超时时间（毫秒），为空使用默认配置</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task RenderToFileAsync(string htmlString, string outputPath, int? timeoutMs = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     HTML 字符串渲染为 PDF 二进制数据（完整选项）
    /// </summary>
    /// <param name="htmlString">HTML 内容</param>
    /// <param name="options">渲染选项：等待策略、登录态、请求拦截、超时、PDF 参数等</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<byte[]> RenderHtmlAsync(string htmlString, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     HTML 字符串渲染为 PDF 并原子写入目标文件（完整选项）
    /// </summary>
    /// <param name="htmlString">HTML 内容</param>
    /// <param name="outputPath">输出文件路径</param>
    /// <param name="options">渲染选项：等待策略、登录态、请求拦截、超时、PDF 参数等</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task RenderHtmlToFileAsync(string htmlString, string outputPath, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     URL 渲染为 PDF 二进制数据
    /// </summary>
    /// <param name="url">页面地址</param>
    /// <param name="options">渲染选项：等待选择器、网络空闲、登录态、请求拦截、超时、PDF 参数等</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<byte[]> RenderUrlAsync(string url, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     URL 渲染为 PDF 并原子写入目标文件
    /// </summary>
    /// <param name="url">页面地址</param>
    /// <param name="outputPath">输出文件路径</param>
    /// <param name="options">渲染选项：等待选择器、网络空闲、登录态、请求拦截、超时、PDF 参数等</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task RenderUrlToFileAsync(string url, string outputPath, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     HTML 字符串渲染为 PDF 并写入目标流
    /// </summary>
    /// <param name="htmlString">HTML 内容</param>
    /// <param name="destination">目标流（由调用方负责释放）</param>
    /// <param name="options">渲染选项</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task RenderHtmlToStreamAsync(string htmlString, Stream destination, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     URL 渲染为 PDF 并写入目标流
    /// </summary>
    /// <param name="url">页面地址</param>
    /// <param name="destination">目标流（由调用方负责释放）</param>
    /// <param name="options">渲染选项</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task RenderUrlToStreamAsync(string url, Stream destination, PlaywrightPdfRenderOptions options = null, CancellationToken cancellationToken = default);
}
