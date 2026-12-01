namespace Findx.Extensions.WorkflowCore.Enums;

/// <summary>
///     任务参与者来源
/// </summary>
/// <remarks>
///     减签只允许撤销「并加签」进来的人，因此来源必须落在数据上而不是靠推断：
///     预设审批人的 <c>Creator</c> 与加签人一样是实例操作人，转办产生的人同样有操作人，
///     光看创建者无法区分，误减会篡改审批链。
///     <para>前加签（在我之前审批）、后加签（在我之后审批）按主流审批产品约定不提供减签，
///     故未列入可撤销来源；将来实现这两类加签时在此追加取值，并保持「不可减」，不要默认放开。</para>
/// </remarks>
public enum FlwActorSource
{
    /// <summary>
    ///     流程预设（设计器配置的固定审批人，不可减签）
    /// </summary>
    Preset = 0,

    /// <summary>
    ///     并加签（与本人同时审批，可减签撤销）
    /// </summary>
    ConcurrencySign = 1
}
