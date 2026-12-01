using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Engine;

/// <summary>
///     办理人解析上下文
/// </summary>
public class FlwActorResolveContext
{
    /// <summary>
    ///     流程实例
    /// </summary>
    public FlwInstanceInfo Instance { get; set; }

    /// <summary>
    ///     当前节点（node.Props.Assignee 为模型上配置的办理人）
    /// </summary>
    public FlwNodeModel Node { get; set; }

    /// <summary>
    ///     发起人
    /// </summary>
    public FlwCreator Creator { get; set; }
}
