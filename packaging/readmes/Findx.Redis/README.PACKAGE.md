# Findx.Redis

Redis 组件：基于 StackExchange.Redis 实现统一缓存操作、分布式锁与多实例客户端，提供约 130 个 `IRedisClient` 方法。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：StackExchange.Redis（net6.0 为 3.1.31，net8.0 / net10.0 为 3.2.0）
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Redis
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 RedisModule
```

`Enabled` 必须显式写 `true`，启用后会同时替换核心包的 `ICache` 与 `ILock`：

```json
{
  "Findx": {
    "Redis": {
      "Enabled": true,
      "Connections": {
        "Default": "127.0.0.1:6379,defaultDatabase=0,password="
      }
    }
  }
}
```

```csharp
public class CacheService(IRedisClientProvider redisClientProvider)
{
    public async Task SetAsync(string key, string value)
    {
        var redis = redisClientProvider.CreateClient();   // 默认连接
        await redis.StringSetAsync(key, value, TimeSpan.FromMinutes(30));
    }
}
```

## 主要能力

- `IRedisClient` 覆盖 String / Hash / List / Set / SortedSet / Geo / HyperLogLog / Lock / 脚本
- `RedisLock` 替换默认 `ILock`，`RedisCache` 替换默认 `ICache`
- 多连接（`Connections` 字典，未命中回落 `Default`）
- 独立序列化配置

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Redis.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
