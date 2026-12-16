# Findx.Extensions.AuditLogs

审计日志组件：把 `[AuditOperation]` 产生的操作审计事件落库，记录请求报文、执行 SQL 与实体变更，并支持 SHA256 哈希链完整性校验。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx`、`Findx.FreeSql`（仓储落库）
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Extensions.AuditLogs
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 AuditLogModule
```

在 Controller 或 Action 上标注 `[AuditOperation]`（由核心包的过滤器采集）：

```csharp
[HttpGet("update"), AuditOperation]
public async Task<Guid> UpdateAsync() => Guid.NewGuid();
```

```json
{
  "Findx": {
    "Auditing": {
      "Enabled": true,
      "ExtractRequestBody": false,
      "ExtractResponseBody": false
    },
    "AuditLog": {
      "EnableIntegrity": true,
      "HashAlgorithm": "SHA256"
    }
  }
}
```

## 主要能力

- `AuditLogSaveEvent` 事件处理器落库 `AuditLogInfo` / `AuditEntityInfo` / `AuditEntityPropertyInfo` / `AuditSqlRawInfo` 等
- 请求人、请求信息、HTTP 报文、SQL 语句与实体属性变更记录
- `Findx:AuditLog:EnableIntegrity = true` 时写入 SHA256 哈希链，`AuditLogIntegrityValidator` 可校验篡改
- 通过核心包 `DisableAuditing` 关闭个别接口审计

## 文档

- 审计原理与使用：https://github.com/q315523275/Findx/blob/main/docs/Auditing.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
