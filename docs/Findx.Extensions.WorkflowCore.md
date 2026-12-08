# Findx.Extensions.WorkflowCore

FlowLong（飞龙）风格的树形节点驱动审批流组件。流程定义是一棵 JSON 树，节点只认自己的后继（`childNode`），没有回溯连线；驳回、回退、复审回路通过"驳回 + 指定节点"或路由分支（`Route`）实现。核心是 9 张表的 JSON 模型 + 一个执行引擎（`FlowEngine`），会签、或签、顺签、并行、包容、条件、路由、触发器、子流程都在同一套驱动里处理。

> Nuget 包引用

| 包 | 内容 | 依赖 |
|---|---|---|
| `Findx.Extensions.WorkflowCore` | 9 张表实体、引擎、存储、审批面板服务 | `Findx.FreeSql`（**不含** `Microsoft.AspNetCore.App`） |
| `Findx.Extensions.WorkflowCore.AspNetCore` | `/api/flw/*` 控制器与控制器基类 | 上一包 + `Findx.AspNetCore` |

目标框架：`net6.0` / `net8.0` / `net10.0`。只有需要 HTTP 入口的宿主才引第二个包；控制台作业、调度节点引核心包即可，发布输出里不会出现 ASP.NET 程序集（边界由 `WorkflowCorePackagingTests` 反查引用程序集守护）。当前用户取自 `Findx.Security.ICurrentUser`，只在 Web 包的控制器基类里解析；引擎只吃 `FlwCreator`，不对 EleAdminPlus 的用户模型产生依赖。

> 本包无独立的 DI 扩展方法

通过 `StartupModule` 机制自动装配，两个包各自有一个模块，随引用自动发现：

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 WorkflowCoreModule / WorkflowCoreAspNetCoreModule
```

`WorkflowCoreAspNetCoreModule`（`ModuleLevel.Application`，`Order = 131`）只做一件事：把控制器所在程序集登记进 `ApplicationPartManager`，让 `/api/flw/*` 在 NuGet 引用形态下也能被 MVC 发现，不依赖框架的"候选程序集"启发式判断。

`WorkflowCoreModule`（`ModuleLevel.Application`，`Order = 130`）注册：

```csharp
services.Configure<WorkflowCoreOptions>(configuration.GetSection("Findx:Workflow"));

services.AddScoped<FlwStore>();              // 9 表读写
services.AddScoped<FlwTimeoutHandler>();     // 提醒与超时处理

services.TryAddScoped<IFlwActorProvider, DefaultFlwActorProvider>();  // 办理人解析扩展点
services.TryAddScoped<IFlwTaskNotifier, DefaultFlwTaskNotifier>();    // 通知扩展点
services.TryAddScoped<FlwBusinessAdapterRegistry>();                  // 业务单据适配器注册表

//  引擎协作者 + 门面：回调外呼 → 节点执行 → 命令/查询
services.TryAddScoped<FlwCallbackDispatcher>();
services.TryAddScoped<FlwTaskContextLoader>();
services.TryAddScoped<FlwChildProcessRunner>();
services.TryAddScoped<NodeExecutor>();
services.TryAddScoped<FlwSignService>();
services.TryAddScoped<FlowCommandService>();
services.TryAddScoped<FlowQueryService>();
services.TryAddScoped<IFlowEngine, FlowEngine>();

//  审批组件：面板 / 列表 / 发起页
services.TryAddScoped<FlwTimelineBuilder>();
services.TryAddScoped<FlwTaskListReader>();
services.TryAddScoped<FlwStartPageReader>();
services.AddScoped<FlwPanelService>();
```

两个 `TryAdd` 扩展点（以及适配器注册表）都可以被宿主 `Replace` 接管，不注册就用默认实现。

> 组件内部分层

引擎不再是单个 `partial` 上帝类，按职责拆到 `Engine` 子目录：

| 目录 | 内容 |
|---|---|
| `Engine/Runtime` | `FlowEngine`（门面）/ `FlowCommandService`（写）/ `FlowQueryService`（读）/ `NodeExecutor` / `FlwNodeAdvancer` / `FlwSession`（工作单元与提交后队列） |
| `Engine/Sign` | 会签、或签、顺签的建任务与推进判定（`FlwSignService` / `FlwSignPlan`） |
| `Engine/Business` | 业务适配器注册表、外呼分发、子流程启动 |
| `Engine/Model` | 模型解析、节点索引、条件求值、变量读写 |
| `Engine/Notify` | 默认任务通知实现 |
| `Storage` | `FlwStore` 按聚合拆分的读写方法 |
| `ServiceDefaults` | 审批面板、时间轴、待办/发起页读取、超时处理 |

> 目录
>
> - [Json 配置](#json-配置)
> - [九张表](#九张表)
> - [流程模型](#流程模型)
> - [引擎 API](#引擎-api)
> - [REST API](#rest-api)
> - [执行语义](#执行语义)
> - [超时提醒与超时处理](#超时提醒与超时处理)
> - [扩展点](#扩展点)
> - [业务单据外挂](#业务单据外挂)
> - [审批组件](#审批组件)
> - [性能与模型缓存](#性能与模型缓存)
> - [当前边界](#当前边界)
> - [接入检查清单](#接入检查清单)

## Json 配置

```json
{
  "Findx": {
    "FreeSql": {
      "Enabled": true,
      "Primary": "Master",
      "Strict": true,
      "DataSource": {
        "Master": {
          "ConnectionString": "Server=.;Database=findx;Trusted_Connection=True;",
          "DbType": "SqlServer"
        },
        "Workflow": {
          "ConnectionString": "Server=.;Database=findx_flow;Trusted_Connection=True;",
          "DbType": "SqlServer",
          "NameConvertType": "None",
          "UseAutoSyncStructure": true
        }
      }
    },
    "Workflow": {
      "DataSource": "Workflow",
      "TimeoutEnabled": true,
      "TimeoutAction": "Remind",
      "ScanBatchSize": 200
    },
    "Jobs": {
      "Enabled": true,
      "ScheduleType": "Simple"
    }
  }
}
```

> 9 张表的实体默认跟随主数据源；配置 `Findx:Workflow:DataSource` 后，模块启动时把该标识写入实体的 `EntityExtension.DataSource`（实体类上不写死，换库只改配置）

该标识必须能在 `Findx:FreeSql:DataSource` 下找到同名键，或命中某个数据源的 `DataSourceSharing` 别名。`Strict = true` 时缺失会直接抛异常；`Strict = false` 会静默回落到 `Primary` 库，工作流表会和业务表混在一个库里，不建议。

> 组件配置（`Findx:Workflow`）

| 配置项 | 默认值 | 说明 |
|---|---|---|
| `DataSource` | 空 | 9 张表归属的数据源标识。为空跟随主数据源；推荐用 `DataSourceSharing` 别名到主库，兼得独立标识与共用事务 |
| `TimeoutEnabled` | `false` | 是否启用任务提醒与超时扫描。**默认关闭**，开启后才会改动任务数据 |
| `TimeoutAction` | `None` | 到期处理动作：`None` / `Remind` / `AutoApprove` / `AutoReject` |
| `ScanBatchSize` | `200` | 单次扫描任务数量上限 |

> 调度配置（`Findx:Jobs`）

| 配置项 | 说明 |
|---|---|
| `Enabled` | 是否启用 `Findx.Jobs`。为 `false` 时超时作业不会被调度，工作流本身仍可正常审批 |
| `ScheduleType` | `Simple` 走内存版调度，`Distributed` 走分布式调度。**组件里的 Job 类不需要区分**，同一个 `IJob` 实现两边通用，由宿主在这决定 |

`FlwTaskTimeoutJob` 打了 `[Job(Cron = "0 * * * * ?")]`，`JobFinder` 会扫所有已加载程序集里的 `IJob` 自动注册，**不需要手工 `services.AddTransient`**。

## 九张表

表名采用下划线，C# 属性与列名采用大驼峰（`NameConvertType = None`）。

| 表 | 说明 | 关键字段 |
|---|---|---|
| `flw_process` | 流程定义 | `Code` / `Name` / `Type` / `Version` / `Status`（0 不可用 / 1 可用 / 2 历史版本）/ `ModelContent`（JSON 树）/ `InstanceUrl` / `UseScope` |
| `flw_instance` | 运行中的流程实例 | `ProcessId` / `ProcessKey` / `ProcessName` / `InstanceState` / `ParentInstanceId` / `InstanceNo` / `BusinessCode` / `Variable`（变量 JSON）/ `CurrentNodeCode` / `CurrentNodeName` / `ExpireTime` |
| `flw_instance_his` | 实例归档 | 同活动实例，另加 `Status` / `EndTime` / `Duration`（耗时） |
| `flw_instance_ext` | 实例模型快照 | `InstanceId` / `ProcessId` / `ProcessName` / `ProcessType` / `ModelContent` |
| `flw_task` | 活动任务 | `InstanceId` / `ParentTaskId` / `TaskKey` / `TaskName` / `TaskType` / `PerformType` / `Variable` / `ExpireTime` / `RemindTime` / `RemindRepeat` / `Viewed` / `AssignorId` |
| `flw_task_his` | 任务归档 | 同活动任务，另加 `CallProcessId` / `CallInstanceId` / `FinishTime` / `TaskState` / `Duration` / `Comment` / `Action` |
| `flw_task_actor` | 任务参与者 | `TaskId` / `InstanceId` / `ActorId` / `ActorName` / `ActorType`（0 用户 / 1 角色 / 2 部门）/ `Source`（0 预设 / 1 并加签）/ `Weight` / `AgentId` |
| `flw_task_actor_his` | 参与者归档 | 结构同活动表，`FlwHisTaskActorInfo` 直接继承 `FlwTaskActorInfo` |
| `flw_task_operation` | 任务操作记录 | 转办 / 加签 / 减签 / 评论这类**不结束任务**的动作用：`InstanceId` / `TaskId` / `TaskKey` / `TaskName` / `Action` / `OperatorId` / `TargetActorId` / `Comment` |

> 三个要点

1. `flw_instance_ext` 是**发起时复制的一份模型快照**，之后修改流程定义不影响在途实例，这是"模型版本化"的关键
2. 任务办结时活动表记录**移到**历史表，活动表不再有该任务，所以"活动任务 = 待办"可以直接查 `flw_task`
3. `flw_task_actor_his` 保留办理痕迹，`flw_task_operation` 保留**未结束任务**的操作痕迹（转办、加签、减签、评论）；两条链路合起来才是完整追溯

## 流程模型

模型 JSON 结构：

```json
{
  "processKey": "leave",
  "processName": "请假审批",
  "root": {
    "nodeKey": "root",
    "nodeName": "发起人",
    "type": 0,
    "childNode": { },
    "conditionNodes": [ ],
    "parallelNodes": [ ]
  }
}
```

- `childNode`：唯一后继节点
- `conditionNodes`：条件分支的子分支列表（条件 / 路由使用）
- `parallelNodes`：并行 / 包容分支的子分支列表

### 节点类型

| 类型 | 值 | 行为 |
|---|---|---|
| `Root` | 0 | 发起节点，模型根 |
| `Approval` | 1 | 审批节点，创建任务并**阻塞**，等办理人处理 |
| `CarbonCopy` | 2 | 抄送节点，创建任务但**不阻塞**，直接走后继 |
| `Condition` | 3 | 条件分支，走第一个表达式成立的分支，必须有默认分支 |
| `Parallel` | 4 | 并行分支，不判条件，所有分支都走，汇聚时等全部到达 |
| `Inclusive` | 5 | 包容分支，只走成立的分支，汇聚时只等被选中的分支 |
| `Route` | 6 | 路由分支，按条件把流程**重定向**到 `targetNodeKey`，用于驳回返工、复审回路 |
| `Trigger` | 7 | 触发器，创建挂起任务，等外部回调或人工完成 |
| `CallProcess` | 8 | 子流程，启动子实例并挂起父实例，子流程通过后自动唤醒 |

### props

| 字段 | 类型 | 说明 |
|---|---|---|
| `assignee` | 数组 | 办理人，元素 `{ type, id, name, weight }` |
| `performType` | 数字 | 参与类型：`0` 单人 / `1` 会签 / `2` 或签 / `3` 顺签 |
| `expireDay` | 数字 | 期望完成天数，`0` 表示不限 |
| `remindDay` | 数字 | 到期前提前提醒天数，`0` 表示不提醒 |
| `remindRepeat` | 数字 | 提醒重复间隔（分钟），`0` 表示只提醒一次 |
| `expression` | 字符串 | 分支条件表达式（条件 / 包容 / 路由分支使用） |
| `targetNodeKey` | 字符串 | 路由分支成立后的目标节点 key |
| `autoApprove` | 布尔 | 无办理人时是否自动通过 |
| `triggerType` / `triggerArgs` | 字符串 | 触发器类型与参数 |
| `delayTime` | 字符串 | 延时时长，格式如 `7:d`、`30:m` |
| `callProcessKey` | 字符串 | 子流程编码，为空校验不通过 |
| `extend` | 对象 | 前端设计器保留字段，引擎不解释 |

### 办理人

| `type` | 说明 |
|---|---|
| `user` | 直接指定用户，`id` 为用户 ID |
| `creator` | 流程发起人本人 |
| `role` | 角色，`id` 为角色编码，匹配时用 `FlwCreator.RoleIds` |
| `dept` | 部门，`id` 为部门 ID，匹配时用 `FlwCreator.DeptId` |
| `superior` | 上级领导。**依赖组织架构，默认实现会跳过并告警**，需要宿主实现 `IFlwActorProvider` |

### 条件表达式

| 能力 | 写法 |
|---|---|
| 逻辑 | `&&` / `||` / `!`，可用括号改变优先级 |
| 比较 | `==` `!=` `>` `>=` `<` `<=` |
| 字符串包含 | `contains` / `not contains`，如 `reason contains '年假'` |
| 空值判断 | `empty(x)` / `notEmpty(x)` |
| 变量引用 | `days` 或 `${days}` |
| 字面量 | 数字、`true` / `false`、单双引号字符串 |

> 三条硬规则

1. 括号子表达式会递归回顶层求值，`(a || b) && c` 能正确解析
2. **裸标识符必须是变量**，变量缺失视为 `null`；字符串字面量必须加引号，否则 `missing` 这种写法会被当成布尔真
3. 数值一律按 `decimal` 比较，避免浮点误差

### 校验规则

`POST /api/flw/model/publish` 和引擎 `StartAsync` 都会走同一套校验，任一条不满足直接抛 `FlwModelException`：

- `root` 必须存在且 `type = 0`
- 所有节点 `nodeKey` 非空且**全局唯一**
- `type = 1` 的审批节点必须有 `assignee`，或显式 `autoApprove = true`
- 条件分支容器必须包含**至少一个 `expression` 为空的默认分支**
- 路由分支（带 `expression` 的）必须配置 `targetNodeKey`，且目标节点必须存在于模型中
- `type = 8` 的子流程节点必须配置 `callProcessKey`

### 设计器节点配置（`props.extend`）

`FlwNodeProps.Extend` 是留给前端设计器的扩展属性，随 `modelContent` 原样保存，引擎默认忽略。
ERP 的审批流程设计器把以下配置放在这里：

| 键 | 含义 | 运行期是否生效 |
|---|---|---|
| `approverType` / `isHandler` | 审批人员类型 / 仅办理不做决策 | 否（设计意图） |
| `formPermissions` | 字段级 可编辑/只读/隐藏 | 否（需宿主渲染表单时消费） |
| `timeoutAction` / `remindEnabled` | 节点级超时动作与提醒 | 超时动作由全局 `FlwTimeoutHandler` 决定 |
| `operations.transfer / addSign / reduceSign / rejectBack` | 允许转交 / 加签 / 减签 / 回退 | **是**，`panel.actions` 会据此过滤 |
| `rejectPolicy` | `prev` 上一节点 / `creator` 发起人 / `specified` 指定节点 / `terminate` 终止 | **是**，`panel.rejectPolicy` 下发给前端 |
| `rejectTargetKey` | `specified` 时的目标节点 key | **是** |

`FlwPanelService.ApplyNodeSettings` 在填充面板时按当前任务 `taskKey` 找到节点，把设计态配置变成运行期行为。
驳回不再是全局二选一：默认 `prev`（退回上一节点），也可按节点配置直接终止流程，
前端 `doAction` 相应传 `endProcess` / `targetNodeKey`。

条件分支的条件组保存在分支节点 `props.extend.groups`（组内 `&&`、组间 `||`），
同时生成 `props.expression` 供 `FlwConditionEvaluator` 求值，例如 `${amount} > 1000`。
标准审批提交 `formData` 时，除写入 `Variables["__form__"]` 外，还会把表单字段平铺到顶层变量，
否则 `${字段}` 取不到值。

> 并行分支的每个分支必须至少有一个子节点；设计器对空分支自动补一个
> `assignee: [] + autoApprove: true` 的占位节点，避免引擎执行 `branch.childNode` 时空指针。

### 完整示例

`Samples/leave-flow.json`：

```json
{
  "processKey": "leave",
  "processName": "请假审批",
  "root": {
    "nodeKey": "root", "nodeName": "发起人", "type": 0,
    "childNode": {
      "nodeKey": "leaderApprove", "nodeName": "直属主管审批", "type": 1,
      "props": {
        "assignee": [ { "type": "user", "id": "1001", "name": "张主管" } ],
        "performType": 0, "expireDay": 1, "remindDay": 1
      },
      "childNode": {
        "nodeKey": "daysJudge", "nodeName": "请假天数判断", "type": 3,
        "childNode": {
          "nodeKey": "hrCopy", "nodeName": "人事抄送", "type": 2,
          "props": { "assignee": [ { "type": "dept", "id": "2001", "name": "人事部" } ] }
        },
        "conditionNodes": [
          {
            "nodeKey": "daysSmall", "nodeName": "三天以内", "type": 3,
            "props": { "expression": "days <= 3" },
            "childNode": {
              "nodeKey": "hrRecord", "nodeName": "人事备案", "type": 1,
              "props": { "assignee": [ { "type": "role", "id": "hr", "name": "人事角色" } ] }
            }
          },
          {
            "nodeKey": "daysLarge", "nodeName": "超过三天", "type": 3, "props": {},
            "childNode": {
              "nodeKey": "gmCountersign", "nodeName": "总经理会签", "type": 1,
              "props": {
                "assignee": [
                  { "type": "user", "id": "1002", "name": "李总" },
                  { "type": "user", "id": "1003", "name": "王总" }
                ],
                "performType": 1, "expireDay": 2
              }
            }
          }
        ]
      }
    }
  }
}
```

注意：`daysLarge` 这个分支没有 `expression`，它就是默认分支，任何不满足 `days <= 3` 的实例都走这里。

## 引擎 API

```csharp
public interface IFlowEngine
{
    Task<FlwInstanceInfo> StartAsync(FlwStartArgs args, CancellationToken ct = default);

    Task ApproveAsync(long taskId, FlwCreator actor, string comment = null, Dictionary<string, object> variables = null, CancellationToken ct = default);
    Task RejectAsync(long taskId, FlwCreator actor, string comment = null, string targetNodeKey = null, bool endProcess = false, CancellationToken ct = default);
    Task RevokeAsync(long instanceId, FlwCreator actor, string comment = null, CancellationToken ct = default);
    Task TransferAsync(long taskId, FlwCreator actor, FlwCreator target, CancellationToken ct = default);
    Task AddSignAsync(long taskId, FlwCreator actor, List<FlwActorModel> actors, CancellationToken ct = default);
    Task ReduceSignAsync(long taskId, FlwCreator actor, List<string> actorIds, CancellationToken ct = default);
    Task JumpAsync(long taskId, FlwCreator actor, string targetNodeKey, string comment = null, CancellationToken ct = default);
    Task TerminateAsync(long instanceId, FlwCreator actor, string comment = null, CancellationToken ct = default);
    Task<bool> RevokeFinishedByBusinessAsync(string businessType, long businessId, FlwCreator actor, string comment = null, CancellationToken ct = default);
    Task CompleteTriggerAsync(long taskId, FlwCreator actor, string comment = null, CancellationToken ct = default);

    Task<List<FlwTaskInfo>> GetTodoTasksAsync(FlwCreator actor, int skip = 0, int top = 100, CancellationToken ct = default, string businessType = null);
    Task<List<FlwHisTaskInfo>> GetDoneTasksAsync(FlwCreator actor, int skip = 0, int top = 100, CancellationToken ct = default, string businessType = null);
    Task<FlwInstanceInfo> GetInstanceAsync(long instanceId, CancellationToken ct = default);
    Task<FlwInstanceDetail> GetInstanceDetailAsync(long instanceId, CancellationToken ct = default);
}
```

几个容易踩的参数语义：

- `ReduceSignAsync` 只能撤销**并加签**进来的人（见 `FlwTaskActorInfo.Source`），预设审批人、转办来的人都会被拒
- `RevokeFinishedByBusinessAsync` 是给业务**反审核**用的：只把实例状态改为「已撤销」，不回调业务适配器，单据状态由调用方自己回写
- `TerminateAsync` 刻意不校验发起人（管理员作废场景），Controller 层需要自己加权限点
- `GetTodoTasksAsync` / `GetDoneTasksAsync` 的 `businessType` 会下推到 SQL，分页在库里完成，不要取回内存再过滤

> 发起 → 办结

```csharp
var engine = serviceProvider.GetRequiredService<IFlowEngine>();

//  发起：processKey 与 processId 二选一，variables 供条件分支使用
var instance = await engine.StartAsync(new FlwStartArgs
{
    ProcessKey = "leave",
    BusinessKey = "LV-2026-0001",
    BusinessType = "hrm.leave",
    BusinessId = 0,
    Creator = new FlwCreator("1001", "张三"),
    Variables = new Dictionary<string, object> { ["days"] = 5, ["reason"] = "年假返乡" }
});

//  办结：会签 / 或签 / 顺签由节点 performType 决定，调用方只管"我同意了"
await engine.ApproveAsync(taskId, new FlwCreator("1002", "李总"), "同意", new Dictionary<string, object> { ["amount"] = 1200 });

//  驳回：不指定目标节点则回退上一审批节点；endProcess = true 直接结束为"拒绝"
await engine.RejectAsync(taskId, new FlwCreator("1002", "李总"), "金额需重新核算", targetNodeKey: null, endProcess: false);
```

`FlwStartArgs` 的关键字段：`ProcessKey` / `ProcessId`（二选一，`ProcessId` 优先）、`BusinessType` / `BusinessId`（业务锚点，`BusinessType` 为空时取流程定义上的值）、`BusinessKey`（落到 `flw_instance.BusinessCode`，DTO 与实体字段名不同）、`InstanceNo`（为空自动生成）、`Priority`、`ExpireTime`。

## REST API

本节接口由 `Findx.Extensions.WorkflowCore.AspNetCore` 提供；只引核心包时这些路由不会注册，访问返回 404（这是拆包后唯一"静默"的失败模式，升级时请显式加包引用）。

控制器统一 `[Area("flw")]`，路由前缀 `/api/flw`。当前操作人取 `Findx.Security.ICurrentUser`（含 `UserId` / `Nickname` / `OrgId` / 角色声明），不需要前端传。审批面板相关接口见后文「审批组件」一节。

> 流程定义 `/api/flw/model`

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/api/flw/model/page` | 流程定义分页 |
| GET | `/api/flw/model/business-types` | 已注册适配器的业务模块清单（设计器选择业务类型用，带 `DisplayName`） |
| GET | `/api/flw/model/business-fields?businessType=` | 该业务可用的条件字段（设计器条件分支下拉用） |
| POST | `/api/flw/model/add` | 新增定义（主键显式用雪花生成，不再出现 `Id = 0`） |
| POST | `/api/flw/model/edit` | 编辑定义 |
| GET | `/api/flw/model/detail?id=` | 详情（含完整 `ModelContent`） |
| POST | `/api/flw/model/publish?id=` | 发布：校验模型 JSON，同编码旧版本置 `Status = 2` |
| POST | `/api/flw/model/disable?id=` | 停用定义 |
| POST | `/api/flw/model/delete` | 删除定义，body 是 `List<long>`（不是 JSON 对象） |

> 实例 `/api/flw/instance`

| 方法 | 路径 | 说明 |
|---|---|---|
| POST | `/api/flw/instance/start` | 发起流程 |
| POST | `/api/flw/instance/revoke` | 撤销（仅发起人） |
| POST | `/api/flw/instance/terminate` | 强制终止（管理员/业务作废）。**只带 `[Authorize]`，权限点由宿主补** |
| GET | `/api/flw/instance/detail?instanceId=` | 实例详情（活动任务 + 历史任务 + 时间轴） |
| GET | `/api/flw/instance/page` | 实例分页 |

> 任务 `/api/flw/task`

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/api/flw/task/todo?skip=&top=` | 我的待办 |
| GET | `/api/flw/task/done?skip=&top=` | 我的已办 |
| POST | `/api/flw/task/approve` | 同意 |
| POST | `/api/flw/task/reject` | 拒绝 / 驳回（`targetNodeKey` / `endProcess`） |
| POST | `/api/flw/task/transfer` | 转办 |
| POST | `/api/flw/task/addSign` | 加签 |
| POST | `/api/flw/task/reduceSign` | 减签（只能减并加签进来的人） |
| POST | `/api/flw/task/jump` | 跳转到指定节点 |

> 触发器任务没有 HTTP 完成入口

`CompleteTriggerAsync` 只提供引擎方法：触发器节点建的是挂起任务，由定时器、MQ 消费者或业务回调拿到 `taskId` 后自行调引擎完成。不给匿名 HTTP 入口是刻意的，避免任意登录用户直接放行挂起流程。

> 发起、同意

```bash
curl -X POST http://localhost:8000/api/flw/instance/start \
  -H "Content-Type: application/json" \
  -d '{"processKey":"leave","businessType":"hrm.leave","businessKey":"LV-2026-0001","variables":{"days":5,"reason":"年假"}}'

curl -X POST http://localhost:8000/api/flw/task/approve \
  -H "Content-Type: application/json" \
  -d '{"taskId":1024,"comment":"同意","variables":{"amount":1200}}'
```

> 发布流程定义

```bash
# 先 add 或 edit 写入 ModelContent，再按 id 发布
curl -X POST "http://localhost:8000/api/flw/model/publish?id=1"
```

发布时会做完整模型校验，模型不合法直接返回失败原因（如"条件分支节点[请假天数判断]缺少默认分支"），不会写库。

## 执行语义

### 发起与推进

```
StartAsync
  ├─ 取流程定义 → 解析模型 → 校验（FlwModelParser）
  ├─ 写 flw_instance + flw_instance_his + flw_instance_ext（模型快照）
  └─ NodeExecutor 从 root.childNode 开始执行
        Approval      → 解析办理人 → 建任务 + 参与者 → 停
        CarbonCopy    → 建任务 → 继续 childNode（不阻塞）
        Condition     → 求值选中分支 → 进分支首节点
        Parallel      → 选中全部分支 → 逐个进首节点（记 __branches__）
        Inclusive     → 选中成立的分支 → 逐个进首节点（记 __branches__）
        Route         → 命中分支的 targetNodeKey → 跳转
        Trigger       → 建挂起任务 → 停
        CallProcess   → 启动子实例 → 父实例挂 Trigger 任务 → 停
```

一次流程操作（发起、办结、驳回、跳转等）的 9 表写入共享同一个 `IUnitOfWork` 事务，中途抛异常整体回滚，不会出现"任务归档了但实例没推进"的中间态。所有推进判定收敛在 `FlwNodeAdvancer`，会签/顺签/汇聚的"要不要继续走"只有一处实现。

### 会签 / 或签 / 顺签

| `performType` | 建任务 | 推进条件 |
|---|---|---|
| `0` 单人 | 一个任务 | 该任务办结即推进 |
| `1` 会签 | 每人一个任务 | 同节点所有活动任务都办结才推进 |
| `2` 或签 | 每人一个任务 | 任一办结即推进，其余任务自动归档为完成 |
| `3` 顺签 | **只给第一人建任务**，其余排队 | 每办结一人就给下一位建任务，最后一人办结才推进 |

顺签的排队人员序列化在任务变量 `__sequence_actors__` 里，`FlwStore.SetSequenceActorsAsync / GetSequenceActors` 负责存取，所以中途转办、加签不会打乱队列顺序。

### 并行 / 包容汇聚

进入分支时把"被选中的分支根列表"写进实例变量 `__branches__{分支节点key}`；任务办到分支末端时把已完成的分支根累加进 `__join__{分支节点key}`，两个集合覆盖后才进入汇聚节点一次，避免多分支同时推进导致重复触发。

节点在解析阶段就标了 `BranchParentKey`（所属分支节点）与 `BranchRootKey`（所属分支根），引擎靠这两个标记判断"我在哪个分支里、是不是最后一人"。

### 异常路径

| 动作 | 行为 |
|---|---|
| 驳回（`endProcess = false`） | 归档同节点全部任务为 `Rejected`；回退目标由 `targetNodeKey` / 节点 `rejectPolicy` 决定（默认上一审批节点）。目标是模型根时按"退回发起人"处理：实例结束为 `Rejected`，由发起人改完重发，不再让同一批人重审 |
| 驳回（`endProcess = true`） | 直接结束实例，状态 `Rejected` |
| 撤销 | 仅发起人可撤销（比对 `CreatorId`）；全部活动任务归档为 `Revoked`，实例结束 |
| 强制终止 | 不校验发起人，实例置 `Terminated`，活动任务批量归档；HTTP 入口需宿主补权限点 |
| 反审核撤销 | `RevokeFinishedByBusinessAsync` 只改实例状态，不回调适配器，单据状态由调用方回写 |
| 转办 | 旧参与者写历史留痕，替换为目标用户；`flw_task_operation` 记 `Action = Transfer` 与目标人 |
| 加签 | 追加参与者（`Source = ConcurrencySign`），记 `Action = AddSign`；会签语义下需都办完才推进 |
| 减签 | 只允许撤并加签进来的人；任务仍活动时记 `Action = ReduceSign`，被撤人任务行归档为 `Terminated` |
| 跳转 | 当前节点任务归档为 `Jump`，直接从 `targetNodeKey` 继续 |
| 评论 | 写 `flw_task_operation`（`Action = Comment`），不再塞进实例变量，避免被变量整列写回冲掉 |
| 子流程 | 父实例挂 `Trigger` 任务；子流程实例通过后自动唤醒父实例继续 |
| 触发器回调 | 外部调 `CompleteTriggerAsync` 后继续 `childNode`；`triggerType` / `delayTime` 仅建模，不自动调度 |

### 状态枚举

任务状态（`FlwTaskState`）：`Active 0` / `Jump 1` / `Completed 2` / `Rejected 3` / `Revoked 4` / `Timeout 5` / `Terminated 6` / `RejectTerminated 7`

实例状态（`FlwInstanceState`）：`Running 0` / `Approved 1` / `Rejected 2` / `Revoked 3` / `Timeout 4` / `Terminated 5`

任务动作（`FlwTaskAction`）：`Agree 0` / `Reject 1` / `Revoke 2` / `Transfer 3` / `AddSign 4` / `ReduceSign 5` / `Jump 6` / `AutoComplete 7` / `Comment 8`

## 超时提醒与超时处理

节点 `props` 配 `expireDay` + `remindDay` + `remindRepeat`，创建任务时写入 `flw_task.ExpireTime` / `RemindTime` / `RemindRepeat`：

```json
"props": {
  "assignee": [ { "type": "user", "id": "1001", "name": "张主管" } ],
  "expireDay": 3,
  "remindDay": 1,
  "remindRepeat": 60
}
```

- `ExpireTime = 现在 + expireDay 天`
- `RemindTime = 到期前 remindDay 天`，若该时点已过则**不提醒**（避免流程一发起就弹提醒）
- `remindRepeat > 0` 且未越过到期时间时，按分钟继续提醒；否则只提醒一次

`FlwTaskTimeoutJob` 每分钟扫一次（`Cron = "0 * * * * ?"`），两类处理：

| 场景 | 处理 |
|---|---|
| `RemindTime <= now` | 调 `IFlwTaskNotifier` 通知办理人，再推进下一次提醒时间 |
| `ExpireTime <= now` | 按 `TimeoutAction`：`Remind` 只通知；`AutoApprove` / `AutoReject` 以任务上的**用户办理人**名义调引擎办结，意见写"系统超时自动通过/拒绝" |

处理完会清空 `ExpireTime` / `RemindTime` / `RemindRepeat`，避免下一轮重复触发；实例已结束但任务残留的，直接清时限不再处理。

### 通知下发：走核心包 IUserNotifier 契约

`IFlwTaskNotifier` 是审批侧的通知扩展点，默认实现 `DefaultFlwTaskNotifier` 写运行时日志后，
把通知转成框架核心包的 `IUserNotifier` 契约下发：

| 场景 | 行为 |
|---|---|
| 宿主未接入任何通知通道 | 容器里是 `NullUserNotifier`，只记 Debug 日志，不抛异常 |
| 接入 `Findx.Extensions.Notify` | 由 `NotifySender` 实现，按 `Findx:Notify:DefaultChannels` 广播到企微/钉钉/邮件/微信 |
| 需要自定义文案或渠道 | 注册自己的 `IFlwTaskNotifier` 覆盖默认实现 |

核心包只放三个类型，不依赖任何厂商 SDK，所以审批组件不必引用通知组件：

```csharp
public interface IUserNotifier
{
    Task SendAsync(UserNotification notification, CancellationToken cancellationToken = default);
}

public class UserNotification
{
    public string[] Receivers { get; set; }        // 用户标识，语义由实现解释
    public string Title { get; set; }
    public string Content { get; set; }
    public bool IsMarkdown { get; set; }
    public BusinessAnchor Business { get; set; }   // 关联单据，接收方据此跳转
    public IDictionary<string, object> Data { get; set; }
}

public class BusinessAnchor
{
    public string BusinessType { get; set; }       // pms.order
    public string BusinessId { get; set; }
    public string BusinessCode { get; set; }       // CGDD2611150001
    public string Title { get; set; }
    public string Url { get; set; }
}
```

> 安全默认

- `TimeoutEnabled` 默认 `false`，不配就只注册不动作
- 办理人只有角色/部门、没有具体用户时**跳过并告警**，不会拿错人代签
- 超时动作抛 `FlwEngineException` 时记录告警并跳过，不影响其它任务

> 用内存还是分布式调度

组件只在 `Jobs/FlwTaskTimeoutJob.cs` 里实现 `IJob`，不关心调度实现。宿主配 `Findx:Jobs:ScheduleType`：

- `Simple`：走 `Findx.Jobs` 内存版（单机、无外部依赖）
- `Distributed`：走分布式调度组件（多实例下同一作业只跑一次）

## 扩展点

### 办理人解析（`IFlwActorProvider`）

各平台的组织模型不同，"取上级""取部门负责人"没法在组件里硬编码，所以抽成接口：

```csharp
public interface IFlwActorProvider
{
    Task<List<FlwTaskActorInfo>> ResolveAsync(FlwActorResolveContext context, CancellationToken ct = default);
}

public class FlwActorResolveContext
{
    public FlwInstanceInfo Instance { get; set; }
    public FlwNodeModel Node { get; set; }
    public FlwCreator Creator { get; set; }
}
```

宿主实现示例（把 `superior` 解析成发起人的直属上级，其余类型沿用默认实现）：

```csharp
public class MyFlwActorProvider : IFlwActorProvider
{
    private readonly IOrgService _orgService;
    private readonly DefaultFlwActorProvider _default;

    public MyFlwActorProvider(IOrgService orgService, DefaultFlwActorProvider defaultProvider)
    {
        _orgService = orgService;
        _default = defaultProvider;
    }

    public async Task<List<FlwTaskActorInfo>> ResolveAsync(FlwActorResolveContext context, CancellationToken ct = default)
    {
        var assignees = context.Node.Props?.Assignee ?? [];

        //  没有 superior 时整体交给默认实现
        if (assignees.All(x => x.Type != "superior"))
            return await _default.ResolveAsync(context, ct);

        var result = new List<FlwTaskActorInfo>();
        foreach (var actor in assignees)
        {
            if (actor.Type != "superior")
            {
                //  user / creator / role / dept 的映射与默认实现一致，示例按 user 处理
                result.Add(new FlwTaskActorInfo { ActorId = actor.Id, ActorName = actor.Name, ActorType = FlwActorType.User });
                continue;
            }

            var leader = await _orgService.GetLeaderAsync(context.Creator.Id, ct);
            if (leader != null)
                result.Add(new FlwTaskActorInfo { ActorId = leader.Id, ActorName = leader.Name, ActorType = FlwActorType.User });
        }
        return result;
    }
}

//  注册（在 AddModules 之后 Replace，否则会被 TryAdd 的默认实现先占位）
services.Replace<IFlwActorProvider, MyFlwActorProvider>(ServiceLifetime.Scoped);
```

默认实现 `DefaultFlwActorProvider` 支持 `user` / `creator` / `role` / `dept`，遇到 `superior` 会 `LogWarning` 并跳过。

### 通知下发（`IFlwTaskNotifier`）

```csharp
public interface IFlwTaskNotifier
{
    Task NotifyAsync(FlwTaskNotifyContext context, CancellationToken ct = default);
}
```

`FlwTaskNotifyContext` 带 `Instance` / `Task` / `Actors` / `Expired`（`true` 表示已超时，`false` 表示临近到期提醒）。默认实现只写日志；接站内信、企微、邮件时替换即可：

```csharp
services.Replace<IFlwTaskNotifier, MyWeComNotifier>(ServiceLifetime.Scoped);
```

### 数据源

组件不自己创建 `IFreeSql`，全部走 `IRepository<T, long>`，连接由 `Findx:FreeSql` 决定。9 张表的归属由 `Findx:Workflow:DataSource` 决定，模块启动时写入实体的 `EntityExtension.DataSource`（实体类上不写死，换库只改配置）：

```jsonc
{
  "Findx": {
    "FreeSql": {
      "Primary": "BunSmart",
      "DataSource": {
        "BunSmart": {
          //  关键：把 workflow 声明为主库的别名，二者共用同一个 IFreeSql
          "DataSourceSharing": [ "system", "workflow" ]
        }
      }
    },
    "Workflow": { "DataSource": "workflow" }
  }
}
```

这样「工作流表有独立标识」和「与业务单据同一个事务」两个目标可以同时满足：

- `DataSourceSharing` 让 `freeSqlClient["workflow"]` 与 `freeSqlClient["BunSmart"]` 指向**同一个 `IFreeSql` 实例**（同一个连接池）
- 框架侧 `UnitOfWorkManager.NormalizePrimary` 会把共享同一实例的别名键归一到真实数据源键，所以两者拿到的是**同一个工作单元、同一个事务**
- 将来真要把 flw 表拆到独立库：去掉别名，改成一条真实的 `workflow` 数据源配置即可，**代码不用动**。但要接受「审批与业务单据分属两个事务」，业务侧需自行补偿

不配 `Findx:Workflow:DataSource` 时跟随主数据源，行为与单库部署完全一致。

### 主键

9 张表的 `Id` 是 `long`，一律由 `IKeyGenerator<long>`（雪花）生成，**表结构不带 `AUTO_INCREMENT`**：

```csharp
// 引擎内部：FlwStore 注入 IKeyGenerator<long>，插入前补主键
public long NewKey() => _keyGenerator.Create();

// 业务侧直接写 FlwProcessInfo 等实体时
model.SetEmptyKey();          // 等价于 Id == 0 时调 IKeyGenerator<long>.Create()
await repo.InsertAsync(model, ct);
```

注意 `IRepository.InsertAsync` **不会**自动补主键（只有 `Save` 路径会走 `SetEmptyKey`），所有插入前都要显式生成，否则落库 Id 恒为 0。实体上的 `Id` 直接继承 `EntityBase<long>` 的虚属性，**不要在子类里 `override`**——FreeSql 按声明所在类型解析主键元数据，重写会导致主键映射丢失。

## 业务单据外挂

引擎不认识业务单据，也不该认识。要让审批挂到已有单据上，只需实现一个适配器并注册进 DI：

```csharp
public class PurchaseOrderFlowAdapter : IFlwBusinessAdapter
{
    public string BusinessType => "pms.order";

    public async Task<FlwBusinessInfo> LoadAsync(long businessId, CancellationToken ct)
    {
        var order = await _orderRepo.GetAsync(businessId, ct);
        if (order == null) return null;
        return new FlwBusinessInfo
        {
            BusinessType = BusinessType, BusinessId = businessId,
            BusinessCode = order.OrderCode, Title = order.SupplierName,
            Url = $"/pms/order/detail?id={businessId}"
        };
    }

    public async Task<bool> OnBeforeStartAsync(FlwBusinessContext ctx, CancellationToken ct)
        => ctx.Business != null;   //  单据不存在 / 已被占用就返回 false，发起直接回滚

    public async Task OnInstanceStateChangedAsync(FlwBusinessContext ctx, FlwInstanceState state, CancellationToken ct)
    {
        //  与流程推进同一事务：这里落库单据状态，要么全成要么全败
        var order = await _orderRepo.WithUnitOfWork(ctx.UnitOfWork).GetAsync(ctx.Business.BusinessId, ct);
        order.ApprovalStatus = state switch
        {
            FlwInstanceState.Running => 3,     //  待审核
            FlwInstanceState.Approved => 1,    //  已审核
            FlwInstanceState.Rejected => 2,    //  已拒绝
            FlwInstanceState.Revoked => 0,     //  回到草稿
            _ => 5                             //  终止/超时 → 作废
        };
        await _orderRepo.WithUnitOfWork(ctx.UnitOfWork).UpdateAsync(order, ct);
    }
}
```

注册与绑定：

```csharp
services.AddScoped<IFlwBusinessAdapter, PurchaseOrderFlowAdapter>();   //  宿主模块 ConfigureServices
```

流程定义上把 `businessType` 设为 `pms.order`，之后按业务类型就能找到流程、找到实例、找到待办。`FlwBusinessAdapterRegistry`（`Engine/Business`）在首次注入时按 `BusinessType` 建索引，**同一类型注册多个实现时后注册的覆盖先注册的**，大小写不敏感。

> 接口里的可选钩子（都有默认实现，按需覆盖）

| 成员 | 默认行为 | 用途 |
|---|---|---|
| `DisplayName` | 等于 `BusinessType` | 审批管理里选择业务模块时展示的中文名 |
| `CanStartAsync(businessId)` | `true` | 面板判断"这单现在能不能发起"，只读、不带工作单元；真正的兜底仍在 `OnBeforeStartAsync` |
| `OnTaskCompletedAsync(ctx, task, action)` | 空实现 | 节点级钩子：每个办理人同意/拒绝后触发一次（或签自动归档、实例结束批量归档的任务不触发） |
| `GetStartCandidatesAsync(keyword, top)` | 空列表 | 发起页"选一张单据发起"的候选来源；返回空表示只能到业务模块内发起 |
| `GetFields()` | 空数组 | 给设计器条件分支用的字段清单（`Prop` 要与变量 key 一致） |
| `GetVariablesAsync(businessId)` | 空字典 | 发起时把单据字段并入流程变量，供条件分支求值 |

> 适配器找不到时按"无业务绑定"处理，流程照跑、不回调业务——**外挂的含义就是不注册也能用**

三类集成模式共用同一套契约：

| 模式 | 数据在哪 | 典型场景 |
|---|---|---|
| 外挂型 | 业务表 | 采购单、销售单、出入库单 |
| 内生型 | 表单数据表 | 请假、报销、用章（配合 `formSchema` 动态表单） |
| 混合型 | 业务表 + 补充字段 | 变更单（业务字段 + 审批意见） |

### 提交后队列与嵌套事务

引擎内部会开工作单元（`GetEntityUnitOfWorkAsync<T>(true)`）。宿主的审核接口如果已经开了工作单元，`ScopedDictionary` 会复用同一个实例，`UnitOfWorkBase._transactionStack` 让内层 `CommitAsync` 只弹栈不落库——**所以业务回写与流程推进天然同事务**。

前提是两边解析到**同一个工作单元键**。工作流表走独立标识（`workflow`）时，靠 `DataSourceSharing` 别名 + `UnitOfWorkManager.NormalizePrimary` 归一，否则会各开一个连接、各开一个事务，上面这句话就不成立。

回调分两层，不要混用：

| 扩展点 | 执行时机 | 失败影响 | 用途 |
|---|---|---|---|
| `IFlwBusinessAdapter` | 引擎事务内 | 回滚整个操作 | 单据状态回写、库存冻结等强一致动作 |
| `IFlwInstanceListener` / `IFlwTaskNotifier` | 提交后队列（组件内部 `FlwPostCommitQueue`，随 `FlwSession` 生命周期） | 只记日志 | 站内信、企微推送、刷新缓存 |

> 注意：宿主自建外层事务时，引擎的提交是嵌套提交，提交后队列会在引擎方法返回时执行，可能早于外层真正提交。需要严格"提交后"语义的场景请用 `IFlwBusinessAdapter` 的同步回调。

## 审批组件

面向业务页面的聚合接口，一个 `panel` 即可渲染发起态 / 审批中 / 已完结三种界面：

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/api/flw/component/panel?businessType=&businessId=` | 状态 + 时间轴 + 可用动作 + 我的待办 |
| GET | `/api/flw/component/instance-panel?instanceId=` | 按实例取同一结构（待办/已办/我的申请页用，标准审批无业务锚点也能看） |
| GET | `/api/flw/component/count` | 待办 / 已办 / 我发起 / 我收到 角标 |
| GET | `/api/flw/component/todo?skip=&top=&businessType=` | 我的待办（带业务锚点，`businessType` 下推到 SQL） |
| GET | `/api/flw/component/done?skip=&top=&businessType=` | 我的已办（带业务锚点 + 处理动作/意见） |
| GET | `/api/flw/component/applied?skip=&top=&businessType=` | 我发起的实例 |
| GET | `/api/flw/component/received?skip=&top=&businessType=` | 我收到的：我参与过但非我发起的实例 |
| GET | `/api/flw/component/start-page` | 发起页：统计 + 最近使用 + 按分组的流程（**排除子流程**） |
| GET | `/api/flw/component/start-candidates?businessType=&keyword=&top=` | 可发起的业务单据（走适配器） |
| POST | `/api/flw/component/submit` | 发起（业务审批按业务类型匹配；标准审批传 `processKey` + `formData`） |
| POST | `/api/flw/component/action` | `approve / reject / transfer / addSign / reduceSign / jump` |
| POST | `/api/flw/component/revoke` | 撤销（仅发起人） |
| POST | `/api/flw/component/urge` | 催办：给在途节点的其他审批人下发提醒，返回 `{count}` |
| POST | `/api/flw/component/comment` | 评论：写 `flw_task_operation`（`Action = Comment`），不进审批时间轴 |
| POST | `/api/flw/instance/terminate` | 强制终止（管理员/业务作废），权限点由宿主补 |

> 发起页要列出「可发起的业务单据」时，由适配器实现 `IFlwBusinessAdapter.GetStartCandidatesAsync`（接口带默认实现，返回空即表示该业务类型只能到业务模块内发起）。

**业务审批 / 标准审批**：用 `FlwProcessInfo.BusinessType` 有没有值区分，不要用 `ProcessType`（那是 Business/Child/Main 拓扑类型）。

| | 标识 | 动态表单 | 发起入口 |
|---|---|---|---|
| 业务审批 | `BusinessType` 有值 | 不需要，表单由业务单据页提供 | 业务单据页 / 发起页选草稿单 |
| 标准审批 | `BusinessType` 为空 | 需要，`FormSchema` 由宿主前端（如 EleAdminPlus `ProFormBuilder`）产出，组件只负责下发与回传 | 发起页填表后提交 |

标准审批提交时把表单数据放在 `submit.formData`，后端写进实例变量 `Variables["__form__"]`，
随 `flw_instance.Variable` 一起落库；`panel` / `instance-panel` 用 `formData` 字段原样返回。
列表（`todo` / `done` / `applied` / `received`）的 `Title` 在没有业务适配器时取表单第一个非空字段作为标题。

**催办**走核心包 `Findx.Notifications.IUserNotifier` 契约，排除催办人自己；未接入任何通知通道时落到
`NullUserNotifier`，只记日志并返回 `{count: 0}`，不会影响业务线程。

`panel` 返回结构（节选）：

```json
{
  "hasProcess": true, "started": true,
  "instanceId": 1024, "instanceNo": "FLW202611150001",
  "instanceState": 0, "currentNodeName": "财务审核",
  "actions": ["approve", "reject", "transfer"],
  "myTaskId": 2048,
  "timeline": [
    { "nodeKey": "leader", "nodeName": "主管审批", "state": 2, "total": 1, "done": 1,
      "actors": [{ "actorName": "王五", "action": 0, "comment": "同意", "time": "2026-11-15 10:12:00" }] },
    { "nodeKey": "finance", "nodeName": "财务会签", "state": 1, "total": 3, "done": 2,
      "actors": [{ "actorName": "李四", "action": 0 }, { "actorName": "赵六", "action": 0 }] }
  ]
}
```

三个设计要点：

1. **时间轴是节点维度**，会签节点的多个任务按 `nodeKey` 合并，UI 直接显示 `2/3`
2. **`actions` 由后端算**，前端不做权限判断，避免两端各写一套
3. **未发起也返回合法结构**（`instanceState = -1` + 节点预览），组件不需要额外分支

`timeline[].state` 取值见 `FlwTimelineNodeState`：0 未开始 / 1 处理中 / 2 已通过 / 3 已驳回 / 4 已跳过 / 5 抄送。

## 性能与模型缓存

当前实现的模型解析时机：

| 场景 | 解析次数 |
|---|---|
| 发起流程 | 1 次（`StartAsync` 内 `FlwModelParser.Parse`） |
| 任务办结 | 1 次（从 `flw_instance_ext.ModelContent` 解析） |
| 查询待办 / 已办 | 0 次（只查表） |

上游 FlowLong 额外提供了 `ProcessModelCache` + `FlowCache`（默认 `ConcurrentHashMap`）来避免重复解析 JSON，并支持 Redis 接管。本组件的 `FlowEngine` 不沿用这套缓存：单个模型 JSON 约几 KB，`FlwModelParser` 解析开销在毫秒级，正常审批场景可接受；解析后由 `FlwModelIndex` 建一次性节点索引，供本次执行内的 key 查找与分支判断复用。

若出现高频审批压测瓶颈，可以接 `Findx.Caching` 做一个 `IFlwModelCache`，按 `processId + version` 缓存解析结果，并在发布新版本时失效（当前未做，属于已知的性能优化空间）。

## 当前边界

| 项 | 状态 |
|---|---|
| 会签 / 或签 / 顺签 | 已实现，并有真实库端到端验证（3 人会签、2 人或签、3 人顺签） |
| 并行 / 包容 / 条件 / 路由分支 | 已实现；条件分支与并行汇聚目前只有单测覆盖，缺真实库端到端验证 |
| 驳回、撤销、转办、加签、减签、跳转、强制终止 | 已实现，转办/加签/减签/评论在 `flw_task_operation` 留痕 |
| 反审核撤销 | 已实现：`RevokeFinishedByBusinessAsync`，只改实例状态、不回调适配器 |
| 评论 / 催办 | 已实现：评论落操作记录表；催办按在途节点通知其他审批人 |
| 子流程、触发器回调 | 已实现；`triggerType` / `delayTime` 仅建模，不会自动定时触发，需外部调 `CompleteTriggerAsync` |
| 超时提醒 / 超时自动通过 / 自动拒绝 | 已实现（Job 每分钟扫描），但 `TimeoutEnabled` 默认 `false`，宿主不开启等于不生效 |
| 票签权重计票 | **未实现**：`Weight` 已存储，会签判定是"全部办完"，不是按权重过半 |
| 业务单据外挂 | 已实现：`IFlwBusinessAdapter` + `FlwBusinessAdapterRegistry`，按 `businessType` 绑定 |
| 审批组件 | 已实现：`panel` / `instance-panel` / `count` / `todo` / `done` / `applied` / `received` / `start-page` / `start-candidates` / `submit` / `action` / `revoke` / `urge` / `comment` |
| 外置表单 | **部分实现**：流程级 `formSchema` 已支持下发；节点级覆盖、表单校验、表单数据落库未做（数据交给宿主） |
| 实例级乐观锁 | **未实现**：任务行有抢占保护，但实例是整列更新，并发下仍是最后写入者获胜。需先给 `flw_instance` 加 `Version` 列并校验影响行数 |
| HTTP 权限点 | **未内置**：`/api/flw/instance/terminate` 只有 `[Authorize]`，任意登录用户可终止任意实例，宿主必须补权限 |
| 实例编号 | `FLW + yyyyMMddHHmmssfff`，同一毫秒并发有撞号的理论风险；需要强唯一时由调用方传 `InstanceNo` |
| 模型缓存 | **未实现**（见上节） |

## 接入检查清单

1. 数据源：不配 `Findx:Workflow:DataSource` 则跟随主库；要独立标识就用 `DataSourceSharing` 别名（见上节），别直接配一个真实数据源，否则审批与单据会分成两个事务
2. 首次启动开 `UseAutoSyncStructure`，9 张表建好后关掉，改由 DDL 脚本管理；`Id` 列是 `bigint` 非自增，主键由 `IKeyGenerator<long>` 生成
3. `WorkflowCoreModule` 通过 `AddModules` 自动装配，不要手工注册控制器
4. `[Area("flw")]` 的权限交给宿主的功能权限过滤器，路由前缀是 `/api/flw`；**至少给 `instance/terminate` 补管理员权限点**
5. 需要 `superior` 取人，实现 `IFlwActorProvider` 并 `Replace`
6. 需要站内信/企微提醒，实现 `IFlwTaskNotifier` 并 `Replace`
7. 要跑超时扫描：`Findx:Jobs:Enabled = true` + `Findx:Workflow:TimeoutEnabled = true`，并按业务选 `TimeoutAction`
8. 流程定义发布前先在测试库跑一遍 `POST /api/flw/model/publish`，模式校验会把你漏配的默认分支、重复 `nodeKey`、审批人缺失直接指出来
9. 业务审批要把单据状态回写到业务表，实现 `IFlwBusinessAdapter`；只读展示（发起页候选、设计器字段、条件变量）再补对应可选钩子
10. 存量库升级时注意 `flw_task_operation` 是新表、`flw_task_actor.Source` 是新列，两者都要走 DDL（`docs/sql/` 下有对应脚本）
