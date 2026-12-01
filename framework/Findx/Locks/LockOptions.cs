using System;

namespace Findx.Locks;

/// <summary>
///     获取锁的选项
///     <para>
///         把「租约时长」和「等待超时」拆开：原来的 <c>timeUntilExpires</c> 一个参数同时承担两件事，
///         想多等一会儿就只能把租约一起拉长，调用方无法表达「最多等 5 秒、锁 30 秒过期」。
///     </para>
/// </summary>
public sealed class LockOptions
{
    /// <summary>
    ///     默认选项：租约 30 秒、只尝试一次、不自动续期
    /// </summary>
    public static LockOptions Default { get; } = new();

    /// <summary>
    ///     租约时长，仅在底层锁支持过期时生效（Redis 锁），本地锁忽略
    /// </summary>
    public TimeSpan LeaseTime { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     最长等待时长；<see cref="TimeSpan.Zero" /> 表示只尝试一次，不做等待
    /// </summary>
    public TimeSpan WaitTimeout { get; init; } = TimeSpan.Zero;

    /// <summary>
    ///     是否开启自动续期（由 <see cref="RLock" /> 定时调用 <see cref="ILock.RenewAsync" />）
    /// </summary>
    public bool AutoRenew { get; init; }

    /// <summary>
    ///     争抢失败后的最长重试间隔（仅轮询型实现使用，指数退避的封顶值）
    /// </summary>
    public TimeSpan MaxRetryInterval { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>
    ///     校验参数，避免把「无限等待」或「零租约」传进底层实现
    /// </summary>
    public void Validate()
    {
        if (LeaseTime <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(LeaseTime), "租约时长必须大于零");

        if (WaitTimeout < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(WaitTimeout), "等待时长不能为负数，只尝试一次请传 TimeSpan.Zero");

        if (WaitTimeout == System.Threading.Timeout.InfiniteTimeSpan)
            throw new ArgumentOutOfRangeException(nameof(WaitTimeout), "不支持无限等待，请设置明确的等待上限");

        if (MaxRetryInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(MaxRetryInterval), "重试间隔必须大于零");
    }
}
