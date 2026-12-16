# Findx.Module.EleAdmin.Shared

EleAdmin 后台的共享契约层：实体、DTO、VO 与接口定义，供 MVC 层与 Web API 层共用。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx.FreeSql`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Module.EleAdmin.Shared
```

## 快速上手

契约包不包含模块类，引用后即可在服务与接口层复用其中的模型与 DTO：

```csharp
using Findx.Module.EleAdmin.Shared.Models;
using Findx.Module.EleAdmin.Shared.ServiceDefaults;
```

完整后端按「Shared + `Findx.Module.EleAdmin.Mvc` + `Findx.Module.EleAdmin.WebAppApi`」组合引用。

## 主要能力

- 权限管理相关实体、DTO、VO 与枚举
- 常量（`Const`）与服务默认实现（`ServiceDefaults`）
- 依赖 `Findx.FreeSql` 的仓储抽象，与核心框架实体约定一致

## 文档

- 仓库与包清单：https://github.com/q315523275/Findx
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
