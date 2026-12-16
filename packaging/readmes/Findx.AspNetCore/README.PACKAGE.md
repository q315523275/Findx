# Findx.AspNetCore

ASP.NET Core 宿主集成包：模块化启动、MVC 全局过滤器（防重、审计、异常、验证、租户、内网、限速、事务）、全局异常处理、Crud 与动态 API、CORS、HttpClient 弹性策略、端点资源处理。

- 目标框架：`net6.0` / `net8.0` / `net10.0`，三个框架下公开 API 一致
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.AspNetCore
```

## 快速上手

```csharp
using Findx.AspNetCore.Extensions;
using Findx.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFindx().AddModules();          // 框架核心 + 全部模块（含 AspNetCoreModule）
builder.Services.AddCorsAccessor();                // 策略名 findx.cors
builder.Services.AddControllers()
    .AddMvcFilter<FindxGlobalAttribute>();         // 全局过滤器：异常 / 验证 / 审计 / 防重等

var app = builder.Build();

app.UseCorrelationId().UseJsonExceptionHandler().UseCorsAccessor();
app.UseRouting();
app.UseFindx();
app.UseEndpointsWithAreaRoute();                   // 按 Area 约定生成路由
app.UseFindxHosting();

app.Run();
```

HttpClient 降级 / 熔断 / 重试 / 超时策略：

```csharp
builder.Services.AddHttpClient("policy")
    .AddFallbackPolicy(CommonResult.Fail(), 200)
    .AddCircuitBreakerPolicy(5, "5s")
    .AddRetryPolicy(1)
    .AddTimeoutPolicy(1);
```

## 主要能力

- MVC 过滤器：防重、审计、全局异常、模型验证、多租户、内网访问、限速、事务
- 全局 JSON 异常处理与统一返回结构 `CommonResult`
- `CrudController` 基类与动态 API、端点资源处理
- HttpClient 降级 / 熔断 / 重试 / 超时策略
- 中间件与管道扩展：`UseFindx`、`UseFindxHosting`、`UseEndpointsWithAreaRoute`、客户端 IP 解析等

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.AspNetCore.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues