using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Options;

namespace Findx.Playwright.Abstractions;

/// <summary>
///     Playwright 页面会话工厂：每次创建独立 BrowserContext，并受全局并发闸门与超时控制
/// </summary>
public interface IPlaywrightPageSessionFactory
{
    /// <summary>
    ///     创建页面会话，使用完毕后需调用 DisposeAsync 释放
    /// </summary>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<IPlaywrightPageSession> CreateAsync(PlaywrightPageOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     创建会话、执行操作并自动释放
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="action"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<T> ExecuteAsync<T>(Func<IPlaywrightPageSession, Task<T>> action, PlaywrightPageOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     创建会话、执行操作并自动释放（传入目标 URL/来源主机用于来源级 HTTPS 例外判定）
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="action"></param>
    /// <param name="options"></param>
    /// <param name="targetUrl"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<T> ExecuteAsync<T>(Func<IPlaywrightPageSession, Task<T>> action, PlaywrightPageOptions options, string targetUrl, CancellationToken cancellationToken = default);

    /// <summary>
    ///     创建会话、执行操作并自动释放
    /// </summary>
    /// <param name="action"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task ExecuteAsync(Func<IPlaywrightPageSession, Task> action, PlaywrightPageOptions options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     创建会话、执行操作并自动释放（传入目标 URL/来源主机用于来源级 HTTPS 例外判定）
    /// </summary>
    /// <param name="action"></param>
    /// <param name="options"></param>
    /// <param name="targetUrl"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task ExecuteAsync(Func<IPlaywrightPageSession, Task> action, PlaywrightPageOptions options, string targetUrl, CancellationToken cancellationToken = default);
}
