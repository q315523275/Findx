# Findx.MailKit

MailKit 邮件发送组件：替换核心包基于 `System.Net.Mail.SmtpClient` 的默认实现，支持 SSL / OAuth2 / STARTTLS 并处理中文邮件编码。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：MailKit（net6.0 为 4.8.0，net8.0 / net10.0 为 4.17.0）
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.MailKit
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 MailKitModule，替换 IEmailSender
```

配置节沿用 `Findx:Email`（键名是 `UserName`，大写 N）：

```json
{
  "Findx": {
    "Email": {
      "Host": "smtp.exmail.qq.com",
      "Port": 465,
      "UserName": "no-reply@example.com",
      "Password": "your-password",
      "EnableSsl": true,
      "FromDisplayName": "Findx 系统",
      "FromAddress": "no-reply@example.com"
    }
  }
}
```

```csharp
public class MailService(IEmailSender sender)
{
    public Task SendAsync(string to, string subject, string body)
        => sender.SendAsync(to, subject, body, true);   // isBodyHtml 默认 true
}
```

## 主要能力

- `IEmailSender` 发信，支持 HTML 邮件、附件、编码设置
- 中文主题与正文编码适配
- 通过 `Replace` 覆盖核心包默认实现，业务注入的 `IEmailSender` 自动切换

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.MailKit.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
