# Findx.Module.EleAdminPlus

EleAdminPlus 权限管理后端服务实现：用户、角色、菜单、机构、字典、文件的完整业务逻辑，附建库脚本，可直接当后台骨架。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx.AspNetCore`、`Findx.Security`、`Findx.Module.EleAdminPlus.Shared`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Module.EleAdminPlus
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 EleAdminPlusFileModule 等模块
```

数据库级接口权限默认关闭，需要时显式开启：

```json
{
  "Modules": {
    "EleAdminPlus": {
      "DatabasePermission": {
        "Enabled": true
      }
    }
  }
}
```

## 主要能力

- 用户、角色、菜单、机构、字典、文件、登录 / 操作记录等业务服务
- `EleAdminPlusModule`：数据库级接口权限（`sys_functions` 驱动、角色权限缓存）
- 依赖 `Findx.Security` 的认证授权与 `Findx.FreeSql` 仓储
- 配套建库脚本：https://github.com/q315523275/Findx/blob/main/modules/db/findx_eleadminplus.sql

## 文档

- 仓库与包清单：https://github.com/q315523275/Findx
- 建库脚本：https://github.com/q315523275/Findx/blob/main/modules/db/findx_eleadminplus.sql
- 问题反馈：https://github.com/q315523275/Findx/issues
