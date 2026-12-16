# Findx.Discovery.Consul

Consul 服务发现后端：为 `Findx.Discovery` 提供 Consul 实现，包含实例注册（带健康检查）、注销、维护模式开关与健康实例查询。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：Consul 1.8.0
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Discovery.Consul
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 ConsulDiscoveryModule，依赖并覆盖 DiscoveryCoreModule
```

开关仍是 `Findx:Discovery:Enabled`（不是 `Findx:Consul:Enabled`），且必须显式配置为 `true`：

```json
{
  "Findx": {
    "Discovery": {
      "Enabled": true,
      "ServiceName": "Findx.WebHost",
      "Scheme": "http",
      "Port": 8888,
      "RegisterHealthCheck": true,
      "HealthCheckPath": "/api/app/health",
      "HealthCheckInterval": "10s",
      "Register": true,
      "Deregister": true
    },
    "Consul": {
      "Host": "127.0.0.1",
      "Port": 8500,
      "Scheme": "http",
      "Datacenter": "dc1",
      "Token": "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx",
      "WaitTime": "30s"
    }
  }
}
```

## 主要能力

- Consul 实例注册（含健康检查）与自动注销后台服务
- `IConsulServiceRegistry` / `IConsulRegistration` 扩展点
- `IServiceEndPointProvider` 的 Consul 端点提供实现
- 维护模式开关与健康实例查询

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Discovery.Consul.md
- 基础包文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Discovery.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
