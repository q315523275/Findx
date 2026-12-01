namespace Findx.Extensions.WorkflowCore.Dtos.Component;

/// <summary>
///     当前节点参与者（面板返回给前端选择「减签对象」用）
/// </summary>
public class FlwPanelActorDto
{
    /// <summary>
    ///     参与者ID
    /// </summary>
    public string ActorId { get; set; }

    /// <summary>
    ///     参与者名称
    /// </summary>
    public string ActorName { get; set; }

    /// <summary>
    ///     参与者类型（0 用户 / 1 角色 / 2 部门）
    /// </summary>
    public int ActorType { get; set; }

    /// <summary>
    ///     参与者来源（0 流程预设 / 1 并加签），只有并加签可减签
    /// </summary>
    public int Source { get; set; }

    /// <summary>
    ///     是否为顺签排队中的人员（true 表示尚未轮到、手里没有待办）
    /// </summary>
    public bool Queued { get; set; }
}
