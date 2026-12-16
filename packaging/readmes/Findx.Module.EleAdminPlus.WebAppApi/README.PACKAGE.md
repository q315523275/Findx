# Findx.Module.EleAdminPlus.WebAppApi

EleAdminPlus 后台的 HTTP API 层：控制器与路由适配，配合 Shared 与服务层组成完整可运行的权限管理后端。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx.Security`、`Findx.Module.EleAdminPlus`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Module.EleAdminPlus.WebAppApi
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动注册控制器与 EleAdminPlusFileModule

var app = builder.Build();
app.UseRouting();
app.UseFindx();
app.UseEndpointsWithAreaRoute();             // 按 Area 约定生成路由
```

路由前缀 `/api/[area]/...`，包含登录 / 验证码、用户、角色、菜单、机构、字典、文件、操作记录等控制器。

上传大小上限通过 `Findx:Storage:Upload:MaxSizeMb` 配置（默认 50 MB）：

```json
{
  "Findx": {
    "Storage": {
      "Upload": { "MaxSizeMb": 50 }
    }
  }
}
```

## 主要能力

- 认证、验证码、用户、角色、菜单、机构、字典、文件、操作记录与登录记录等 REST 控制器
- `EleAdminPlusFileModule` 同步放宽 multipart 与 Kestrel 请求体上限
- 与 `Findx.Extensions.WorkflowCore.AspNetCore` 等其它控制器包共存，按 Area 生成路由

## 文档

- 仓库与包清单：https://github.com/q315523275/Findx
- 建库脚本：https://github.com/q315523275/Findx/blob/main/modules/db/findx_eleadminplus.sql
- 问题反馈：https://github.com/q315523275/Findx/issues
