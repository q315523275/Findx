using System.ComponentModel;
using System.ComponentModel.DataAnnotations.Schema;
using Findx.Data;
using FsIndex = FreeSql.DataAnnotations.IndexAttribute;
using Findx.Extensions.WorkflowCore.Enums;

namespace Findx.Extensions.WorkflowCore.Entity;

/// <summary>
///     任务参与者表（活动任务的办理人/候选人）
/// </summary>
[Table("flw_task_actor")]
[FsIndex("idx_flw_actor_task", "TaskId")]
[FsIndex("idx_flw_actor_actor", "ActorId,InstanceId")]
[Description("任务参与者表")]
public class FlwTaskActorInfo: EntityBase<long>, ITenant<long>
{
    /// <summary>
    ///     流程实例ID
    /// </summary>
    public long InstanceId { get; set; }

    /// <summary>
    ///     任务ID
    /// </summary>
    public long TaskId { get; set; }

    /// <summary>
    ///     参与者ID
    /// </summary>
    public string ActorId { get; set; }

    /// <summary>
    ///     参与者名称
    /// </summary>
    public string ActorName { get; set; }

    /// <summary>
    ///     参与者类型（用户/角色/部门）
    /// </summary>
    public FlwActorType ActorType { get; set; }

    /// <summary>
    ///     参与者来源（流程预设 / 并加签）
    /// </summary>
    /// <remarks>
    ///     减签的语义是「撤销并加签」，只允许移除来源为并加签的人员；流程预设的审批人是流程设计的
    ///     一部分，改人应走转办或调整流程，不能在办理环节被悄悄减掉，否则审批链被篡改且无法追溯责任。
    /// </remarks>
    public FlwActorSource Source { get; set; }

    /// <summary>
    ///     权重（票签按比例计权；转办/委托任务为 1 表示代理人）
    /// </summary>
    public int Weight { get; set; }

    /// <summary>
    ///     代理人ID
    /// </summary>
    public string AgentId { get; set; }

    /// <summary>
    ///     代理类型 0 代理 1 被代理 2 认领角色 3 认领部门
    /// </summary>
    public int AgentType { get; set; }

    /// <summary>
    ///     扩展 json
    /// </summary>
    [global::FreeSql.DataAnnotations.Column(StringLength = -2)]
    public string Ext { get; set; }

    /// <summary>
    ///     租户
    /// </summary>
    public long? TenantId { get; set; }
}
