using System.ComponentModel;
using System.ComponentModel.DataAnnotations.Schema;
using Findx.Data;
using Findx.Extensions.WorkflowCore.Enums;
using FsIndex = FreeSql.DataAnnotations.IndexAttribute;

namespace Findx.Extensions.WorkflowCore.Entity;

/// <summary>
///     任务操作记录：转办 / 加签 / 减签 / 评论这类「不结束任务」的动作用
/// </summary>
/// <remarks>
///     这些动作不产生历史任务（任务仍在活动表中），因此审批追溯在 flw_task_his 里查不到；
///     按动作类型区分，转办加签看 TargetActor，评论只看 Comment。本表只追加不修改。
/// </remarks>
[Table("flw_task_operation")]
[FsIndex("idx_flw_task_operation_instance", "InstanceId")]
[FsIndex("idx_flw_task_operation_task", "TaskId")]
[Description("任务操作记录")]
public class FlwTaskOperationInfo: FlowEntityBase, ITenant<long>
{
    /// <summary>
    ///     流程实例ID
    /// </summary>
    public long InstanceId { get; set; }

    /// <summary>
    ///     任务ID（被操作的活动任务）
    /// </summary>
    public long TaskId { get; set; }

    /// <summary>
    ///     节点 key
    /// </summary>
    public string TaskKey { get; set; }

    /// <summary>
    ///     节点名称
    /// </summary>
    public string TaskName { get; set; }

    /// <summary>
    ///     动作：转办 / 加签 / 减签
    /// </summary>
    public FlwTaskAction Action { get; set; }

    /// <summary>
    ///     操作人ID
    /// </summary>
    public string OperatorId { get; set; }

    /// <summary>
    ///     操作人名称
    /// </summary>
    public string OperatorName { get; set; }

    /// <summary>
    ///     目标参与者ID（转办为目标用户；加签为逗号分隔的人员ID）
    /// </summary>
    public string TargetActorId { get; set; }

    /// <summary>
    ///     目标参与者名称（转办为目标用户；加签为逗号分隔的人员名称）
    /// </summary>
    public string TargetActorName { get; set; }

    /// <summary>
    ///     说明
    /// </summary>
    public string Comment { get; set; }

    /// <summary>
    ///     租户
    /// </summary>
    public long? TenantId { get; set; }
}
