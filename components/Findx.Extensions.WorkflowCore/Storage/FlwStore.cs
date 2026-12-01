using Findx.Data;
using Findx.NewId;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.FreeSql;
using Microsoft.Extensions.DependencyInjection;

namespace Findx.Extensions.WorkflowCore.Storage;

/// <summary>
///     工作流存储（Flow 8 张表的读写封装）
/// </summary>
public partial class FlwStore
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IKeyGenerator<long> _keyGenerator;
    private IUnitOfWork _unitOfWork;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="serviceProvider"></param>
    /// <param name="keyGenerator"></param>
    public FlwStore(IServiceProvider serviceProvider, IKeyGenerator<long> keyGenerator)
    {
        _serviceProvider = serviceProvider;
        _keyGenerator = keyGenerator;
    }

    #region 存储

    /// <summary>
    ///     当前绑定的工作单元（业务适配器回写单据时复用，保证同事务）
    /// </summary>
    public IUnitOfWork CurrentUnitOfWork => _unitOfWork;

    /// <summary>
    ///     绑定工作单元（引擎在一次流程操作内让 8 张表的写入共享同一事务）
    /// </summary>
    /// <param name="unitOfWork"></param>
    public void AttachUnitOfWork(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }
    
    /// <summary>
    ///     把当前工作单元从 DI 作用域缓存中移除（会话释放时调用）
    /// </summary>
    /// <remarks>
    ///     工作单元被释放后仍留在作用域字典里，同一作用域内下一次流程操作会复用到它。
    ///     移除后下一次调用会新建工作单元，避免「复用已释放事务」导致的异常与丢事务。
    /// </remarks>
    public void DetachUnitOfWorkFromScope()
    {
        if (_unitOfWork == null) return;
        _serviceProvider.GetService<ScopedDictionary>()?.RemoveUnitOfWork(_unitOfWork);
    }

    /// <summary>
    ///     FreeSql 实例：列表分页、参与者匹配这类需要在数据库完成的查询直接用（全局过滤器含租户条件）
    /// </summary>
    private IFreeSql FreeSql => _serviceProvider.GetRequiredService<IRepository<FlwInstanceInfo, long>>().AsFreeSql();

    /// <summary>
    ///     仓储实例：默认已开启级联删除
    /// </summary>
    /// <typeparam name="TEntity"></typeparam>
    /// <returns></returns>
    private IRepository<TEntity, long> Repo<TEntity>() where TEntity : class, IEntity<long>
    {
        var repo = _serviceProvider.GetRequiredService<IRepository<TEntity, long>>();
        if (_unitOfWork != null) repo.UnitOfWork = _unitOfWork;
        return repo;
    }

    /// <summary>
    ///     生成主键（long 统一走 IKeyGenerator&lt;long&gt; 雪花算法，不依赖数据库自增）
    /// </summary>
    /// <returns></returns>
    private long NewKey() => _keyGenerator.Create();

    /// <summary>
    ///     插入单条并补雪花主键
    /// </summary>
    /// <param name="entity"></param>
    /// <param name="cancellationToken"></param>
    /// <typeparam name="TEntity"></typeparam>
    private async Task InsertAsync<TEntity>(TEntity entity, CancellationToken cancellationToken) where TEntity : class, IEntity<long>
    {
        if (entity.Id.Equals(0)) entity.Id = NewKey();
        await Repo<TEntity>().InsertAsync(entity, cancellationToken);
    }

    /// <summary>
    ///     批量插入并补雪花主键
    /// </summary>
    /// <param name="entities"></param>
    /// <param name="cancellationToken"></param>
    /// <typeparam name="TEntity"></typeparam>
    private async Task InsertAsync<TEntity>(IEnumerable<TEntity> entities, CancellationToken cancellationToken) where TEntity : class, IEntity<long>
    {
        var list = entities?.ToList() ?? [];
        if (list.Count == 0) return;
        foreach (var entity in list)
        {
            if (entity.Id.Equals(0)) entity.Id = NewKey();
        }
        await Repo<TEntity>().InsertAsync(list, cancellationToken);
    }

    #endregion
    
    #region 流程定义

    /// <summary>
    ///     获取可用的流程定义（按编码取最高版本）
    /// </summary>
    /// <param name="processKey"></param>
    /// <param name="processId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwProcessInfo> GetProcessAsync(string processKey, long processId = 0, CancellationToken cancellationToken = default)
    {
        var repo = Repo<FlwProcessInfo>();
        if (processId > 0) return await repo.GetAsync(processId, cancellationToken);

        if (string.IsNullOrWhiteSpace(processKey)) return null;

        var list = await repo.SelectAsync(x => x.Code == processKey && x.Status == 1, cancellationToken: cancellationToken);
        return FlwProcessPicker.Published(list);
    }

    /// <summary>
    ///     按业务类型获取生效流程（同一业务类型只允许一条生效流程）
    /// </summary>
    /// <param name="businessType">业务类型标识，如 pms.order</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<FlwProcessInfo> GetProcessByBusinessTypeAsync(string businessType, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(businessType)) return null;

        var list = await Repo<FlwProcessInfo>().SelectAsync(x => x.BusinessType == businessType && x.Status == 1, cancellationToken: cancellationToken);
        return FlwProcessPicker.Published(list);
    }

    #endregion

    #region 流程实例

    /// <summary>
    ///     获取活动实例
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwInstanceInfo> GetInstanceAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        return await Repo<FlwInstanceInfo>().GetAsync(instanceId, cancellationToken);
    }

    /// <summary>
    ///     按业务锚点取最近一条实例（在途优先，其次取最新的）
    /// </summary>
    /// <param name="businessType">业务类型标识</param>
    /// <param name="businessId">业务主键</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<FlwInstanceInfo> GetInstanceByBusinessAsync(string businessType, long businessId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(businessType) || businessId <= 0) return null;
        var list = await Repo<FlwInstanceInfo>().SelectAsync(x => x.BusinessType == businessType && x.BusinessId == businessId, cancellationToken: cancellationToken);
        return FlwInstancePicker.Active(list);
    }

    /// <summary>
    ///     获取历史实例（历史实例 Id 与活动实例 Id 一致）
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwHisInstanceInfo> GetHisInstanceAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        return await Repo<FlwHisInstanceInfo>().GetAsync(instanceId, cancellationToken);
    }

    /// <summary>
    ///     批量获取实例（列表装配时按 id 一次取回，避免逐条查询）
    /// </summary>
    /// <param name="instanceIds">实例主键集合</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<List<FlwInstanceInfo>> GetInstancesAsync(IReadOnlyCollection<long> instanceIds, CancellationToken cancellationToken = default)
    {
        var ids = instanceIds?.Where(x => x > 0).Distinct().ToList();
        if (ids is not { Count: > 0 }) return [];

        return await Repo<FlwInstanceInfo>().SelectAsync(x => ids.Contains(x.Id), cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     取用户最近发起过的流程编码（发起页「最近使用」用，去重后按最近顺序返回）
    ///     <para>只取有界的一段再在内存去重：不能为了 4 个编码把这个用户的全部实例拉进内存</para>
    /// </summary>
    /// <param name="creatorId">发起人主键</param>
    /// <param name="take">需要的去重后条数</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<List<string>> QueryRecentProcessKeysAsync(long creatorId, int take, CancellationToken cancellationToken = default)
    {
        if (creatorId <= 0 || take <= 0) return [];

        var keys = await FreeSql.Select<FlwInstanceInfo>()
                                .Where(x => x.CreatorId == creatorId && x.ProcessKey != null && x.ProcessKey != "")
                                .OrderByDescending(x => x.Id)
                                .Take(take * 5)
                                .ToListAsync(x => x.ProcessKey, cancellationToken);

        return keys.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).Take(take).ToList();
    }

    /// <summary>
    ///     获取实例的流程模型快照
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwExtInstanceInfo> GetExtAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        return await Repo<FlwExtInstanceInfo>().FirstAsync(x => x.InstanceId == instanceId, cancellationToken);
    }

    /// <summary>
    ///     创建流程实例（活动实例 + 历史实例 + 扩展实例三表同时落库）
    /// </summary>
    /// <param name="process"></param>
    /// <param name="modelContent"></param>
    /// <param name="args"></param>
    /// <param name="parentInstanceId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwInstanceInfo> CreateInstanceAsync(FlwProcessInfo process, string modelContent, FlwStartArgs args, long parentInstanceId = 0, CancellationToken cancellationToken = default)
    {
        var now = DateTime.Now;
        var instance = new FlwInstanceInfo
        {
            ProcessId = process.Id,
            ProcessKey = process.Code,
            ProcessName = process.Name,
            InstanceState = FlwInstanceState.Running,
            ParentInstanceId = parentInstanceId,
            Priority = args.Priority,
            InstanceNo = string.IsNullOrWhiteSpace(args.InstanceNo) ? BuildInstanceNo() : args.InstanceNo,
            BusinessCode = args.BusinessKey,
            BusinessType = string.IsNullOrWhiteSpace(args.BusinessType) ? process.BusinessType : args.BusinessType,
            BusinessId = args.BusinessId,
            Variable = FlwJsonHelper.Serialize(args.Variables ?? new Dictionary<string, object>()),
            CurrentNodeName = process.Name,
            CurrentNodeCode = "root",
            ExpireTime = args.ExpireTime,
            Creator = args.Creator?.Name,
            CreatorId = TryParseLong(args.Creator?.Id),
            CreatedTime = now,
            LastUpdater = args.Creator?.Name,
            LastUpdaterId = TryParseLong(args.Creator?.Id),
            LastUpdatedTime = now
        };
        await InsertAsync(instance, cancellationToken);

        var his = new FlwHisInstanceInfo
        {
            Id = instance.Id,
            ProcessId = instance.ProcessId,
            ParentInstanceId = instance.ParentInstanceId,
            Priority = instance.Priority,
            InstanceNo = instance.InstanceNo,
            BusinessCode = instance.BusinessCode,
            Variable = instance.Variable,
            CurrentNodeName = instance.CurrentNodeName,
            CurrentNodeCode = instance.CurrentNodeCode,
            ExpireTime = instance.ExpireTime,
            Status = (int)FlwInstanceState.Running,
            Duration = 0,
            Creator = instance.Creator,
            CreatorId = instance.CreatorId,
            CreatedTime = now,
            LastUpdater = instance.Creator,
            LastUpdaterId = instance.CreatorId,
            LastUpdatedTime = now
        };
        await InsertAsync(his, cancellationToken);

        var ext = new FlwExtInstanceInfo
        {
            InstanceId = instance.Id,
            ProcessId = process.Id,
            ProcessName = process.Name,
            ProcessType = process.Type,
            ModelContent = modelContent,
        };
        await InsertAsync(ext, cancellationToken);

        return instance;
    }

    /// <summary>
    ///     实例快照：同步活动实例与历史实例的当前节点/变量
    /// </summary>
    /// <param name="instance"></param>
    /// <param name="cancellationToken"></param>
    public async Task SaveInstanceAsync(FlwInstanceInfo instance, CancellationToken cancellationToken = default)
    {
        instance.LastUpdatedTime = DateTime.Now;
        await Repo<FlwInstanceInfo>().SaveAsync(instance, cancellationToken: cancellationToken);

        var his = await GetHisInstanceAsync(instance.Id, cancellationToken);
        if (his == null) return;
        his.CurrentNodeName = instance.CurrentNodeName;
        his.CurrentNodeCode = instance.CurrentNodeCode;
        his.Variable = instance.Variable;
        his.LastUpdater = instance.LastUpdater;
        his.LastUpdaterId = instance.LastUpdaterId;
        his.LastUpdatedTime = DateTime.Now;
        await Repo<FlwHisInstanceInfo>().SaveAsync(his, cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     结束流程实例（更新活动实例状态，同时归档历史实例）
    /// </summary>
    /// <param name="instance"></param>
    /// <param name="state"></param>
    /// <param name="cancellationToken"></param>
    public async Task FinishInstanceAsync(FlwInstanceInfo instance, FlwInstanceState state, CancellationToken cancellationToken = default)
    {
        var now = DateTime.Now;
        instance.InstanceState = state;
        instance.LastUpdatedTime = now;
        await Repo<FlwInstanceInfo>().SaveAsync(instance, cancellationToken: cancellationToken);

        var his = await GetHisInstanceAsync(instance.Id, cancellationToken);
        if (his == null) return;
        his.Status = (int)state;
        his.EndTime = now;
        his.Duration = instance.CreatedTime == null ? 0 : (decimal)Math.Round((now - instance.CreatedTime.Value).TotalSeconds, 2);
        his.CurrentNodeName = instance.CurrentNodeName;
        his.CurrentNodeCode = instance.CurrentNodeCode;
        his.Variable = instance.Variable;
        his.LastUpdater = instance.LastUpdater;
        his.LastUpdaterId = instance.LastUpdaterId;
        his.LastUpdatedTime = now;
        await Repo<FlwHisInstanceInfo>().SaveAsync(his, cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     查询实例的历史任务（按完成时间倒序）
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<FlwHisTaskInfo>> GetHisTasksAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        var list = await Repo<FlwHisTaskInfo>().SelectAsync(x => x.InstanceId == instanceId, cancellationToken: cancellationToken);
        return list.OrderByDescending(x => x.FinishTime).ToList();
    }

    /// <summary>
    ///     查询实例的活动任务
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<FlwTaskInfo>> GetActiveTasksAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        return await Repo<FlwTaskInfo>().SelectAsync(x => x.InstanceId == instanceId, cancellationToken: cancellationToken);
    }

    #endregion

    #region 任务

    /// <summary>
    ///     获取活动任务
    /// </summary>
    /// <param name="taskId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwTaskInfo> GetTaskAsync(long taskId, CancellationToken cancellationToken = default)
    {
        return await Repo<FlwTaskInfo>().GetAsync(taskId, cancellationToken);
    }

    /// <summary>
    ///     获取任务参与者
    /// </summary>
    /// <param name="taskId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<FlwTaskActorInfo>> GetActorsAsync(long taskId, CancellationToken cancellationToken = default)
    {
        return await Repo<FlwTaskActorInfo>().SelectAsync(x => x.TaskId == taskId, cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     批量获取任务参与者（时间轴一次取回，避免按节点逐个查）
    /// </summary>
    /// <param name="taskIds">任务ID集合</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<List<FlwTaskActorInfo>> GetActorsAsync(IReadOnlyCollection<long> taskIds, CancellationToken cancellationToken = default)
    {
        if (taskIds == null || taskIds.Count == 0) return [];
        var ids = taskIds.ToList();
        return await Repo<FlwTaskActorInfo>().SelectAsync(x => ids.Contains(x.TaskId), cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     批量获取已归档任务的历史参与者
    ///     <para>历史任务的 <c>LastUpdater</c> 是"最后更新人"语义，历史上因审计字段配置为
    ///     <c>CanInsert = false</c> 而恒为 NULL，不能作为办理人展示；已办节点的办理人
    ///     必须回落到本表（任务归档时参与者一并落库，名称是可靠的）</para>
    /// </summary>
    /// <param name="taskIds">任务ID集合</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<List<FlwHisTaskActorInfo>> GetArchivedActorsAsync(IReadOnlyCollection<long> taskIds, CancellationToken cancellationToken = default)
    {
        if (taskIds == null || taskIds.Count == 0) return [];
        var ids = taskIds.ToList();
        return await Repo<FlwHisTaskActorInfo>().SelectAsync(x => ids.Contains(x.TaskId), cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     获取同实例同节点的全部活动任务
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="nodeKey"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<FlwTaskInfo>> GetNodeTasksAsync(long instanceId, string nodeKey, CancellationToken cancellationToken = default)
    {
        return await Repo<FlwTaskInfo>().SelectAsync(x => x.InstanceId == instanceId && x.TaskKey == nodeKey, cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     创建任务及其参与者
    /// </summary>
    /// <param name="instance"></param>
    /// <param name="node"></param>
    /// <param name="actors"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwTaskInfo> CreateTaskAsync(FlwInstanceInfo instance, FlwNodeModel node, List<FlwTaskActorInfo> actors, CancellationToken cancellationToken = default)
    {
        var now = DateTime.Now;
        var props = node.Props ?? new FlwNodeProps();
        var task = new FlwTaskInfo
        {
            InstanceId = instance.Id,
            TaskName = node.NodeName,
            TaskKey = node.NodeKey,
            TaskType = node.Type switch
            {
                FlwNodeType.CarbonCopy => FlwTaskType.CarbonCopy,
                FlwNodeType.Trigger or FlwNodeType.CallProcess => FlwTaskType.Trigger,
                _ => FlwTaskType.Approval
            },
            PerformType = props.PerformType,
            Variable = instance.Variable,
            ExpireTime = props.ExpireDay > 0 ? now.AddDays(props.ExpireDay) : null,
            RemindTime = ComputeRemindTime(now, props),
            RemindRepeat = props.RemindRepeat,
            Viewed = 0,
            Creator = instance.LastUpdater,
            CreatorId = instance.LastUpdaterId,
            CreatedTime = now,
            LastUpdater = instance.LastUpdater,
            LastUpdaterId = instance.LastUpdaterId,
            LastUpdatedTime = now
        };
        await InsertAsync(task, cancellationToken);

        foreach (var actor in actors)
        {
            actor.TaskId = task.Id;
            actor.InstanceId = instance.Id;
        }
        if (actors.Count > 0) await InsertAsync(actors, cancellationToken);

        return task;
    }

    #endregion

    private static string BuildInstanceNo()
    {
        return "FLW" + DateTime.Now.ToString("yyyyMMddHHmmssfff", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static long? TryParseLong(string value)
    {
        return long.TryParse(value, out var result) ? result : null;
    }
}
