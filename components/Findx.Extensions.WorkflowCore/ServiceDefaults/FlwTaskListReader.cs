using Findx.Extensions.WorkflowCore.Dtos.Component;
using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;

namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     任务与实例列表读取：待办、已办、我发起的、我收到的、角标
///     <para>把列表装配从审批面板里拆出来 —— 面板回答"这一单现在能不能办"，
///     列表回答"我要办哪些单"，两者的查询形态与性能关注点完全不同</para>
/// </summary>
public sealed class FlwTaskListReader
{
    private readonly FlwStore _store;
    private readonly IFlowEngine _engine;
    private readonly FlwBusinessAdapterRegistry _adapters;

    /// <summary>
    ///     Ctor
    /// </summary>
    public FlwTaskListReader(FlwStore store, IFlowEngine engine, FlwBusinessAdapterRegistry adapters)
    {
        _store = store;
        _engine = engine;
        _adapters = adapters;
    }

    /// <summary>
    ///     待办列表：任务 + 业务锚点，前端可直接跳业务详情
    /// </summary>
    /// <param name="actor">操作人</param>
    /// <param name="skip">偏移</param>
    /// <param name="top">条数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    public Task<List<FlwTodoItemDto>> GetTodoListAsync(FlwCreator actor, int skip = 0, int top = 100,
        CancellationToken cancellationToken = default, string businessType = null)
    {
        return LoadTaskPageAsync(async (offset, size, token) => await _engine.GetTodoTasksAsync(actor, offset, size, token, businessType),
            skip, top, null, cancellationToken);
    }

    /// <summary>
    ///     已办列表：历史任务 + 业务锚点，前端可直接打开审批面板或业务详情
    /// </summary>
    /// <param name="actor">操作人</param>
    /// <param name="skip">偏移</param>
    /// <param name="top">条数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    public Task<List<FlwTodoItemDto>> GetDoneListAsync(FlwCreator actor, int skip = 0, int top = 100,
        CancellationToken cancellationToken = default, string businessType = null)
    {
        return LoadTaskPageAsync(async (offset, size, token) => await _engine.GetDoneTasksAsync(actor, offset, size, token, businessType),
            skip, top,
            (item, task) =>
            {
                if (task is not FlwHisTaskInfo his) return;
                item.Action = (int)his.Action;
                item.Comment = his.Comment;
                item.FinishTime = his.FinishTime;
            },
            cancellationToken);
    }

    /// <summary>
    ///     待办 / 已办 / 我发起 / 我收到 角标
    /// </summary>
    /// <param name="actor">操作人</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    public async Task<FlwTaskCountDto> GetCountAsync(FlwCreator actor, CancellationToken cancellationToken = default, string businessType = null)
    {
        var userId = ToUserId(actor);

        //  角标只要数量，走 COUNT 查询，不拉明细再计数
        var todo = await _store.CountTodoAsync(actor, cancellationToken, businessType);
        var done = await _store.CountDoneAsync(actor, cancellationToken, businessType);
        var applied = userId > 0 ? await _store.CountAppliedAsync(userId, cancellationToken, businessType) : 0;
        var received = userId > 0 ? await _store.CountReceivedAsync(actor, userId, cancellationToken, businessType) : 0;

        return new FlwTaskCountDto
        {
            TodoCount = (int)todo,
            DoneCount = (int)done,
            AppliedCount = (int)applied,
            ReceivedCount = (int)received
        };
    }

    /// <summary>
    ///     我发起的实例
    /// </summary>
    /// <param name="actor">操作人</param>
    /// <param name="skip">偏移</param>
    /// <param name="top">条数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    public async Task<List<FlwInstanceItemDto>> GetAppliedListAsync(FlwCreator actor, int skip = 0, int top = 100,
        CancellationToken cancellationToken = default, string businessType = null)
    {
        var userId = ToUserId(actor);
        if (userId <= 0) return [];

        var rows = await _store.QueryAppliedInstancesAsync(userId, skip, top, cancellationToken, businessType);
        return await MapInstancesAsync(rows, userId, cancellationToken);
    }

    /// <summary>
    ///     我收到的实例：我参与过（活动/历史任务参与者）且发起人不是我
    /// </summary>
    /// <param name="actor">操作人</param>
    /// <param name="skip">偏移</param>
    /// <param name="top">条数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    public async Task<List<FlwInstanceItemDto>> GetReceivedListAsync(FlwCreator actor, int skip = 0, int top = 100,
        CancellationToken cancellationToken = default, string businessType = null)
    {
        var userId = ToUserId(actor);
        if (userId <= 0) return [];

        var rows = await _store.QueryReceivedInstancesAsync(actor, userId, skip, top, cancellationToken, businessType);
        return await MapInstancesAsync(rows, userId, cancellationToken);
    }

    /// <summary>
    ///     按页装配任务列表。
    ///     <para>实例已不存在的任务会在装配时被丢弃，因此底层「源偏移」与「有效条数」不等；
    ///     这里统一把 skip / top 定义为**有效行**的偏移与条数：先累计取满 skip + top 条有效数据，
    ///     再截取中间一段，保证前端按已显示条数翻页不会重复或漏行。</para>
    ///     <para>每批任务的实例改为一次性批量查询 —— 否则一页 100 条待办会打出 100 次实例查询</para>
    /// </summary>
    private async Task<List<FlwTodoItemDto>> LoadTaskPageAsync(
        Func<int, int, CancellationToken, Task<IEnumerable<FlwTaskInfo>>> fetch,
        int skip,
        int top,
        Action<FlwTodoItemDto, FlwTaskInfo> fill,
        CancellationToken cancellationToken)
    {
        var page = new List<FlwTodoItemDto>();
        if (top <= 0) return page;

        var want = skip + top;
        var offset = 0;
        while (page.Count < want)
        {
            var need = want - page.Count;
            var tasks = (await fetch(offset, need, cancellationToken))?.ToList();
            if (tasks == null || tasks.Count == 0) break;
            offset += tasks.Count;

            //  本批任务的实例一次取回，避免逐条查询
            var instances = await _store.GetInstancesAsync(tasks.Select(x => x.InstanceId).ToList(), cancellationToken);
            var instanceMap = instances.ToDictionary(x => x.Id);

            foreach (var task in tasks)
            {
                if (!instanceMap.TryGetValue(task.InstanceId, out var instance)) continue;

                var adapter = _adapters.Get(instance.BusinessType);
                var business = adapter == null ? null : await adapter.LoadAsync(instance.BusinessId, cancellationToken);

                var item = new FlwTodoItemDto
                {
                    TaskId = task.Id,
                    TaskName = task.TaskName,
                    InstanceId = instance.Id,
                    InstanceNo = instance.InstanceNo,
                    ProcessName = instance.ProcessName,
                    BusinessType = instance.BusinessType,
                    BusinessId = instance.BusinessId,
                    BusinessCode = instance.BusinessCode ?? business?.BusinessCode,
                    Title = business?.Title ?? FlwInstancePayload.SummarizeForm(FlwInstancePayload.ReadFormData(instance)),
                    Url = business?.Url,
                    Creator = instance.Creator,
                    CreatedTime = task.CreatedTime
                };
                fill?.Invoke(item, task);
                page.Add(item);
            }

            //  源数据不足一页说明已经取完，再补也是空列表
            if (tasks.Count < need) break;
        }

        return page.Skip(skip).Take(top).ToList();
    }

    private async Task<List<FlwInstanceItemDto>> MapInstancesAsync(List<FlwInstanceInfo> instances, long userId,
        CancellationToken cancellationToken)
    {
        var result = new List<FlwInstanceItemDto>();
        foreach (var instance in instances)
        {
            var adapter = _adapters.Get(instance.BusinessType);
            var business = adapter == null ? null : await adapter.LoadAsync(instance.BusinessId, cancellationToken);

            result.Add(new FlwInstanceItemDto
            {
                InstanceId = instance.Id,
                InstanceNo = instance.InstanceNo,
                ProcessKey = instance.ProcessKey,
                ProcessName = instance.ProcessName,
                InstanceState = (int)instance.InstanceState,
                CurrentNodeName = instance.CurrentNodeName,
                BusinessType = instance.BusinessType,
                BusinessId = instance.BusinessId,
                BusinessCode = instance.BusinessCode ?? business?.BusinessCode,
                Title = business?.Title ?? FlwInstancePayload.SummarizeForm(FlwInstancePayload.ReadFormData(instance)),
                Url = business?.Url,
                Creator = instance.Creator,
                CreatedTime = instance.CreatedTime,
                CanRevoke = instance.InstanceState == FlwInstanceState.Running && instance.CreatorId == userId
            });
        }

        return result;
    }

    private static long ToUserId(FlwCreator actor)
    {
        return long.TryParse(actor?.Id, out var id) ? id : 0;
    }
}
