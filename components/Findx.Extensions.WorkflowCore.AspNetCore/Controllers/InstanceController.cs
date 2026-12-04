using System.ComponentModel;
using Findx.Data;
using Findx.Expressions;
using Findx.Extensions.WorkflowCore.Dtos.Instance;
using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Findx.Extensions.WorkflowCore.AspNetCore.Controllers;

/// <summary>
///     工作流-流程实例
/// </summary>
[Area("flw")]
[Route("api/[area]/instance")]
[Authorize]
[ApiExplorerSettings(GroupName = "Workflow"), Description("工作流-流程实例")]
public class InstanceController: FlwControllerBase
{
    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="currentUser"></param>
    public InstanceController(ICurrentUser currentUser): base(currentUser) { }

    /// <summary>
    ///     发起流程
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("start")]
    [Description("发起流程")]
    public async Task<CommonResult> StartAsync([FromBody] InstanceStartDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        //  外部变量剥离保留键；业务单据字段随后以快照为准覆盖同名 key
        var variables = SanitizeVariables(req.Variables);
        await MergeBusinessVariablesAsync(variables, req.BusinessType, req.BusinessId, cancellationToken);

        var instance = await engine.StartAsync(new FlwStartArgs
        {
            ProcessKey = req.ProcessKey,
            ProcessId = req.ProcessId,
            BusinessKey = req.BusinessKey,
            BusinessType = req.BusinessType,
            BusinessId = req.BusinessId,
            Variables = variables,
            InstanceNo = req.InstanceNo,
            Priority = req.Priority,
            ExpireTime = req.ExpireTime,
            Creator = CurrentActor
        }, cancellationToken);

        return CommonResult.Success(instance);
    }

    /// <summary>
    ///     撤销流程（仅发起人）
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("revoke")]
    [Description("撤销流程")]
    public async Task<CommonResult> RevokeAsync([FromBody] InstanceRevokeDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        await engine.RevokeAsync(req.InstanceId, CurrentActor, req.Comment, cancellationToken);
        return CommonResult.Success();
    }

    /// <summary>
    ///     强制终止（管理员 / 业务作废场景，不校验发起人）
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("terminate")]
    [Description("终止流程")]
    public async Task<CommonResult> TerminateAsync([FromBody] InstanceRevokeDto req, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        await engine.TerminateAsync(req.InstanceId, CurrentActor, req.Comment, cancellationToken);
        return CommonResult.Success();
    }

    /// <summary>
    ///     实例详情（活动任务 + 历史任务）
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("detail")]
    [Description("实例详情")]
    public async Task<CommonResult> DetailAsync([FromQuery] long instanceId, CancellationToken cancellationToken)
    {
        var engine = GetRequiredService<IFlowEngine>();
        var detail = await engine.GetInstanceDetailAsync(instanceId, cancellationToken);
        return CommonResult.Success(detail);
    }

    /// <summary>
    ///     实例分页
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("page")]
    [Description("实例分页")]
    public async Task<CommonResult> PageAsync([FromQuery] InstancePageQueryDto req, CancellationToken cancellationToken)
    {
        var repo = GetRepository<FlwInstanceInfo, long>();
        var whereExpression = PredicateBuilder.New<FlwInstanceInfo>()
                                            .AndIf(req.ProcessKey.IsNotNullOrWhiteSpace(), x => x.ProcessKey == req.ProcessKey)
                                            .AndIf(req.BusinessCode.IsNotNullOrWhiteSpace(), x => x.BusinessCode == req.BusinessCode)
                                            .AndIf(req.InstanceState.HasValue, x => x.InstanceState == (FlwInstanceState)req.InstanceState.Value)
                                            .Build();

        var result = await repo.PagedAsync<FlwInstanceInfo>(req.PageNo, req.PageSize, whereExpression, cancellationToken: cancellationToken);
        return CommonResult.Success(result);
    }
}
