# Findx.NLog

NLog 日志组件：用 NLog 实现日志输出与记录，内置 `nlog.config`，并扩展 `TraceIdentifier` 布局渲染器。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：NLog 6.2.0
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.NLog
```

## 快速上手

**不要调用 `AddNLog()`**，本包自行实现 `ILoggerProvider` 并替换默认实现。开关 `Logging:Enabled` 是**根级配置**，必须显式写 `true`：

```json
{
  "Logging": {
    "Enabled": true,
    "LogLevel": {
      "Default": "Information",
      "Microsoft": "Warning"
    }
  }
}
```

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 NLogModule
```

## 主要能力

- `NLogLoggerProvider` 替换所有 `ILoggerProvider`
- 包内 `nlog.config` 自动复制到输出目录（按天分文件、归档、utf-8）
- 自定义 `${TraceIdentifier}` 布局渲染器，关联请求链路

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.NLog.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
