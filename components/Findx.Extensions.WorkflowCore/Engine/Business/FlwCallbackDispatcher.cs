using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Microsoft.Extensions.Logging;

namespace Findx.Extensions.WorkflowCore.Engine.Business;

/// <summary>
///     流程外呼：把实例/任务状态变化转成对宿主的三类出口
///     <list type="bullet">
///         <item>业务适配器回调：事务内同步执行，抛异常回滚整个操作</item>
///         <item>实例完结监听器：事务提交后执行，失败只记日志</item>
///         <item>任务通知：事务提交后执行，失败只记日志</item>
///     </list>
/// </summary>
public sealed class FlwCallbackDispatcher
{
    private readonly FlwBusinessAdapterRegistry _adapterRegistry;
    private readonly IReadOnlyList<IFlwInstanceListener> _instanceListeners;
    private readonly IFlwTaskNotifier _taskNotifier;
    private readonly ILogger<FlwCallbackDispatcher> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    public FlwCallbackDispatcher(FlwBusinessAdapterRegistry adapterRegistry, IEnumerable<IFlwInstanceListener> instanceListeners,
        IFlwTaskNotifier taskNotifier, ILogger<FlwCallbackDispatcher> logger)
    {
        _adapterRegistry = adapterRegistry;
        _instanceListeners = instanceListeners?.ToList() ?? new List<IFlwInstanceListener>();
        _taskNotifier = taskNotifier;
        _logger = logger;
    }

    /// <summary>
    ///     实例状态变化：同步回调业务适配器（引擎事务内）
    /// </summary>
    public async Task NotifyInstanceStateChangedAsync(FlwSession session, FlwExecution execution, FlwInstanceState state,
        CancellationToken cancellationToken = default)
    {
        var adapter = _adapterRegistry.Get(execution.Instance?.BusinessType);
        if (adapter == null) return;

        var context = await BuildContextAsync(session, execution, adapter, cancellationToken);
        await adapter.OnInstanceStateChangedAsync(context, state, cancellationToken);
    }

    /// <summary>
    ///     任务办理完成：同步回调业务适配器（引擎事务内）。
    ///     <para>每个办理人「同意 / 拒绝」后各触发一次；或签自动归档、实例结束批量归档的任务不触发</para>
    /// </summary>
    public async Task NotifyTaskCompletedAsync(FlwSession session, FlwExecution execution, FlwTaskInfo task, FlwTaskAction action,
        CancellationToken cancellationToken = default)
    {
        var adapter = _adapterRegistry.Get(execution.Instance?.BusinessType);
        if (adapter == null) return;

        var context = await BuildContextAsync(session, execution, adapter, cancellationToken);
        await adapter.OnTaskCompletedAsync(context, task, action, cancellationToken);
    }

    /// <summary>
    ///     任务产生通知：入提交后队列，事务回滚则不会发出
    /// </summary>
    public void QueueTaskNotify(FlwSession session, FlwInstanceInfo instance, FlwTaskInfo task, List<FlwTaskActorInfo> actors)
    {
        if (task == null) return;

        session.Enqueue(token => _taskNotifier.NotifyAsync(new FlwTaskNotifyContext
        {
            Instance = instance,
            Task = task,
            Actors = actors ?? new List<FlwTaskActorInfo>(),
            Expired = false
        }, token));
    }

    /// <summary>
    ///     实例完结通知：入提交后队列，失败只记日志
    /// </summary>
    public void QueueInstanceFinished(FlwSession session, FlwExecution execution, FlwInstanceState state)
    {
        if (execution?.Instance == null) return;
        if (_instanceListeners.Count == 0) return;

        var instance = execution.Instance;
        var duration = instance.CreatedTime == null
            ? 0
            : (decimal)Math.Round((DateTime.Now - instance.CreatedTime.Value).TotalSeconds, 2);

        session.Enqueue(async token =>
        {
            var adapter = _adapterRegistry.Get(instance.BusinessType);
            var business = adapter == null ? null : await adapter.LoadAsync(instance.BusinessId, token);

            foreach (var listener in _instanceListeners)
            {
                try
                {
                    await listener.OnInstanceFinishedAsync(new FlwInstanceFinishedContext
                    {
                        Instance = instance,
                        Business = business,
                        State = state,
                        Duration = duration
                    }, token);
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "流程实例[{InstanceId}]完结监听器执行失败", instance.Id);
                }
            }
        });
    }

    /// <summary>
    ///     构造业务上下文：单据锚点由适配器按业务主键读取，工作单元取自当前会话（与流程推进同事务）
    /// </summary>
    private static async Task<FlwBusinessContext> BuildContextAsync(FlwSession session, FlwExecution execution,
        IFlwBusinessAdapter adapter, CancellationToken cancellationToken)
    {
        var business = await adapter.LoadAsync(execution.Instance.BusinessId, cancellationToken);
        return new FlwBusinessContext
        {
            Instance = execution.Instance,
            Business = business,
            UnitOfWork = session.UnitOfWork,
            Operator = execution.Operator,
            Comment = execution.LastComment
        };
    }
}
