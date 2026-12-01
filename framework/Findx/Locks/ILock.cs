using System.Threading.Tasks;

namespace Findx.Locks;

/// <summary>
///     锁
/// </summary>
public interface ILock
{
    /// <summary>
    ///     尝试获取锁，不等待
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="leaseTime">租约时长，默认 30 秒</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>未抢到时返回 null</returns>
    Task<RLock> TryAcquireAsync(string resource, TimeSpan? leaseTime = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     按选项获取锁：租约时长与最长等待时长分别指定
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="options">获取选项</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>超时未抢到时返回 null</returns>
    Task<RLock> AcquireAsync(string resource, LockOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    ///     释放锁
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="cancellationToken">取消标记</param>
    Task ReleaseAsync(string resource, string lockId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     更新锁时间，自动续期
    ///     <para>返回 false 表示当前调用方已不再持有该锁（token 不匹配或锁已过期），调用方应停止按持有锁继续执行。</para>
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="timeUntilExpires">续期时长</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>是否仍持有并已成功续期</returns>
    Task<bool> RenewAsync(string resource, string lockId, TimeSpan timeUntilExpires, CancellationToken cancellationToken = default);
}
