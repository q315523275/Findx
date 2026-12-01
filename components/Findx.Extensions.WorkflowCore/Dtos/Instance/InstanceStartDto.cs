using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Instance;

/// <summary>
///     发起流程参数
/// </summary>
public class InstanceStartDto: IRequest
{
    /// <summary>
    ///     流程编码（与 ProcessId 二选一）
    /// </summary>
    public string ProcessKey { get; set; }

    /// <summary>
    ///     流程定义ID
    /// </summary>
    public long ProcessId { get; set; }

    /// <summary>
    ///     业务编码
    /// </summary>
    public string BusinessKey { get; set; }

    /// <summary>
    ///     业务类型标识（为空取流程定义上的 BusinessType）
    /// </summary>
    public string BusinessType { get; set; }

    /// <summary>
    ///     业务主键
    /// </summary>
    public long BusinessId { get; set; }

    /// <summary>
    ///     流程变量
    /// </summary>
    public Dictionary<string, object> Variables { get; set; }

    /// <summary>
    ///     流程实例编号（为空自动生成）
    /// </summary>
    public string InstanceNo { get; set; }

    /// <summary>
    ///     优先级
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    ///     期望完成时间
    /// </summary>
    public DateTime? ExpireTime { get; set; }
}
