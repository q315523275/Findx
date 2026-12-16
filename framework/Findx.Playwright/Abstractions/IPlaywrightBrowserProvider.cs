using System.Threading.Tasks;
using System.Threading;
using Findx.Playwright.Models;
using Microsoft.Playwright;

namespace Findx.Playwright.Abstractions;

/// <summary>
///     Playwright 浏览器提供者，单例持有浏览器池实例
/// </summary>
public interface IPlaywrightBrowserProvider
{
    /// <summary>
    ///     浏览器池大小
    /// </summary>
    int PoolSize { get; }

    /// <summary>
    ///     是否有已启动且处于连接状态的浏览器
    /// </summary>
    bool IsLaunched { get; }

    /// <summary>
    ///     获取共享浏览器实例（按池轮询），首次调用时惰性启动
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<IBrowser> GetBrowserAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     获取浏览器池健康状态
    /// </summary>
    /// <returns></returns>
    PlaywrightHealthResult GetHealth();

    /// <summary>
    ///     重置浏览器池实例，下次获取时重新启动
    /// </summary>
    /// <returns></returns>
    Task ResetAsync();
}