# Findx.Castle

Castle 异步 AOP 组件：基于 `Castle.DynamicProxy` + `Castle.Core.AsyncInterceptor` 实现异步动态拦截，替代核心包默认的拦截器实现。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 底层依赖：Castle.Core 5.2.1、Castle.Core.AsyncInterceptor 2.1.0
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Castle
```

## 快速上手

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 CastleModule
```

定义拦截器：继承 `InterceptorBase`，重写 `InterceptAsync`：

```csharp
using Findx.Aspect;

public class LogInterceptor : InterceptorBase
{
    public override async Task InterceptAsync(IMethodInvocation invocation)
    {
        Console.WriteLine($"before:{invocation.Method.Name}");
        await invocation.ProceedAsync();          // 洋葱模型，不调用即短路
        Console.WriteLine($"after:{invocation.ReturnValue}");
    }
}
```

## 主要能力

- 异步 AOP 拦截：`InterceptorBase` / `IMethodInvocation` / `ProceedAsync`
- `IProxyGenerator` 单例注入，可创建接口或类代理
- `ProxyHelper.UnProxy` / `GetUnProxiedType` 脱壳辅助
- `DynamicProxyIgnoreTypes` 全局忽略类型

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Castle.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
