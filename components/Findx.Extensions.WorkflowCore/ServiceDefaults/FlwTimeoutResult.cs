namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     一次超时扫描的结果
/// </summary>
public class FlwTimeoutResult
{
    /// <summary>
    ///     提醒数量
    /// </summary>
    public int Reminded { get; set; }

    /// <summary>
    ///     超时处理数量
    /// </summary>
    public int TimeoutHandled { get; set; }

    /// <summary>
    ///     跳过数量（无用户办理人、处理失败）
    /// </summary>
    public int Skipped { get; set; }

    /// <summary>
    ///     摘要
    /// </summary>
    public override string ToString()
    {
        return $"提醒 {Reminded}，超时处理 {TimeoutHandled}，跳过 {Skipped}";
    }
}
