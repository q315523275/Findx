# Findx.Configuration

配置中心客户端：通过 HTTP 长轮询拉取配置并热更新，实现 `IConfiguration` 读取配置零侵入，所有 `IOptionsMonitor<T>` 自动刷新。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Configuration
```

## 快速上手

```csharp
using Findx.Configuration.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddFindxConfig(o =>
{
    o.AppId = "findx";
    o.Secret = "your-secret";
    o.Environment = "dev";
    o.Servers = "http://a:9010;http://b:9010";
});

builder.Services.AddFindx().AddModules();
```

也支持无参重载 `AddFindxConfig()` 直接读取 `Findx:Config` 配置节；`IHostBuilder` 场景使用 `UseFindxConfig(...)`。

## 主要能力

- 配置注入原生 `IConfiguration`，业务代码继续用 `IConfiguration` / `IOptions<T>`
- Http 长轮询热更新，变更后触发 `OnReload()`
- `Findx:Email`、`Findx:Mapping`、`Findx:Redis` 等配置节改完即生效
- 配套服务端：`Findx.Extensions.ConfigurationServer`

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Configuration.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
