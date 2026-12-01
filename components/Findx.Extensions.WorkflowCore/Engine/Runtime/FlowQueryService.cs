using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;

namespace Findx.Extensions.WorkflowCore.Engine.Runtime;

/// <summary>
///     流程查询：待办、已办、实例与实例详情
///     <para>与写操作分开后，只读调用方不必依赖工作单元与通知等写侧协作者</para>
/// </summary>
public sealed class FlowQueryService
{
    private readonly FlwStore _store;

    /// <summary>
    ///     Ctor
    /// </summary>
    public FlowQueryService(FlwStore store)
    {
        _store = store;
    }

    /// <summary>
    ///     待办任务
    /// </summary>
    /// <param name="actor">操作人</param>
    /// <param name="skip">偏移</param>
    /// <param name="top">条数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    public Task<List<FlwTaskInfo>> GetTodoTasksAsync(FlwCreator actor, int skip = 0, int top = 100,
        CancellationToken cancellationToken = default, string businessType = null)
    {
        return _store.QueryTodoAsync(actor, skip, top, cancellationToken, businessType);
    }

    /// <summary>
    ///     已办任务
    /// </summary>
    /// <param name="actor">操作人</param>
    /// <param name="skip">偏移</param>
    /// <param name="top">条数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    public Task<List<FlwHisTaskInfo>> GetDoneTasksAsync(FlwCreator actor, int skip = 0, int top = 100,
        CancellationToken cancellationToken = default, string businessType = null)
    {
        return _store.QueryDoneAsync(actor, skip, top, cancellationToken, businessType);
    }

    /// <summary>
    ///     获取实例
    /// </summary>
    public Task<FlwInstanceInfo> GetInstanceAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        return _store.GetInstanceAsync(instanceId, cancellationToken);
    }

    /// <summary>
    ///     获取实例详情（活动任务 + 历史任务）
    /// </summary>
    public async Task<FlwInstanceDetail> GetInstanceDetailAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        var instance = await _store.GetInstanceAsync(instanceId, cancellationToken);
        if (instance == null) throw new FlwEngineException($"流程实例不存在：{instanceId}");

        return new FlwInstanceDetail
        {
            Instance = instance,
            ActiveTasks = await _store.GetActiveTasksAsync(instanceId, cancellationToken),
            HisTasks = await _store.GetHisTasksAsync(instanceId, cancellationToken)
        };
    }
}
