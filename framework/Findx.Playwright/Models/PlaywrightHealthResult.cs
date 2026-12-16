namespace Findx.Playwright.Models;

/// <summary>
///     浏览器健康状态
/// </summary>
public class PlaywrightHealthResult
{
    /// <summary>
    ///     状态：尚未启动 / 正常 / 部分断连 / 正在重建
    /// </summary>
    public PlaywrightHealthStatus Status { get; set; }

    /// <summary>
    ///     是否健康（尚未启动或正常时为 true，部分断连或重建中为 false）
    /// </summary>
    public bool Healthy { get; set; }

    /// <summary>
    ///     浏览器池大小
    /// </summary>
    public int PoolSize { get; set; }

    /// <summary>
    ///     已启动且连接正常的浏览器数量
    /// </summary>
    public int ConnectedCount { get; set; }

    /// <summary>
    ///     说明信息
    /// </summary>
    public string Description { get; set; }
}
