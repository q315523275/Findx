# Findx.RabbitMQ

RabbitMQ 消息队列组件：基于 RabbitMQ.Client 7.x 异步客户端，支持特性标记的消费者、异常回调与自定义消息序列化。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：RabbitMQ.Client 7.2.2
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.RabbitMQ
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 FindxRabbitMqModule
```

`Enabled` 读取原始配置值，必须显式写 `true`：

```json
{
  "Findx": {
    "RabbitMQ": {
      "Enabled": true,
      "Connections": {
        "Default": {
          "HostName": "localhost",
          "Port": 5672,
          "UserName": "guest",
          "Password": "guest",
          "VirtualHost": "/"
        }
      }
    }
  }
}
```

定义消费者：类上标注 `[RabbitListener]`，方法上标注 `[RabbitConsumer]`：

```csharp
[RabbitListener]
public class DefaultConsumer
{
    [RabbitConsumer("findx_event_bus", "direct", "Findx.Consumer", 1, "MyEvent")]
    public async Task<string> ReceiveMessage(MyEvent message)
    {
        Console.WriteLine($"收到消息：{message.ToJson()}");
        await Task.Delay(3);
        return "1";
    }
}
```

## 主要能力

- 连接池 / 通道池复用，按连接名隔离多实例
- 特性驱动的消费者自动发现与后台装配
- 交换机 / 队列 / 路由键声明与异常处理回调
- 可替换的 `IRabbitMqSerializer` 消息序列化器

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.RabbitMQ.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
