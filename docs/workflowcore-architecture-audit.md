# Findx.Extensions.WorkflowCore 架构体检报告

- 体检对象：`components/Findx.Extensions.WorkflowCore`（83 个 .cs，7,498 行，排除 obj/bin）
- 体检时间：2026-11-24
- 方法：`improve-codebase-architecture` 技能（架构气味清单 + 机械式重构配方）
- 引擎边界说明：技能自带的 `arch_engine.py` 只扫描 `.ts/.tsx/.js/.jsx`，对 C# 返回"未找到源码文件"。本报告按同一套气味定义（Horcrux 业务逻辑撕碎、God File、stringly-typed、隐式约定、fail-open、可变服务状态）人工映射到 C# 侧，结论均可由「文件:行」复核。

## 综合评分：58 / 100（D）

| 维度 | 评价 |
|---|---|
| 分层与目录 | 好。Entity / Enums / Models / Storage / Engine / ServiceDefaults / Dtos / Controllers 边界清楚，扩展点（`IFlwActorProvider`、`IFlwBusinessAdapter`、`IFlwInstanceListener`、`IFlwTaskNotifier`）设计得体 |
| 可读性 | 好。XML 注释覆盖完整，注释解释"为什么"而不是"做什么"，多处关键取舍有据可查 |
| 正确性 | **差**。会签、并行汇聚两处核心语义未实现；并发无保护；变量列被多方覆写 |
| 结构 | 中。`FlowEngine` 是 partial 拼出的上帝类，事务模板三处重复，同一查询四处实现 |
| 完备性 | 中。`Trigger` 节点、转办/加签留痕、`performType=2` 等枚举存在但无行为 |

> 还能"正常跑通"的原因：线上流程都是**单人审批 + 线性节点**，恰好绕开了 P0-1 与 P0-2 的失效区。一旦业务配了会签或并行分支就会出错，而且测试里没有任何一条覆盖执行链（`tests/Findx.UnitTests/WorkflowCoreModelTests.cs` 只测模型解析、表达式求值、提醒时间、Options 默认值）。

---

## P0 缺陷（语义错误，必须修）

### P0-1 会签没有实现，实际行为等于或签

**证据**
- `Engine/FlowEngine.cs:152` —— 审批节点对 N 个办理人只建 **1 个任务**，N 个参与者挂在这个任务上：
  ```csharp
  var task = await _store.CreateTaskAsync(execution.Instance, node, actors, cancellationToken);
  ```
- `Engine/FlowEngine.Task.cs:32` —— 任何一人同意，就把**整个任务**归档（任务行删除，其余办理人的待办一起消失）：
  ```csharp
  await _store.ArchiveTaskAsync(task, FlwTaskState.Completed, FlwTaskAction.Agree, actor, comment, cancellationToken);
  ```
- `Engine/FlowEngine.Task.cs:38-48` —— 推进判定只看"同节点还剩几个任务"：
  ```csharp
  var remaining = (await _store.GetNodeTasksAsync(...)).Where(x => x.TaskType == FlwTaskType.Approval).ToList();
  var shouldAdvance = remaining.Count == 0;      // ← 单人单任务，永远为 true
  if (task.PerformType == FlwPerformType.OrSign && remaining.Count > 0) { ... }
  ```
- `Enums/FlwPerformType.cs:14` 声明的语义是 `Countersign = 1 // 所有参与者全部完成才流转`，但 `Countersign` 在整个引擎里**没有任何分支处理**，直接落进 `shouldAdvance = true`。

**影响**：配成会签（`performType: 1`）的节点，第一个人点同意流程就往下走，其余会签人看不到待办、也没有投票记录。这是审批合规性问题，不只是功能缺陷。

**修法（小步）**
1. 先补一条集成测试：3 人会签，1 人同意后断言节点仍有 2 条活动任务、实例仍在原节点 —— 让问题变成红灯。
2. `CreateTaskAsync` 调用处按 `PerformType` 分派：`Countersign` 走"每人一任务"（`ParentTaskId` 指向父任务，建 N 条），`OrSign`/`Single` 保持"单任务多参与者"，`SequenceSign` 保持现有排队逻辑。
3. `ApproveAsync` 改为按 `PerformType` 显式分派，`Countersign` 分支：归档当前人任务后若同节点仍有活动任务，直接 `return`，不推进。

### P0-2 并行/包容分支的汇聚状态从不落库，第一个到达的分支直接放行

**证据**
- `Engine/FlowEngine.cs:186-187` 把汇聚所需状态写进**内存字典**：
  ```csharp
  execution.Variables[$"__branches__{node.NodeKey}"] = selected.Select(x => x.NodeKey).ToList();
  execution.Variables[$"__join__{node.NodeKey}"] = new List<string>();
  ```
- 全模块只有一处把 `execution.Variables` 写回实例（`Engine/FlowEngine.Task.cs:26`），且条件苛刻：
  ```csharp
  if (variables is { Count: > 0 }) { ...; execution.Instance.Variable = FlwJsonHelper.Serialize(execution.Variables); }
  ```
- `Storage/FlwStore.cs:223-237` `SaveInstanceAsync` 只写 `instance.Variable`，而它从未包含 `__branches__` / `__join__`。
- `Engine/FlowEngine.Branch.cs:46-51` 汇聚判定因此每次都读到空：
  ```csharp
  var expected = GetStringList(execution.Variables, $"__branches__{parent.NodeKey}");
  if (expected.Count == 0 || expected.All(joined.Contains))   // ← expected 恒为空 → 恒成立
  ```

**对照**：顺签的排队人员是**真的落库**的（`Storage/FlwStoreTask.cs:173-186` `SetSequenceActorsAsync` 写 `task.Variable`），所以顺签跨请求正常。并行汇聚少了这一步。

**影响**：只要并行分支上存在审批节点（必然跨请求），分支 A 走完就判定汇聚完成，直接进入汇聚后节点；分支 B 之后再同意，会在已经过期的节点上推进，产生重复任务或实例状态错乱。分支全为抄送（同请求内跑完）时才是对的 —— 又是一处"测试数据刚好绕开"。

**修法**
1. `ExecuteNodeAsync` 进入 Parallel/Inclusive 时，同步把 `__branches__` 与空的 `__join__` 写入 `instance.Variable` 并 `SaveInstanceAsync`。
2. `AdvanceFromNodeAsync` 记录 join 后同样回写 `instance.Variable`。
3. 把这两个键收进 `FlwEngineKeys` 常量类，与业务变量命名空间显式隔离（见 P1-6）。

### P0-3 无并发保护：双击同意 / 两人同时同意会重复推进

**证据**
- 实体无并发标记：`Entity/FlwInstanceInfo.cs`、`Entity/FlwTaskInfo.cs` 均无 `Version` / `RowVersion`。
- `Storage/FlwStoreTask.cs:80` 删除任务不校验影响行数：
  ```csharp
  await Repo<FlwTaskInfo>().DeleteAsync(x => x.Id == task.Id, cancellationToken);
  ```
- `Storage/FlwStore.cs:226` 全列更新，后写覆盖先写：
  ```csharp
  await Repo<FlwInstanceInfo>().UpdateAsync(instance, cancellationToken: cancellationToken);
  ```

**影响**：两个请求同时通过 `LoadTaskContextAsync`（此时任务都还在）→ 各自归档 → 各自 `AdvanceFromNodeAsync` → 下一节点建两条任务、`CurrentNodeCode` 被写两次。前端连点、网络重发都能触发。

**修法**：`ArchiveTaskAsync` 改为 `DELETE WHERE Id=@id` 并断言影响行数 == 1，为 0 时抛 `FlwEngineException("任务已被处理")`；`FlwInstanceInfo` 加 `Version` 列做乐观锁。

### P0-4 实例变量列被引擎与评论写入互相覆盖

**证据**
- 引擎侧：读整列 → 改内存 → 写整列（`FlowEngine.Task.cs:26`、`FlwStore.cs:226/258`）。
- 评论侧：同样的"读整列-改-写整列"，且**只写活动实例表**（`ServiceDefaults/FlwPanelService.cs:532-546`）：
  ```csharp
  var variables = FlwJsonHelper.DeserializeVariables(instance.Variable);
  ...
  await _instanceRepo.UpdateColumnsAsync(x => new FlwInstanceInfo { Variable = variable }, x => x.Id == instanceId, ...);
  ```
- `FlwStore.cs:258` 实例结束时用引擎内存里的旧 `Variable` 覆盖历史实例：`his.Variable = instance.Variable;`

**影响**：审批进行中有人发评论 → 引擎提交时把评论覆盖掉；实例结束时评论被彻底丢弃（历史表也拿不到）。`FlwPanelService.ReadComments` 读的正是这一列，用户会发现评论"消失"。

**修法**：评论独立建表 `flw_comment`（或至少独立列），不再寄生在 `variable` JSON 里；`__form__` 同理。

### P0-5 子流程发起绕过整套校验，且 BusinessId 丢失

**证据** `Engine/FlowEngine.Branch.cs:97-126`
```csharp
var subInstance = await _store.CreateInstanceAsync(subProcess, subProcess.ModelContent, subArgs, execution.Instance.Id, cancellationToken);
```
- 直接调存储层，**跳过** `StartAsync` 的：`process.Status != 1` 校验、`adapter.OnBeforeStartAsync` 前置校验、`adapter.OnInstanceStateChangedAsync(Running)` 业务回写、`_postCommit` 生命周期管理。
- `subArgs` 未传 `BusinessType` / `BusinessId` → 子实例 `BusinessId = 0`（`FlwStore.cs:159`），之后 `NotifyInstanceStateChangedAsync` 会拿 `BusinessId = 0` 去 `adapter.LoadAsync(0)`。
- `Variables = execution.Variables`（`FlowEngine.Branch.cs:108`）直接共享**同一个字典引用**：父流程的 `execution.Variables` 与子流程 `subExecution.Variables` 是同一个对象，子流程改变量会污染父流程内存态。

**修法**：抽出 `CreateInstanceCoreAsync` 供 `StartAsync` 与 `StartChildProcessAsync` 共用（含校验与适配器回调），子流程变量传 `new Dictionary<>(execution.Variables)` 拷贝。

### P0-6 驳回目标靠"历史里最近一个别的节点"猜，不是拓扑前驱

**证据** `Engine/FlowEngine.Task.cs:285-290`
```csharp
var hisTasks = await _store.GetHisTasksAsync(execution.Instance.Id, cancellationToken);
var previous = hisTasks.FirstOrDefault(x => x.TaskKey != currentNodeKey && x.TaskType == FlwTaskType.Approval);
return previous == null ? null : FindNode(execution.Model, previous.TaskKey);
```
- `GetHisTasksAsync` 按 `FinishTime` 倒序（`FlwStore.cs:271`），取"最近完成的另一个审批节点"当作上一节点。
- 并行分支、跳转（`JumpAsync`）、子流程回流之后，这个"最近完成"的节点**不一定是拓扑前驱**，可能是另一个分支上的兄弟节点。
- 模型里明明有完整的树信息（`ChildNode` / `BranchParentKey` / `BranchRootKey`），却没用。

**修法**：改为沿模型树做反向索引（遍历一次建 `nodeKey → parentPath` 映射），驳回默认目标 = 路径上的前一个审批节点；`BranchParentKey` 场景退回分支容器之前的节点。

---

## P1 结构性问题

| # | 气味 | 证据 | 影响 |
|---|---|---|---|
| 1 | **God Class（partial 拼装）** | `FlowEngine` 4 个 partial 共 1,111 行、8 个依赖、15 个公有方法（`FlowEngine.cs` / `.Task.cs` / `.Branch.cs` / `.Query.cs`）。命令 9 个 + 查询 4 个 + 节点驱动 + 事务编排 + 通知编排 + 适配器编排混在一个类 | partial 只是拆文件，不是拆职责。改任何一处都要在 4 个文件间跳。建议拆 `FlowCommandService` / `FlowQueryService` / `NodeExecutor` / `NotificationDispatcher` |
| 2 | **参数化构造 + 空判断兜底** | `FlowEngine.cs:29-31` 8 参构造，其中 5 个可选 `= null`；类内 5 处 `_adapterRegistry?.Get(...)` | 注册漏了不报错，静默降级。应改为必填依赖，`TryAdd` 保默认实现 |
| 3 | **可变状态挂在 Scoped Service 上** | `FlowEngine.cs:24` `private FlwPostCommitQueue _postCommit = new();` 每个入口重赋；`FlwStore.cs:18` `private IUnitOfWork _unitOfWork` 只 `Attach` **从不清空** | `uow` 被 `await using` 释放后仍挂在 store 上，同 scope 后续任何 `_store` 调用都会把已释放的 UoW 塞进 `repo.UnitOfWork`（`FlwStore.cs:50`）。当前没炸纯粹因为调用顺序恰好是先 panel 后 engine。正确做法：把队列/UoW 作为参数显式下传，或放进一个 `FlwSession` 作用域对象 |
| 4 | **事务模板重复三处** | `FlowEngine.cs:55-103`、`FlowEngine.Task.cs:292-311`、`FlowEngine.Task.cs:213-227`（`RevokeFinishedByBusinessAsync` 手抄一遍 uow + try/catch + commit/rollback） | 三份 `catch { rollback; throw; }` 无日志无包装，且违反项目规范"不手写 try-catch"。统一走 `ExecuteInTransactionAsync` |
| 5 | **同一规则四处实现** | "同编码取最高版本生效流程"：`FlwStore.cs:87-96`、`FlwPanelService.cs:611-626`（两个方法）、`ModelController.cs:242-266`（生效唯一校验） | 规则变化要改 4 处。收敛到 `IFlwProcessResolver` |
| 6 | **stringly-typed 魔法键散落** | `__form__` / `__comments__`（`FlwPanelService.cs:495/506/533`、`ComponentController.cs:275`）、`__join__` / `__branches__`（Engine）、`__sequence_actors__`（`FlwStoreTask.cs:168`）、`rejectPolicy` / `rejectTargetKey` / `"prev"`（`FlwPanelService.cs:245-246`）、`operations.transfer/addSign/rejectBack`（同 238-243） | 跨 4 个文件靠字符串对齐，拼错即静默失效。至少收成常量类，`rejectPolicy` 应改枚举 |
| 7 | **同样的映射写两份** | 办理人类型映射：`DefaultFlwActorProvider.cs:54-59` 的 switch vs `FlowEngine.Task.cs:176-178` 的三元表达式 | `AddSignAsync` 那份**不处理 `superior`**，加签 superior 会静默变成普通 User。抽 `FlwActorTypeParser.Parse` |
| 8 | **N+1 与无界查询** | `FlwPanelService.cs:347-398` `LoadTaskPageAsync` 每条任务各查 1 次实例 + 1 次 `adapter.LoadAsync`（一页 100 条 ≈ 200 次查询）；`FlwPanelService.cs:470` 为算"最近 4 个流程"把该用户**全部**实例拉进内存 | 待办页数据量上来就慢。实例按 id 批查，recent 用 `OrderByDescending(...).Take(4)` 下推 SQL |
| 9 | **进程内锁当分布式锁用** | `ComponentController.cs:377-422` `KeyedGateTable` 是 `static Dictionary` + `SemaphoreSlim` | 只防单实例并发；多副本部署下"同一单据重复发起"的保底失效。应有 DB 条件唯一索引（`BusinessType+BusinessId+Running`）或分布式锁 |
| 10 | **活动表/历史表 15 字段手抄三遍** | `FlwStore.cs:176-199`（CreateInstance）、`FlwStoreTask.cs:60-75`（ArchiveTask）、`FlwStoreTask.cs:109-124`（ReplaceActors） | 加字段要改 3 处。抽 `ToHistory()` 扩展 + 用 AutoMapper/`MapTo()` |
| 11 | **枚举/字段已声明但无行为** | `FlwNodeType.Trigger` 只建空任务，`props.TriggerType` / `TriggerArgs` / `DelayTime` **引擎从不读取**（全模块仅定义处出现）；`FlwTaskAction.Transfer / AddSign / ReduceSign` **从未写入** → 转办/加签在 `flw_his_task` 里查不到 | 假接口。转办/加签必须落留痕，否则审批追溯断链；Trigger 的定时/HTTP 语义要么实现要么从模型里删掉 |
| 12 | **租户覆盖不一致** | 只有 `FlwProcessInfo` / `FlwTaskInfo` / `FlwTaskActorInfo` 实现 `ITenant`；`FlwInstanceInfo` / `FlwHisInstanceInfo` / `FlwHisTaskInfo` 没有 | "我发起的 / 我收到的"查询无租户过滤。多租户开启后隔离口径不一致 |
| 13 | **fail-open 的死分支** | `FlowEngine.cs:213-215` `default:` 分支对未知节点类型静默放行 | 新增节点类型时忘了处理 → 静默跳过而不是报错。应 `throw` |
| 14 | **空分支抛异常而非放行** | `FlowEngine.cs:173` / `188` 的 `branch.ChildNode ?? branch`：分支内无节点时拿分支节点本身去执行 → 抛"未命中任何分支" | 空分支应当直接过。这个 `?? branch` 兜底把"分支无内容"伪装成"条件不成立" |

---

## P2 规范与 API

| # | 问题 | 位置 |
|---|---|---|
| 1 | `IFlowEngine` 命令查询混在一个接口（15 方法）；`TaskController` 与 `ComponentController` 的 approve/reject/transfer 各有两套入口，`ActionAsync` 又用 magic action 字符串再分发一遍 | `Engine/IFlowEngine.cs`、`Controllers/*` |
| 2 | `CommonResult.Fail("500", ex.Message)` —— "500" 是传输层语义，不是业务码，其余地方用的是 `flow.xxx` | `ModelController.cs:239` |
| 3 | `DetailAsync` 直接返回实体（无 Vo），`PageAsync` 用内联投影 → 违反"必须返回强类型 Vo" | `ModelController.cs:210-217`、`98-108` |
| 4 | `catch { return [] }` 吞掉模型损坏：`ParseNodes` 失败后用户看到"没有审批节点"，日志里什么都没有 | `FlwPanelService.cs:644-655` |
| 5 | `FlwTimeoutHandler` 只 catch `FlwEngineException`，其它异常（DB 等）会让整个作业失败；且 `_notifier` 未判空，而引擎侧判了 | `FlwTimeoutHandler.cs:107`、`56/84` |
| 6 | 14 处 `DateTime.Now`：分布式/多时区下提醒、超时、`Duration` 口径不一致 | 全模块 |
| 7 | `GetHisTasksAsync` / `GetActiveTasksAsync` / `GetNodeTasksAsync` 都是拉全量再内存排序筛选 | `FlwStore.cs:268-280` |
| 8 | `BuildInstanceNo` 用时间戳字符串，并发同毫秒撞号；不符合项目"单号走 `ISnTemplateSharedApi`"的规范 | `FlwStore.cs:358-361` |
| 9 | `FlwPostCommitQueue` 自己的注释承认：外层已有 UoW 时"提交后"是假的（`FlwPostCommitQueue.cs:7-9`）。这是设计债，不是实现债 —— 要么接 `IUnitOfWork` 的 `OnCompleted` 钩子，要么改成 outbox 表 | 同上 |
| 10 | `AdvanceParentAsync` 用 `TaskType == Trigger` 找 `CallProcess` 的挂起任务（`FlowEngine.Branch.cs:149`），而 Trigger 节点也产出 Trigger 任务 —— 同一 taskType 承担两种语义，靠"节点类型映射"隐式区分（`FlwStore.cs:322-327`） | 同上 |

---

## 重构排期（按 严重度 × 泛滥度 排序，机械小步）

**原则：每个阶段只有一个"可验证的失败"，改完立刻跑测试；不允许一把梭。**

### 阶段 0：先建安全网（0.5 天）
1. 建 `tests/` 下的引擎集成测试骨架（内存 FreeSql / Sqlite）：`Start → 单人审批 → 通过`。
2. 补 4 条**当前会失败**的测试，作为后续的验收标准：
   - 3 人会签：1 人同意后节点仍有 2 条活动任务；
   - 并行双分支：分支 A 完成后实例仍在等待节点，未跳到汇聚后节点；
   - 同一任务并发两次 `ApproveAsync`：第二次抛"任务已被处理"；
   - 转办后 `flw_his_task` 里存在 `Action = Transfer` 记录。

### 阶段 1：修 P0（2–3 天）
3. P0-1 会签：`CreateTaskAsync` 调用处按 `PerformType` 分派 → 测试 1 转绿。
4. P0-2 汇聚落库：把 `__branches__` / `__join__` 写入 `instance.Variable` → 测试 2 转绿。
5. P0-3 并发：`ArchiveTaskAsync` 断言影响行数 + `FlwInstanceInfo.Version` → 测试 3 转绿。
6. P0-6 驳回拓扑：建反向索引替代"最近完成节点"。
7. P0-5 子流程：抽 `CreateInstanceCoreAsync` 共用。
8. P0-4 评论独立表：加 `flw_comment` 表 + 迁移，`ReadComments` 改读新表 → 老数据一次性回填。

### 阶段 2：止血结构（2 天，不改行为）
9. 魔法键收成 `FlwEngineKeys` / `FlwPanelKeys` 常量类（纯机械替换，可一次 commit）。
10. 办理人类型映射收敛成 `FlwActorTypeParser`（顺带修掉加签 superior 静默降级）。
11. 事务模板收敛：`RevokeFinishedByBusinessAsync` 改走 `ExecuteInTransactionAsync`。
12. 流程定义查找收敛成 `IFlwProcessResolver`，4 处调用改指向。
13. `FlowEngine` 构造函数去可选参数，DI 侧补 `TryAdd`。

### 阶段 3：拆职责（3–4 天）
14. `FlowEngine` → `FlowCommandService`（9 个写方法）/ `FlowQueryService`（4 个查询）/ `NodeExecutor`（`ExecuteNodeAsync` + 分支）/ `FlwSession`（UoW + postCommit，参数下传而非字段）。
15. `FlwPanelService` → `FlwPanelBuilder`（面板装配）/ `FlwTimelineBuilder`（时间轴）/ `FlwTaskListReader`（列表，修 N+1）。
16. `FlwStore` → 按聚合拆 `FlwProcessStore` / `FlwInstanceStore` / `FlwTaskStore` / `FlwQueryStore`。

### 阶段 4：补齐假接口（按业务需要排期）
17. 转办/加签写 `flw_his_task` 留痕（`Action = Transfer / AddSign`）。
18. Trigger 节点的 `triggerType` / `triggerArgs` / `delayTime` 要么实现（定时器接 `Findx.Jobs`，HTTP 接回调 token），要么从模型定义和设计器里移除。
19. `Duration` / 提醒口径统一接 `TimeProvider`。
20. 多租户：`FlwInstanceInfo` / 历史表补 `ITenant`，或明确文档声明"实例表不参与租户隔离"。

---

## 一句话总结

骨架和扩展点设计是专业的，问题集中在**"只实现了 happy path"**：会签（P0-1）、并行汇聚（P0-2）、并发（P0-3）、变量覆写（P0-4）四处都是"主流程单人线性审批能跑通、配了复杂节点就错"的同一类病根 —— 执行链没有测试覆盖，导致实现缺口能一路跑到生产。**先补测试，再按 P0 → 结构 → 拆类 四步走**，每步都能独立上线。

---

# 附录：执行记录（2026-11-24）

本轮执行「阶段 0 安全网 + 阶段 1 修 P0」，并按要求落实「一个 class 一个文件」。

## 已修复

| 缺陷 | 修法 | 验收 |
|---|---|---|
| **P0-1 会签=或签** | `FlwTaskPlan` + `FlwTaskPlanBuilder`（纯函数）按参与类型拆分任务：会签每人一任务、或签/单人共用、顺签只放行首人；`FlwPerformDecision.Decide` 取代 `shouldAdvance` 的双重赋值 | `WorkflowCoreTaskPlanTests`（9）+ `WorkflowCorePerformDecisionTests`（8） |
| **P0-2 并行汇聚失效** | `FlwJoinState` 收敛 `__branches__`/`__join__` 读写；新增 `SaveExecutionAsync`，所有保存前先把 `execution.Variables` 同步进 `instance.Variable`（根因就是这一列从未被同步） | `WorkflowCoreJoinStateTests`（12），含"两次到达之间做 JSON round-trip"的跨请求验证 |
| **P0-3 并发重复推进** | `FlwStore.TryClaimTaskAsync`：先删活动任务并校验影响行数，再写历史；同意/拒绝/触发器回调改走抢占，删不到即抛"任务已被处理" | 无 DB 环境，靠代码契约保证；**待补集成测试** |
| **P0-5 子流程丢业务锚点** | `FlwChildStartArgs.Create`：继承 `BusinessType`/`BusinessId`/`Priority`、变量深拷贝、补 `Status` 校验 | `WorkflowCoreNavigatorTests`（子流程 3 条） |
| **P0-6 驳回靠猜历史节点** | `FlwModelIndex` + `FlwNodeNavigator.FindPreviousApprovalNode`：沿模型树反查拓扑前驱，替换"历史里最近完成的另一个节点" | `WorkflowCoreNavigatorTests`（6 条拓扑用例） |

顺带修掉：`ApproveAsync` 缺少 `TaskType` 校验与 `FindNode` 空引用（原为静默推进 / NRE）。

## 结构规范落地

- 拆开 7 个"多类型共存"文件 + 3 个 DTO 聚合文件（`ComponentDtos` 15 类、`TaskDtos` 6 类、`InstanceDtos` 3 类）。
- 模块由 83 个 `.cs` 变为 **109 个，每个文件恰好一个类型**（脚本校验通过）。

## 验证

```
dotnet build Findx.ALL.sln          → Build succeeded, 0 Error
dotnet test tests/Findx.UnitTests   → Passed: 319, Failed: 0
```

## 本轮未做（需要 DDL 或独立排期）

1. **P0-4 评论独立表** —— 需新建 `flw_comment` 并回填历史 JSON 评论，属 schema 变更，单独排期。
2. **P0-3 的乐观锁列** —— `FlwInstanceInfo.Version` 需加列；当前只做到任务行抢占，实例整列更新仍是最后写入者获胜。
3. **真 DB 集成测试** —— 本机无 SQLite 驱动、无可用数据库，P0-3/P0-4 的回归测试需在有库环境下补。
4. **阶段 3 拆类** —— `FlowEngine` 仍是 4 个 partial 一个类、`FlwPanelService` 720 行未拆、`FlwStore` 5 个 partial 未拆、`FlwPanelService.LoadTaskPageAsync` 的 N+1 未修。
5. **P1/P2 其余项** —— 转办/加签留痕、Trigger 节点的 triggerType/delayTime 未实现、`DateTime.Now` 未接 `TimeProvider`、`BuildInstanceNo` 撞号风险、租户覆盖不一致、`FlwPanelService.ParseNodes` 吞异常。

---

# 阶段 2：结构收敛记录（2026-11-24）

原则：**零行为变化**（除主动修掉的一处静默降级），全部可机械验证。

| 收敛项 | 新增 | 替换 |
|---|---|---|
| 引擎保留键 | `Models/FlwEngineKeys`（`__branches__` / `__join__` / `__sequence_actors__` / `__` 前缀 + `BranchKey()`） | `FlwJoinState` 4 处拼接、`FlwStore.SequenceActorsKey`（改为引用同一常量，保持公开 API）、`ComponentController` 的 `StartsWith("__")` |
| 面板变量键 | `ServiceDefaults/FlwPanelKeys`（`__form__` / `__comments__`） | `FlwPanelService` 4 处、`ComponentController` 1 处 |
| 节点设计态配置键 | `ServiceDefaults/FlwNodeExtendKeys`（`operations` / `transfer` / `addSign` / `rejectBack` / `rejectPolicy` / `rejectTargetKey`） | `FlwPanelService.ApplyNodeSettings` 全部字面量 |
| 驳回策略取值 | `Models/FlwRejectPolicy`（prev / creator / specified / terminate） | `FlwPanelService` 默认值、`FlwPanelDto.RejectPolicy` 初值 |
| 办理人类型映射 | `Engine/FlwActorTypeParser`（含 `IsCreator` / `IsSuperior` / `TryParse`） | `DefaultFlwActorProvider` 的 switch、`AddSignAsync` 的三元表达式（**两份合并为一份**） |
| 生效流程选取 | `Models/FlwProcessPicker` | `FlwStore.GetProcessAsync`、`FlwPanelService.FindProcessAsync` / `FindProcessByKeyAsync`（改为复用 Store） |
| 业务锚点实例选取 | `Models/FlwInstancePicker` | `FlwStore.GetInstanceByBusinessAsync`、`FlwPanelService.FindInstanceAsync`（改为复用 Store） |
| 事务模板 | `ExecuteInTransactionAsync<T>` 泛型重载 | `RevokeFinishedByBusinessAsync` 手写的 uow + try/catch/commit/rollback |
| 依赖声明 | `FlowEngine` 7 个构造参数全部必填 | 类内 4 处 `_adapterRegistry?.`、2 处 `_logger?.`、1 处 `_actorProvider ?? new Default...` 全部去掉；模块 `TryAdd` 保证默认实现 |

### 唯一的行为变更（有意为之）

`AddSignAsync` 与 `DefaultFlwActorProvider` 原本各写一份类型映射，且 `AddSignAsync` 那份**不认 `superior`**，加签 superior 会静默变成普通 User。
现在统一：
- `DefaultFlwActorProvider`：`superior` 跳过 + 告警；类型**缺失**仍按 User（兼容老配置，不制造"无人可办"）；类型**写错**跳过 + 告警（原来静默当 User）。
- `AddSignAsync`：类型**缺失**仍按 User；类型**写错或为 superior** 抛业务异常，明确告知"请指定具体用户、角色或部门"。

### 验证

```
dotnet build Findx.ALL.sln          → Build succeeded, 0 Error
dotnet test tests/Findx.UnitTests   → Passed: 359, Failed: 0
```

新增测试：`WorkflowCorePickerTests`（10）、`WorkflowCoreActorTypeTests`（21）、`WorkflowCoreActorProviderTests`（9）。
模块现为 **116 个 `.cs`，每个文件恰好一个类型**。

---

# 阶段 3：拆类记录（2026-11-24）

## 引擎：1,111 行上帝类 → 门面 + 5 个协作者

| 类 | 行数 | 职责 |
|---|---|---|
| `FlowEngine` | 114 | 只做 `IFlowEngine` 门面转发，Controller 无需改动 |
| `FlowCommandService` | 418 | 10 个写操作 + 事务边界 + 状态/权限校验 |
| `NodeExecutor` | 331 | 节点驱动：按类型建任务、推进、汇聚、收尾、子流程 |
| `FlowQueryService` | 64 | 待办/已办/实例/详情 |
| `FlwSession` | 123 | 工作单元 + 提交后队列 + 事务模板 `RunAsync<T>` |
| `FlwCallbackDispatcher` | 131 | 业务适配器 / 完结监听器 / 任务通知三类外呼 |

关键收益：`_postCommit` 与 `_store.CurrentUnitOfWork` 原本是引擎上的**可变字段**，靠"每个入口重新赋值"维持正确；现在变成 `FlwSession` 实例，沿调用链显式下传。同时 `FlwSession.DisposeAsync` 会 `AttachUnitOfWork(null)`，修掉 P1-3 里"已释放的工作单元仍挂在 Store 上"的隐患。

## 面板：720 行 → 383 行 + 4 个协作者

| 类 | 行数 | 职责 |
|---|---|---|
| `FlwPanelService` | 383 | 面板装配（这一单能不能办）、催办、评论 |
| `FlwTaskListReader` | 205 | 待办/已办/我发起/我收到/角标 |
| `FlwTimelineBuilder` | 114 | 时间轴构建 + 模型节点解析 |
| `FlwStartPageReader` | 90 | 发起页统计、分组、最近使用、业务候选 |
| `FlwInstancePayload` | 57 | 实例变量里的表单/评论载荷读写 |

`ComponentController` 改为按用途注入对应服务，不再经由面板服务转发。

## 顺带修掉的两处

1. **N+1**：`LoadTaskPageAsync` 原来每条任务查一次实例（一页 100 条 ≈ 100 次查询），改为按批 `GetInstancesAsync` 一次取回；发起页"最近使用"原来把用户全部实例拉进内存，改为 `QueryRecentProcessKeysAsync` 的有界查询（`Take(take*5)` 后去重）。
2. **顺签放行不通知**：`ApproveAsync` 的 `NextSequence` 分支给下一位办理人建任务时没有发通知（其余建任务路径都有），已补齐。
3. `ParseNodes` 的 `catch { return [] }` 改为记错误日志后再降级，避免"前端看不到审批节点、日志里什么都没有"。

## 留痕：转办 / 加签

新增 `FlwTaskOperationInfo`（`flw_task_operation` 表）+ `FlwStore.AddOperationAsync/GetOperationsAsync`，
转办与加签在改参与者之后各写一条记录（`Action = Transfer / AddSign`）。
实体已加入 `WorkflowCoreModule.EntityTypes`，配置了 `Findx:Workflow:DataSource` 时随该数据源生效。

建表脚本：`docs/sql/workflow_task_operation.sql`（未开 `UseAutoSyncStructure` 的环境需先执行）。

## 本轮明确未做

1. **评论独立表（P0-4）** —— 按你的要求暂时不做评论功能；评论仍寄存在 `flw_instance.variable` 的 `__comments__`，与引擎写变量仍存在互相覆盖的风险，保留在待办里。
2. **`FlwInstanceInfo.Version` 乐观锁列** —— 需要给**已有表**加列，而 FreeSql 的 `UseAutoSyncStructure` 不会给存量表补列。本机无可用数据库，我不想在无法验证的情况下改实体映射（列不存在会让所有实例查询直接报错）。建议单独一轮：先执行 DDL，再改实体。
3. **`FlwStore` 按聚合拆分** —— 仍是 5 个 partial（~900 行）。拆分要改 `FlwStore` 所有调用点，风险与收益比不如前两步，留到有完整回归环境时做。
4. `FlwStore.GetOperationsAsync` 目前只对外暴露存储层读方法，尚未接入面板/时间轴 UI。

## 说明：期间检测到的并行改动

本轮进行中检测到 `components/Findx.Extensions.WorkflowCore/Entity/` 下有人在把 `EntityBase` 重命名为 `FlowEntityBase`（文件改名 + 全部派生类同步）。
该改动不属于本次重构，我没有修改它；只是在其落定后重新编译验证通过。若这不是你本人的操作，建议核对一下来源。

---

# 阶段 4：消费方核验（bunsmart-erp）与上线前置（2026-11-24）

前面三轮都只在 findx 仓库内自证。这一轮把真实消费方测了一遍。

## 消费面到底有多宽

| 面 | 实际情况 |
|---|---|
| 引用方式 | `ProjectReference` 直连源码，不是 NuGet 包 —— 改 findx 等于改 ERP |
| 后端调用 | 31 个模块引用，但**只用到一个方法**：`IFlowEngine.RevokeFinishedByBusinessAsync`（30 个控制器里的反审核） |
| 审批中心 | `frontend/src/views/workflow/*`（待办/已办/我发起/我收到/发起/流程设计器/实例详情），走 34 个 `/flw/*` HTTP 端点，不碰内部服务 |
| 扩展点 | `services.Replace(IFlwActorProvider, ErpFlwActorProvider)` 接管，自行补齐 superior / multiSuperior / selfSelect |

结论：拆类（阶段 3）改的全是 ERP 不直接引用的内部类型，**契约面只有 1 个引擎方法 + HTTP 接口**，这就是为什么拆完编译仍然 0 error。

## 核验结果（都是实跑，不是推断）

1. `dotnet build backend/BunSmart.ERP.sln` → **0 Error**
2. findx 全量测试 → **365 passed**
3. 审批中心用到的面板字段逐项比对（`started / canStart / modelContent / timeline / myTaskId / actions / rejectPolicy / rejectTargetKey / businessFields / instanceState …`）→ 全部存在，无缺口
4. 直连真实库 `bun_smart_erp` 查数据：**4 个实例（3 通过 / 1 拒绝）、0 条在途任务、70 个流程定义** → 本轮改动没有在途数据要兼容
5. 用 FreeSql 的 `GetComparisonDDLStatements` 把 8 张表实体与真实库逐表比对 → **7 张零漂移**，我的重构没有偷偷改 schema

## 这一轮修掉的三个问题（都是我自己埋的）

**1. 留痕建表脚本的类型是错的**
原脚本把 `Action` 写成 `int`、字符串写成 `varchar(64/500/1000)`。查真实库才发现 FreeSql 把枚举映射成 MySQL `enum(...)`（`flw_task_his.Action` 就是 `enum('Agree','Reject',...)`），字符串一律 `varchar(255)`、时间 `datetime(3)`。按 FreeSql 生成的权威 DDL 重写，并在临时库上真执行验证列类型与索引。

**2. 缺表会让转办/加签整体不可用**
生产 `UseAutoSyncStructure = false`，新表不会自动建。而留痕写在转办之后、同一事务内 —— 表不存在就是 500，等于把原本能用的转办搞坏。改为 `TryAddOperationAsync`：留痕失败只记一次错误日志（含脚本路径），转办本身照常生效。这是「审计旁路不得阻断主流程」的取舍，已在代码注释里写明。

**3. 留痕写进去但没人看得到**
新增表如果没有出口就是死数据。把操作记录并进 `FlwTimelineBuilder` 的节点时间轴 —— 前端 `actionText` 本来就有 `3 转办 / 4 加签 / 5 减签` 的文案，因此**审批中心零改动即可显示**。顺带把时间轴里「每个活动任务查一次参与者」的 N+1 改成一次批量查询。

## ⚠️ 上线前置：两个 DDL，缺一不可

| 脚本 | 作用 | 不执行的后果 |
|---|---|---|
| `docs/sql/workflow_instance_version.sql` | 给 `flw_instance` 加 `Version` 列 | **所有实例查询报 Unknown column 'Version'** —— 审批中心全部列表与面板直接不可用 |
| `docs/sql/workflow_task_operation.sql` | 建 `flw_task_operation` | 转办/加签可用，但留痕丢失（已降级，不再报错） |

两个脚本都在临时库上验证过：可重复执行、存量行默认值 0、索引正确，验证完即删库（主库零改动）。

## 需要你确认的一件事

`FlwInstanceInfo.Version` **不是我加的** —— 本轮检测到实体里已经出现了 `[Column(IsVersion = true)] public int Version`（和上一轮的 `EntityBase → FlowEntityBase` 重命名一样，属于并行改动），但库里没有这一列。

而且**加了列也不等于乐观锁生效**：`SaveInstanceAsync` 走 `UpdateAsync` 时没有校验影响行数，版本过期时 FreeSql 会更新 0 行，代码当成功继续走 —— 冲突依然是静默覆盖，只是更难发现。要真正生效需要补影响行数校验，但那会和「评论写 `variable`」的路径打架（评论更新会撞版本），所以建议把「评论独立表 + 实例影响行数校验」放在同一轮做。

如果那个 `Version` 是你本人加的、且打算现在就用起来，告诉我，我把影响行数校验补上并加并发测试。

---

# 阶段 5：收尾审查（2026-11-24）

数据库已手动处理完毕，实测确认：`flw_instance.Version` 为 `int NOT NULL DEFAULT 0`、`flw_task_operation` 18 列且 `Action` 枚举正确、在途实例 0 条。下面是最后一轮全量体检的结果。

## 一、找到并修掉的 3 个 bug

**1. 批量归档把「操作人」套到了每个被归档的人头上（最严重）**

`ArchiveNodeTasksAsync` / `ArchiveTasksAsync` 会对同节点所有任务复用同一个 `actor`，而 `flw_task_his.LastUpdater` 取自它。后果：

- **会签驳回**：张三驳回 → 李四、王五的历史任务被记成「张三 驳回」，审批记录指向错误的人
- **或签**：本人同意 → 其余人的任务记成「本人 同意」
- **跳转**：同节点所有人记成「跳转人 跳转」

修法：新增 `ArchiveSiblingTasksAsync`，按**任务自身的参与者**归因、动作统一记 `AutoComplete`、原因写进意见（如「会签-他人驳回」）。三个调用点改为：主任务抢占后归档自己，兄弟任务走新方法（状态分别为 `RejectTerminated` / `Completed` / `Terminated`）。

**2. 跳转没有抢占，双击会重复跳转**

`JumpAsync` 直接归档任务、没有 `TryClaimTaskAsync`，并发或误双击会给目标节点建两批任务。已补抢占（失败抛「任务已被处理」）。

**3. 子流程父子关联靠「猜」**

父实例挂起后，`AdvanceParentAsync` 取「第一个 `TaskType == Trigger` 的任务」来推进。父实例若有并行多个子流程节点（或并行分支里各挂一个子流程），A 子流程结束会把 B 的节点推下去。

修法：挂起任务创建后写入 `__call_instance__`（子实例ID），父实例推进时**按 ID 精确匹配**，匹配不到才回退按任务类型（兼容历史在途数据）。新增 `WorkflowCoreCallInstanceTests`（5 条）锁住解析。

## 二、清掉的 3 处冗余

| 冗余 | 处理 |
|---|---|
| `FlwEngineKeys.BranchKey(prefix, nodeKey)` 从未被调用 | 删除 |
| `FlwJoinState.BranchesKeyPrefix/JoinedKeyPrefix` 只是 `FlwEngineKeys` 的别名 | 删除别名，直接用单一来源 |
| `FlwStore.SequenceActorsKey` 同上是别名 | 删除别名，直接用 `FlwEngineKeys.SequenceActors` |

全库重新扫描：「仅声明、无人引用」的公开方法 **0 个**；魔法键字面量回潮 **0 处**。

## 三、仍未实现的功能（诚实清单，需要你排期）

1. **减签（ReduceSign）** —— `FlwTaskAction.ReduceSign`、前端文案 5=减签、设计器提示「允许加签/减签」都在，但**后端没有接口、前端也没有按钮**。要么补 `ReduceSignAsync`（移除参与者 + 留痕 + 至少保留一人），要么把设计器那句提示去掉，别让它误导配置者。
2. **触发器节点的延时/定时/HTTP 能力** —— `props.triggerType / triggerArgs / delayTime` 三个字段**引擎从未读取**；`FlwNodeType.Trigger` 现在只是「建一个空任务挂起，等外部调 `CompleteTriggerAsync`」。要支持定时/延时需引入调度，不是小改动。
3. **评论** —— 接口 `/flw/component/comment` 存在，写 `__comments__`；但引擎保存实例变量时会整列覆盖，评论仍可能被冲掉。你说暂时不做评论表，那建议**直接下掉这个接口**，别留一个会丢数据的入口。
4. **`FlwHisTaskInfo.CallProcessId / CallInstanceId`** —— 数据库有列，代码从未写入。父子关联现在记在任务变量里（`__call_instance__`），这两列属历史设计残留。
5. **`FlwInstanceInfo.Version` 的乐观锁尚未生效** —— 列已加，但 `SaveInstanceAsync` 走 `UpdateAsync` 时**不校验影响行数**，版本过期时 FreeSql 更新 0 行、代码当成功继续跑，冲突依然静默覆盖。

## 四、代码风格统一性

| 检查项 | 结果 |
|---|---|
| 一个 class/interface/enum 一个文件 | **125 个 `.cs`，0 违规**（逐文件正则校验） |
| 命名空间与目录一致 | **0 不一致** |
| 魔法字符串 | 引擎键 / 面板键 / 设计态键 / 驳回策略全部常量化，无裸字面量 |
| 公开成员 XML 注释 | 全量覆盖（含新增方法） |
| `try/catch` | 12 处，全部为「边界必须有」的三类：事务回滚后重抛、解析降级、外呼/通知失败不阻断主干；业务失败一律走 `FlwEngineException` + 控制器 `CommonResult.Fail` |
| 时间取值 | 统一 `DateTime.Now`（15 处），未混用 UTC |
| 空值与兜底 | `FlowEngine`/`NodeExecutor` 依赖全必填，类内无 `?.` 静默降级 |

常量分层规则（本轮确认，未改代码）：**引擎与存储都要用的键放 `Models`**（`FlwEngineKeys` / `FlwRejectPolicy` / 两个 Picker），**只有面板自己读写的键留 `ServiceDefaults`**（`FlwPanelKeys` / `FlwNodeExtendKeys`）。这是「谁拥有契约谁定位置」，不是随手放。

## 五、过度封装评估（自查）

需要承认：文件数从 83 涨到 125，其中 DTO 拆分是你明确要求的「一个类一个文件」，不算过度。真正需要掂量的是 Engine 下的几个值对象：

| 类型 | 判断 |
|---|---|
| `FlwPerformDecision` + `FlwApproveOutcome` | **保留**。把「会签要不要等」从 IO 里剥出来，是唯一能直测的判定点，测试值回票价 |
| `FlwTaskPlan` + `FlwTaskPlanBuilder` | **保留**。会签/或签/顺签建几个任务这件事必须有可测入口 |
| `FlwJoinState` | **保留**。汇聚状态读写曾是 P0-2 的根因 |
| `FlwAdvanceDecision` + `FlwAdvanceTarget` | **略可合并**。三态 + 一个可空节点，用 `record` 或 `(target, node)` 元组即可，49 行工厂方法是本轮最「重」的一处封装。没动，因为它是纯值对象、无行为风险，动了只省 30 行 |
| `FlwInstancePayload` / `FlwOperationSummary` | **保留**。分别是面板表单/评论解析与留痕文案，都是纯函数 |

一句话：**没有为了分层而分层的空壳**，最重的 `FlwAdvanceDecision` 也只是略显啰嗦，不构成维护负担。

## 验证

- `dotnet build Findx.ALL.sln` → **0 error**
- `dotnet test` → **370 passed**（本轮 +5）
- `dotnet build backend/BunSmart.ERP.sln`（消费方）→ **0 error**
- 真实库结构比对（FreeSql `GetComparisonDDLStatements`）：
  - 8 张既有表 → **零差异**
  - `flw_task_operation` → 类型 / 约束 / 索引 / 主键可空性全部一致（`Id bigint NOT NULL`，与另 8 张表同口径）；**仅列注释文案**与我手写脚本那一版不同（表是刚建的空表，无功能影响，且 `UseAutoSyncStructure=false` 时不会被比较）
- 建表脚本已按 FreeSql 的 CodeFirst 输出逐字对齐（含列注释）：在空库执行脚本后再跑比对 → **零差异**。新环境直接执行脚本即可，开发环境开自动同步也不会再产生 COMMENT 变更语句。

> 顺带把 `FlwTaskOperationInfo` 的类注释从「`<summary>` 里塞 `<para>`」改成 `summary` 一行 + `remarks` 展开，因为 FreeSql 会把 `summary` 全文写进表注释，之前注释里的 XML 标签全跑到表 COMMENT 里了。

---

# 阶段 6：补功能（减签 / 评论 / 版本提示 / 子流程关联）

按你的 5 条反馈逐项落地。

## 1. 减签：语义是「撤销并加签」，不是改流程预设

### 口径按主流审批产品收紧

初版把减签做成「节点上任何人可减」，方向错了。按飞书、钉钉等产品的约定重做：

- **只作用于「并加签」进来的人员**
- **前加签 / 后加签不提供减签**（主流产品明确不支持）
- **流程设计时固定的审批人不开放减签入口** —— 要换人走转办或调整流程

不是保守，而是追溯性要求：预设审批人被悄悄移出审批链，事后从数据上无法判断「谁本来该审」，
而审批记录正是这类系统的核心凭证。

### 来源必须落在数据上

`flw_task_actor` 新增 `Source`（`Preset` / `ConcurrencySign`）。不能靠现有字段推断 ——
预设审批人、加签人、转办来的人，`Creator/CreatorId` 全都是实例操作人，区分不了。

- 加签写 `ConcurrencySign`；转办显式写 `Preset`（换人是转办，不是加签）
- 存量行默认 `Preset`（不可减，安全一侧；历史加签没有留来源，保守处理）
- 顺签队列存在任务变量里，`__sequence_actors__` 同样记录 `source`，否则队列里的加签者识别不出来

### 顺带修正：加签必须按参与类型分派

原来加签一律塞进当前任务，会签和顺签都会因此走形：

- **会签**每人一条任务，塞进当前任务不增加剩余计数 → 节点提前放行，退化成或签
- **顺签**是有序审批，塞进当前任务会让队列彻底失效

现在：会签给每个加签人新建任务、顺签插入队尾、或签/单人加入当前任务。
不改这里，减签「撤销加签」就没有正确的前提。

### 减签执行

后端：`IFlowEngine.ReduceSignAsync` → `FlowCommandService` → `FlwStore.RemoveActorsAsync`。
约束全部做成明确报错，不静默忽略：

- **只能减并加签人员** —— 命中预设/前加签/后加签直接报错，不给「看着能减、其实不该减」的余地
- **不能减掉本人** —— 提示「如需交由他人处理请使用转办」
- **至少保留一名审批人** —— 否则节点无人可办、流程卡死
- **会签按任务粒度减** —— 某条任务的人被减光就把任务归档，只删参与者行会留下无人可办的空任务，
  会签的剩余计数永远减不到 0，节点直接卡死（这是第一版写完才发现的）
- **顺签按名单重排** —— 减掉排队中的并加签人员；若减的是当前办理人，队首顺延接手同一条任务并单独通知

`FlwReduceSignPlan` 是纯函数，16 条测试覆盖：会签归档 / 或签删人 / 混合场景、顺签四种分支、
预设不可减、来源混合只减加签。

一个实现坑值得记下来：实体基类按主键判等，未入库对象主键都是 0，
把参与者放进 `HashSet<实体>` 会把整份名单当成同一个人 —— 已改为引用比较。

接口：
- `POST /flw/task/reduceSign`（`TaskReduceSignDto { TaskId, ActorIds }`）
- `POST /flw/component/action` 的 `action = reduceSign`（前端走这个）

面板 `currentActors` 返回节点全部参与者（含顺签排队人员），带 `source` 与 `queued`；
没有并加签人员时不下发 `reduceSign` 动作。

前端四处配套，候选一律按 `source=1` 且排除本人：

| 端 | 文件 | 改动 |
|---|---|---|
| PC 审批中心 | `views/workflow/components/instance-detail.vue` | 加「加签」「减签」按钮 + 两个弹窗 |
| PC 业务单据面板 | `views/workflow/components/business-approval.vue` | 同上，加签复用现有 `UserSelect` 多选 |
| 移动端业务单据 | `mobile/src/components/flow-approval/index.vue` | 加「加签」「减签」+ 弹层，复用 `FlowActorPicker`；减签用自绘多选（不引表单组件，避免图标/API 版本差异） |
| 移动端待办详情 | `mobile/src/pages-approval/flow-view.vue` | 同上 |

DDL：`docs/sql/workflow_task_actor_source.sql`（加 `Source` 列，在临时 MySQL 8.4 验证：一次执行零差异、存量行落 `Preset`、重复执行幂等）。


## 2. 评论：不建独立表，复用操作记录表

按你的意见改成 `flw_task_operation` + `Action = Comment`：

- `FlwTaskAction` 追加 `Comment = 8`（末尾追加，与 DDL 枚举同序）
- `FlwStore.AddCommentRecordAsync` 写入；`GetCommentsAsync` 按类型过滤
- `FlwPanelService.AddCommentAsync` 不再读写 `instance.variable` —— 评论被引擎覆盖的根因直接消失
- 时间轴合并留痕时**排除 Comment**，否则评论会在「审批记录」和「评论」两处重复出现

存量数据：实测 `flw_instance.variable` 里 `__comments__` **0 条**、`__form__` **0 条**，无需迁移。
`FlwPanelKeys.Comments` 常量随之删除（不再有 JSON 评论键）。

## 3. 版本号：你说的对，直接 update 就会校验

实测 FreeSql `IsVersion` 的 UPDATE 语句：

```sql
UPDATE flw_instance SET ..., `Version` = ifnull(`Version`, 0) + 1
WHERE (`Id` = 1) AND `Version` = 0
```

影响 0 行时抛 `FreeSql.Internal.DbUpdateVersionException`（"row level optimistic lock version is out of date"）。
所以不需要我手工加校验，**要做的是把异常翻译成人话**：在事务模板 `FlwSession.RunAsync` 统一捕获，回滚后转成
`FlwEngineException("该流程已被其他人处理，请刷新后重试")`。放在模板里而不是逐个方法里，是因为所有写入口都过它。

## 4. 子流程关联列

`flw_task_his.CallProcessId / CallInstanceId` 原先从不写入。现在 `ArchiveTaskAsync` 增加两个可选参数，
子流程结束时回填定义ID与子实例ID —— 审批记录里能直接看到「这次等的是哪个子流程实例」。

## 5. 触发器节点

按你说的作为后续计划，**代码未动**：`FlwNodeType.Trigger` 仍只负责挂起等外部回调，
设计器里不作为可创建节点（`triggerType / delayTime / triggerArgs` 保留字段，等做定时器时再读）。

## ⚠️ 需要执行一次 DDL（增量，3 条语句）

`docs/sql/workflow_action_comment.sql`：

1. `flw_task_operation.Action` 枚举追加 `Comment`
2. `flw_task_operation` 表注释更新
3. `flw_task_his.Action` 枚举同步追加 `Comment`（评论不写这张表，只为保持枚举一致，否则开发环境自动同步会反复生成 MODIFY）

已验证：用旧枚举建表 → 执行脚本 → **新连接比对零差异**；重复执行仍然零差异（幂等）。
全新环境直接跑 `workflow_task_operation.sql`（枚举已含 Comment），不用执行这个增量脚本。

## 验证

| 项 | 结果 |
|---|---|
| findx 全量编译 | 0 error |
| findx 测试 | **396 passed**（+26：枚举顺序守卫 10、减签计划 16） |
| ERP 后端编译 | 0 error |
| PC 端 eslint（改动文件） | 0 error（prettier 已自动修复） |
| 移动端 `type-check` | 通过 |
| 移动端 `check:icons` | 通过（302 个可用图标） |
| `flw_task_actor.Source` DDL | 临时 MySQL 8.4 验证：零差异、存量行落 `Preset`、重复执行幂等 |

未覆盖：加签按参与类型分派（会签建任务 / 顺签入队 / 或签加入）需要真实库跑通，
本轮用临时容器只验证了 DDL；引擎链路建议在有库环境里实测一次会签加签与顺签加签。




---

# 阶段 8：端到端审批流验证（临时库 + 真实引擎）

前几轮的验证都是「编译通过 + 纯函数测试 + 静态审查」，这次把引擎真正跑起来：临时 MySQL 8.4 容器 +
手工装配 DI（FreeSql / UnitOfWork / 引擎全部协作者），用真实模型 JSON 发起流程并逐条断言库里的状态。
**44 条断言全部通过**，容器与数据用完即删，未触碰你的数据库。

## 验证通过的能力

| 场景 | 结论 |
|---|---|
| 单人两级 | 逐级流转、终态正确、结束后无待办残留 |
| 会签（3 人） | 每人一条任务；一人通过不流转，全员通过才流转 |
| 或签（2 人） | 任一人通过即流转，他人任务自动归档 |
| 顺签（3 人） | 严格依次放行，前一人通过才轮到下一人 |
| 加签 | 会签节点加签后新增独立任务，节点计数正确 |
| 减签 | 只撤并加签；预设审批人被拒；无加签人员时不下发 `reduceSign` |
| 转办 | 换人成功，转办来的人不可被减签 |
| 驳回（中间节点） | 回到上一节点并重建待办 |
| 驳回（退回发起人） | 结束为已拒绝，不再让同一批人重审 |
| 撤回 | 发起人校验、待办清空 |
| 重复发起 | 同一业务单据第二次发起被拒 |
| 评论 | 落操作记录表 `Action=Comment`，不混入审批时间轴 |
| 抄送 | 不阻塞流程，任务类型正确 |
| 并发提交 | 同一任务两个并发请求只推进一次 |

## 修掉的 4 个问题

### 1. 同一 DI 作用域内第二次流程操作必失败（最严重）

`UnitOfWorkManager` 用 `TryAdd` 把工作单元缓存进 `ScopedDictionary`，而 `FlwSession` 释放时只解绑了
store 上的引用、**没有清缓存**。同一作用域内第二次流程操作会拿到已释放的工作单元：

- 轻则抛 `Stack empty`，而且**盖掉真实异常**（审批人只看到一个框架内部错误）
- 重则事务对象仍非空 → `BeginOrUseTransactionAsync` 直接返回 → **后续写操作不在事务里**

一次 HTTP 请求通常只调一次引擎，所以没暴露；批量审批、审批后连续操作、循环发起都会踩到。

修复：新增 `ScopedDictionaryExtensions.RemoveUnitOfWork`，`FlwSession.DisposeAsync` 先清缓存再释放。

### 2. 同一业务单据可以重复发起

`StartAsync` 没有任何重复校验，同一 `businessType + businessId` 连发两次就是两条并行审批流，
两条都能回写单据状态，审批人还会看到重复待办。

修复：发起前查在途实例，已有 `Running` 直接报错「已有审批中的流程，请勿重复发起」。
并发窗口仍需业务侧唯一约束兜底（引擎不持有业务表）。

### 3. `rejectPolicy = creator` 名不副实（配置了不生效）

流程设计器提供四种驳回策略，前端把 `creator` 翻成 `targetNodeKey = "root"` 传给引擎。
但引擎把 `root` 当普通节点处理 → 重新执行第一个审批节点，实测结果：

- 实例仍 `Running`，当前节点回到「部门审批」
- 发起人待办 **0**，拿不到任何通知，也改不了数据
- 第一审批人又被安排审一遍同样的内容

修复：`RejectAsync` 识别目标是模型根节点时，按「退回发起人」处理 —— 本次审批结束为 `Rejected`，
由发起人修改后重新发起。`specified` / `terminate` 原本就走对了，未改。

### 4. 回滚失败会覆盖原始异常

`RunAsync` 的 catch 里直接 `RollbackAsync`，回滚再抛（例如工作单元状态已乱）就顶掉了真正的业务异常。
改为 `SafeRollbackAsync`：回滚异常只记日志，原始异常照常抛出。

## 仍然存在、需要你决定的两项

1. **`/api/flw/instance/terminate` 只要求登录** —— 任意用户可终止任意实例。
   引擎刻意不校验发起人（管理员作废场景要用），但 Controller 层也没有权限特性，
   等于把「管理员能力」开放给了所有登录用户。建议在 Controller 上加权限点（需要你确认权限命名）。
2. **超时/提醒依赖宿主启用 Job** —— `FlwTaskTimeoutJob` 实现了 `IJob` 但需要宿主开启 Findx.Jobs 并调度，
   且 `WorkflowCoreOptions.TimeoutEnabled` 默认 false、`TimeoutAction` 默认 `None`。
   ERP 侧未见相关配置，现状等于不生效。

## 未覆盖

- 条件分支 / 并行网关 / 包含网关的汇聚：模型 JSON 构造复杂，本轮未测
- 子流程父子联动：未测（逻辑上轮已改精确匹配）
- 前端真机点击：PC 只做了构建 + lint，移动端做了 type-check + 图标校验，没有跑真机
