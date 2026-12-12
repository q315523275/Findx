# Findx

**模块化、可插拔的 .NET 后台开发框架。** 把「每个项目都要重写一遍」的东西做成包：模块装配、仓储与多租户、认证授权、事件总线、任务调度、审批工作流、文件存储。启动类里一行 `AddModules()` 完成注册，业务代码只写业务。

支持 `net6.0` / `net8.0` / `net10.0`，MIT 开源。

## 安装

```bash
dotnet add package Findx
dotnet add package Findx.AspNetCore
dotnet add package Findx.FreeSql
dotnet add package Findx.Security
```

按需引入即可：`Findx` 是核心，其余能力各自独立成包，不用的不进来。

## 30 秒上手

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFindx().AddModules();
builder.Services.AddControllers();

var app = builder.Build();

app.UseJsonExceptionHandler();
app.UseRouting();
app.UseFindx();
app.MapControllersWithAreaRoute();
```

## 这个包能做什么

- **模块自动装配** —— `AddModules()` 扫描全部模块，按 `ModuleLevel` + `Order` 排序，依赖自动带入
- **统一仓储** —— 软删除、多租户、多数据源、分表分库，靠实体标注生效
- **认证授权** —— JWT / Cookie + 角色 / 资源权限 + `IFunctionStore` 动态端点
- **文件存储** —— 本地 / MinIO 一套接口，换后端只改配置键
- **分布式调度** —— 只依赖数据库 + HTTP，不引入 Redis / MQ / 注册中心
- **审批流** —— 树形 JSON 定义，会签 / 或签 / 顺签 / 并行 / 子流程同一套引擎
- **消息通知** —— 一个 `INotifySender` 打通企微 / 钉钉 / 邮件 / 公众号 / 小程序

## 链接

| 内容 | 地址 |
|---|---|
| 源码与示例 | https://github.com/q315523275/Findx |
| 完整文档 | https://github.com/q315523275/Findx/tree/main/docs |
| 包清单（35 个） | https://github.com/q315523275/Findx#-包清单 |
| 示例项目 | https://github.com/q315523275/Findx/tree/main/samples |

## 许可证

MIT。有问题请开 Issue：https://github.com/q315523275/Findx/issues
