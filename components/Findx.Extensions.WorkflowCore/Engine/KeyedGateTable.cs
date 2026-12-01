namespace Findx.Extensions.WorkflowCore.Engine;

/// <summary>
///     按业务键共享的进程内串行锁（基础设施工具，与 Controller 无关，宿主可复用）：带引用计数，持有/等待归零后立即从字典移除，避免锁对象随单据累积
///     <para>仅对单进程有效。多副本部署时同一单据仍可能被并发发起，
///     真正的幂等保障应由数据库唯一约束或分布式锁提供，本表只是把单机并发收敛掉</para>
/// </summary>
public static class KeyedGateTable
{
    /// <summary>
    ///     单个业务键的锁与引用计数
    /// </summary>
    private sealed class Entry
    {
        public SemaphoreSlim Gate;
        public int Refs;
    }

    private static readonly object Sync = new();
    private static readonly Dictionary<string, Entry> Gates = new();

    /// <summary>
    ///     获取（或创建）业务键的锁，引用计数 +1
    /// </summary>
    /// <param name="key"></param>
    /// <returns></returns>
    public static SemaphoreSlim Acquire(string key)
    {
        lock (Sync)
        {
            if (!Gates.TryGetValue(key, out var entry))
            {
                entry = new Entry { Gate = new SemaphoreSlim(1, 1) };
                Gates[key] = entry;
            }
            entry.Refs++;
            return entry.Gate;
        }
    }

    /// <summary>
    ///     释放锁并把引用计数 -1，计数归零即移除条目
    /// </summary>
    /// <param name="key"></param>
    /// <param name="gate"></param>
    public static void Release(string key, SemaphoreSlim gate)
    {
        gate.Release();
        lock (Sync) ReleaseRef(key, gate);
    }

    /// <summary>
    ///     未取到锁（超时/取消）时只归还引用计数，不释放信号量
    /// </summary>
    /// <param name="key"></param>
    /// <param name="gate"></param>
    public static void Cancel(string key, SemaphoreSlim gate)
    {
        lock (Sync) ReleaseRef(key, gate);
    }

    /// <summary>
    ///     释放引用
    /// </summary>
    /// <param name="key"></param>
    /// <param name="gate"></param>
    private static void ReleaseRef(string key, SemaphoreSlim gate)
    {
        if (!Gates.TryGetValue(key, out var entry) || !ReferenceEquals(entry.Gate, gate)) return;
        entry.Refs--;
        if (entry.Refs <= 0) Gates.Remove(key);
    }
}
