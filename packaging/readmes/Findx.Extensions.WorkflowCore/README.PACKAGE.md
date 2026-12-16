# Findx.Extensions.WorkflowCore

FlowLong（飞龙）风格的树形节点驱动审批流组件：流程定义是一棵 JSON 树，节点只认自己的后继（`childNode`）；执行引擎 `FlowEngine` 统一处理会签、或签、顺签、并行、包容、条件、路由、触发器与子流程，数据落在 9 张表。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx.FreeSql`（不含 `Microsoft.AspNetCore.App`）
- 许可证：MIT

> 需要 `/api/flw/*` HTTP 接口时再引 `Findx.Extensions.WorkflowCore.AspNetCore`（额外依赖 `Findx.AspNetCore`）。

## 安装

```bash
dotnet add package Findx.Extensions.WorkflowCore
```

## 快速上手

本包**没有独立的 DI 扩展方法**，`WorkflowCoreModule` 随模块机制自动装配：

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 WorkflowCoreModule
```

```json
{
  "Findx": {
    "FreeSql": {
      "Enabled": true,
      "Primary": "Master",
      "Strict": true,
      "DataSource": {
        "Master": { "ConnectionString": "Server=.;Database=findx;Trusted_Connection=True;", "DbType": "SqlServer" }
      }
    },
    "Workflow": { "DataSource": "Master", "TimeoutEnabled": false, "TimeoutAction": "None" }
  }
}
```

引擎调用（发起 → 同意）：

```csharp
var engine = serviceProvider.GetRequiredService<IFlowEngine>();

var instance = await engine.StartAsync(new FlwStartArgs
{
    ProcessKey = "leave",
    BusinessKey = "LV-2026-0001",
    BusinessType = "hrm.leave",
    BusinessId = 0,
    Creator = new FlwCreator("1001", "张三"),
    Variables = new Dictionary<string, object> { ["days"] = 5 }
});

await engine.ApproveAsync(taskId, new FlwCreator("1002", "李总"), "同意");
```

## 主要能力

- 9 张表实体 + `IFlowEngine` 引擎，流程模型 JSON 校验、发布与版本切换
- 会签 / 或签 / 顺签、并行 / 包容汇聚、条件与路由分支、异常路径
- 驳回、回退指定节点、撤销、转办、加签 / 减签、跳转、强制终止
- 超时提醒与超时处理（`TimeoutAction`：`Remind` / `AutoApprove` / `AutoReject`）
- 扩展点 `IFlwActorProvider`（办理人解析）与 `IFlwTaskNotifier`（任务通知）

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Extensions.WorkflowCore.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues