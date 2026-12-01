using System.Threading.Tasks;
using Findx.DependencyInjection;

namespace Findx.Locks;

/// <summary>
///     进程内锁：按资源键共享 <see cref="SemaphoreSlim" />，释放方直接唤醒等待方，不做轮询
///     <para>
///         仅对单进程有效，多副本部署时同一资源仍可能被并发获取；跨进程请使用 Redis 锁或数据库层面的约束/锁。
///     </para>
/// </summary>
public class LocalLock : ILock, IServiceNameAware
{
    /// <summary>
    ///     单个资源键的信号量与引用计数
    /// </summary>
    private sealed class Entry
    {
        public readonly SemaphoreSlim Gate = new(1, 1);
        public readonly object Sync = new();
        public int Refs;
        public string Owner;
    }

    private readonly object _sync = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>
    ///     服务名称
    /// </summary>
    public string Name => "LocalLock";

    /// <summary>
    ///     尝试获取锁，不等待
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="leaseTime">租约时长（进程内锁不使用，仅为接口兼容）</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>未抢到时返回 null</returns>
    public Task<RLock> TryAcquireAsync(string resource, TimeSpan? leaseTime = null, CancellationToken cancellationToken = default)
    {
        return AcquireAsync(resource, new LockOptions
        {
            LeaseTime = leaseTime ?? TimeSpan.FromSeconds(30),
            WaitTimeout = TimeSpan.Zero
        }, cancellationToken);
    }

    /// <summary>
    ///     按选项获取锁：等待上限由 <see cref="LockOptions.WaitTimeout" /> 决定，到时返回 null
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="options">获取选项</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>超时未抢到时返回 null</returns>
    public async Task<RLock> AcquireAsync(string resource, LockOptions options, CancellationToken cancellationToken = default)
    {
        if (options == null) throw new ArgumentNullException(nameof(options));
        options.Validate();

        var lockId = Guid.NewGuid().ToString();
        var entry = Rent(resource);

        var gotLock = false;
        try
        {
            //  WaitAsync(TimeSpan) 有界等待：释放方 Release 时立即唤醒，不会无限挂住
            gotLock = await entry.Gate.WaitAsync(options.WaitTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            Return(resource, entry);
            throw;
        }

        if (!gotLock)
        {
            Return(resource, entry);
            return null;
        }

        lock (entry.Sync)
        {
            entry.Owner = lockId;
        }

        //  进程内锁没有租约，不需要续期
        return new RLock(resource, lockId, this, options.LeaseTime);
    }

    /// <summary>
    ///     释放锁：仅持有者可释放，重复释放不产生副作用
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="cancellationToken">取消标记</param>
    public Task ReleaseAsync(string resource, string lockId, CancellationToken cancellationToken = default)
    {
        Entry entry;
        lock (_sync)
        {
            _entries.TryGetValue(resource, out entry);
        }

        if (entry == null) return Task.CompletedTask;

        var released = false;
        lock (entry.Sync)
        {
            if (entry.Owner == lockId)
            {
                entry.Owner = null;
                released = true;
            }
        }

        if (!released) return Task.CompletedTask;

        //  先释放信号量唤醒等待者，再归还持有者的引用计数
        entry.Gate.Release();
        Return(resource, entry);

        return Task.CompletedTask;
    }

    /// <summary>
    ///     续期：进程内锁没有 TTL，只校验当前调用方是否仍持有
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="timeUntilExpires">续期时长（不使用）</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>是否仍持有</returns>
    public Task<bool> RenewAsync(string resource, string lockId, TimeSpan timeUntilExpires, CancellationToken cancellationToken = default)
    {
        Entry entry;
        lock (_sync)
        {
            _entries.TryGetValue(resource, out entry);
        }

        if (entry == null) return Task.FromResult(false);

        lock (entry.Sync)
        {
            return Task.FromResult(entry.Owner == lockId);
        }
    }

    /// <summary>
    ///     租用资源条目，引用计数 +1
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <returns>条目</returns>
    private Entry Rent(string resource)
    {
        lock (_sync)
        {
            if (!_entries.TryGetValue(resource, out var entry))
            {
                entry = new Entry();
                _entries[resource] = entry;
            }

            entry.Refs++;
            return entry;
        }
    }

    /// <summary>
    ///     归还引用计数；持有者与等待者全部退出后移除条目并释放信号量
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="entry">条目</param>
    private void Return(string resource, Entry entry)
    {
        lock (_sync)
        {
            if (!_entries.TryGetValue(resource, out var current) || !ReferenceEquals(current, entry)) return;

            entry.Refs--;
            if (entry.Refs > 0) return;

            _entries.Remove(resource);
            entry.Gate.Dispose();
        }
    }
}
