# Findx.WebSocketCore

WebSocket 组件：基于 `System.Net.WebSockets` 实现服务端 Handler、会话与分组管理、鉴权、客户端以及分布式扩展。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.WebSocketCore
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 WebSocketCoreModule
```

```csharp
using Findx.WebSocketCore;

public class WebSocketHandler : WebSocketHandlerBase
{
    public WebSocketHandler(IWebSocketSessionManager sessionManager) : base(sessionManager) { }

    public override async Task ReceiveAsync(IWebSocketSession client, ResponseMessage message,
        ValueWebSocketReceiveResult result, CancellationToken cancellationToken = default)
    {
        var text = await message.AsTextAsync(cancellationToken);
        await SendMessageAsync(client, new RequestTextMessage(text), cancellationToken);
    }
}
```

```csharp
app.UseWebSockets().MapWebSocket("/ws", app.Services.GetRequiredService<WebSocketHandler>());
```

## 主要能力

- `WebSocketHandlerBase` 服务端处理器（`OnConnected` / `OnDisconnected` / `ReceiveAsync`）
- `IWebSocketSessionManager` 会话计数、分组（频道）、点播与广播
- 默认 / 自定义 `IWebSocketAuthorization` 鉴权
- 客户端 `Hubs/Client` 与服务端配套，支持分布式扩展

> 覆写 `OnConnected` / `OnDisconnected` 时必须调用 `base`，否则连接不会被登记。

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.WebSocketCore.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
