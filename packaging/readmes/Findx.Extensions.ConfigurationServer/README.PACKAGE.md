# Findx.Extensions.ConfigurationServer

配置中心服务端：提供配置的存储、版本与发布，客户端长轮询拉取，配套 `Findx.Configuration` 即可自建配置中心。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Extensions.ConfigurationServer
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 ConfigServerModule
```

配置节 `Findx:Config`（也可与 `Findx.Configuration` 客户端共用同一节）：

```json
{
  "Findx": {
    "Config": {
      "CurrentNode": "http://localhost:9010",
      "ClusterNodes": [],
      "ClusterToken": "replace-with-your-token",
      "ClientLongPollTimeout": 30,
      "ReplayWindowMinutes": 5
    }
  }
}
```

服务端接口前缀 `/api/config`；客户端侧引入 `Findx.Configuration` 后调用 `AddFindxConfig(...)`。

## 主要能力

- 配置存储、版本管理与发布，客户端长轮询变更通知
- 集群节点变更通知（`X-Cluster-Token` 鉴权）
- 客户端签名与防重放时间窗
- 模块自动装配控制器，随 `AddModules()` 生效

## 文档

- 客户端组件文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Configuration.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
