# Findx.Guids.NewId

连续有序 Guid 生成组件：引入 MassTransit NewId（Flake 算法）替换核心包默认的 `IGuidGenerator`。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：NewId 4.0.1
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Guids.NewId
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // NewIdModule 自动 Replace IGuidGenerator
```

安装后两个入口都返回 NewId 的连续递增 Guid：

```csharp
public class OrderService(IGuidGenerator guidGenerator, IKeyGenerator<Guid> keyGenerator)
{
    public Guid CreateId() => guidGenerator.Create();   // keyGenerator.Create() 同样走 NewId
}
```

## 主要能力

- 连续递增 Guid，写入密集场景索引更友好
- 通过 `Replace` 覆盖核心包 `IGuidGenerator`，`GuidKeyGenerator` 自动生效
- 相比核心包默认的毫秒时间戳 + 随机数实现同一时间窗内保持连续

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Guids.NewId.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
