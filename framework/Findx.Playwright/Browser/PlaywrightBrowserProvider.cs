using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Models;
using Findx.Playwright.Options;
using Findx.Playwright.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace Findx.Playwright.Browser;

/// <summary>
///     Playwright 浏览器提供者：单例持有浏览器池，惰性启动，断连后自动重建
/// </summary>
public class PlaywrightBrowserProvider : IPlaywrightBrowserProvider, IAsyncDisposable, IDisposable
{
    private readonly IOptionsMonitor<PlaywrightOptions> _optionsMonitor;
    private readonly ILogger<PlaywrightBrowserProvider> _logger;
    private readonly PlaywrightTelemetry _telemetry;
    private readonly IPlaywrightSecretResolver _secretResolver;
    private readonly SemaphoreSlim _playwrightLock = new(1, 1);
    private readonly BrowserSlot[] _slots;

    private IPlaywright _playwright;
    private int _cursor = -1;
    private bool _disposed;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="optionsMonitor"></param>
    /// <param name="logger"></param>
    /// <param name="telemetry"></param>
    /// <param name="secretResolver"></param>
    public PlaywrightBrowserProvider(IOptionsMonitor<PlaywrightOptions> optionsMonitor, ILogger<PlaywrightBrowserProvider> logger = null, PlaywrightTelemetry telemetry = null, IPlaywrightSecretResolver secretResolver = null)
    {
        _optionsMonitor = optionsMonitor;
        _logger = logger;
        _telemetry = telemetry;
        _secretResolver = secretResolver ?? new PlaywrightDefaultSecretResolver();

        var poolSize = optionsMonitor.CurrentValue.BrowserPoolSize;
        if (poolSize <= 0)
            poolSize = 1;
        _slots = new BrowserSlot[poolSize];
        for (var i = 0; i < poolSize; i++)
            _slots[i] = new BrowserSlot(i);
    }

    /// <summary>
    ///     浏览器池大小
    /// </summary>
    public int PoolSize => _slots.Length;

    /// <summary>
    ///     是否有已启动且处于连接状态的浏览器
    /// </summary>
    public bool IsLaunched
    {
        get
        {
            foreach (var slot in _slots)
            {
                if (slot.Browser?.IsConnected == true)
                    return true;
            }
            return false;
        }
    }

    /// <summary>
    ///     获取共享浏览器实例（按池轮询），首次调用时惰性启动
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<IBrowser> GetBrowserAsync(CancellationToken cancellationToken = default)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(PlaywrightBrowserProvider));

        var slot = NextSlot();
        var browser = slot.Browser;
        if (browser != null && browser.IsConnected)
            return browser;

        await slot.InitLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(PlaywrightBrowserProvider));

            if (slot.Browser != null && slot.Browser.IsConnected)
                return slot.Browser;

            var isRelaunch = slot.LaunchedOnce;
            await CloseSlotAsync(slot).ConfigureAwait(false);

            slot.Rebuilding = isRelaunch;
            try
            {
                var options = _optionsMonitor.CurrentValue;
                var browserType = ResolveBrowserType(options.BrowserType);
                var playwright = await GetPlaywrightAsync(cancellationToken).ConfigureAwait(false);
                slot.Browser = await LaunchAsync(playwright, browserType, options).ConfigureAwait(false);
                slot.Browser.Disconnected += (_, _) => OnBrowserDisconnected(slot);
                slot.LaunchedOnce = true;

                _telemetry?.RecordBrowserLaunch();
                _logger?.LogInformation("Playwright browser launched: slot={Slot}, BrowserType={BrowserType}, Headless={Headless}", slot.Index, options.BrowserType, options.Headless);
                return slot.Browser;
            }
            finally
            {
                slot.Rebuilding = false;
            }
        }
        finally
        {
            slot.InitLock.Release();
        }
    }

    /// <summary>
    ///     获取浏览器池健康状态
    /// </summary>
    /// <returns></returns>
    public PlaywrightHealthResult GetHealth()
    {
        var connected = 0;
        var disconnected = 0;
        var rebuilding = 0;
        foreach (var slot in _slots)
        {
            if (slot.Rebuilding)
                rebuilding++;

            var browser = slot.Browser;
            if (browser == null)
                continue;

            if (browser.IsConnected)
                connected++;
            else
                disconnected++;
        }

        PlaywrightHealthStatus status;
        if (rebuilding > 0)
            status = PlaywrightHealthStatus.Rebuilding;
        else if (disconnected > 0)
            status = PlaywrightHealthStatus.PartiallyDisconnected;
        else if (connected == 0)
            status = PlaywrightHealthStatus.NotStarted;
        else
            status = PlaywrightHealthStatus.Healthy;

        return new PlaywrightHealthResult
        {
            Status = status,
            Healthy = status == PlaywrightHealthStatus.Healthy || status == PlaywrightHealthStatus.NotStarted,
            PoolSize = _slots.Length,
            ConnectedCount = connected,
            Description = status switch
            {
                PlaywrightHealthStatus.NotStarted => $"not started 0/{_slots.Length}",
                PlaywrightHealthStatus.Healthy => $"connected {connected}/{_slots.Length}",
                PlaywrightHealthStatus.Rebuilding => $"rebuilding {rebuilding}, connected {connected}/{_slots.Length}",
                _ => $"connected {connected}/{_slots.Length}, disconnected {disconnected} pending rebuild"
            }
        };
    }

    /// <summary>
    ///     重置浏览器池实例，下次获取时重新启动
    /// </summary>
    /// <returns></returns>
    public async Task ResetAsync()
    {
        foreach (var slot in _slots)
        {
            await slot.InitLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await CloseSlotAsync(slot).ConfigureAwait(false);
            }
            finally
            {
                slot.InitLock.Release();
            }
        }

        await _playwrightLock.WaitAsync().ConfigureAwait(false);
        try
        {
            _playwright?.Dispose();
            _playwright = null;
        }
        finally
        {
            _playwrightLock.Release();
        }
    }

    private BrowserSlot NextSlot()
    {
        var index = (int)((uint)Interlocked.Increment(ref _cursor) % (uint)_slots.Length);
        return _slots[index];
    }

    private async Task<IPlaywright> GetPlaywrightAsync(CancellationToken cancellationToken)
    {
        if (_playwright != null)
            return _playwright;

        await _playwrightLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _playwright ??= await Microsoft.Playwright.Playwright.CreateAsync().ConfigureAwait(false);
            return _playwright;
        }
        finally
        {
            _playwrightLock.Release();
        }
    }

    private async Task<IBrowser> LaunchAsync(IPlaywright playwright, string browserType, PlaywrightOptions options)
    {
        var launchOptions = new BrowserTypeLaunchOptions
        {
            Headless = options.Headless,
            Timeout = options.LaunchTimeoutMs > 0 ? options.LaunchTimeoutMs : null,
            Args = options.Args
        };

        if (!string.IsNullOrWhiteSpace(options.ExecutablePath))
            launchOptions.ExecutablePath = options.ExecutablePath;

        if (!string.IsNullOrWhiteSpace(options.Channel))
            launchOptions.Channel = options.Channel;

        if (options.Proxy != null && !string.IsNullOrWhiteSpace(options.Proxy.Server))
        {
            launchOptions.Proxy = new Proxy
            {
                Server = options.Proxy.Server,
                Bypass = options.Proxy.Bypass,
                Username = ResolveSecret(options.Proxy.Username),
                Password = ResolveSecret(options.Proxy.Password)
            };
        }

        return browserType.ToLowerInvariant() switch
        {
            "chromium" or "chrome" => await playwright.Chromium.LaunchAsync(launchOptions).ConfigureAwait(false),
            "firefox" => await playwright.Firefox.LaunchAsync(launchOptions).ConfigureAwait(false),
            "webkit" => await playwright.Webkit.LaunchAsync(launchOptions).ConfigureAwait(false),
            _ => throw new InvalidOperationException($"不支持的 Playwright 浏览器类型：{options.BrowserType}，可选值 Chromium / Firefox / Webkit")
        };
    }

    private static string ResolveBrowserType(string browserType)
    {
        var value = string.IsNullOrWhiteSpace(browserType) ? "Chromium" : browserType.Trim();
        var lower = value.ToLowerInvariant();
        if (lower is not ("chromium" or "chrome" or "firefox" or "webkit"))
            throw new InvalidOperationException($"不支持的 Playwright 浏览器类型：{browserType}，可选值 Chromium / Firefox / Webkit");
        return value;
    }

    private void OnBrowserDisconnected(BrowserSlot slot)
    {
        _telemetry?.RecordBrowserDisconnected(slot.Index);
        _logger?.LogWarning("Playwright browser disconnected: slot={Slot}, it will be relaunched on next request", slot.Index);
    }

    private string ResolveSecret(string value)
    {
        return string.IsNullOrEmpty(value) ? value : _secretResolver.Resolve(value);
    }

    private async Task CloseSlotAsync(BrowserSlot slot)
    {
        var browser = slot.Browser;
        if (browser == null)
            return;

        slot.Browser = null;

        var timeout = _optionsMonitor.CurrentValue.CloseTimeoutMs > 0 ? _optionsMonitor.CurrentValue.CloseTimeoutMs : 5000;
        try
        {
            var closeTask = browser.CloseAsync();
            _ = closeTask.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            await closeTask.WaitAsync(TimeSpan.FromMilliseconds(timeout)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _logger?.LogWarning("Close Playwright browser timed out after {TimeoutMs}ms, slot={Slot}", timeout, slot.Index);
        }
        catch (Exception ex)
        {
            // 浏览器可能已断连，忽略关闭异常
            _logger?.LogDebug(ex, "Close Playwright browser failed, slot={Slot}", slot.Index);
        }
    }

    /// <summary>
    ///     释放浏览器池与 Playwright 实例
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;

        foreach (var slot in _slots)
        {
            await slot.InitLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await CloseSlotAsync(slot).ConfigureAwait(false);
            }
            finally
            {
                slot.InitLock.Release();
            }
        }

        await _playwrightLock.WaitAsync().ConfigureAwait(false);
        try
        {
            _playwright?.Dispose();
            _playwright = null;
        }
        finally
        {
            _playwrightLock.Release();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    ///     释放浏览器池与 Playwright 实例
    /// </summary>
    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private sealed class BrowserSlot
    {
        public BrowserSlot(int index)
        {
            Index = index;
        }

        public int Index { get; }

        public SemaphoreSlim InitLock { get; } = new(1, 1);

        public IBrowser Browser { get; set; }

        public bool LaunchedOnce { get; set; }

        public volatile bool Rebuilding;
    }
}