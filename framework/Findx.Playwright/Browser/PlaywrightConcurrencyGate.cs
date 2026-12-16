using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Options;
using Microsoft.Extensions.Options;

namespace Findx.Playwright.Browser;

/// <summary>
///     全局并发闸门：通过信号量限制所有页面操作的并发数量
/// </summary>
public sealed class PlaywrightConcurrencyGate : IDisposable
{
    private readonly SemaphoreSlim _semaphore;
    private int _activeCount;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="optionsMonitor"></param>
    public PlaywrightConcurrencyGate(IOptionsMonitor<PlaywrightOptions> optionsMonitor)
    {
        var maxConcurrency = optionsMonitor.CurrentValue.MaxConcurrency;
        if (maxConcurrency <= 0)
            maxConcurrency = 1;
        MaxConcurrency = maxConcurrency;
        _semaphore = new SemaphoreSlim(maxConcurrency, maxConcurrency);
    }

    /// <summary>
    ///     最大并发数
    /// </summary>
    public int MaxConcurrency { get; }

    /// <summary>
    ///     当前已占用并发数
    /// </summary>
    public int ActiveCount => Volatile.Read(ref _activeCount);

    /// <summary>
    ///     等待获取并发名额，释放返回值即归还名额
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<IAsyncDisposable> AcquireAsync(CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        Interlocked.Increment(ref _activeCount);
        return new Lease(this);
    }

    /// <summary>
    ///     释放信号量
    /// </summary>
    public void Dispose()
    {
        _semaphore.Dispose();
    }

    private sealed class Lease : IAsyncDisposable
    {
        private PlaywrightConcurrencyGate _gate;

        public Lease(PlaywrightConcurrencyGate gate)
        {
            _gate = gate;
        }

        public ValueTask DisposeAsync()
        {
            var gate = Interlocked.Exchange(ref _gate, null);
            if (gate != null)
            {
                Interlocked.Decrement(ref gate._activeCount);
                gate._semaphore.Release();
            }
            return ValueTask.CompletedTask;
        }
    }
}