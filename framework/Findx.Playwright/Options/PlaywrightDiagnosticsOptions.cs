using System;

namespace Findx.Playwright.Options;

/// <summary>
///     诊断配置
/// </summary>
public class PlaywrightDiagnosticsOptions
{
    /// <summary>
    ///     是否将页面 console 输出写入日志
    /// </summary>
    public bool LogConsoleMessages { get; set; }

    /// <summary>
    ///     是否将失败的网络请求写入日志
    /// </summary>
    public bool LogFailedRequests { get; set; }

    /// <summary>
    ///     日志 URL 脱敏回调；为空时使用默认查询参数脱敏（掩码 token / password / sign 等敏感字段值）
    /// </summary>
    public Func<string, string> UrlRedactor { get; set; }

    /// <summary>
    ///     控制台日志脱敏回调，输出前对 message.Text 做处理；为空不处理
    /// </summary>
    public Func<string, string> ConsoleRedactor { get; set; }
}