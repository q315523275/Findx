# Findx.Extensions.Notify

统一消息通知组件：一个 `INotifySender` 出口，把同一份内容发到企业微信、钉钉、邮件、微信公众号、微信小程序；通道按配置启用。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx`、`Findx.FreeSql`（日志表）、`Microsoft.Extensions.Http`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Extensions.Notify
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 NotifyModule
```

```json
{
  "Findx": {
    "Notify": {
      "Enabled": true,
      "LogEnabled": true,
      "QueueCapacity": 2048,
      "WeCom": {
        "Enabled": true,
        "WebhookUrl": "https://qyapi.weixin.qq.com/cgi-bin/webhook/send?key=xxxxxxxx"
      },
      "Email": {
        "Enabled": true,
        "IsBodyHtml": true
      }
    }
  }
}
```

```csharp
public class OrderService(INotifySender notifySender)
{
    public Task PayAsync(Order order)
        => notifySender.QueueAsync(new NotifyMessage
        {
            Channel = NotifyChannel.WeCom,
            Title = "新订单",
            Content = $"订单 {order.No} 已支付",
            BusinessKey = order.No
        });
}
```

## 主要能力

- 五通道统一出口：企业微信 / 钉钉 / 邮件 / 微信公众号 / 微信小程序，通道未启用时返回可读原因
- 业务线程零 IO：`QueueAsync` 只入内存队列，后台线程发送并落 `notify_log`
- `SendAsync` 立即获知成败；多通道并行广播自动去重
- 发送超时收敛、队列满降级同步发送、日志表可按业务键查询

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Extensions.Notify.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
