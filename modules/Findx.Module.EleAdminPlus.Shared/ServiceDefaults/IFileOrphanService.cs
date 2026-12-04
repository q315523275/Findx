using Findx.Module.EleAdminPlus.Shared.Vos.File;

namespace Findx.Module.EleAdminPlus.Shared.ServiceDefaults;

/// <summary>
///     存储孤儿巡检服务
/// </summary>
public interface IFileOrphanService
{
    /// <summary>
    ///     扫描孤儿键（不删除）
    /// </summary>
    /// <param name="prefix">扫描前缀</param>
    /// <param name="retentionDays">保留天数（早于该天数的才纳入）</param>
    /// <param name="sampleSize">返回样例条数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<FileOrphanScanResult> ScanAsync(string prefix, int retentionDays, int sampleSize, CancellationToken cancellationToken = default);

    /// <summary>
    ///     删除扫描出的孤儿键
    /// </summary>
    /// <param name="prefix">扫描前缀</param>
    /// <param name="retentionDays">保留天数</param>
    /// <param name="maxDelete">本次最多删除条数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<FileOrphanScanResult> CleanAsync(string prefix, int retentionDays, int maxDelete, CancellationToken cancellationToken = default);
}
