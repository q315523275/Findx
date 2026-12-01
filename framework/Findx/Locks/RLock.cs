using System.Threading.Tasks;
using Findx.DependencyInjection;
using Findx.Threading;
using Microsoft.Extensions.Logging.Abstractions;

namespace Findx.Locks;

/// <summary>
///     续期锁
///     <para>
///         自动续期失败会通过 <see cref="IsLost" /> 暴露：token 不匹配（锁已过期或被他人持有）立即判定丢失；
///         存储抖动等异常允许连续失败两次后判定丢失，给一次重试窗口。
///     </para>
/// </summary>
public class RLock : IAsyncDisposable
{
    /// <summary>
    ///     连续续期异常达到该次数后判定锁已丢失
    /// </summary>
    private const int LostAfterRenewFailures = 2;

    private readonly ILock _lock;

    private readonly ILogger<RLock> _logger;
    private readonly int _period;
    private readonly TimeSpan _timeUntilExpires;

    /// <summary>
    ///     释放状态：0 持有中、1 释放中、2 已释放
    /// </summary>
    private int _state;

    /// <summary>
    ///     连续续期异常次数，成功一次即清零
    /// </summary>
    private int _renewFailures;

    /// <summary>
    ///     是否已丢失：0 否、1 是
    /// </summary>
    private int _lost;

    private AsyncTimer _timer;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="resource"></param>
    /// <param name="lockId"></param>
    /// <param name="lock"></param>
    /// <param name="timeUntilExpires"></param>
    /// <param name="autoRenew"></param>
    /// <param name="period"></param>
    public RLock(string resource, string lockId, ILock @lock, TimeSpan timeUntilExpires, bool autoRenew = false, int period = 10000)
    {
        _lock = @lock;
        _period = period;
        _timeUntilExpires = timeUntilExpires;
        Renewal = autoRenew;

        Resource = resource;
        LockId = lockId;

        _logger = ResolveLogger();

        // 开启自动续期
        if (autoRenew) RunAutoRenew();
    }

    /// <summary>
    ///     解析日志器：容器尚未初始化（如单测、独立工具）时退化为 NullLogger，避免构造锁对象直接抛异常
    /// </summary>
    /// <returns>日志器</returns>
    private static ILogger<RLock> ResolveLogger()
    {
        try
        {
            return ServiceLocator.GetService<ILogger<RLock>>() ?? NullLogger<RLock>.Instance;
        }
        catch
        {
            return NullLogger<RLock>.Instance;
        }
    }

    /// <summary>
    ///     资源
    /// </summary>
    public string Resource { get; }

    /// <summary>
    ///     锁id
    /// </summary>
    public string LockId { get; }

    /// <summary>
    ///     续期次数
    /// </summary>
    public int RenewalCount { get; private set; }

    /// <summary>
    ///     是否续期
    /// </summary>
    public bool Renewal { get; }

    /// <summary>
    ///     锁是否已丢失；为 true 时不应再认为仍持有互斥权
    /// </summary>
    public bool IsLost => Volatile.Read(ref _lost) == 1;

    /// <summary>
    ///     释放类
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await ReleaseAsync();
    }

    /// <summary>
    ///     续期操作
    /// </summary>
    /// <param name="lockExtension">续期时长</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>是否仍持有并已成功续期</returns>
    public async Task<bool> RenewAsync(TimeSpan lockExtension, CancellationToken cancellationToken = default)
    {
        //  已释放或已判定丢失：不再发起续期
        if (Volatile.Read(ref _state) != 0 || IsLost) return false;

        try
        {
            var renewed = await _lock.RenewAsync(Resource, LockId, lockExtension, cancellationToken);

            //  token 不匹配 / 锁已不存在 = 确定丢失，立即停止按持有锁继续执行
            if (!renewed)
            {
                MarkLost(null, "token mismatch or lock expired");
                return false;
            }

            Interlocked.Exchange(ref _renewFailures, 0);
            RenewalCount++;
            _logger.LogDebug("the resource ({Resource}) lock is renewed {RenewalCount} times, and the current execution time is {Now}", Resource, RenewalCount, DateTime.Now);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            //  存储抖动允许重试一次：租约窗口内下一轮续期仍可能成功，连续失败才判定丢失
            var failures = Interlocked.Increment(ref _renewFailures);
            if (failures >= LostAfterRenewFailures)
            {
                MarkLost(exception, $"{failures} consecutive renew failures");
                return false;
            }

            _logger.LogWarning(exception, "the resource ({Resource}) lock renew failed {Failures} times, will retry", Resource, failures);
            return false;
        }
    }

    /// <summary>
    ///     释放锁
    /// </summary>
    /// <param name="cancellationToken">取消标记</param>
    public async Task ReleaseAsync(CancellationToken cancellationToken = default)
    {
        //  0 → 1 抢占释放权；重复释放或释放中直接返回，避免信号量被二次 Release
        if (Interlocked.CompareExchange(ref _state, 1, 0) != 0) return;

        try
        {
            //  先停续期定时器，再释放锁：避免释放后还有一次续期请求把已释放的锁重新写回去
            var timer = Interlocked.Exchange(ref _timer, null);
            timer?.Stop(cancellationToken);

            await _lock.ReleaseAsync(Resource, LockId, cancellationToken);
            Volatile.Write(ref _state, 2);
        }
        catch
        {
            //  释放失败恢复为持有中，允许调用方重试
            Volatile.Write(ref _state, 0);
            throw;
        }
    }

    /// <summary>
    ///     执行定期续期
    /// </summary>
    public void RunAutoRenew()
    {
        if (IsLost) return;

        var oldTimer = Interlocked.Exchange(ref _timer, null);
        oldTimer?.Stop();

        var timer = new AsyncTimer
        {
            Period = _period,
            Elapsed = Timer_Elapsed,
            RunOnStart = false
        };
        _timer = timer;
        timer.Start();
    }

    /// <summary>
    ///     定时续期方法
    ///     <para>不在回调内部停止定时器：AsyncTimer.Stop 会等待当前回调结束，在回调里调用会死锁。</para>
    /// </summary>
    /// <param name="timer">定时器</param>
    private async Task Timer_Elapsed(AsyncTimer timer)
    {
        try
        {
            await RenewAsync(_timeUntilExpires);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "the resource ({Resource}) lock renew callback failed", Resource);
        }
    }

    /// <summary>
    ///     标记锁已丢失（幂等）
    /// </summary>
    /// <param name="exception">导致丢失的异常，可为空</param>
    /// <param name="reason">原因</param>
    private void MarkLost(Exception exception, string reason)
    {
        if (Interlocked.Exchange(ref _lost, 1) == 1) return;

        _logger.LogWarning(exception, "the resource ({Resource}) lock is marked lost: {Reason}", Resource, reason);
    }
}
