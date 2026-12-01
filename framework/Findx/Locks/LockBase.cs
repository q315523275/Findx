using System;
using System.Threading.Tasks;
using Findx.Utilities;

namespace Findx.Locks;

/// <summary>
///     锁基类
///     <para>
///         适用于「尝试一次 + 失败后按退避重试」的锁实现（Redis 等跨进程锁）。
///         进程内锁请使用 <see cref="LocalLock" />，它基于 <see cref="System.Threading.SemaphoreSlim" />，
///         由释放方直接唤醒等待方，不做轮询。
///     </para>
/// </summary>
public abstract class LockBase : ILock
{
    /// <summary>
    ///     首次重试间隔
    /// </summary>
    private static readonly TimeSpan InitialRetryInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>
    ///     尝试获取锁，不等待
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="leaseTime">租约时长，默认 30 秒</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>未抢到时返回 null</returns>
    public Task<RLock> TryAcquireAsync(string resource, TimeSpan? leaseTime = null, CancellationToken cancellationToken = default)
    {
        return AcquireAsync(resource, new LockOptions { LeaseTime = leaseTime ?? TimeSpan.FromSeconds(30), WaitTimeout = TimeSpan.Zero }, cancellationToken);
    }

    /// <summary>
    ///     按选项获取锁：租约与等待时长分离，失败后按指数退避 + 抖动重试
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="options">获取选项</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>超时未抢到时返回 null</returns>
    public async Task<RLock> AcquireAsync(string resource, LockOptions options, CancellationToken cancellationToken = default)
    {
        if (options == null) throw new ArgumentNullException(nameof(options));
        options.Validate();

        var leaseTime = options.LeaseTime;
        var waitTimeout = options.WaitTimeout;
        var lockId = GenerateNewLockId();

        //  WaitTimeout 为零时只尝试一次，不进入等待分支
        var deadline = DateTime.UtcNow + waitTimeout;
        var retryInterval = options.MaxRetryInterval < InitialRetryInterval ? options.MaxRetryInterval : InitialRetryInterval;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            bool gotLock;
            try
            {
                gotLock = await TryLockAsync(resource, lockId, leaseTime, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                //  底层存储抖动（Redis 超时等）按「未抢到」处理，继续按退避重试；
                //  不再静默吞掉整段等待结果，超时后统一返回 null
                gotLock = false;
            }

            if (gotLock)
                return CreateRLock(resource, lockId, leaseTime, options.AutoRenew);

            if (waitTimeout <= TimeSpan.Zero)
                return null;

            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
                return null;

            var sleep = retryInterval < remaining ? retryInterval : remaining;
            sleep = ApplyJitter(sleep);
            if (sleep > remaining) sleep = remaining;

            await Task.Delay(sleep, cancellationToken).ConfigureAwait(false);

            //  指数退避：10ms → 20ms → 40ms …… 封顶 MaxRetryInterval
            var nextInterval = retryInterval.TotalMilliseconds * 2;
            var maxInterval = options.MaxRetryInterval.TotalMilliseconds;
            retryInterval = TimeSpan.FromMilliseconds(Math.Min(nextInterval, maxInterval));
        }
    }

    /// <summary>
    ///     创建锁对象，续期间隔取租约的三分之一（限制在 100ms~30s）
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="leaseTime">租约时长</param>
    /// <param name="autoRenew">是否自动续期</param>
    /// <returns>锁对象</returns>
    private RLock CreateRLock(string resource, string lockId, TimeSpan leaseTime, bool autoRenew)
    {
        var period = (int)Math.Clamp(leaseTime.TotalMilliseconds / 3, 100, 30000);
        return new RLock(resource, lockId, this, leaseTime, autoRenew, period);
    }

    /// <summary>
    ///     给重试间隔加 ±20% 抖动，避免所有等待者同一时刻醒来形成惊群
    /// </summary>
    /// <param name="interval">原间隔</param>
    /// <returns>抖动后的间隔</returns>
    private static TimeSpan ApplyJitter(TimeSpan interval)
    {
        var factor = 0.8 + Random.Shared.NextDouble() * 0.4;
        var milliseconds = interval.TotalMilliseconds * factor;
        return milliseconds <= 0 ? TimeSpan.FromMilliseconds(1) : TimeSpan.FromMilliseconds(milliseconds);
    }

    /// <summary>
    ///     释放锁
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="cancellationToken">取消标记</param>
    public abstract Task ReleaseAsync(string resource, string lockId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     锁续期
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="timeUntilExpires">续期时长</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>是否仍持有并已成功续期</returns>
    public abstract Task<bool> RenewAsync(string resource, string lockId, TimeSpan timeUntilExpires, CancellationToken cancellationToken = default);

    /// <summary>
    ///     创建锁标识
    /// </summary>
    /// <returns>锁标识</returns>
    private static string GenerateNewLockId()
    {
        return SnowflakeIdUtility.Default().NextId().ToString();
    }

    /// <summary>
    ///     创建锁键值
    /// </summary>
    /// <param name="key">资源</param>
    /// <returns>锁键</returns>
    protected string GenerateNewLockKey(string key)
    {
        return $"lock:{key}";
    }

    /// <summary>
    ///     尝试获取锁
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="timeUntilExpires">租约时长</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>是否抢到</returns>
    protected abstract Task<bool> TryLockAsync(string resource, string lockId, TimeSpan timeUntilExpires, CancellationToken cancellationToken = default);
}
