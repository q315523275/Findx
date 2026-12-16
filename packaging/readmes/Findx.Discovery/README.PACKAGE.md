# Findx.Discovery

服务发现核心组件：服务发现与注册抽象、内置负载均衡算法（IP 哈希一致性、最小连接数、随机、轮询），默认提供配置文件方式的服务发现。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Discovery
```

## 快速上手

本包无独立 DI 扩展方法，`DiscoveryCoreModule` 随模块机制自动装配。**模块开关读取原始配置值，必须显式写 `true`**：

```json
{
  "Findx": {
    "Discovery": {
      "Enabled": true,
      "ServiceName": "Findx.WebHost",
      "Scheme": "http",
      "Port": 8888,
      "PreferIpAddress": true,
      "Register": true,
      "Deregister": true
    }
  }
}
```

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 DiscoveryCoreModule
```

## 主要能力

- 服务实例注册 / 注销与健康实例查询抽象
- 四种负载均衡算法，`HttpClient` 通过 `HttpMessageHandler` 解析负载端点
- 配置文件方式的服务发现默认实现
- 可替换为 Consul 后端（`Findx.Discovery.Consul`）

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Discovery.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
