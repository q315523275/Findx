namespace Findx.Module.EleAdminPlus.Shared.Vos.File;

/// <summary>
///     孤儿巡检结果
/// </summary>
public class FileOrphanScanResult
{
    /// <summary>
    ///     是否支持巡检
    /// </summary>
    public bool Supported { get; set; } = true;

    /// <summary>
    ///     不支持原因
    /// </summary>
    public string Message { get; set; }

    /// <summary>
    ///     扫描前缀
    /// </summary>
    public string Prefix { get; set; }

    /// <summary>
    ///     保留天数
    /// </summary>
    public int RetentionDays { get; set; }

    /// <summary>
    ///     前缀下对象总数
    /// </summary>
    public int Total { get; set; }

    /// <summary>
    ///     候选集合中被数据库引用的键数量
    /// </summary>
    public int Referenced { get; set; }

    /// <summary>
    ///     孤儿候选数量
    /// </summary>
    public int Candidates { get; set; }

    /// <summary>
    ///     孤儿候选总字节数
    /// </summary>
    public long CandidateBytes { get; set; }

    /// <summary>
    ///     结果是否被 MaxScanEntries 上限截断（true 表示本次只扫了前 N 条）
    /// </summary>
    public bool Truncated { get; set; }

    /// <summary>
    ///     本次扫描耗时（毫秒）
    /// </summary>
    public long ElapsedMs { get; set; }

    /// <summary>
    ///     本次删除成功数量
    /// </summary>
    public int Deleted { get; set; }

    /// <summary>
    ///     本次删除失败数量
    /// </summary>
    public int Failed { get; set; }

    /// <summary>
    ///     孤儿样例键（最多 100 条）
    /// </summary>
    public List<string> Sample { get; set; } = [];
}
