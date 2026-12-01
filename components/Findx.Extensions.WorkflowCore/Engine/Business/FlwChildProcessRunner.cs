using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;

namespace Findx.Extensions.WorkflowCore.Engine.Business;

/// <summary>
///     子流程编排：父实例在 CallProcess 节点挂起触发器任务，子流程结束后精确推进父实例
///     <para>从 <see cref="NodeExecutor" /> 剥离：节点推进只关心"当前实例的节点去哪"，
///     跨实例的父子协调单独成类，避免执行器既管单实例又管跨实例</para>
/// </summary>
public sealed class FlwChildProcessRunner
{
    private readonly FlwStore _store;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="store">工作流存储</param>
    public FlwChildProcessRunner(FlwStore store)
    {
        _store = store;
    }

    /// <summary>
    ///     启动子流程并在父实例上挂起一个触发器任务
    /// </summary>
    public async Task StartAsync(FlwSession session, FlwExecution execution, FlwNodeModel node,
        NodeExecutor executor, CancellationToken cancellationToken)
    {
        var processKey = node.Props?.CallProcessKey;
        var subProcess = await _store.GetProcessAsync(processKey, 0, cancellationToken);
        if (subProcess == null) throw new FlwEngineException($"子流程定义不存在：{processKey}");
        if (subProcess.Status != 1) throw new FlwEngineException($"子流程[{subProcess.Name}]未发布或已停用");

        var subArgs = FlwChildStartArgs.Create(execution.Instance, execution.Variables, execution.Operator, subProcess);
        var subInstance = await _store.CreateInstanceAsync(subProcess, subProcess.ModelContent, subArgs, execution.Instance.Id, cancellationToken);

        var subModel = FlwModelParser.Parse(subProcess.ModelContent, subProcess.Code, subProcess.Name, subProcess.Type);
        var subExecution = new FlwExecution
        {
            Instance = subInstance,
            Model = subModel,
            Variables = subArgs.Variables,
            Operator = execution.Operator
        };
        await executor.ExecuteAsync(session, subExecution, subModel.Root.ChildNode, cancellationToken);
        await executor.SaveExecutionAsync(session, subExecution, cancellationToken);

        //  父实例挂起：等子流程结束（AdvanceParentAsync）后继续后续节点
        //  挂起任务必须记下"等的是哪个子实例"，否则并行多个子流程时无法判断该推进哪个节点
        var callTask = await _store.CreateTaskAsync(execution.Instance, node, new List<FlwTaskActorInfo>(), cancellationToken);
        await _store.SetCallInstanceAsync(callTask, subInstance.Id, cancellationToken);
    }

    /// <summary>
    ///     子流程结束后推进父实例
    /// </summary>
    public async Task AdvanceParentAsync(FlwSession session, FlwInstanceInfo childInstance,
        NodeExecutor executor, CancellationToken cancellationToken)
    {
        var parentInstance = await _store.GetInstanceAsync(childInstance.ParentInstanceId, cancellationToken);
        if (parentInstance == null || parentInstance.InstanceState != FlwInstanceState.Running) return;

        var ext = await _store.GetExtAsync(parentInstance.Id, cancellationToken);
        if (ext == null) return;

        var model = FlwModelParser.Parse(ext.ModelContent, parentInstance.ProcessKey, parentInstance.ProcessName, ext.ProcessType);
        var execution = new FlwExecution
        {
            Instance = parentInstance,
            Model = model,
            Variables = FlwJsonHelper.DeserializeVariables(parentInstance.Variable),
            Operator = new FlwCreator(parentInstance.CreatorId?.ToString(), parentInstance.Creator)
        };

        var activeTasks = await _store.GetActiveTasksAsync(parentInstance.Id, cancellationToken);

        //  优先按「挂起任务记录的子实例ID」精确定位：父实例可能并行拉了多个子流程，
        //  只按任务类型取第一个会把 A 的完成推成 B 的节点流转
        var callTask = activeTasks.FirstOrDefault(x => FlwStore.GetCallInstanceId(x) == childInstance.Id)
                       ?? activeTasks.FirstOrDefault(x => x.TaskType == FlwTaskType.Trigger);
        if (callTask == null) return;

        var node = FlwNodeNavigator.Find(model, callTask.TaskKey);
        //  归档挂起任务时回填子流程定义/实例ID：审批记录里能直接看到「这次等的是哪个子流程」
        await _store.ArchiveTaskAsync(callTask, FlwTaskState.Completed, FlwTaskAction.AutoComplete, null, "子流程结束",
            childInstance.ProcessId, childInstance.Id, cancellationToken);
        await executor.AdvanceAsync(session, execution, node, cancellationToken);
        await executor.SaveExecutionAsync(session, execution, cancellationToken);
    }
}

/// <summary>
///     子流程发起参数工厂
///     <para>子流程与父流程共用同一笔业务单据，因此必须把业务锚点（BusinessType / BusinessId）带下去：
///     漏传会让子实例的 BusinessId 变成 0，后续业务适配器回调会拿着 0 去查单据</para>
/// </summary>
public static class FlwChildStartArgs
{
    /// <summary>
    ///     由父实例构造子流程发起参数
    /// </summary>
    /// <param name="parentInstance">父实例</param>
    /// <param name="parentVariables">父实例的流程变量（内部会拷贝，父子互不影响）</param>
    /// <param name="parentOperator">父实例的当前操作人（为空时回退为发起人）</param>
    /// <param name="subProcess">子流程定义</param>
    public static FlwStartArgs Create(FlwInstanceInfo parentInstance, IDictionary<string, object> parentVariables,
        FlwCreator parentOperator, FlwProcessInfo subProcess)
    {
        return new FlwStartArgs
        {
            ProcessId = subProcess.Id,
            ProcessKey = subProcess.Code,
            BusinessKey = parentInstance.BusinessCode,

            //  业务锚点继承父实例，子流程的业务回调才能定位到同一张单据
            BusinessType = parentInstance.BusinessType,
            BusinessId = parentInstance.BusinessId,
            Priority = parentInstance.Priority,

            //  变量必须拷贝：父子共享同一个字典会让子流程的写入污染父流程的内存态
            Variables = parentVariables == null
                ? new Dictionary<string, object>()
                : new Dictionary<string, object>(parentVariables),
            Creator = parentOperator ?? new FlwCreator(parentInstance.CreatorId?.ToString(), parentInstance.Creator)
        };
    }
}
