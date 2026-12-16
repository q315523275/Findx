# Findx.WebApiClient

声明式远端接口请求组件：基于 WebApiClientCore，扩展服务发现、负载均衡、熔断、降级、重试与超时，并实现配置设置优先策略。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：WebApiClientCore 2.1.6
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.WebApiClient
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 WebApiClientModule，扫描并注册 [WebApiClient] 接口
```

```csharp
using Findx.WebApiClient;
using WebApiClientCore.Attributes;

[WebApiClient("http://OrderService", UseDiscovery = true, LoadBalancerType = LoadBalancerType.RoundRobin,
              Timeout = 5, Retry = 2)]
public interface IOrderApi
{
    [HttpGet("/api/orders/{id}")]
    Task<OrderDto> GetAsync([PathVar("id")] int id, CancellationToken cancellationToken = default);
}

public class OrderService(IOrderApi api)
{
    public Task<OrderDto> GetAsync(int id, CancellationToken ct) => api.GetAsync(id, ct);   // 直接注入
}
```

## 主要能力

- `[WebApiClient]` 解析服务名并装配服务发现 + 负载均衡 + 弹性管道
- 降级（`FallbackStatus` / `FallbackMessage`）、熔断（`ExceptionsAllowedBeforeBreaking` / `DurationOfBreak`）、重试、超时
- 配置覆盖优先：`Findx:WebApiClient:{接口类型名}` 可覆盖特性上的可空配置项

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.WebApiClient.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
