# Findx 文档中心

> 按「能力」而不是按「目录」找文档。每篇文档顶部都标注了**归属包**与**目标框架**；只想要能跑起来的代码，直接看文中的 `csharp` 块。

- 📌 **第一次来** → 先读 [Findx.md](Findx.md) 的「模块化」章节，理解模块装配，再看具体包。
- 🔍 **只找一个能力** → 用下面的表格，按能力分组，倒数第二列是「需要引用哪个 NuGet 包」。
- 🧭 **文档存放约定** → 见文末 [附录 B](#附录-b文档约定)。

## 我想做什么

| 目标 | 从这里开始 | 大约需要 |
|---|---|---|
| 跑通一个宿主 | [Findx.md](Findx.md) → [Module.md](Module.md) → 仓库根 `README.md`「30 秒上手」 | 30 分钟 |
| 写一套 CRUD 接口 | [Findx.AspNetCore.md](Findx.AspNetCore.md) → [Findx.FreeSql.md](Findx.FreeSql.md) → [Findx.Security.md](Findx.Security.md) | 半天 |
| 接文件上传 / 预览 | [Findx.Storage.md](Findx.Storage.md) → [Findx.Storage.Frontend.md](Findx.Storage.Frontend.md) | 半天 |
| 做分布式定时任务 | [Findx.Extensions.Scheduler.md](Findx.Extensions.Scheduler.md) → [Cron.md](Cron.md) | 半天 |
| 做审批流 | [Findx.Extensions.WorkflowCore.md](Findx.Extensions.WorkflowCore.md) | 一天 |
| 发通知（企微 / 钉钉 / 邮件 / 公众号） | [Findx.Extensions.Notify.md](Findx.Extensions.Notify.md) | 半天 |
| 做配置热更新 | [Findx.Configuration.md](Findx.Configuration.md) | 1 小时 |
| 排查文件服务性能 | [Findx.Storage.LoadTest.md](Findx.Storage.LoadTest.md) | 按需 |
| 自己跑一遍性能基准 | [Findx.FreeSql.md](Findx.FreeSql.md#性能基准) → `benchmark/Findx.Benchmarks/README.md` | 10 分钟 |
| 看调度 / 通知的图文说明页 | [design/](design/) 下的 HTML | 随查 |

## 一、起步与总览

| 文档 | 内容 |
|---|---|
| [Findx.md](Findx.md) | 核心包总览：模块化、实体约定、仓储、工作单元、事件总线、锁、Id、工具集，**篇幅最长，优先看** |
| [Module.md](Module.md) | 模块化速查：`StartupModule`、模块等级与排序、依赖、加载控制 |
| [Aspect.md](Aspect.md) | 基于 Castle 的异步 AOP 拦截：定义拦截器、注册、使用 |
| [Auditing.md](Auditing.md) | 审计日志：触发方式、记录字段、存储扩展 |
| [Cache.md](Cache.md) | 缓存：本地 / Redis 两级、有效期类型、缓存键生成 |
| [ConsistentHash.md](ConsistentHash.md) | 一致性哈希：虚拟节点环、并发语义、使用场景 |
| [Cron.md](Cron.md) | Cron 表达式：`CronUtility.GetNextOccurrence` 与内置调度的关系 |

## 二、数据访问

| 文档 | 内容 | 包 |
|---|---|---|
| [Findx.FreeSql.md](Findx.FreeSql.md) | 统一仓储实现、软删除、多租户、多实例、分表分库、工作单元、慢 SQL、性能基准 | `Findx.FreeSql` |

## 三、Web 与安全

| 文档 | 内容 | 包 |
|---|---|---|
| [Findx.AspNetCore.md](Findx.AspNetCore.md) | 模块化构建、CRUD 基类、过滤器（防重 / 限速 / 租户 / 内网 / 事务）、全局异常、CORS | `Findx.AspNetCore` |
| [Findx.Security.md](Findx.Security.md) | JWT / Cookie 认证、角色与资源权限、`IFunctionStore` 动态端点 | `Findx.Security` |
| [Findx.Swagger.md](Findx.Swagger.md) | 在线接口文档、中文场景展示优化 | `Findx.Swagger` |

## 四、通讯与集成

| 文档 | 内容 | 包 |
|---|---|---|
| [Findx.Redis.md](Findx.Redis.md) | `IRedisClient`、分布式锁、多实例、独立序列化 | `Findx.Redis` |
| [Findx.RabbitMQ.md](Findx.RabbitMQ.md) | 队列声明式消费、异常回调、自定义序列化 | `Findx.RabbitMQ` |
| [Findx.WebSocketCore.md](Findx.WebSocketCore.md) | WebSocket 客户端 / 服务端、会话管理 | `Findx.WebSocketCore` |
| [Findx.WebApiClient.md](Findx.WebApiClient.md) | 声明式远程调用：服务发现、熔断、降级、超时 | `Findx.WebApiClient` |
| [Findx.Discovery.md](Findx.Discovery.md) | 服务发现与负载均衡（IP 哈希 / 最小连接 / 随机 / 轮询） | `Findx.Discovery` |
| [Findx.Discovery.Consul.md](Findx.Discovery.Consul.md) | 以 Consul 实现注册与发现 | `Findx.Discovery.Consul` |
| [Findx.MailKit.md](Findx.MailKit.md) | 邮件发送，重点解决中文编码 | `Findx.MailKit` |

## 五、组件（components）

| 文档 | 内容 | 包 |
|---|---|---|
| [Findx.Extensions.Scheduler.md](Findx.Extensions.Scheduler.md) | 分布式调度：Master/Worker、预取、重试、死信、集群鉴权 | `Findx.Extensions.Scheduler` |
| [Findx.Extensions.WorkflowCore.md](Findx.Extensions.WorkflowCore.md) | 树形审批流：9 张表、执行引擎、会签/或签/顺签、REST API | `Findx.Extensions.WorkflowCore`（+ `.AspNetCore`） |
| [Findx.Extensions.Notify.md](Findx.Extensions.Notify.md) | 统一通知出口：企微 / 钉钉 / 邮件 / 公众号 / 小程序 | `Findx.Extensions.Notify` |
| [Findx.Configuration.md](Findx.Configuration.md) | 配置中心**客户端**，长轮询热更新 | `Findx.Configuration` |

## 六、文件存储（专题）

| 文档 | 内容 | 适用对象 |
|---|---|---|
| [Findx.Storage.md](Findx.Storage.md) | `IFileStore` / `IFileStoreDriver` 分层、换后端、MinIO 配置 | 后端开发 |
| [Findx.Storage.Frontend.md](Findx.Storage.Frontend.md) | PC / 移动端接入：上传、预览、`fileId` 回填、缩略图 | 前端 / 移动端 |
| [Findx.Storage.LoadTest.md](Findx.Storage.LoadTest.md) | 回归与压力测试报告：范围、数据、结论 | 测试 / 运维 |

## 七、工具与扩展包

| 文档 | 内容 | 包 |
|---|---|---|
| [Findx.Castle.md](Findx.Castle.md) | 异步 AOP 的封装与使用 | `Findx.Castle` |
| [Findx.Mapster.md](Findx.Mapster.md) | 对象映射 | `Findx.Mapster` |
| [Findx.NLog.md](Findx.NLog.md) | 日志输出与内置配置 | `Findx.NLog` |
| [Findx.Playwright.md](Findx.Playwright.md) | HTML/URL 转 PDF、截图、抓取与网页自动化（Playwright 底层，替代并归档 Findx.DinkToPdf） | `Findx.Playwright` |
| [Findx.ImageSharp.md](Findx.ImageSharp.md) | 缩放 / 裁剪 / 压缩 / 灰度 / 水印 / 验证码 | `Findx.ImageSharp` |
| [Findx.SkiaSharp.md](Findx.SkiaSharp.md) | 与 ImageSharp 等价的能力，含中文文字渲染 | `Findx.SkiaSharp` |
| [Findx.RulesEngine.md](Findx.RulesEngine.md) | 规则校验、注册、执行 | `Findx.RulesEngine` |
| [Findx.Guids.NewId.md](Findx.Guids.NewId.md) | 有序 Guid（NewId） | `Findx.Guids.NewId` |
| [Findx.IP.md](Findx.IP.md) | 离线 IP 归属地查询 | `Findx.IP` |
| [Findx.Net.md](Findx.Net.md) | ⚠️ **预留包**：只有 csproj，无源码，暂不可用 | — |

## 八、设计稿与归档（design/）

| 文档 | 内容 |
|---|---|
| [design/scheduler-architecture.html](design/scheduler-architecture.html) | 调度组件图文说明页：目录、链路、协议、配置 |
| [design/notify-architecture.html](design/notify-architecture.html) | 通知组件图文说明页：3 张架构图 + 通道矩阵 |
| [design/scheduler-vs-xxljob-perf.html](design/scheduler-vs-xxljob-perf.html) | 调度组件与 XXL-JOB 的性能对比 |

> `design/` 是**过程资料**，不是使用文档：结论可能已过时，以对应包的正文为准。渲染中间产物放在 `design/assets/`。
>
> 内部评审记录（架构体检、各类日志与阶段报告）不随仓库分发，仅保留在本地 `docs/.local/`。

## 附录 A：SQL 脚本

| 脚本 | 用途 | 执行提示 |
|---|---|---|
| [sql/scheduler_v2.sql](sql/scheduler_v2.sql) | 分布式调度建表（MySQL 8.0+ / utf8mb4） | 首次启用调度时执行 |
| [sql/sys_file_records_size_index.sql](sql/sys_file_records_size_index.sql) | 文件表补 `Size` 列 + `Path` 索引 | MySQL 5.7+ / PG 12+，重复执行前先确认 |
| [sql/backfill_user_file_file_id.sql](sql/backfill_user_file_file_id.sql) | 老数据回填 `file_id`（由 path 反查） | **先跑校验，再跑更新**；软删与目录行跳过 |
| [sql/drop_file_snapshot_columns.sql](sql/drop_file_snapshot_columns.sql) | 删除冗余快照列 | 顺序不可反：**先发代码，再删列** |
| [sql/workflow_instance_version.sql](sql/workflow_instance_version.sql) | 流程实例乐观锁版本列 | 工作流升级增量脚本 |
| [sql/workflow_task_actor_source.sql](sql/workflow_task_actor_source.sql) | 任务参与者「来源」列 | 同上 |
| [sql/workflow_task_operation.sql](sql/workflow_task_operation.sql) | 任务操作记录表（转办 / 加签留痕） | 同上 |
| [sql/workflow_action_comment.sql](sql/workflow_action_comment.sql) | 操作记录支持「评论」类型 | 同上 |

## 附录 B：文档约定

1. **命名**：包文档用 `包名.md`；专题文档用主题名（如 `Cache.md`、`Cron.md`）；过程资料进 `design/`。
2. **头部三件套**：一级标题 + `> 归属：包名 ｜ 目标框架 ｜ 相关文档` + 一句话说明。
3. **代码块标注语言**：`csharp`、`json`、`sql`、`bash`、`text`。历史文档里的 ```js 块实际是 C#，改动时顺手改标注。
4. **图片**：全部放 `docs/images/`，用相对路径 `images/xxx.png` 引用。
5. **长文（> 400 行）**：一级标题下必须有一个 `> 目录`，列出二级标题锚点。
6. **包状态**：预留 / 未实现的包必须在文档首行标注 ⚠️，避免被误引用。
