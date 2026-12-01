using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;

namespace Findx.Extensions.WorkflowCore.Engine.Sign;

/// <summary>
///     任务上下文载入：把"一次审批动作需要读的任务/实例/参与者/执行上下文"与校验从命令服务里剥出来
///     <para>发起、审批、转办、跳转、触发器回调都复用同一套载入与权限判定，避免规则散落</para>
/// </summary>
public sealed class FlwTaskContextLoader
{
    private readonly FlwStore _store;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="store">工作流存储</param>
    public FlwTaskContextLoader(FlwStore store)
    {
        _store = store;
    }

    /// <summary>
    ///     载入一次审批动作的上下文：任务、实例、参与者、执行上下文，并做权限与状态校验
    /// </summary>
    public async Task<FlwEngineContext> LoadAsync(long taskId, FlwCreator actor, CancellationToken cancellationToken)
    {
        if (actor == null || string.IsNullOrWhiteSpace(actor.Id)) throw new FlwEngineException("操作人不能为空");

        var task = await _store.GetTaskAsync(taskId, cancellationToken);
        if (task == null) throw new FlwEngineException($"任务不存在或已处理：{taskId}");

        //  抄送/触发器任务不走审批动作：放进来会按审批节点推进，把实例带到错误的分支
        if (task.TaskType != FlwTaskType.Approval) throw new FlwEngineException($"任务[{taskId}]不是审批任务，不能执行审批动作");

        var instance = await _store.GetInstanceAsync(task.InstanceId, cancellationToken);
        if (instance == null || instance.InstanceState != FlwInstanceState.Running) throw new FlwEngineException("流程实例已结束");

        var actors = await _store.GetActorsAsync(taskId, cancellationToken);
        if (!actors.Any(x => FlwStore.MatchActor(x, actor))) throw new FlwEngineException("当前用户无权处理该任务");

        var execution = await BuildExecutionAsync(instance, actor, cancellationToken);
        return new FlwEngineContext { Task = task, Instance = instance, Actors = actors, Execution = execution };
    }

    /// <summary>
    ///     用实例上的模型快照构造执行上下文
    /// </summary>
    public async Task<FlwExecution> BuildExecutionAsync(FlwInstanceInfo instance, FlwCreator actor, CancellationToken cancellationToken)
    {
        var ext = await _store.GetExtAsync(instance.Id, cancellationToken);
        if (ext == null || string.IsNullOrWhiteSpace(ext.ModelContent)) throw new FlwEngineException($"实例[{instance.InstanceNo}]缺少流程模型快照");

        var model = FlwModelParser.Parse(ext.ModelContent, instance.ProcessKey, instance.ProcessName, ext.ProcessType);
        return new FlwExecution
        {
            Instance = instance,
            Model = model,
            Variables = FlwJsonHelper.DeserializeVariables(instance.Variable),
            Operator = actor
        };
    }
}
