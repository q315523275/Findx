using FreeSql;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Storage;

/// <summary>
///     工作流存储 - 任务归档与查询
/// </summary>
public partial class FlwStore
{
    /// <summary>
    ///     归档单个任务（宽松）：任务已被他人办结时视为已归档，不报错也不重复写历史。
    ///     <para>用于批量收尾场景（或签自动完成、实例结束时批量归档）</para>
    /// </summary>
    public Task ArchiveTaskAsync(FlwTaskInfo task, FlwTaskState state, FlwTaskAction action, FlwCreator actor, string comment = null, long callProcessId = 0, long callInstanceId = 0, CancellationToken cancellationToken = default)
    {
        return ArchiveCoreAsync(task, state, action, actor, comment, false, callProcessId, callInstanceId, cancellationToken);
    }

    /// <summary>
    ///     抢占并归档任务（严格）：先删除活动任务占位，删除影响 0 行说明任务已被他人处理。
    ///     <para>用于办理入口（同意/拒绝/触发器回调）：没有这一步，两个并发请求会各自归档、
    ///     各自推进节点，产生两条下一节点任务和重复的业务回调</para>
    /// </summary>
    /// <returns>true 表示本次调用成功抢到任务并完成归档；false 表示任务已被他人处理</returns>
    public Task<bool> TryClaimTaskAsync(FlwTaskInfo task, FlwTaskState state, FlwTaskAction action, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        return ArchiveCoreAsync(task, state, action, actor, comment, true, 0, 0, cancellationToken);
    }

    /// <summary>
    ///     归档核心：先删活动任务（抢占），再写历史任务与历史参与者
    /// </summary>
    /// <param name="task">待归档任务</param>
    /// <param name="state">归档后的任务状态</param>
    /// <param name="action">办理动作</param>
    /// <param name="actor">办理人</param>
    /// <param name="comment">办理意见</param>
    /// <param name="requireClaim">true 时删除影响 0 行返回 false（已被他人处理）；false 时视为已归档直接返回 true</param>
    /// <param name="callProcessId">子流程定义ID（子流程挂起任务归档时回填，便于追溯）</param>
    /// <param name="callInstanceId">子流程实例ID（同上）</param>
    /// <param name="cancellationToken">取消标记</param>
    private async Task<bool> ArchiveCoreAsync(FlwTaskInfo task, FlwTaskState state, FlwTaskAction action, FlwCreator actor, string comment, bool requireClaim, long callProcessId, long callInstanceId, CancellationToken cancellationToken)
    {
        if (task == null) return false;

        //  参与者必须在删除任务前读取：删掉任务行之后就查不到参与者了
        var actors = await GetActorsAsync(task.Id, cancellationToken);

        var affected = await Repo<FlwTaskInfo>().DeleteAsync(x => x.Id == task.Id, cancellationToken);
        if (affected == 0)
        {
            //  任务已被他人归档：严格模式判定为抢占失败，宽松模式当作已完成
            return !requireClaim;
        }

        //  调用方没传操作人时（内部收尾、批处理、历史调用方），用任务自身的参与者兜底，
        //  否则整表办理人字段为 NULL，审批记录只能显示"未知办理人"
        var operatorActor = actor ?? actors.Where(x => !string.IsNullOrWhiteSpace(x.ActorName))
                                           .Select(x => new FlwCreator(x.ActorId, x.ActorName))
                                           .FirstOrDefault();

        var now = DateTime.Now;
        var hisTask = new FlwHisTaskInfo
        {
            Id = task.Id,
            InstanceId = task.InstanceId,
            ParentTaskId = task.ParentTaskId,
            TaskName = task.TaskName,
            TaskKey = task.TaskKey,
            TaskType = task.TaskType,
            PerformType = task.PerformType,
            ActionUrl = task.ActionUrl,
            Variable = task.Variable,
            CallProcessId = callProcessId,
            CallInstanceId = callInstanceId,
            AssignorId = task.AssignorId,
            Assignor = task.Assignor,
            ExpireTime = task.ExpireTime,
            RemindTime = task.RemindTime,
            RemindRepeat = task.RemindRepeat,
            Viewed = task.Viewed,
            TenantId = task.TenantId,
            Creator = task.Creator,
            CreatorId = task.CreatorId,
            CreatedTime = task.CreatedTime,
            LastUpdater = operatorActor?.Name ?? task.LastUpdater,
            LastUpdaterId = operatorActor == null ? task.LastUpdaterId : TryParseLong(operatorActor.Id),
            LastUpdatedTime = now,
            FinishTime = now,
            TaskState = state,
            Duration = task.CreatedTime == null ? 0 : (decimal)Math.Round((now - task.CreatedTime.Value).TotalSeconds, 2),
            Comment = comment,
            Action = action
        };
        await InsertAsync(hisTask, cancellationToken);

        if (actors.Count > 0)
        {
            var hisActors = actors.Select(x => new FlwHisTaskActorInfo
            {
                InstanceId = x.InstanceId,
                TaskId = x.TaskId,
                ActorId = x.ActorId,
                ActorName = x.ActorName,
                ActorType = x.ActorType,
                Weight = x.Weight,
                AgentId = x.AgentId,
                AgentType = x.AgentType,
                Ext = x.Ext,
                TenantId = x.TenantId
            }).ToList();
            await InsertAsync(hisActors, cancellationToken);
            await Repo<FlwTaskActorInfo>().DeleteAsync(x => x.TaskId == task.Id, cancellationToken);
        }

        return true;
    }

    /// <summary>
    ///     批量归档任务
    /// </summary>
    public async Task ArchiveTasksAsync(IEnumerable<FlwTaskInfo> tasks, FlwTaskState state, FlwTaskAction action, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        foreach (var task in tasks) await ArchiveTaskAsync(task, state, action, actor, comment, cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     归档「兄弟任务」：同节点上因他人操作而被动结束的任务
    ///     <para>这些任务不是被某个人办理掉的，不能把操作人套到它们头上。会签中张三驳回时，
    ///     若把李四、王五的任务也记成「张三 驳回」，审批记录会指向错误的人。
    ///     因此按任务自身的参与者归因，动作统一记为自动完成，并把原因写进意见。</para>
    /// </summary>
    /// <param name="tasks">待归档的兄弟任务</param>
    /// <param name="state">归档后的任务状态</param>
    /// <param name="reason">归档原因（写入意见，便于审批记录展示）</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task ArchiveSiblingTasksAsync(IEnumerable<FlwTaskInfo> tasks, FlwTaskState state, string reason,
        CancellationToken cancellationToken = default)
    {
        var taskList = tasks.ToList();
        if (taskList.Count == 0) return;

        //  批量取参与者：或签/会签一次归档多条任务，逐条查参与者会退化成 N 次查询
        var allActors = await GetActorsAsync(taskList.Select(x => x.Id).ToList(), cancellationToken);
        foreach (var task in taskList)
        {
            var owner = allActors.FirstOrDefault(x => x.TaskId == task.Id && !string.IsNullOrWhiteSpace(x.ActorName));
            var proxy = owner == null ? null : new FlwCreator(owner.ActorId, owner.ActorName);
            await ArchiveTaskAsync(task, state, FlwTaskAction.AutoComplete, proxy, reason, cancellationToken: cancellationToken);
        }
    }

    /// <summary>
    ///     归档实例下指定节点（为空则全部）的活动任务
    /// </summary>
    public async Task ArchiveNodeTasksAsync(long instanceId, string nodeKey, FlwTaskState state, FlwTaskAction action, FlwCreator actor, string comment = null, CancellationToken cancellationToken = default)
    {
        var tasks = await GetActiveTasksAsync(instanceId, cancellationToken);
        var targets = string.IsNullOrWhiteSpace(nodeKey) ? tasks : tasks.Where(x => x.TaskKey == nodeKey).ToList();
        await ArchiveTasksAsync(targets, state, action, actor, comment, cancellationToken);
    }

    /// <summary>
    ///     替换任务参与者（转办）：旧参与者归档留痕后写入新参与者
    /// </summary>
    public async Task ReplaceActorsAsync(FlwTaskInfo task, List<FlwTaskActorInfo> actors, FlwCreator actor, CancellationToken cancellationToken = default)
    {
        var oldActors = await GetActorsAsync(task.Id, cancellationToken);
        if (oldActors.Count > 0)
        {
            var hisActors = oldActors.Select(x => new FlwHisTaskActorInfo
            {
                InstanceId = x.InstanceId,
                TaskId = x.TaskId,
                ActorId = x.ActorId,
                ActorName = x.ActorName,
                ActorType = x.ActorType,
                Weight = x.Weight,
                AgentId = x.AgentId,
                AgentType = x.AgentType,
                Ext = x.Ext,
                TenantId = x.TenantId
            }).ToList();
            await InsertAsync(hisActors, cancellationToken);
            await Repo<FlwTaskActorInfo>().DeleteAsync(x => x.TaskId == task.Id, cancellationToken);
        }

        var now = DateTime.Now;
        foreach (var item in actors)
        {
            item.TaskId = task.Id;
            item.InstanceId = task.InstanceId;
            //  转办是「把任务换人办理」，不是加签，因此不能被打上可减签的来源；
            //  这里显式落为预设，避免调用方传进来的对象带着别的来源
            item.Source = FlwActorSource.Preset;
        }
        await InsertAsync(actors, cancellationToken);

        task.Assignor = actor?.Name;
        task.AssignorId = actor?.Id;
        task.LastUpdater = actor?.Name;
        task.LastUpdaterId = TryParseLong(actor?.Id);
        task.LastUpdatedTime = now;
        await Repo<FlwTaskInfo>().UpdateAsync(task, cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     追加任务参与者
    /// </summary>
    /// <param name="task">目标任务</param>
    /// <param name="actors">要追加的参与者</param>
    /// <param name="actor">操作人</param>
    /// <param name="source">参与者来源（决定后续能否被减签）</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task AddActorsAsync(FlwTaskInfo task, List<FlwTaskActorInfo> actors, FlwCreator actor, FlwActorSource source, CancellationToken cancellationToken = default)
    {
        foreach (var item in actors)
        {
            item.TaskId = task.Id;
            item.InstanceId = task.InstanceId;
            item.Source = source;
        }
        await InsertAsync(actors, cancellationToken);
    }

    /// <summary>
    ///     移除任务参与者（减签）：只删活动参与者，不改任务本身
    /// </summary>
    /// <param name="task">被操作的活动任务</param>
    /// <param name="actorIds">要移除的参与者ID</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>实际删除的行数；0 表示参与者已经被别人调整过</returns>
    public async Task<int> RemoveActorsAsync(FlwTaskInfo task, IReadOnlyCollection<string> actorIds,
        CancellationToken cancellationToken = default)
    {
        if (task == null || actorIds == null || actorIds.Count == 0) return 0;

        var ids = actorIds.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0) return 0;

        return await Repo<FlwTaskActorInfo>().DeleteAsync(x => x.TaskId == task.Id && ids.Contains(x.ActorId), cancellationToken);
    }

    /// <summary>
    ///     记录父实例挂起任务等待的子实例（子流程节点使用）
    /// </summary>
    /// <param name="task">父实例上的挂起任务</param>
    /// <param name="childInstanceId">子流程实例ID</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task SetCallInstanceAsync(FlwTaskInfo task, long childInstanceId, CancellationToken cancellationToken = default)
    {
        if (task == null || childInstanceId <= 0) return;

        var variables = FlwJsonHelper.DeserializeVariables(task.Variable);
        variables[FlwEngineKeys.CallInstance] = childInstanceId;

        task.Variable = FlwJsonHelper.Serialize(variables);
        await Repo<FlwTaskInfo>().UpdateAsync(task, cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     读取父实例挂起任务等待的子实例ID
    /// </summary>
    /// <param name="task">父实例上的挂起任务</param>
    /// <returns>子实例ID；未记录（历史数据）时返回 0</returns>
    public static long GetCallInstanceId(FlwTaskInfo task)
    {
        if (task == null) return 0;

        var variables = FlwJsonHelper.DeserializeVariables(task.Variable);
        if (!variables.TryGetValue(FlwEngineKeys.CallInstance, out var raw) || raw == null) return 0;

        return long.TryParse(raw.ToString(), out var instanceId) ? instanceId : 0;
    }

    /// <summary>
    ///     保存顺签排队人员（前一人办结后依次放行）
    /// </summary>
    public async Task SetSequenceActorsAsync(FlwTaskInfo task, List<FlwTaskActorInfo> actors, CancellationToken cancellationToken = default)
    {
        var variables = FlwJsonHelper.DeserializeVariables(task.Variable);
        variables[FlwEngineKeys.SequenceActors] = actors.Select(x => new Dictionary<string, object>
        {
            ["id"] = x.ActorId,
            ["name"] = x.ActorName,
            ["type"] = (int)x.ActorType,
            ["weight"] = x.Weight,
            //  来源必须一起存：队列里的并加签人员要能被减签，预设排队人员不能
            ["source"] = (int)x.Source
        }).ToList();

        task.Variable = FlwJsonHelper.Serialize(variables);
        await Repo<FlwTaskInfo>().UpdateAsync(task, cancellationToken: cancellationToken);
    }

    /// <summary>
    ///     读取顺签排队人员
    /// </summary>
    public static List<FlwTaskActorInfo> GetSequenceActors(FlwTaskInfo task)
    {
        var result = new List<FlwTaskActorInfo>();
        if (task == null) return result;

        var variables = FlwJsonHelper.DeserializeVariables(task.Variable);
        if (!variables.TryGetValue(FlwEngineKeys.SequenceActors, out var raw) || raw is not IEnumerable<object> items) return result;

        foreach (var item in items)
        {
            if (item is not Dictionary<string, object> dict) continue;
            result.Add(new FlwTaskActorInfo
            {
                InstanceId = task.InstanceId,
                TaskId = task.Id,
                ActorId = dict.TryGetValue("id", out var id) ? id?.ToString() : null,
                ActorName = dict.TryGetValue("name", out var name) ? name?.ToString() : null,
                ActorType = dict.TryGetValue("type", out var type) && int.TryParse(type?.ToString(), out var typeValue) ? (FlwActorType)typeValue : FlwActorType.User,
                Weight = dict.TryGetValue("weight", out var weight) && int.TryParse(weight?.ToString(), out var weightValue) ? weightValue : 1,
                //  历史数据没有该键，按预设处理（预设不可减，是安全的一侧）
                Source = dict.TryGetValue("source", out var source) && int.TryParse(source?.ToString(), out var sourceValue)
                    ? (FlwActorSource)sourceValue
                    : FlwActorSource.Preset
            });
        }
        return result;
    }

    /// <summary>
    ///     待办任务查询（按用户、角色、部门匹配参与者）
    ///     参与者匹配下推为 EXISTS 子查询，一条 SQL 完成过滤 + 排序 + 分页，
    ///     不再全表拉取任务后逐条查参与者（数据量大时是主要瓶颈）。
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="skip"></param>
    /// <param name="top"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="businessType">按业务类型过滤，可为空</param>
    /// <returns></returns>
    public Task<List<FlwTaskInfo>> QueryTodoAsync(FlwCreator actor, int skip = 0, int top = 100, CancellationToken cancellationToken = default, string businessType = null)
    {
        return BuildTodoQuery(actor, businessType).OrderByDescending(t => t.CreatedTime).OrderByDescending(t => t.Id).Skip(skip).Take(top).ToListAsync(cancellationToken);
    }

    /// <summary>
    ///     待办数量（角标用，COUNT 查询）
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    /// <returns></returns>
    public Task<long> CountTodoAsync(FlwCreator actor, CancellationToken cancellationToken = default, string businessType = null)
    {
        return BuildTodoQuery(actor, businessType).CountAsync(cancellationToken);
    }

    /// <summary>
    ///     指定实例下「我的」待办任务（审批面板判断可执行动作用，避免拉全量再筛）
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="actor"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<FlwTaskInfo> FindTodoTaskAsync(long instanceId, FlwCreator actor, CancellationToken cancellationToken = default)
    {
        return BuildTodoQuery(actor).Where(t => t.InstanceId == instanceId).FirstAsync(cancellationToken);
    }

    /// <summary>
    ///     已办任务查询（历史参与者匹配 + 历史任务）
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="skip"></param>
    /// <param name="top"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="businessType">按业务类型过滤，可为空</param>
    /// <returns></returns>
    public Task<List<FlwHisTaskInfo>> QueryDoneAsync(FlwCreator actor, int skip = 0, int top = 100, CancellationToken cancellationToken = default, string businessType = null)
    {
        return BuildDoneQuery(actor, businessType).OrderByDescending(t => t.FinishTime).OrderByDescending(t => t.Id).Skip(skip).Take(top).ToListAsync(cancellationToken);
    }

    /// <summary>
    ///     已办数量（角标用，COUNT 查询）
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    /// <returns></returns>
    public Task<long> CountDoneAsync(FlwCreator actor, CancellationToken cancellationToken = default, string businessType = null)
    {
        return BuildDoneQuery(actor, businessType).CountAsync(cancellationToken);
    }

    /// <summary>
    ///     我发起的实例（SQL 分页）
    /// </summary>
    /// <param name="creatorId"></param>
    /// <param name="skip"></param>
    /// <param name="top"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="businessType">按业务类型过滤，可为空</param>
    /// <returns></returns>
    public Task<List<FlwInstanceInfo>> QueryAppliedInstancesAsync(long creatorId, int skip = 0, int top = 100, CancellationToken cancellationToken = default, string businessType = null)
    {
        return BuildAppliedQuery(creatorId, businessType).OrderByDescending(i => i.Id).Skip(skip).Take(top).ToListAsync(cancellationToken);
    }

    /// <summary>
    ///     我发起的实例数量
    /// </summary>
    /// <param name="creatorId"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    /// <returns></returns>
    public Task<long> CountAppliedAsync(long creatorId, CancellationToken cancellationToken = default, string businessType = null)
    {
        return BuildAppliedQuery(creatorId, businessType).CountAsync(cancellationToken);
    }

    /// <summary>
    ///     我收到的实例：我参与过（活动/历史参与者）且发起人不是我（SQL 分页）
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="userId"></param>
    /// <param name="skip"></param>
    /// <param name="top"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="businessType">按业务类型过滤，可为空</param>
    /// <returns></returns>
    public Task<List<FlwInstanceInfo>> QueryReceivedInstancesAsync(FlwCreator actor, long userId, int skip = 0, int top = 100, CancellationToken cancellationToken = default, string businessType = null)
    {
        return BuildReceivedQuery(actor, userId, businessType).OrderByDescending(i => i.Id).Skip(skip).Take(top).ToListAsync(cancellationToken);
    }

    /// <summary>
    ///     我收到的实例数量
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="userId"></param>
    /// <param name="cancellationToken"></param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    /// <returns></returns>
    public Task<long> CountReceivedAsync(FlwCreator actor, long userId, CancellationToken cancellationToken = default, string businessType = null)
    {
        return BuildReceivedQuery(actor, userId, businessType).CountAsync(cancellationToken);
    }

    /* ---------- 查询条件构造：列表、计数、单条定位共用同一套条件 ---------- */
    
    /// <summary>
    ///     待办任务查询条件构造
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="businessType">业务类型过滤（推送为实例子查询条件，保证分页正确），为空表示全部</param>
    /// <returns></returns>
    private ISelect<FlwTaskInfo> BuildTodoQuery(FlwCreator actor, string businessType = null)
    {
        //  匹配条件用「不可能命中的占位值」兜底，保证 = / IN 子句始终合法
        var userId = actor == null || string.IsNullOrWhiteSpace(actor.Id) ? NoMatch : actor.Id;
        var deptId = actor == null || string.IsNullOrWhiteSpace(actor.DeptId) ? NoMatch : actor.DeptId;
        var roleIds = (actor?.RoleIds ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        if (roleIds.Count == 0) roleIds.Add(NoMatch);

        //  实例已删除的任务不参与列表与计数，避免角标数量与列表条数不一致
        var query = FreeSql.Select<FlwTaskInfo>().Where(t => FreeSql.Select<FlwInstanceInfo>().Where(i => i.Id == t.InstanceId).Any())
                                     .Where(t => FreeSql.Select<FlwTaskActorInfo>().Where(a => a.TaskId == t.Id && ((a.ActorType == FlwActorType.User && a.ActorId == userId)
                                                        || (a.ActorType == FlwActorType.Department && a.ActorId == deptId)
                                                        || (a.ActorType == FlwActorType.Role && roleIds.Contains(a.ActorId)))).Any());

        //  业务类型必须下推到 SQL：若在内存里过滤，skip/top 会按未过滤的结果分页，前端翻页必然漏数据
        if (!string.IsNullOrWhiteSpace(businessType))
            query = query.Where(t => FreeSql.Select<FlwInstanceInfo>().Where(i => i.Id == t.InstanceId && i.BusinessType == businessType).Any());

        return query;
    }

    /// <summary>
    ///     已办任务查询条件构造
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="businessType">业务类型过滤（推送为实例子查询条件，保证分页正确），为空表示全部</param>
    /// <returns></returns>
    private ISelect<FlwHisTaskInfo> BuildDoneQuery(FlwCreator actor, string businessType = null)
    {
        var userId = actor == null || string.IsNullOrWhiteSpace(actor.Id) ? NoMatch : actor.Id;
        //  同待办：实例已删除的历史任务不计入
        var query = FreeSql.Select<FlwHisTaskInfo>().Where(t => FreeSql.Select<FlwInstanceInfo>().Where(i => i.Id == t.InstanceId).Any())
                                            .Where(t => FreeSql.Select<FlwHisTaskActorInfo>()
                                            .Where(a => a.TaskId == t.Id && a.ActorType == FlwActorType.User && a.ActorId == userId).Any());

        if (!string.IsNullOrWhiteSpace(businessType))
            query = query.Where(t => FreeSql.Select<FlwInstanceInfo>().Where(i => i.Id == t.InstanceId && i.BusinessType == businessType).Any());

        return query;
    }

    /// <summary>
    ///     我发起的实例查询条件构造
    /// </summary>
    /// <param name="creatorId"></param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    /// <returns></returns>
    private ISelect<FlwInstanceInfo> BuildAppliedQuery(long creatorId, string businessType = null)
    {
        var query = FreeSql.Select<FlwInstanceInfo>().Where(i => i.CreatorId == creatorId);
        if (!string.IsNullOrWhiteSpace(businessType))
            query = query.Where(i => i.BusinessType == businessType);
        return query;
    }

    /// <summary>
    ///     我收到的实例查询条件构造
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="userId"></param>
    /// <param name="businessType">业务类型过滤，为空表示全部</param>
    /// <returns></returns>
    private ISelect<FlwInstanceInfo> BuildReceivedQuery(FlwCreator actor, long userId, string businessType = null)
    {
        var actorId = actor == null || string.IsNullOrWhiteSpace(actor.Id) ? NoMatch : actor.Id;
        
        //  发起人为空的实例（系统创建）按原逻辑视为「不是我发起的」
        var query = FreeSql.Select<FlwInstanceInfo>().Where(i => i.CreatorId == null || i.CreatorId != userId)
                                             .Where(i => FreeSql.Select<FlwTaskActorInfo>().Where(a => a.InstanceId == i.Id && a.ActorId == actorId).Any()
                                                         || FreeSql.Select<FlwHisTaskActorInfo>().Where(a => a.InstanceId == i.Id && a.ActorId == actorId).Any());

        if (!string.IsNullOrWhiteSpace(businessType))
            query = query.Where(i => i.BusinessType == businessType);

        return query;
    }

    /// <summary>
    ///     参与者匹配的条件占位值：确保生成的条件不可能命中任何真实数据
    /// </summary>
    private const string NoMatch = "__flw_no_match__";

    /// <summary>
    ///     参与者匹配：用户直配、角色、部门
    /// </summary>
    /// <param name="actor"></param>
    /// <param name="user"></param>
    /// <returns></returns>
    public static bool MatchActor(FlwTaskActorInfo actor, FlwCreator user)
    {
        if (actor == null || user == null) return false;
        switch (actor.ActorType)
        {
            case FlwActorType.User:
                return !string.IsNullOrWhiteSpace(actor.ActorId) && actor.ActorId == user.Id;
            case FlwActorType.Role:
                return user.RoleIds is { Count: > 0 } && user.RoleIds.Contains(actor.ActorId);
            case FlwActorType.Department:
                return !string.IsNullOrWhiteSpace(actor.ActorId) && actor.ActorId == user.DeptId;
            default:
                return false;
        }
    }
}
