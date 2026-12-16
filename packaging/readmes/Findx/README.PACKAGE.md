# Findx

模块化 .NET 后台框架核心库：模块自动装配、依赖注入约定、缓存与锁、统一仓储与工作单元抽象、事件总线、文件存储、序列化、对象映射与工具集。

本包只提供**核心接口定义与默认实现**，ORM、缓存、日志、图片等第三方实现由配套包替换。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx
```

## 快速上手

```csharp
using Findx.Extensions;

var builder = WebApplication.CreateBuilder(args);

// 扫描程序集内的全部 StartupModule，按 ModuleLevel + Order 排序，依赖自动带入
builder.Services.AddFindx().AddModules();
```

自定义模块继承 `StartupModule`，用 `[DependsOnModules]` 声明依赖：

```csharp
using Findx.Modularity;

[DependsOnModules([typeof(DiscoveryCoreModule)])]
public class ConsulDiscoveryModule : StartupModule
{
    public override ModuleLevel Level => ModuleLevel.Application;
    public override int Order => 100;
}
```

`AddModules(params Type[] exceptModuleTypes)` 的参数是**要排除**的模块类型。

## 主要能力

- 模块化：`StartupModule` 自动发现、依赖解析、`ModuleLevel` + `Order` 排序
- 依赖注入：按约定注册与解析服务，支持 `Replace` / `TryAdd` 替换
- 缓存、分布式锁、Cron 表达式、调度任务与事件总线契约
- 数据访问抽象：实体约定、`IRepository<T, TKey>`、`IUnitOfWorkManager`
- 统一返回结果、序列化、对象映射、文件存储、邮件短信、Id 生成器等基础能力

## 配套包

- `Findx.AspNetCore`：AspNetCore 宿主集成（过滤器、全局异常、Crud、HttpClient 策略）
- `Findx.FreeSql`：FreeSql 仓储、工作单元、多数据源、逻辑删除、多租户
- `Findx.Security`：JWT / Cookie 认证与角色资源授权
- `Findx.Redis`、`Findx.NLog`、`Findx.Mapster` 等：核心接口的第三方实现

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues