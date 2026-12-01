using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Engine.Runtime;

/// <summary>
///     工作流引擎（树形节点驱动，无回溯线；回溯靠驳回/跳转/路由分支）
///     <para>对外只做门面：写操作转 <see cref="FlowCommandService" />，查询转 <see cref="FlowQueryService" />。
///     真正的实现分别在命令服务（事务与校验）、节点执行器（节点驱动）、回调分发器（外呼宿主）里</para>
/// </summary>
public sealed class FlowEngine: IFlowEngine
{
    private readonly FlowCommandService _commands;
    private readonly FlowQueryService _queries;

    /// <summary>
    ///     Ctor
    /// </summary>
    public FlowEngine(FlowCommandService commands, FlowQueryService queries)
    {
        _commands = commands;
        _queries = queries;
    }

    /// <inheritdoc />
    public Task<FlwInstanceInfo> StartAsync(FlwStartArgs args, CancellationToken cancellationToken = default)
    {
        return _commands.StartAsync(args, cancellationToken);
    }

    /// <inheritdoc />
    public Task ApproveAsync(long taskId, FlwCreator actor, string comment = null, Dictionary<string, object> variables = null,
        CancellationToken cancellationToken = default)
    {
        return _commands.ApproveAsync(taskId, actor, comment, variables, cancellationToken);
    }

    /// <inheritdoc />
    public Task RejectAsync(long taskId, FlwCreator actor, string comment = null, string targetNodeKey = null, bool endProcess = false,
        CancellationToken cancellationToken = default)
    {
        return _commands.RejectAsync(taskId, actor, comment, targetNodeKey, endProcess, cancellationToken);
    }

    /// <inheritdoc />
    public Task RevokeAsync(long instanceId, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        return _commands.RevokeAsync(instanceId, actor, comment, cancellationToken);
    }

    /// <inheritdoc />
    public Task TransferAsync(long taskId, FlwCreator actor, FlwCreator target, CancellationToken cancellationToken = default)
    {
        return _commands.TransferAsync(taskId, actor, target, cancellationToken);
    }

    /// <inheritdoc />
    public Task AddSignAsync(long taskId, FlwCreator actor, List<FlwActorModel> actors, CancellationToken cancellationToken = default)
    {
        return _commands.AddSignAsync(taskId, actor, actors, cancellationToken);
    }

    /// <inheritdoc />
    public Task ReduceSignAsync(long taskId, FlwCreator actor, List<string> actorIds, CancellationToken cancellationToken = default)
    {
        return _commands.ReduceSignAsync(taskId, actor, actorIds, cancellationToken);
    }

    /// <inheritdoc />
    public Task JumpAsync(long taskId, FlwCreator actor, string targetNodeKey, string comment = null,
        CancellationToken cancellationToken = default)
    {
        return _commands.JumpAsync(taskId, actor, targetNodeKey, comment, cancellationToken);
    }

    /// <inheritdoc />
    public Task TerminateAsync(long instanceId, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        return _commands.TerminateAsync(instanceId, actor, comment, cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> RevokeFinishedByBusinessAsync(string businessType, long businessId, FlwCreator actor, string comment = null,
        CancellationToken cancellationToken = default)
    {
        return _commands.RevokeFinishedByBusinessAsync(businessType, businessId, actor, comment, cancellationToken);
    }

    /// <inheritdoc />
    public Task CompleteTriggerAsync(long taskId, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        return _commands.CompleteTriggerAsync(taskId, actor, comment, cancellationToken);
    }

    /// <inheritdoc />
    public Task<List<FlwTaskInfo>> GetTodoTasksAsync(FlwCreator actor, int skip = 0, int top = 100,
        CancellationToken cancellationToken = default, string businessType = null)
    {
        return _queries.GetTodoTasksAsync(actor, skip, top, cancellationToken, businessType);
    }

    /// <inheritdoc />
    public Task<List<FlwHisTaskInfo>> GetDoneTasksAsync(FlwCreator actor, int skip = 0, int top = 100,
        CancellationToken cancellationToken = default, string businessType = null)
    {
        return _queries.GetDoneTasksAsync(actor, skip, top, cancellationToken, businessType);
    }

    /// <inheritdoc />
    public Task<FlwInstanceInfo> GetInstanceAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        return _queries.GetInstanceAsync(instanceId, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FlwInstanceDetail> GetInstanceDetailAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        return _queries.GetInstanceDetailAsync(instanceId, cancellationToken);
    }
}
