using Findx.Data;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Engine;

/// <summary>
///     业务单据上下文
/// </summary>
public class FlwBusinessContext
{
    /// <summary>
    ///     流程实例
    /// </summary>
    public FlwInstanceInfo Instance { get; set; }

    /// <summary>
    ///     业务锚点
    /// </summary>
    public FlwBusinessInfo Business { get; set; }

    /// <summary>
    ///     当前工作单元：业务回写请用 <c>repo.WithUnitOfWork(UnitOfWork)</c>，与流程推进同事务
    /// </summary>
    public IUnitOfWork UnitOfWork { get; set; }

    /// <summary>
    ///     当前操作人
    /// </summary>
    public FlwCreator Operator { get; set; }

    /// <summary>
    ///     本次操作的审批意见（发起或终态动作时由引擎透传，可能为空）
    /// </summary>
    public string Comment { get; set; }
}
