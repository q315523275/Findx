using System.Text.Json;
using Findx.Data;
using Findx.Extensions.WorkflowCore.Dtos.Component;
using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;
using Findx.Notifications;

namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     审批面板：把"流程定义 + 实例 + 任务 + 业务锚点"拼成一个结构，
///     前端一个接口即可渲染发起态 / 审批中 / 已完结三种界面
///     <para>只管"这一单现在能不能办"；列表与发起页分别在
///     <see cref="FlwTaskListReader" /> 与 <see cref="FlwStartPageReader" /></para>
/// </summary>
public sealed class FlwPanelService
{
    private readonly IRepository<FlwInstanceInfo, long> _instanceRepo;
    private readonly FlwStore _store;
    private readonly FlwBusinessAdapterRegistry _adapters;
    private readonly FlwTimelineBuilder _timelineBuilder;
    private readonly IUserNotifier _notifier;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="instanceRepo">实例仓储（评论写入走单列更新）</param>
    /// <param name="store">工作流存储</param>
    /// <param name="adapters">业务适配器注册表</param>
    /// <param name="timelineBuilder">时间轴构建器</param>
    /// <param name="notifier">催办通知通道，宿主未接入时为空（只记日志）</param>
    public FlwPanelService(IRepository<FlwInstanceInfo, long> instanceRepo, FlwStore store, FlwBusinessAdapterRegistry adapters, FlwTimelineBuilder timelineBuilder, IUserNotifier notifier = null)
    {
        _instanceRepo = instanceRepo;
        _store = store;
        _adapters = adapters;
        _timelineBuilder = timelineBuilder;
        _notifier = notifier;
    }

    /// <summary>
    ///     按业务单据获取审批面板
    /// </summary>
    /// <param name="businessType"></param>
    /// <param name="businessId"></param>
    /// <param name="actor"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwPanelDto> GetPanelAsync(string businessType, long businessId, FlwCreator actor, CancellationToken cancellationToken = default)
    {
        var dto = new FlwPanelDto();

        var adapter = _adapters.Get(businessType);
        if (adapter != null) dto.Business = await adapter.LoadAsync(businessId, cancellationToken);

        var process = await FindProcessAsync(businessType, cancellationToken);
        dto.HasProcess = process != null;
        dto.ProcessKey = process?.Code;
        dto.ProcessName = process?.Name;
        dto.FormSchema = process?.FormSchema;
        dto.ModelContent = process?.ModelContent;
        dto.BusinessType = businessType;
        dto.BusinessId = businessId;
        if (adapter != null) dto.BusinessFields = await BuildBusinessFieldsAsync(adapter, businessId, cancellationToken);

        //  是否可发起由业务适配器判定（如采购单只有草稿/已拒绝才能发起），
        //  避免面板对着已审核单据渲染一个点了就失败的发起入口
        var canStart = process != null && (adapter == null || await adapter.CanStartAsync(businessId, cancellationToken));

        var instance = await FindInstanceAsync(businessType, businessId, cancellationToken);
        if (instance == null)
        {
            //  未发起：给节点预览，前端可以先把流程走线画出来
            dto.Started = false;
            dto.InstanceState = -1;
            dto.CanStart = canStart;
            if (process != null)
            {
                if (canStart) dto.Actions = ["submit"];
                dto.Timeline = await _timelineBuilder.BuildAsync(_timelineBuilder.ParseNodes(process.ModelContent, process.Code, process.Name, process.Type), [], [], 0, cancellationToken);
            }
            return dto;
        }

        await FillFromInstanceAsync(dto, instance, process, actor, cancellationToken);
        return dto;
    }

    /// <summary>
    ///     按实例获取审批面板
    ///     <para>待办/已办页只知道实例ID，且标准审批没有业务锚点，不能走"业务类型 + 业务主键"这条路</para>
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="actor"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FlwPanelDto> GetPanelByInstanceAsync(long instanceId, FlwCreator actor, CancellationToken cancellationToken = default)
    {
        var dto = new FlwPanelDto();
        if (instanceId <= 0) return dto;

        var instance = await _store.GetInstanceAsync(instanceId, cancellationToken);
        if (instance == null) return dto;

        var process = await FindProcessByKeyAsync(instance.ProcessKey, cancellationToken);
        dto.FormSchema = process?.FormSchema;
        await FillFromInstanceAsync(dto, instance, process, actor, cancellationToken);
        return dto;
    }

    /// <summary>
    ///     催办：给当前在途节点的其他审批人下发提醒（不含催办人自己）
    ///     <para>未接入任何通知通道时走 NullUserNotifier，只记日志不影响调用方</para>
    /// </summary>
    /// <param name="instanceId"></param>
    /// <param name="actor"></param>
    /// <param name="comment"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<int> UrgeAsync(long instanceId, FlwCreator actor, string comment, CancellationToken cancellationToken = default)
    {
        var instance = await _store.GetInstanceAsync(instanceId, cancellationToken);
        if (instance is not { InstanceState: FlwInstanceState.Running }) return 0;

        var receivers = new List<string>();
        var activeTasks = await _store.GetActiveTasksAsync(instanceId, cancellationToken);
        //  批量取参与者：催办是低频但节点可能多个任务，逐个查会把一次催办放大成 N 次查询
        var actors = await _store.GetActorsAsync(activeTasks.Select(x => x.Id).ToList(), cancellationToken);
        receivers.AddRange(actors.Where(x => !x.ActorId.IsNullOrWhiteSpace()).Select(x => x.ActorId));

        var targets = receivers.Distinct().Where(x => x != actor?.Id).ToList();
        if (targets.Count == 0) return 0;

        if (_notifier != null)
        {
            await _notifier.SendAsync(new UserNotification
            {
                Receivers = targets.ToArray(),
                Title = $"{instance.ProcessName} 待您审批",
                Content = comment.IsNullOrWhiteSpace() ? $"{actor?.Name ?? "发起人"} 催办了【{instance.ProcessName}】，请尽快处理。" : $"{actor?.Name ?? "发起人"} 催办了【{instance.ProcessName}】：{comment}",
                Business = new BusinessAnchor
                {
                    BusinessType = instance.BusinessType,
                    BusinessId = instance.BusinessId.ToString(),
                    BusinessCode = instance.BusinessCode,
                    Title = instance.ProcessName
                }
            }, cancellationToken);
        }

        return targets.Count;
    }

    /// <summary>
    ///     追加一条评论（复用操作记录表，动作类型为 Comment）
    /// </summary>
    /// <remarks>
    ///     评论曾写在 <c>flw_instance.variable</c> 的 <c>__comments__</c> 里，而引擎每次推进都会
    ///     把内存变量整列写回实例，评论必被覆盖。现在落到操作记录表，与流程变量彻底解耦；
    ///     转办/加签/评论本来就是同一类「过程事实」，共用一张表只是用动作类型区分。
    /// </remarks>
    public async Task AddCommentAsync(long instanceId, FlwCreator actor, string content, CancellationToken cancellationToken = default)
    {
        if (instanceId <= 0 || string.IsNullOrWhiteSpace(content)) return;

        var instance = await _instanceRepo.GetAsync(instanceId, cancellationToken);
        if (instance == null) return;

        //  评论人当时若有待办，顺便记下节点，便于审批记录里按节点归位
        var myTask = await _store.FindTodoTaskAsync(instanceId, actor, cancellationToken);
        await _store.AddCommentRecordAsync(instance, myTask, actor, content, cancellationToken);
    }

    /// <summary>
    ///     读取标准审批存放在实例变量中的表单数据
    /// </summary>
    public static Dictionary<string, object> ReadFormData(FlwInstanceInfo instance)
    {
        return FlwInstancePayload.ReadFormData(instance);
    }

    /// <summary>
    ///     按业务类型找当前生效的流程定义（规则见 <see cref="FlwProcessPicker" />）
    /// </summary>
    public Task<FlwProcessInfo> FindProcessAsync(string businessType, CancellationToken cancellationToken = default)
    {
        return _store.GetProcessByBusinessTypeAsync(businessType, cancellationToken);
    }

    /// <summary>
    ///     按流程编码找当前生效的流程定义
    /// </summary>
    public Task<FlwProcessInfo> FindProcessByKeyAsync(string processKey, CancellationToken cancellationToken = default)
    {
        return _store.GetProcessAsync(processKey, 0, cancellationToken);
    }

    /// <summary>
    ///     按业务锚点找实例（规则见 <see cref="FlwInstancePicker" />）
    /// </summary>
    /// <param name="businessType"></param>
    /// <param name="businessId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<FlwInstanceInfo> FindInstanceAsync(string businessType, long businessId, CancellationToken cancellationToken = default)
    {
        return _store.GetInstanceByBusinessAsync(businessType, businessId, cancellationToken);
    }

    /// <summary>
    ///     按实例填充面板：状态、时间轴、可用动作、业务锚点
    /// </summary>
    /// <param name="dto"></param>
    /// <param name="instance"></param>
    /// <param name="process"></param>
    /// <param name="actor"></param>
    /// <param name="cancellationToken"></param>
    private async Task FillFromInstanceAsync(FlwPanelDto dto, FlwInstanceInfo instance, FlwProcessInfo process, FlwCreator actor, CancellationToken cancellationToken)
    {
        dto.HasProcess = true;
        dto.Started = true;
        dto.InstanceId = instance.Id;
        dto.InstanceNo = instance.InstanceNo;
        dto.InstanceState = (int)instance.InstanceState;
        dto.CurrentNodeName = instance.CurrentNodeName;
        dto.ProcessName = instance.ProcessName ?? dto.ProcessName;
        dto.ProcessKey = instance.ProcessKey;
        dto.Creator = instance.Creator;
        dto.CreatedTime = instance.CreatedTime;
        dto.FormData = FlwInstancePayload.ReadFormData(instance);

        //  评论来自操作记录表里 Action = Comment 的条目：不再解析实例变量
        var comments = await _store.GetCommentsAsync(instance.Id, cancellationToken);
        dto.Comments = comments.Select(x => new FlwCommentDto
        {
            Actor = x.OperatorName,
            Content = x.Comment,
            Time = x.CreatedTime
        }).ToList();

        //  标准审批没有业务锚点，业务信息留空由前端按动态表单渲染
        if (!instance.BusinessType.IsNullOrWhiteSpace())
        {
            dto.BusinessType = instance.BusinessType;
            dto.BusinessId = instance.BusinessId;
            var adapter = _adapters.Get(instance.BusinessType);
            if (adapter != null)
            {
                dto.Business ??= await adapter.LoadAsync(instance.BusinessId, cancellationToken);
                dto.BusinessFields = await BuildBusinessFieldsAsync(adapter, instance.BusinessId, cancellationToken);
            }
        }

        //  时间轴用实例启动时的模型快照，流程改版不影响在途单据
        var ext = await _store.GetExtAsync(instance.Id, cancellationToken);
        var modelContent = ext?.ModelContent ?? process?.ModelContent;
        dto.ModelContent = modelContent;
        var nodes = _timelineBuilder.ParseNodes(modelContent, instance.ProcessKey, instance.ProcessName, ProcessType.Business);

        var hisTasks = await _store.GetHisTasksAsync(instance.Id, cancellationToken);
        var activeTasks = await _store.GetActiveTasksAsync(instance.Id, cancellationToken);
        dto.Timeline = await _timelineBuilder.BuildAsync(nodes, hisTasks, activeTasks, instance.Id, cancellationToken);

        //  已结束的实例（通过 / 拒绝 / 撤回 / 终止）若单据仍可发起，允许重新发起：
        //  单据被拒后再无入口是设计缺陷；已通过的实例被「反审核」退回草稿时也要能重新发起
        if (instance.InstanceState is FlwInstanceState.Approved or FlwInstanceState.Rejected or FlwInstanceState.Revoked or FlwInstanceState.Terminated)
        {
            var adapter = _adapters.Get(instance.BusinessType);
            if (adapter != null && instance.BusinessId > 0 && await adapter.CanStartAsync(instance.BusinessId, cancellationToken))
            {
                dto.CanStart = true;
                dto.Actions.Add("submit");

                //  重新发起走的是"当前生效"的流程定义，节点预览也必须以定义为准：
                //  旧实例快照可能已经被改过（例如新增/去掉了「发起人自选」节点），
                //  拿旧快照渲染会让发起人漏选办理人，直接卡在后端
                var current = await FindProcessAsync(instance.BusinessType, cancellationToken);
                if (current != null && !string.Equals(current.ModelContent, modelContent, StringComparison.Ordinal))
                {
                    dto.ProcessKey = current.Code;
                    dto.ProcessName = current.Name;
                    dto.ModelContent = current.ModelContent;
                    dto.Timeline = await _timelineBuilder.BuildAsync(_timelineBuilder.ParseNodes(current.ModelContent, current.Code, current.Name, current.Type), [], [], 0, cancellationToken);
                }
            }
            return;
        }

        if (instance.InstanceState != FlwInstanceState.Running) return;

        //  按实例精确定位「我的」待办任务，避免为了判断动作权限而拉取全量待办
        var myTask = await _store.FindTodoTaskAsync(instance.Id, actor, cancellationToken);
        if (myTask != null)
        {
            dto.MyTaskId = myTask.Id;
            dto.Actions.AddRange(["approve", "reject", "transfer", "addSign", "reduceSign"]);

            //  减签需要知道「当前节点还有哪些办理人」：会签每人一个任务，必须把同节点任务的
            //  参与者汇总去重后给前端，否则只能瞎减
            var nodeTasks = activeTasks.Where(x => x.TaskKey == myTask.TaskKey && x.TaskType == FlwTaskType.Approval).ToList();
            var nodeActors = await _store.GetActorsAsync(nodeTasks.Select(x => x.Id).ToList(), cancellationToken);

            //  顺签排队人员不在参与者表里，但同样要返回（带 Queued / Source），
            //  前端据此判断「谁能减签」：只有并加签人员可减，预设审批人与排队中的预设人不开放入口
            var candidates = nodeActors
                             .Where(x => !string.IsNullOrWhiteSpace(x.ActorId))
                             .Select(x => new FlwPanelActorDto
                             {
                                 ActorId = x.ActorId,
                                 ActorName = x.ActorName,
                                 ActorType = (int)x.ActorType,
                                 Source = (int)x.Source
                             })
                             .ToList();
            candidates.AddRange(nodeTasks
                                .SelectMany(FlwStore.GetSequenceActors)
                                .Where(x => !string.IsNullOrWhiteSpace(x.ActorId))
                                .Select(x => new FlwPanelActorDto
                                {
                                    ActorId = x.ActorId,
                                    ActorName = x.ActorName,
                                    ActorType = (int)x.ActorType,
                                    Source = (int)x.Source,
                                    Queued = true
                                }));

            dto.CurrentActors = candidates
                                .GroupBy(x => x.ActorId)
                                .Select(g => g.OrderBy(x => x.Queued).First())
                                .ToList();

            //  没有并加签人员就没有可撤销的对象，不下发减签动作，
            //  避免前端只靠「候选为空」兜底（那也是流程预设人不可减的正确表现）
            if (dto.CurrentActors.All(x => x.Source != (int)FlwActorSource.ConcurrencySign))
                dto.Actions.Remove("reduceSign");

            ApplyNodeSettings(dto, instance, nodes, myTask.TaskKey);
        }
        if (actor != null && instance.CreatorId?.ToString() == actor.Id) dto.Actions.Add("revoke");
    }

    /// <summary>
    ///     读取业务单据字段值：名称/类型取适配器声明的字段元数据，值取适配器当前读取结果
    /// </summary>
    /// <param name="adapter"></param>
    /// <param name="businessId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    private static async Task<List<FlwBusinessFieldValueDto>> BuildBusinessFieldsAsync(IFlwBusinessAdapter adapter, long businessId, CancellationToken cancellationToken)
    {
        var fields = adapter.GetFields();
        if (fields == null || fields.Count == 0) return [];

        var values = await adapter.GetVariablesAsync(businessId, cancellationToken) ?? new Dictionary<string, object>();
        var result = new List<FlwBusinessFieldValueDto>(fields.Count);
        foreach (var field in fields)
        {
            values.TryGetValue(field.Prop, out var value);
            result.Add(new FlwBusinessFieldValueDto
            {
                Prop = field.Prop,
                Label = string.IsNullOrWhiteSpace(field.Label) ? field.Prop : field.Label,
                Type = field.Type,
                Value = FormatBusinessValue(value)
            });
        }
        return result;
    }

    /// <summary>
    ///     统一值格式：日期只留 yyyy-MM-dd，其余转字符串，空值给空串由前端显示占位
    /// </summary>
    /// <param name="value"></param>
    /// <returns></returns>
    private static string FormatBusinessValue(object value)
    {
        if (value == null) return string.Empty;
        if (value is DateTime dateTime) return dateTime.ToString("yyyy-MM-dd");
        if (value is decimal decimalValue) return decimalValue.ToString("0.####");
        if (value is double doubleValue) return doubleValue.ToString("0.####");
        if (value is float floatValue) return floatValue.ToString("0.####");
        return Convert.ToString(value) ?? string.Empty;
    }

    /// <summary>
    ///     把当前节点 props.extend 里的设计态配置变成运行期行为：过滤可用动作、下发驳回策略
    /// </summary>
    /// <param name="dto"></param>
    /// <param name="instance"></param>
    /// <param name="nodes"></param>
    /// <param name="taskKey"></param>
    private static void ApplyNodeSettings(FlwPanelDto dto, FlwInstanceInfo instance, List<FlwNodeModel> nodes, string taskKey)
    {
        var key = string.IsNullOrWhiteSpace(taskKey) ? instance.CurrentNodeCode : taskKey;
        var extend = nodes.FirstOrDefault(x => x.NodeKey == key)?.Props?.Extend;
        if (extend == null || extend.Count == 0) return;

        if (Normalize(Get(extend, FlwNodeExtendKeys.Operations)) is Dictionary<string, object> operations)
        {
            if (GetBool(operations, FlwNodeExtendKeys.Transfer) == false) dto.Actions.Remove("transfer");
            if (GetBool(operations, FlwNodeExtendKeys.AddSign) == false) dto.Actions.Remove("addSign");
            if (GetBool(operations, FlwNodeExtendKeys.ReduceSign) == false) dto.Actions.Remove("reduceSign");
            if (GetBool(operations, FlwNodeExtendKeys.RejectBack) == false) dto.Actions.Remove("reject");
        }

        dto.RejectPolicy = GetString(extend, FlwNodeExtendKeys.RejectPolicy) ?? FlwRejectPolicy.Prev;
        dto.RejectTargetKey = GetString(extend, FlwNodeExtendKeys.RejectTargetKey) ?? string.Empty;
    }
    
    private static object Get(IDictionary<string, object> source, string key)
    {
        return source != null && source.TryGetValue(key, out var value) ? value : null;
    }

    private static object Normalize(object value)
    {
        return value is JsonElement element ? FlwJsonHelper.ToClrValue(element) : value;
    }

    private static bool? GetBool(IDictionary<string, object> source, string key)
    {
        var value = Normalize(Get(source, key));
        if (value is bool flag) return flag;
        if (value is string text && bool.TryParse(text, out var parsed)) return parsed;
        return null;
    }

    private static string GetString(IDictionary<string, object> source, string key)
    {
        var value = Normalize(Get(source, key));
        return value?.ToString();
    }
}
