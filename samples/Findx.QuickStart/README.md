# Findx.QuickStart

**只用 nuget.org 上发布版包的最小可运行宿主。** 这个项目不引用本仓库的任何源码项目，全部走 `PackageReference`——它存在的意义是验证「发布出去的包真的能装、能跑」，也是一个可以直接复制走的最小模板。

## 跑起来

```bash
cd samples/Findx.QuickStart
dotnet run
```

```bash
curl http://localhost:5000/api/health
```

```json
{
  "data": {
    "framework": "Findx",
    "message": "发布版 NuGet 包装配成功",
    "serverTime": "2026-12-12T09:36:00+08:00"
  },
  "code": "0000",
  "msg": "操作成功"
}
```

## 引用了什么

| 包 | 版本 | 说明 |
|---|---|---|
| `Findx` | 11.1.2026.1204 | 核心：模块装配、仓储、缓存、工具集 |
| `Findx.AspNetCore` | 11.1.2026.1204 | ASP.NET Core 集成：动态 API、过滤器、异常处理 |

版本固定在 csproj 的 `$(FindxVersion)` 属性里，升级时只改这一行。依赖还原结果锁定在 `packages.lock.json`，可直接 `dotnet restore --locked-mode` 复现。

## 整个启动代码

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFindx().AddModules();
builder.Services.AddControllers();

var app = builder.Build();

app.UseJsonExceptionHandler();
app.UseRouting();
app.UseFindx();
app.UseEndpointsWithAreaRoute();

app.Run();
```

需要数据库就再加 `Findx.FreeSql` + 一个 FreeSql Provider；需要在线文档再加 `Findx.Swagger`。其余能力按需加包，不用的一律不进依赖树。

## 和 `samples/Findx.WebHost` 的区别

| | Findx.QuickStart | Findx.WebHost |
|---|---|---|
| 引用方式 | `PackageReference`（nuget.org 发布版） | `ProjectReference`（本仓库源码） |
| 用途 | 验证发布版可用、当模板复制 | 覆盖全部能力的综合演示 |
| 依赖数量 | 2 个包 | 16 个源码项目 + 数据库 |

改本仓库源码时，`QuickStart` 不会跟着变——这是刻意的：它代表「用户视角」。
