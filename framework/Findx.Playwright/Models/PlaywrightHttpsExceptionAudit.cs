namespace Findx.Playwright.Models;

/// <summary>
///     HTTPS 证书忽略例外审计事件
/// </summary>
public class PlaywrightHttpsExceptionAudit
{
    /// <summary>
    ///     目标主机（含端口）
    /// </summary>
    public string Host { get; set; }

    /// <summary>
    ///     操作类型（scrape / pdf / screenshot / session）
    /// </summary>
    public string Operation { get; set; }

    /// <summary>
    ///     命中的例外规则（主机通配规则或 PageOptions 显式覆盖）
    /// </summary>
    public string Rule { get; set; }

    /// <summary>
    ///     是否全局开关（GlobalSwitch=true 时记录为未生效的告警审计）
    /// </summary>
    public bool GlobalSwitch { get; set; }
}
