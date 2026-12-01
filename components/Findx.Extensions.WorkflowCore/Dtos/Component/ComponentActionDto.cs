using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     审批组件动作请求
/// </summary>
public class ComponentActionDto
{
    /// <summary>
    ///     任务ID
    /// </summary>
    public long TaskId { get; set; }

    /// <summary>
    ///     动作：approve / reject / transfer / addSign / jump
    /// </summary>
    public string Action { get; set; }

    /// <summary>
    ///     处理意见
    /// </summary>
    public string Comment { get; set; }

    /// <summary>
    ///     流程变量（如金额变化后重算分支）
    /// </summary>
    public Dictionary<string, object> Variables { get; set; }

    /// <summary>
    ///     驳回目标节点 / 跳转目标节点
    /// </summary>
    public string TargetNodeKey { get; set; }

    /// <summary>
    ///     驳回时是否直接结束流程
    /// </summary>
    public bool EndProcess { get; set; }

    /// <summary>
    ///     转办目标人
    /// </summary>
    public string TargetActorId { get; set; }

    /// <summary>
    ///     转办目标人名称
    /// </summary>
    public string TargetActorName { get; set; }

    /// <summary>
    ///     加签人员
    /// </summary>
    public List<FlwActorModel> Actors { get; set; }

    /// <summary>
    ///     减签人员ID（action = reduceSign 时使用）
    /// </summary>
    public List<string> ActorIds { get; set; }
}
