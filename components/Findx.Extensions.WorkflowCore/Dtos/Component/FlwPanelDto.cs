using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     审批组件面板：一个接口渲染"发起态 / 审批中 / 已完结"三种界面
/// </summary>
public class FlwPanelDto
{
    /// <summary>
    ///     该业务类型是否配置了已发布的流程
    /// </summary>
    public bool HasProcess { get; set; }

    /// <summary>
    ///     是否已发起
    /// </summary>
    public bool Started { get; set; }

    /// <summary>
    ///     当前是否可发起（含已结束单据的重新发起）。
    ///     <para>由业务适配器的 CanStartAsync 判定；未配置流程、审批中、已通过时为 false</para>
    /// </summary>
    public bool CanStart { get; set; }

    /// <summary>
    ///     流程实例ID
    /// </summary>
    public long InstanceId { get; set; }

    /// <summary>
    ///     流程实例编号
    /// </summary>
    public string InstanceNo { get; set; }

    /// <summary>
    ///     流程名称
    /// </summary>
    public string ProcessName { get; set; }

    /// <summary>
    ///     流程编码
    /// </summary>
    public string ProcessKey { get; set; }

    /// <summary>
    ///     业务类型
    /// </summary>
    public string BusinessType { get; set; }

    /// <summary>
    ///     业务主键
    /// </summary>
    public long BusinessId { get; set; }

    /// <summary>
    ///     发起人
    /// </summary>
    public string Creator { get; set; }

    /// <summary>
    ///     提交时间
    /// </summary>
    public DateTime? CreatedTime { get; set; }

    /// <summary>
    ///     实例状态：-1 未发起；0 审批中 1 通过 2 拒绝 3 撤销 4 超时 5 终止
    /// </summary>
    public int InstanceState { get; set; } = -1;

    /// <summary>
    ///     当前节点名称
    /// </summary>
    public string CurrentNodeName { get; set; }

    /// <summary>
    ///     表单定义 JSON（动态表单场景下发，外挂单据返回 null）
    /// </summary>
    public string FormSchema { get; set; }

    /// <summary>
    ///     标准审批提交的表单数据（存于实例变量 __form__，业务审批为空）
    /// </summary>
    public Dictionary<string, object> FormData { get; set; } = new();

    /// <summary>
    ///     业务锚点（单号/标题/详情地址）
    /// </summary>
    public FlwBusinessInfo Business { get; set; }

    /// <summary>
    ///     业务单据字段值（审批详情只读展示；标准审批或未注册适配器时为空）
    /// </summary>
    public List<FlwBusinessFieldValueDto> BusinessFields { get; set; } = new();

    /// <summary>
    ///     流程定义模型 JSON（审批详情按流程配置只读渲染流程图用；实例态取发起时的模型快照）
    /// </summary>
    public string ModelContent { get; set; }

    /// <summary>
    ///     当前登录人可执行的动作：submit / revoke / approve / reject / transfer / addSign / jump
    /// </summary>
    public List<string> Actions { get; set; } = [];

    /// <summary>
    ///     当前节点的驳回策略：prev 上一节点 / creator 发起人 / specified 指定节点 / terminate 终止流程
    /// </summary>
    public string RejectPolicy { get; set; } = FlwRejectPolicy.Prev;

    /// <summary>
    ///     驳回策略为 specified 时的目标节点 key
    /// </summary>
    public string RejectTargetKey { get; set; }

    /// <summary>
    ///     当前登录人的待办任务ID（为 0 表示当前无待办）
    /// </summary>
    public long MyTaskId { get; set; }

    /// <summary>
    ///     当前待办任务所在节点的参与者（减签时选择要移除的人；未发起或无人可办时为空）
    /// </summary>
    public List<FlwPanelActorDto> CurrentActors { get; set; } = [];

    /// <summary>
    ///     审批时间轴（节点维度，会签节点按节点合并）
    /// </summary>
    public List<FlwTimelineNodeDto> Timeline { get; set; } = [];

    /// <summary>
    ///     评论列表（存于实例变量 __comments__）
    /// </summary>
    public List<FlwCommentDto> Comments { get; set; } = [];
}
