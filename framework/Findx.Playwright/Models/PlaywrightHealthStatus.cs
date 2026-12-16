namespace Findx.Playwright.Models;

/// <summary>
///     浏览器池健康状态
/// </summary>
public enum PlaywrightHealthStatus
{
    /// <summary>
    ///     尚未启动
    /// </summary>
    NotStarted = 0,

    /// <summary>
    ///     正常
    /// </summary>
    Healthy = 1,

    /// <summary>
    ///     部分断连
    /// </summary>
    PartiallyDisconnected = 2,

    /// <summary>
    ///     正在重建
    /// </summary>
    Rebuilding = 3
}
