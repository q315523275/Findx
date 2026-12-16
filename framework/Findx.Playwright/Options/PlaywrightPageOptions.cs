using System.Collections.Generic;

namespace Findx.Playwright.Options;

/// <summary>
///     页面级通用请求选项：会话、PDF、截图、抓取共用
/// </summary>
public class PlaywrightPageOptions
{
    /// <summary>
    ///     本次操作超时时间（毫秒），为空使用配置 DefaultTimeoutMs
    /// </summary>
    public int? TimeoutMs { get; set; }

    /// <summary>
    ///     内容加载完成判定：Load（默认）/ DOMContentLoaded / NetworkIdle / Commit
    /// </summary>
    public string WaitUntil { get; set; }

    /// <summary>
    ///     加载后再等待指定选择器出现
    /// </summary>
    public string WaitSelector { get; set; }

    /// <summary>
    ///     加载后再等待网络空闲
    /// </summary>
    public bool WaitForNetworkIdle { get; set; }

    /// <summary>
    ///     显式等待目标业务响应（在开始导航前就开始监听，支持 URL 包含/谓词、状态码、资源类型、超时）
    /// </summary>
    public PlaywrightResponseWaitOptions WaitForResponse { get; set; }

    /// <summary>
    ///     StorageState 文件路径（登录态复用）
    /// </summary>
    public string StorageStatePath { get; set; }

    /// <summary>
    ///     StorageState JSON 内容（登录态复用），与 StorageStatePath 二选一
    /// </summary>
    public string StorageStateJson { get; set; }

    /// <summary>
    ///     需要拦截阻断的资源类型，如 image / font / media / stylesheet / script
    /// </summary>
    public string[] BlockResources { get; set; }

    /// <summary>
    ///     需要拦截阻断的 URL 通配模式，如 *.png / *analytics*
    /// </summary>
    public string[] BlockUrlPatterns { get; set; }

    /// <summary>
    ///     附加请求头
    /// </summary>
    public Dictionary<string, string> Headers { get; set; }

    /// <summary>
    ///     本次操作视口宽度，为空使用配置值
    /// </summary>
    public int? ViewportWidth { get; set; }

    /// <summary>
    ///     本次操作视口高度，为空使用配置值
    /// </summary>
    public int? ViewportHeight { get; set; }

    /// <summary>
    ///     User-Agent，为空使用配置值
    /// </summary>
    public string UserAgent { get; set; }

    /// <summary>
    ///     语言区域，为空使用配置值
    /// </summary>
    public string Locale { get; set; }

    /// <summary>
    ///     时区，为空使用配置值
    /// </summary>
    public string TimezoneId { get; set; }

    /// <summary>
    ///     是否忽略 HTTPS 证书错误：默认 false；仅显式 true 作为本次操作级例外（会审计）或主机命中 IgnoreHTTPSErrorsHosts 时生效
    /// </summary>
    public bool? IgnoreHTTPSErrors { get; set; }

    /// <summary>
    ///     本次操作的来源级 HTTPS 证书忽略例外主机列表（与全局 IgnoreHTTPSErrorsHosts 合并）
    /// </summary>
    public string[] IgnoreHTTPSErrorsHosts { get; set; }

    /// <summary>
    ///     基础 URL，用于解析页面内相对路径
    /// </summary>
    public string BaseUrl { get; set; }

    /// <summary>
    ///     是否启用 JavaScript，为空默认启用
    /// </summary>
    public bool? JavaScriptEnabled { get; set; }
}