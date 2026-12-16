# Findx.Extensions.Scheduler

轻量级分布式任务调度组件：**只依赖数据库 + HTTP**，不引入 Redis / MQ / 注册中心。作业定义持久化在 `scheduler_jobs`，Master 按 Cron 计算到期时刻并投递到具备该能力的 Worker，失败按指数退避重试，超限后隔离为死信等待人工放行。

作业实现复用 `Findx.Jobs` 的 `IJob`，同一份 Job 代码在内存版与分布式版通用。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx`、`Findx.AspNetCore`、`Findx.FreeSql`（数据源 `jobs`）
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Extensions.Scheduler
```

## 快速上手

定义作业（与内存版调度通用）：

```csharp
using Findx.Jobs.Client;
using Findx.Jobs.Common;

[Job(Name = "演示-问候", Description = "每 10 秒成功一次的示例任务")]
public class HelloJob : IJob
{
    public async Task<JobResult> RunAsync(JobExecuteContext context, CancellationToken cancellationToken = default)
    {
        context.LogRecorder.Info($"[HelloJob] 开始执行，任务={context.JobExecuteInfo.Name}");
        await Task.Delay(TimeSpan.FromMilliseconds(300), cancellationToken);
        return JobResult.Success;
    }
}
```

配置（启用调度端或执行端时必须同时满足 `Findx:Jobs:ScheduleType = Distributed` 且 `ClusterToken` 非空，否则启动直接抛异常）：

```json
{
  "Findx": {
    "Jobs": { "Enabled": true, "ScheduleType": "Distributed" },
    "Scheduler": {
      "NodeName": "scheduler-worker-1",
      "NodeAddress": "http://localhost:7101",
      "SchedulerEnabled": false,
      "WorkerEnabled": true,
      "ClusterToken": "replace-with-your-token",
      "MasterEndpoints": ["http://localhost:7100"]
    }
  }
}
```

建表：组件首次运行按实体自动建表，但唯一键与查询索引需手工执行 https://github.com/q315523275/Findx/blob/main/docs/sql/scheduler_v2.sql 。

## 主要能力

- 选主租约 + 节点心跳 + 任务能力清单，Master / Worker 可同进程或分离部署
- 到点扫描与批量领取、执行状态机、超时兜底、指数退避重试、死信隔离
- 执行账本、结果摘要与过程日志分批上报，按 `RetentionDays` 自动清理历史
- 并发、队列等在飞容量参数按机器能力自动推导，零配置即可运行
- 管理面 API，`IMasterLease` 等协调抽象可替换为 Redis / etcd / ZK 实现

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Extensions.Scheduler.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues