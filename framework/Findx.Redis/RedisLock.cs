using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Findx.DependencyInjection;
using Findx.Locks;

namespace Findx.Redis;

public class RedisLock : LockBase, IServiceNameAware
{
    private readonly IRedisClient _redisClient;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="redisClientProvider"></param>
    public RedisLock(IRedisClientProvider redisClientProvider)
    {
        _redisClient = redisClientProvider.CreateClient();
    }

    protected override async Task<bool> TryLockAsync(string resource, string lockId, TimeSpan timeUntilExpires, CancellationToken cancellationToken = default)
    {
        return await _redisClient.LockAsync(GenerateNewLockKey(resource), lockId, timeUntilExpires, cancellationToken);
    }

    public override async Task ReleaseAsync(string resource, string lockId, CancellationToken cancellationToken = default)
    {
        await _redisClient.LockReleaseAsync(GenerateNewLockKey(resource), lockId, cancellationToken);
    }

    /// <summary>
    ///     续期：仅当锁当前持有者 token 仍匹配时才延长 TTL
    /// </summary>
    /// <param name="resource">锁资源</param>
    /// <param name="lockId">锁标识</param>
    /// <param name="timeUntilExpires">续期时长</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>是否仍持有并已成功续期</returns>
    public override async Task<bool> RenewAsync(string resource, string lockId, TimeSpan timeUntilExpires, CancellationToken cancellationToken = default)
    {
        //  Lua 原子续期：避免 StringGet+Expire 两步非原子导致误续期他人持有的锁。
        var lockKey = GenerateNewLockKey(resource);
        var script = "if redis.call('get', KEYS[1]) == ARGV[1] then return redis.call('pexpire', KEYS[1], ARGV[2]) else return 0 end";
        var milliseconds = ((long)timeUntilExpires.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
        var result = await _redisClient.EvalAsync(script, lockKey, [lockId, milliseconds]);
        return IsRenewed(result);
    }

    /// <summary>
    ///     解析 Lua 返回值：1 表示续期成功，0 表示 token 已不匹配
    /// </summary>
    /// <param name="result">Lua 返回值</param>
    /// <returns>是否续期成功</returns>
    private static bool IsRenewed(object result)
    {
        if (result is null) return false;
        if (result is long longValue) return longValue == 1;
        if (result is int intValue) return intValue == 1;
        return string.Equals(result.ToString(), "1", StringComparison.Ordinal);
    }

    public string Name => "DistributedLock.Redis";
}