# Findx.Module.EleAdmin.Mvc

EleAdmin 后台的 MVC 层实现：控制器、路由与视图适配，配合 Shared 契约与核心框架直接跑起权限管理后台。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx.AspNetCore`、`Findx.Module.EleAdmin.Shared`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Module.EleAdmin.Mvc
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动装配模块与模块内组件
```

配合 `Findx.AspNetCore` 的启动管道：

```csharp
var app = builder.Build();
app.UseRouting();
app.UseFindx();
app.UseEndpointsWithAreaRoute();
```

## 主要能力

- EleAdmin 后台 MVC 层控制器、过滤器与路由适配
- 依赖 `Findx.AspNetCore` 的全局过滤器、异常处理与 Crud 能力
- 与 `Findx.Module.EleAdmin.WebAppApi` 组合对外提供 HTTP API

## 文档

- 仓库与包清单：https://github.com/q315523275/Findx
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
