using Findx.Data;
using Findx.Extensions;
using Findx.DependencyInjection;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.Shared.ServiceDefaults;
using Findx.Module.EleAdminPlus.Shared.Vos.File;
using Findx.Storage;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     存储孤儿文件巡检
///     <para>孤儿 = 存储里有、但 sys_file_records / sys_user_file 都不再引用的键</para>
///     <para>只处理配置前缀下、且超过保留期的文件；默认只扫描不删除</para>
/// </summary>
public class FileOrphanCleaner : IFileOrphanService, IScopeDependency
{
    /// <summary>
    ///     头像键前缀：由头像更新逻辑负责新旧键替换，默认排除，不允许被配置移除
    /// </summary>
    private const string AvatarKeyPrefix = "storage/avatar/";

    /// <summary>
    ///     排除前缀：这些目录下的文件由各自业务自行管理，巡检一律跳过
    /// </summary>
    private readonly IReadOnlyList<string> _excludePrefixes;

    /// <summary>
    ///     单次扫描最多枚举条数，防止大目录把内存和耗时打满
    /// </summary>
    private readonly int _maxScanEntries;

    /// <summary>
    ///     系统生成键形态：{group}/yyyy/MM/dd/{32 位 GuidN}{ext}
    /// </summary>
    private static readonly Regex SystemKeyPattern = new(@"^(?<group>[^/]+(?:/[^/]+)*)/\d{4}/\d{2}/\d{2}/[0-9a-f]{32}(\.[a-z0-9]{1,10})?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly IFileStore _fileStore;
    private readonly IEnumerable<IFileStoreDriver> _drivers;
    private readonly IConfiguration _configuration;
    private readonly IRepository<SysFileInfo, long> _fileRepo;
    private readonly IRepository<SysUserFileInfo, long> _userFileRepo;
    private readonly ILogger<FileOrphanCleaner> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="fileStore"></param>
    /// <param name="drivers"></param>
    /// <param name="configuration"></param>
    /// <param name="fileRepo"></param>
    /// <param name="userFileRepo"></param>
    /// <param name="logger"></param>
    public FileOrphanCleaner(IFileStore fileStore, IEnumerable<IFileStoreDriver> drivers, IConfiguration configuration, IRepository<SysFileInfo, long> fileRepo, IRepository<SysUserFileInfo, long> userFileRepo, ILogger<FileOrphanCleaner> logger)
    {
        //  默认排除头像目录；额外排除项按逗号分隔配置
        var excludes = configuration.GetValue<string>("Findx:Storage:Orphan:ExcludePrefixes")
                       ?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        _excludePrefixes = [AvatarKeyPrefix, .. excludes.Where(x => !x.StartsWith(AvatarKeyPrefix, StringComparison.OrdinalIgnoreCase))];

        var maxScanEntries = configuration.GetValue<int?>("Findx:Storage:Orphan:MaxScanEntries") ?? 200000;
        _maxScanEntries = maxScanEntries <= 0 ? 200000 : maxScanEntries;

        _fileStore = fileStore;
        _drivers = drivers;
        _configuration = configuration;
        _fileRepo = fileRepo;
        _userFileRepo = userFileRepo;
        _logger = logger;
    }

    /// <summary>
    ///     扫描孤儿文件
    /// </summary>
    /// <param name="prefix">扫描前缀</param>
    /// <param name="retentionDays">保留天数（早于该天数的才纳入）</param>
    /// <param name="sampleSize">返回的样例条数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FileOrphanScanResult> ScanAsync(string prefix, int retentionDays, int sampleSize, CancellationToken cancellationToken = default)
    {
        var (result, orphans) = await ScanCoreAsync(prefix, retentionDays, cancellationToken);
        result.Sample = orphans.Take(Math.Clamp(sampleSize, 0, 100)).Select(x => x.Key).ToList();
        return result;
    }

    /// <summary>
    ///     删除扫描出的孤儿文件
    /// </summary>
    /// <param name="prefix">扫描前缀</param>
    /// <param name="retentionDays">保留天数</param>
    /// <param name="maxDelete">本次最多删除条数（防止一次删爆）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FileOrphanScanResult> CleanAsync(string prefix, int retentionDays, int maxDelete, CancellationToken cancellationToken = default)
    {
        var (result, orphans) = await ScanCoreAsync(prefix, retentionDays, cancellationToken);
        if (!result.Supported)
            return result;

        var limit = Math.Max(maxDelete, 1);
        foreach (var entry in orphans)
        {
            if (result.Deleted + result.Failed >= limit)
                break;

            try
            {
                if (await _fileStore.DeleteAsync(entry.Key, cancellationToken))
                {
                    result.Deleted++;
                }
                else
                {
                    result.Failed++;
                }
            }
            catch (Exception ex)
            {
                result.Failed++;
                _logger.LogWarning(ex, "孤儿文件删除失败：{Key}", entry.Key);
            }
        }

        _logger.LogInformation("孤儿文件清理完成：前缀={Prefix}，删除={Deleted}，失败={Failed}", prefix, result.Deleted, result.Failed);
        return result;
    }

    /// <summary>
    ///     巡检核心：枚举 → 本地规则过滤 → 候选键分批查库 → 得到孤儿
    ///     <para>先过滤再查库，只把真实候选的键发给数据库，不再把全表引用路径拉进内存</para>
    /// </summary>
    private async Task<(FileOrphanScanResult Result, List<FileKeyEntry> Orphans)> ScanCoreAsync(string prefix, int retentionDays, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new FileOrphanScanResult { Prefix = prefix, RetentionDays = retentionDays };

        var enumerator = ResolveEnumerator();
        if (enumerator == null)
        {
            result.Supported = false;
            result.Message = "当前存储驱动器不支持键枚举，无法巡检（本地目录/ MinIO 支持）";
            result.ElapsedMs = stopwatch.ElapsedMilliseconds;
            return (result, []);
        }

        var entries = await enumerator.ListAsync(prefix, cancellationToken);
        result.Total = entries.Count;
        result.Truncated = entries.Count >= _maxScanEntries;

        var cutoff = DateTimeOffset.Now.AddDays(-Math.Max(retentionDays, 0));

        var candidates = new List<FileKeyEntry>();
        foreach (var entry in entries)
        {
            //  头像键由头像逻辑管理（旧键在更新时删除），巡检一律跳过
            if (IsExcluded(entry.Key))
                continue;

            //  只认系统生成键：手工拷贝/自定义目录里的文件不满足形态，永不进入候选
            if (!IsSystemGenerated(entry.Key, prefix))
                continue;

            //  新写入但尚未落库（或事务未提交）的文件不清理，避免误删在途上传
            if (entry.LastModified > cutoff)
                continue;

            candidates.Add(entry);
        }

        var referenced = await LoadReferencedAsync(candidates.Select(x => x.Key).ToList(), cancellationToken);
        result.Referenced = referenced.Count;

        var orphans = candidates.Where(x => !referenced.Contains(x.Key)).ToList();
        result.Candidates = orphans.Count;
        result.CandidateBytes = orphans.Sum(x => x.Size);
        result.ElapsedMs = stopwatch.ElapsedMilliseconds;
        return (result, orphans);
    }

    /// <summary>
    ///     分批查询两张表的引用键：每批 500 条 IN 查询，内存占用与表规模无关
    /// </summary>
    private async Task<HashSet<string>> LoadReferencedAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        var referenced = new HashSet<string>(StringComparer.Ordinal);
        const int batchSize = 500;

        for (var offset = 0; offset < keys.Count; offset += batchSize)
        {
            var batch = keys.Skip(offset).Take(batchSize).ToList();

            //  文件记录：命中路径即被引用，同时收集 id 供用户文件侧按 FileId 判定
            var files = await _fileRepo.SelectAsync(x => batch.Contains(x.Path), x => new SysFileInfo { Id = x.Id, Path = x.Path }, cancellationToken: cancellationToken);
            var fileIds = new List<long>(files.Count);
            foreach (var file in files)
            {
                if (file.Path.IsNullOrWhiteSpace())
                    continue;
                referenced.Add(file.Path.NormalizePath().TrimStart('/'));
                fileIds.Add(file.Id);
            }

            //  历史数据靠 Path 兜底（老行 FileId 为空，回填尚未做完）
            foreach (var path in await _userFileRepo.SelectAsync(x => batch.Contains(x.Path), x => x.Path, cancellationToken: cancellationToken))
            {
                if (!path.IsNullOrWhiteSpace())
                    referenced.Add(path.NormalizePath().TrimStart('/'));
            }

            //  新口径按 FileId 锚定：Path 将来停写也不影响引用判定
            if (fileIds.Count == 0)
                continue;

            var linked = await _userFileRepo.SelectAsync(x => fileIds.Contains(x.FileId ?? 0), x => x.FileId, cancellationToken: cancellationToken);
            var hitIds = new HashSet<long>();
            foreach (var fileId in linked)
            {
                if (fileId.HasValue)
                    hitIds.Add(fileId.Value);
            }

            foreach (var file in files)
            {
                if (file.Path.IsNullOrWhiteSpace() || !hitIds.Contains(file.Id))
                    continue;
                referenced.Add(file.Path.NormalizePath().TrimStart('/'));
            }
        }

        return referenced;
    }

    /// <summary>
    ///     找到当前生效驱动器中的枚举实现
    /// </summary>
    /// <returns></returns>
    private IFileKeyEnumerator ResolveEnumerator()
    {
        var defaultName = _configuration.GetValue<string>("Findx:Storage:Default");
        var driver = DefaultFileStore.SelectDriver(_drivers, defaultName);
        return driver as IFileKeyEnumerator;
    }

    /// <summary>
    ///     键是否为系统按约定生成的形态（且组前缀落在巡检范围内）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="prefix"></param>
    /// <returns></returns>
    private static bool IsSystemGenerated(string key, string prefix)
    {
        var normalized = key.Replace('\\', '/').Trim('/');
        var match = SystemKeyPattern.Match(normalized);
        if (!match.Success)
            return false;

        var group = match.Groups["group"].Value;
        var scope = (prefix ?? string.Empty).Replace('\\', '/').Trim('/');
        return (group.Equals(scope, StringComparison.OrdinalIgnoreCase)
                || group.StartsWith(scope + "/", StringComparison.OrdinalIgnoreCase)) && FileKeyValidator.IsGenerated(normalized, group);
    }

    /// <summary>
    ///     键是否落在排除前缀内（统一按正斜杠、忽略大小写比较）
    /// </summary>
    /// <param name="key"></param>
    /// <returns></returns>
    private bool IsExcluded(string key)
    {
        var normalized = key.Replace('\\', '/');
        return normalized.StartsWith(AvatarKeyPrefix, StringComparison.OrdinalIgnoreCase)
               || _excludePrefixes.Any(x => normalized.StartsWith(x.Replace('\\', '/').TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase));
    }
}
