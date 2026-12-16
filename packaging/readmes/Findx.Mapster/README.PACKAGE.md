# Findx.Mapster

Mapster 对象映射组件：用高性能 Mapster 实现核心包的 `IObjectMapper`，并支持启动期全局映射规则。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：Mapster（net6.0 为 7.4.0，net8.0 / net10.0 为 10.0.12）
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Mapster
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 MapsterMapperModule
```

```csharp
public class UserService(IObjectMapper mapper)
{
    public UserVo ToVo(SysUserInfo entity) => mapper.MapTo<UserVo>(entity);
}
```

配置节 `Findx:Mapping`：

```json
{
  "Findx": {
    "Mapping": {
      "IgnoreCase": true,
      "IgnoreNullValues": false
    }
  }
}
```

## 主要能力

- `IObjectMapper.MapTo<TTarget>(source)` 与 `MapTo(source, target)` 原地映射
- `IgnoreCase`：属性名忽略大小写；`IgnoreNullValues`：源为 null 不覆盖目标
- 全局识别 `[IgnoreMapping]` 特性

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Mapster.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
