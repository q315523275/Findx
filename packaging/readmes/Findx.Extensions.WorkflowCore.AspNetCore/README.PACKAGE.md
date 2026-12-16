# Findx.Extensions.WorkflowCore.AspNetCore

工作流 HTTP 入口：把 `Findx.Extensions.WorkflowCore` 的引擎暴露为 `/api/flw/*` REST API，包含审批面板所需的查询、提交、同意、驳回、转办等端点。

- 目标框架：`net6.0` / `net8.0` / `net10.0`
- 依赖：`Findx.Extensions.WorkflowCore`、`Findx.AspNetCore`
- 许可证：MIT

## 安装

```bash
dotnet add package Findx.Extensions.WorkflowCore.AspNetCore
```

## 快速上手

通过 `StartupModule` 自动装配，`WorkflowCoreAspNetCoreModule` 会把控制器程序集登记进 `ApplicationPartManager`：

```csharp
builder.Services.AddFindx().AddModules();   // 自动发现 WorkflowCoreAspNetCoreModule
```

```bash
# 发起流程
curl -X POST http://localhost:8000/api/flw/instance/start \
  -H "Content-Type: application/json" \
  -d '{"processKey":"leave","businessType":"hrm.leave","businessKey":"LV-2026-0001","variables":{"days":5}}'

# 同意任务
curl -X POST http://localhost:8000/api/flw/task/approve \
  -H "Content-Type: application/json" \
  -d '{"taskId":1024,"comment":"同意"}'
```

## 主要能力

- 流程定义 `/api/flw/model`：分页、新增、编辑、发布、停用、删除、业务类型与条件字段
- 实例 `/api/flw/instance`：发起、撤销、强制终止、详情、分页
- 任务 `/api/flw/task`：待办 / 已办、同意、驳回、转办、加签、减签、跳转
- 当前操作人取自 `Findx.Security.ICurrentUser`，无需前端传

> 只引核心包时 `/api/flw/*` 路由不会注册（访问 404）；需要 HTTP 入口必须额外引用本包。

## 文档

- 完整文档：https://github.com/q315523275/Findx/blob/main/docs/Findx.Extensions.WorkflowCore.md
- 源码与示例：https://github.com/q315523275/Findx
- 问题反馈：https://github.com/q315523275/Findx/issues
