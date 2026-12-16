# Findx.Module.EleAdminPlus.Shared

EleAdminPlus 后台共享契约层：实体、DTO、VO 与接口定义集中在这里，供服务层与 API 层共用，避免类型重复定义。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx.FreeSql`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Module.EleAdminPlus.Shared
```

## 快速上手

契约包不包含模块类，引用后即可在服务层与 API 层之间复用其中的实体、DTO、VO：

```csharp
using Findx.Module.EleAdminPlus.Shared.Models;

// 例如：在业务代码中使用用户实体或 DTO 进行查询与映射
IRepository<SysUserInfo, long> repo;
```

完整后端按「Shared + `Findx.Module.EleAdminPlus` + `Findx.Module.EleAdminPlus.WebAppApi`」三件套引用。

## 主要能力

- 用户、角色、菜单、机构、字典、文件等权限模型的实体与 DTO / VO
- 常量（`Const`）、枚举（`Enums`）、事件（`Events`）与选项（`Options`）契约
- 服务接口与默认实现（`ServiceDefaults`），供上层服务与 API 实现

## 文档

- 仓库与包清单：https://github.com/q315523275/Findx
- 建库脚本：https://github.com/q315523275/Findx/blob/main/modules/db/findx_eleadminplus.sql
- 问题反馈：https://github.com/q315523275/Findx/issues
