using System.ComponentModel;
using Findx.Data;
using Findx.Extensions.WorkflowCore.Dtos.Task;
using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Findx.Extensions.WorkflowCore.AspNetCore.Controllers;

/// <summary>
///     工作流-任务中心
/// </summary>
[Area("flw")]
[Route("api/[area]/task")]
[Authorize]
[ApiExplorerSettings(GroupName = "Workflow"), Description("工作流-任务中心")]
public class TaskController: FlwControllerBase
{
    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="currentUser"></param>
    public TaskController(ICurrentUser currentUser): base(currentUser) {}

    /// <summary>
    ///     我的待办
    /// </summary>
    /// <param name="skip"></param>
    /// <param name="top"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("todo")]
    [Description("我的待办")]
    public async Task<CommonResult> TodoAsync([FromQuery] int skip = 0, [FromQuery] int top = 100, CancellationToken cancellationToken = default)
    {
        var engine = GetRequiredService<IFlowEngine>();
        var tasks = await engine.GetTodoTasksAsync(CurrentActor, skip, top, cancellationToken);
        return CommonResult.Success(tasks);
    }

    /// <summary>
    ///     我的已办
    /// </summary>
    /// <param name="skip"></param>
    /// <param name="top"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("done")]
    [Description("我的已办")]
    public async Task<CommonResult> DoneAsync([FromQuery] int skip = 0, [FromQuery] int top = 100, CancellationToken cancellationToken = default)
    {
        var engine = GetRequiredService<IFlowEngine>();
        var tasks = await engine.GetDoneTasksAsync(CurrentActor, skip, top, cancellationToken);
        return CommonResult.Success(tasks);
    }

    /// <summary>
    ///     同意
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("approve")]
    [Description("审批同意")]
    public async Task<CommonResult> ApproveAsync([FromBody] TaskApproveDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        await engine.ApproveAsync(req.TaskId, CurrentActor, req.Comment, SanitizeVariables(req.Variables), cancellationToken);
        return CommonResult.Success();
    }

    /// <summary>
    ///     拒绝
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("reject")]
    [Description("审批拒绝")]
    public async Task<CommonResult> RejectAsync([FromBody] TaskRejectDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        await engine.RejectAsync(req.TaskId, CurrentActor, req.Comment, req.TargetNodeKey, req.EndProcess, cancellationToken);
        return CommonResult.Success();
    }

    /// <summary>
    ///     转办
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("transfer")]
    [Description("任务转办")]
    public async Task<CommonResult> TransferAsync([FromBody] TaskTransferDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        await engine.TransferAsync(req.TaskId, CurrentActor, new FlwCreator(req.TargetActorId, req.TargetActorName), cancellationToken);
        return CommonResult.Success();
    }

    /// <summary>
    ///     加签
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("addSign")]
    [Description("任务加签")]
    public async Task<CommonResult> AddSignAsync([FromBody] TaskAddSignDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        await engine.AddSignAsync(req.TaskId, CurrentActor, req.Actors, cancellationToken);
        return CommonResult.Success();
    }

    /// <summary>
    ///     减签
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("reduceSign")]
    [Description("任务减签")]
    public async Task<CommonResult> ReduceSignAsync([FromBody] TaskReduceSignDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        await engine.ReduceSignAsync(req.TaskId, CurrentActor, req.ActorIds, cancellationToken);
        return CommonResult.Success();
    }

    /// <summary>
    ///     跳转
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("jump")]
    [Description("任务跳转")]
    public async Task<CommonResult> JumpAsync([FromBody] TaskJumpDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        await engine.JumpAsync(req.TaskId, CurrentActor, req.TargetNodeKey, req.Comment, cancellationToken);
        return CommonResult.Success();
    }

    //  触发器任务完成回调不暴露 HTTP 端点：触发器本意是定时器/外部系统无人工参与地推进，
    //  走普通用户鉴权等价于「任何登录用户传 taskId 即可推进流程」，属越权。
    //  框架内部 Job 直接注入 IFlowEngine.CompleteTriggerAsync 调用，不经 HTTP。
}
