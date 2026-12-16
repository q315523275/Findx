# Findx.Module.EleAdmin.WebAppApi

EleAdmin 后台的 HTTP API 层：把契约与服务实现暴露为 REST 接口，前端可直接对接。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx.Security`、`Findx.Module.EleAdmin.Mvc`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Module.EleAdmin.WebAppApi
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动注册控制器
```

控制器统一 `[Area("system")]`，路由前缀 `/api/system/...`（菜单、验证码、组织、应用、操作记录等）：

```csharp
var app = builder.Build();
app.UseRouting();
app.UseFindx();
app.UseEndpointsWithAreaRoute();
```

## 主要能力

- EleAdmin 后台 REST 控制器：登录 / 验证码、菜单、机构、应用、操作记录等
- 依赖 `Findx.Security` 的认证与角色资源授权
- 与 `Findx.Module.EleAdmin.Mvc` / `Shared` 组合成完整后台

## 文档

- 仓库与包清单：https://github.com/q315523275/Findx
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
