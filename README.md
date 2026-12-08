<h1 align="center">🔷 Findx</h1>

<p align="center"><b>模块化的 .NET 快速开发框架</b><br/>
<sub>需要什么装什么 · 装完即用 · 换实现只改配置</sub></p>

<p align="center">
  <a href="https://www.nuget.org/packages/Findx/"><img src="https://img.shields.io/nuget/v/Findx?style=flat-square&logo=nuget&logoColor=white&color=004880" alt="NuGet"/></a>
  <a href="https://dotnet.microsoft.com"><img src="https://img.shields.io/badge/.NET-6%20%7C%208%20%7C%2010-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET"/></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/q315523275/Findx?style=flat-square&color=green" alt="License"/></a>
  <a href="tests/Findx.UnitTests"><img src="https://img.shields.io/badge/tests-474%20passed-brightgreen?style=flat-square&logo=xunit&logoColor=white" alt="Tests"/></a>
  <a href="https://github.com/q315523275/Findx/stargazers"><img src="https://img.shields.io/github/stars/q315523275/Findx?style=flat-square&color=yellow" alt="Stars"/></a>
</p>

<p align="center">
  <a href="framework"><img src="https://img.shields.io/badge/framework-22%20packages-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt="framework"/></a>
  <a href="components"><img src="https://img.shields.io/badge/components-7%20packages-8A2BE2?style=for-the-badge&logo=nuget&logoColor=white" alt="components"/></a>
  <a href="modules"><img src="https://img.shields.io/badge/modules-6%20packages-FF6B35?style=for-the-badge&logo=databricks&logoColor=white" alt="modules"/></a>
  <a href="docs"><img src="https://img.shields.io/badge/docs-%E4%B8%AD%E6%96%87%E6%96%87%E6%A1%A3-2F81F7?style=for-the-badge&logo=readthedocs&logoColor=white" alt="docs"/></a>
  <a href="samples"><img src="https://img.shields.io/badge/samples-8%20projects-10B981?style=for-the-badge&logo=visualstudio&logoColor=white" alt="samples"/></a>
</p>

---

> **Findx 想解决的问题**：业务系统里那些「每个项目都要重写一遍」的东西 —— 模块装配、仓储与多租户、认证授权、事件总线、任务调度、工作流、文件存储 —— 全部做成可插拔的包。启动类里一行 `AddModules()` 完成注册，业务代码只写业务。

## ✨ 四个关键设计

| | 设计 | 效果 |
|---|---|---|
| 🧩 | **装配式模块** | 一个 NuGet 包 = 一个能力；`IScopeDependency` / `ISingletonDependency` 自动注册，不写装配代码 |
| 📐 | **约定优于配置** | 软删除、多租户、分表分库、审计、工作单元靠实体标注生效，不做层层包装 |
| 🔌 | **实现可替换** | 缓存、存储、服务发现、消息队列都面向接口，换实现只改配置键 |
| 🧪 | **示例即测试** | `samples/` 下每个组件都有可运行宿主，`tests/` 474 项单测兜底 |

## 🧭 能力全景

| 领域 | 能力 |
|---|---|
| 🧱 **基础设施** | 模块化与自动注入、Aspect、有序 Guid / 雪花 Id、Cron、锁（含续期）、对象池、一致性哈希、进程事件总线、领域事件、表达式扩展、对象映射、序列化、配置聚合、工具集（压缩 / CSV / 脱敏 / 加密 / 随机 / 校验） |
| 🗃 **数据访问** | 统一仓储、工作单元与事件、软删除、多租户、多数据源、分表分库、审计与脱敏、慢 SQL 事件、分页 |
| 🛡 **Web 与安全** | JWT / Cookie 认证、角色与资源权限、CRUD 控制器基类、防重 / 限速 / 租户 / 内网 / 事务过滤器、全局异常、Swagger、CORS、客户端 IP |
| 🔗 **通讯与集成** | Redis、RabbitMQ、WebSocket、声明式 WebApiClient（发现 / 熔断 / 降级 / 重试）、邮件、短信、通知（企微 / 钉钉 / 公众号 / 小程序） |
| 🗄 **文件存储** | `IFileStore` 门面 + `IFileStoreDriver` 驱动（本地 / MinIO）、上传 / 预览 / 缩略图 / 下载、Range 与 ETag、按 Id 取文件、孤儿巡检 |
| ⚙️ **业务组件** | 分布式调度（Master/Worker 选举、预取、重试、死信）、工作流（树形审批、会签 / 或签 / 顺签、超时扫描）、配置中心（客户端 + 服务端） |
| 🧩 **参考模块** | EleAdmin / EleAdminPlus 完整权限管理后端：用户、角色、菜单、机构、字典、文件，附建库脚本 |

## 🏗 分层架构

```text
┌──────────────────────────────────────────────────────────────┐
│  宿主应用 / 业务模块                                          │
│  WebHost · ERP · MES · 自研业务                              │
├──────────────────────────────────────────────────────────────┤
│  Findx.Module.EleAdminPlus*     权限管理参考实现              │
├──────────────────────────────────────────────────────────────┤
│  Findx.Extensions.*             Scheduler · Workflow · Notify │
│                                 AuditLogs · MinIO · ConfigSrv │
├──────────────────────────────────────────────────────────────┤
│  Findx.AspNetCore               模块化 · CRUD · 过滤器 · 异常 │
│  Findx.FreeSql · Findx.Security · Findx.Redis · WebApiClient  │
├──────────────────────────────────────────────────────────────┤
│  Findx                          核心接口与实现                │
│  仓储 · 工作单元 · 事件总线 · 锁 · Id · 存储 · 工具集         │
└──────────────────────────────────────────────────────────────┘
```

## ⚡ 30 秒上手

**① 引入包**

```bash
dotnet add package Findx
dotnet add package Findx.AspNetCore
dotnet add package Findx.FreeSql
dotnet add package Findx.Security
```

本地或内网源：

```bash
dotnet nuget add source <包目录> -n nuget.local
dotnet add package Findx --source nuget.local
```

**② 启动**

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFindx().AddModules();
builder.Services.AddControllers();
builder.Services.AddCorsAccessor();
builder.Services.AddWebSockets(x => x.KeepAliveInterval = TimeSpan.FromMinutes(2));

var app = builder.Build();

app.UseJsonExceptionHandler();
app.UseCorsAccessor().UseRouting();
app.UseFindx();
app.MapControllersWithAreaRoute();
app.UseFindxHosting();
```

**③ 配置**

```json
{
  "Findx": {
    "Storage": {
      "Default": "Folder",
      "Folder": {
        "DefaultFolder": "",
        "Host": "http://localhost:5000"
      },
      "Upload": { "MaxSizeMb": 50 }
    }
  }
}
```

> 长整型默认按字符串输出（`LongStringJsonConverter`），前端不需要处理 JS 精度丢失。

## 📂 仓库地图

```text
findx/
├── 📦 framework/   22 个可发布包 —— 核心、AspNetCore、FreeSql、Security、Redis…
├── 🧩 components/  7 个可发布包 —— 调度、工作流、通知、审计日志、配置中心、MinIO
├── 🏛 modules/     6 个可发布包 —— EleAdmin / EleAdminPlus 后端与建库脚本
├── 🎬 samples/     8 个可运行示例 —— WebHost、FileProbeHost、Scheduler 三件套…
├── 🧪 tests/       474 项单元测试
├── 📚 docs/        按主题拆分的开发文档与 SQL 脚本
└── 🖼 images/      文档配图
```

| 目录 | 一句话 |
|---|---|
| `framework/` | 框架主干，几乎每个包都可单独引用 |
| `components/` | 与业务无关的扩展能力，按需引入 |
| `modules/` | 完整权限管理模块，可直接当后台骨架 |
| `samples/` | 每个能力都有宿主，复制即用 |
| `tests/` | 单测覆盖核心扩展、仓储、缓存、调度、工作流 |

目标框架：主目标 `net6.0 / net8.0 / net10.0`，调度、工作流等组件额外保留 `net9.0`。

## 🗄 文件存储

存储按三层拆分，职责边界清晰：

| 层 | 类型 | 职责 |
|---|---|---|
| 🚪 门面 | `IFileStore` | 生成存储键、按组落盘、拼对外地址、删除 |
| 🔌 驱动 | `IFileStoreDriver` | 按 key 读写字节、返回 ETag 与长度；不生成 key、不拼 URL |
| 🧰 服务 | `IFileUploadService` / `IFileQueryService` | 上传落库、按 Id 集合批量取元数据与访问地址 |

切换对象存储只改配置：

```json
{
  "Findx": {
    "Storage": {
      "Default": "Minio",
      "Minio": {
        "Endpoint": "minio.example.com:9000",
        "AccessKey": "",
        "SecretKey": "",
        "Bucket": "findx",
        "UseSsl": true,
        "AutoCreateBucket": true,
        "PresignExpirySeconds": 300
      }
    }
  }
}
```

业务表引用文件时**只存 `fileId`**（多文件用 `jsonb` 存 id 数组），读取时一次批量回填：

```csharp
var refs = await _fileQueryService.GetByIdsAsync(photoIds, HttpContext.User, HttpContext.Request.Scheme);
// fileId / name / size / contentType / extension / url / downloadUrl / thumbnail
```

地址由服务按请求实时生成、不落库；换域名、换网关前缀都不需要改数据。详见 [docs/Findx.Storage.md](docs/Findx.Storage.md)。

## 📦 包清单

仓库内共 **35 个可发布包**，版本遵循 `11.1.<年份>.<MMDD>`。

<details open>
<summary><b>🧱 framework · 22 个</b></summary>

| 包 | 说明 |
|---|---|
| `Findx` | 核心：模块化、Aspect、缓存、仓储、工作单元、事件总线、锁、Id、Cron、工具集 |
| `Findx.AspNetCore` | 模块化构建、CRUD 基类、过滤器、异常处理、CORS、静态资源 |
| `Findx.FreeSql` | FreeSql 仓储实现：软删除、多租户、分表分库、工作单元、慢 SQL |
| `Findx.Security` | JWT / Cookie 认证，角色与资源权限 |
| `Findx.Redis` | Redis 客户端封装、缓存、分布式锁 |
| `Findx.Castle` | Castle 异步 AOP |
| `Findx.Configuration` | 配置中心客户端（长轮询热更新） |
| `Findx.Discovery` / `Findx.Discovery.Consul` | 服务发现与负载均衡（配置 / Consul） |
| `Findx.WebApiClient` | 声明式远程调用：服务发现、熔断、降级、重试 |
| `Findx.WebSocketCore` | WebSocket 客户端与服务端、会话管理 |
| `Findx.RabbitMQ` | 队列声明式消费、异常回调、自定义序列化 |
| `Findx.MailKit` / `Findx.NLog` | 邮件发送 / NLog 日志 |
| `Findx.Mapster` | 对象映射 |
| `Findx.Swagger` | 在线接口文档 |
| `Findx.ImageSharp` / `Findx.SkiaSharp` | 图片处理与验证码（SkiaSharp 支持中文字形回退） |
| `Findx.DinkToPdf` | HTML 转 PDF，内嵌 wkhtmltox |
| `Findx.Guids.NewId` | 有序 Guid |
| `Findx.IP` | IP 归属地解析 |
| `Findx.RulesEngine` | 规则引擎 |

</details>

<details open>
<summary><b>🧩 components · 7 个</b></summary>

| 包 | 说明 |
|---|---|
| `Findx.Extensions.Scheduler` | 分布式调度：Master/Worker 选举、预取窗口、重试、死信 |
| `Findx.Extensions.WorkflowCore` | 工作流引擎：树形审批、会签 / 或签 / 顺签、8 张表、超时扫描 |
| `Findx.Extensions.WorkflowCore.AspNetCore` | 工作流 REST API |
| `Findx.Extensions.Notify` | 通知：企业微信、钉钉、邮件、公众号、小程序订阅 |
| `Findx.Extensions.AuditLogs` | 审计日志（哈希链完整性校验） |
| `Findx.Extensions.ConfigurationServer` | 配置中心服务端 |
| `Findx.Extensions.Storage.Minio` | MinIO 存储驱动 |

</details>

<details open>
<summary><b>🏛 modules · 6 个</b></summary>

| 包 | 说明 |
|---|---|
| `Findx.Module.EleAdminPlus` | EleAdminPlus 后端服务实现 |
| `Findx.Module.EleAdminPlus.Shared` | 模型、DTO、VO、接口契约 |
| `Findx.Module.EleAdminPlus.WebAppApi` | 控制器与 HTTP 适配层 |
| `Findx.Module.EleAdmin.Mvc` | EleAdmin 后端 MVC 实现 |
| `Findx.Module.EleAdmin.Shared` | EleAdmin 模型与契约 |
| `Findx.Module.EleAdmin.WebAppApi` | EleAdmin 控制器层 |

</details>

建库脚本：`modules/db/findx_eleadminplus.sql`。

## 📚 文档

| 主题 | 文档 |
|---|---|
| 🧱 框架核心、实体约定、仓储、事件总线、锁、工具集 | [docs/Findx.md](docs/Findx.md) |
| 🧩 模块化与自动注入 | [docs/Module.md](docs/Module.md) |
| 🎭 Aspect 与审计 | [docs/Aspect.md](docs/Aspect.md) / [docs/Auditing.md](docs/Auditing.md) |
| ⚡ 缓存 | [docs/Cache.md](docs/Cache.md) |
| 🛡 认证授权 | [docs/Findx.Security.md](docs/Findx.Security.md) |
| 🌐 AspNetCore | [docs/Findx.AspNetCore.md](docs/Findx.AspNetCore.md) |
| 🗃 FreeSql 数据访问 | [docs/Findx.FreeSql.md](docs/Findx.FreeSql.md) |
| 🔴 Redis | [docs/Findx.Redis.md](docs/Findx.Redis.md) |
| 🗄 文件存储与前端接入 | [docs/Findx.Storage.md](docs/Findx.Storage.md) / [docs/Findx.Storage.Frontend.md](docs/Findx.Storage.Frontend.md) |
| 🧭 服务发现 | [docs/Findx.Discovery.md](docs/Findx.Discovery.md) / [docs/Findx.Discovery.Consul.md](docs/Findx.Discovery.Consul.md) |
| ⚙️ 分布式调度 | [docs/Findx.Extensions.Scheduler.md](docs/Findx.Extensions.Scheduler.md) |
| 🔀 工作流 | [docs/Findx.Extensions.WorkflowCore.md](docs/Findx.Extensions.WorkflowCore.md) |
| 🔔 消息通知 | [docs/Findx.Extensions.Notify.md](docs/Findx.Extensions.Notify.md) |
| 🎛 配置中心 | [docs/Findx.Configuration.md](docs/Findx.Configuration.md) |
| 📄 其余组件 | `docs/` 下同名文档 |

## 🛠 构建与发布

```bash
# 构建（Release，全量）
dotnet build Findx.ALL.sln -c Release --no-incremental

# 单元测试
dotnet test tests/Findx.UnitTests/Findx.UnitTests.csproj

# 打包（逐个项目输出到指定目录）
dotnet pack framework/Findx/Findx.csproj -c Release -o ./nupkgs
```

**版本规则**：`11.1.<年份>.<MMDD>`，一次发布建议统一 bump 全部包，避免依赖版本错配。

**发布顺序**：先发代码包，再执行数据库 DDL；涉及删列的脚本见 `docs/sql/`。

## 🎬 示例项目

| 项目 | 内容 |
|---|---|
| `samples/Findx.WebHost` | 综合示例：AOP、缓存、映射、消息管道、任务、WebApiClient、RabbitMQ |
| `samples/Findx.FileProbeHost` | 文件服务独立探针：上传、预览、缩略图、Range 下载、孤儿巡检（含回归脚本） |
| `samples/SchedulerServer` / `SchedulerWorker` / `SchedulerDemo` | 分布式调度服务端 / 执行端 / 演示 |
| `samples/WebApplication1` | 配置中心客户端 |
| `samples/ConsoleApp1` / `ConsoleApp2` | 控制台示例 |

---

<p align="center"><b>如果 Findx 帮你省下了搭脚手架的时间，点个 ⭐ Star 就是最好的支持</b></p>

<p align="center">
  <a href="https://github.com/q315523275/Findx/stargazers"><img src="https://img.shields.io/github/stars/q315523275/Findx?style=social" alt="Star"/></a>
  <a href="https://github.com/q315523275/Findx/network"><img src="https://img.shields.io/github/forks/q315523275/Findx?style=social" alt="Fork"/></a>
</p>

<p align="center"><sub><a href="LICENSE">MIT</a> © 2022 tianlaing</sub></p>
