using Findx.Playwright.Models;

namespace Findx.Playwright.Options;

/// <summary>
///     Playwright 组件配置
/// </summary>
public class PlaywrightOptions
{
    /// <summary>
    ///     配置节名称
    /// </summary>
    public const string SectionName = "Findx:Playwright";

    /// <summary>
    ///     浏览器引擎：Chromium（默认）/ Firefox / Webkit
    /// </summary>
    public string BrowserType { get; set; } = "Chromium";

    /// <summary>
    ///     是否无头模式。生成 PDF 时仅支持无头 Chromium
    /// </summary>
    public bool Headless { get; set; } = true;

    /// <summary>
    ///     浏览器可执行文件路径，为空时使用 Playwright 自带浏览器
    /// </summary>
    public string ExecutablePath { get; set; }

    /// <summary>
    ///     浏览器渠道（如 chrome / msedge），与 ExecutablePath 二选一
    /// </summary>
    public string Channel { get; set; }

    /// <summary>
    ///     浏览器启动参数
    /// </summary>
    public string[] Args { get; set; }

    /// <summary>
    ///     浏览器启动超时时间（毫秒）
    /// </summary>
    public int LaunchTimeoutMs { get; set; } = 30000;

    /// <summary>
    ///     页面加载、截图、PDF 生成的默认超时时间（毫秒）
    /// </summary>
    public int DefaultTimeoutMs { get; set; } = 30000;

    /// <summary>
    ///     全局最大并发页面数，通过信号量限制同时打开并执行的页面数量
    /// </summary>
    public int MaxConcurrency { get; set; } = 2;

    /// <summary>
    ///     浏览器池大小，进程内维护的浏览器实例数量（默认 1）
    /// </summary>
    public int BrowserPoolSize { get; set; } = 1;

    /// <summary>
    ///     应用启动时是否在后台预启动浏览器，降低首个请求的冷启动延迟（默认 false）
    /// </summary>
    public bool PreLaunch { get; set; }

    /// <summary>
    ///     全局忽略 HTTPS 证书错误开关（已废弃且默认 false；为满足来源级例外要求，该全局开关不再启用忽略，请使用 IgnoreHTTPSErrorsHosts）
    /// </summary>
    public bool IgnoreHTTPSErrors { get; set; }

    /// <summary>
    ///     来源级 HTTPS 证书忽略例外主机列表（精确主机、host:port 或 *.example.com 通配；仅显式配置的主机生效并记录审计）
    /// </summary>
    public string[] IgnoreHTTPSErrorsHosts { get; set; }

    /// <summary>
    ///     HTTPS 证书忽略例外审计回调（用于审计与回滚追踪）
    /// </summary>
    public System.Action<PlaywrightHttpsExceptionAudit> HttpsExceptionAudit { get; set; }

    /// <summary>
    ///     浏览器/上下文关闭超时时间（毫秒），默认 5000
    /// </summary>
    public int CloseTimeoutMs { get; set; } = 5000;

    /// <summary>
    ///     默认视口宽度
    /// </summary>
    public int ViewportWidth { get; set; } = 1280;

    /// <summary>
    ///     默认视口高度
    /// </summary>
    public int ViewportHeight { get; set; } = 720;

    /// <summary>
    ///     默认 User-Agent，为空使用浏览器默认值
    /// </summary>
    public string UserAgent { get; set; }

    /// <summary>
    ///     默认语言区域，如 zh-CN
    /// </summary>
    public string Locale { get; set; }

    /// <summary>
    ///     默认时区，如 Asia/Shanghai
    /// </summary>
    public string TimezoneId { get; set; }

    /// <summary>
    ///     浏览器代理配置
    /// </summary>
    public PlaywrightProxyOptions Proxy { get; set; }

    /// <summary>
    ///     PDF 输出配置
    /// </summary>
    public PlaywrightPdfOptions Pdf { get; set; } = new();

    /// <summary>
    ///     诊断配置
    /// </summary>
    public PlaywrightDiagnosticsOptions Diagnostics { get; set; } = new();
}