using System.IO.Enumeration;
using System.Threading.Tasks;
using Findx.DependencyInjection;
using Findx.Utilities;

namespace Findx.Storage;

/// <summary>
///     本地文件系统驱动器
///     <para>存储根默认取应用 ContentRoot，可通过 Findx:Storage:Folder:DefaultFolder 指向独立媒体目录</para>
///     <para>键解析后必须落在存储根内；需要挂载其它磁盘时把 DefaultFolder 指过去，不再提供越界开关</para>
/// </summary>
public class FileSystemStoreDriver : IFileStoreDriver, IFileKeyEnumerator, IServiceNameAware
{
    private readonly ILogger<FileSystemStoreDriver> _logger;
    private readonly string _rootFolder;
    private readonly int _maxScanEntries;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="app"></param>
    /// <param name="logger"></param>
    /// <param name="config"></param>
    public FileSystemStoreDriver(IApplicationContext app, ILogger<FileSystemStoreDriver> logger, IConfiguration config)
    {
        _logger = logger;
        //  空字符串同样视为未配置：配置模板里 "DefaultFolder": "" 很常见，直接当路径会让后续 Path 操作抛异常
        var configuredFolder = config.GetValue<string>("Findx:Storage:Folder:DefaultFolder");
        _rootFolder = string.IsNullOrWhiteSpace(configuredFolder) ? app.MapPath("~/") : configuredFolder;

        //  单次巡检最多枚举多少条，防止大目录无限占用内存与耗时
        var maxScanEntries = config.GetValue<int?>("Findx:Storage:Orphan:MaxScanEntries") ?? 200000;
        _maxScanEntries = maxScanEntries <= 0 ? 200000 : maxScanEntries;
    }

    /// <summary>
    ///     驱动器名称
    /// </summary>
    public string Name => nameof(FileStorageType.Folder);

    /// <summary>
    ///     写入文件
    /// </summary>
    /// <param name="key"></param>
    /// <param name="content"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<PutResult> PutAsync(string key, Stream content, CancellationToken cancellationToken = default)
    {
        string fullPath;
        try
        {
            fullPath = ResolvePath(key);
        }
        catch (InvalidOperationException ex)
        {
            return PutResult.Fail(key, ex.Message);
        }

        try
        {
            if (content.CanSeek)
                content.Seek(0, SeekOrigin.Begin);

            await using var target = CreateFileStream(fullPath);
            await content.CopyToAsync(target, cancellationToken);
            await target.FlushAsync(cancellationToken);

            var info = new FileInfo(fullPath);
            return PutResult.Ok(key, info.Length, BuildETag(info));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "写入文件失败：{Key}", key);
            return PutResult.Fail(key, ex.Message);
        }
    }

    /// <summary>
    ///     读取文件流
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = ResolvePath(key);
            return Task.FromResult<Stream>(File.OpenRead(fullPath));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            if (_logger.IsEnabled(LogLevel.Trace))
                _logger.LogTrace(ex, "读取文件失败：{Key}", key);

            return Task.FromResult<Stream>(null);
        }
    }

    /// <summary>
    ///     读取文件元数据
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<FileStat> StatAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = ResolvePath(key);
            var info = new FileInfo(fullPath);
            if (!info.Exists)
                return Task.FromResult<FileStat>(null);

            return Task.FromResult(new FileStat
            {
                Key = key,
                Size = info.Length,
                ETag = BuildETag(info),
                LastModified = new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero)
            });
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return Task.FromResult<FileStat>(null);
        }
    }

    /// <summary>
    ///     列出指定前缀下的全部文件（孤儿巡检用）
    /// </summary>
    /// <param name="prefix"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<IReadOnlyList<FileKeyEntry>> ListAsync(string prefix, CancellationToken cancellationToken = default)
    {
        if (!FileKeyValidator.TryNormalize(prefix, out var normalized))
            return Task.FromResult<IReadOnlyList<FileKeyEntry>>(Array.Empty<FileKeyEntry>());

        var baseDir = Path.GetFullPath(Path.Combine(_rootFolder, normalized));
        if (!Directory.Exists(baseDir))
            return Task.FromResult<IReadOnlyList<FileKeyEntry>>(Array.Empty<FileKeyEntry>());

        var root = Path.GetFullPath(_rootFolder);
        var maxEntries = _maxScanEntries;

        //  目录遍历是同步 IO：放到线程池执行，避免长时间占用请求线程；
        //  IgnoreInaccessible 让不可读子目录跳过而不是中断整次巡检；
        //  FileSystemEntry 自带长度与修改时间，省掉每个文件二次 stat。
        return Task.Run<IReadOnlyList<FileKeyEntry>>(() =>
        {
            var result = new List<FileKeyEntry>(Math.Min(maxEntries, 1024));
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = 0,
                MatchType = MatchType.Simple
            };

            var enumerable = new FileSystemEnumerable<FileKeyEntry>(baseDir,
                (ref entry) =>
                {
                    var relative = Path.GetRelativePath(root, entry.ToFullPath()).Replace('\\', '/');
                    //  跳过隐藏文件与非规范键（.keep、临时文件等不作为巡检对象）
                    return FileKeyValidator.TryNormalize(relative, out var key)
                        ? new FileKeyEntry { Key = key, Size = entry.Length, LastModified = entry.LastWriteTimeUtc }
                        : null;
                }, options)
            {
                ShouldIncludePredicate = (ref entry) => !entry.IsDirectory
            };

            foreach (var item in enumerable)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (item is null)
                    continue;

                result.Add(item);
                if (result.Count >= maxEntries)
                    break;
            }

            return result;
        }, cancellationToken);
    }

    /// <summary>
    ///     删除文件
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            File.Delete(ResolvePath(key));
            return Task.FromResult(true);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            _logger.LogDebug(ex, "删除文件失败（不存在）：{Key}", key);
            return Task.FromResult(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "删除文件失败：{Key}", key);
            return Task.FromResult(false);
        }
    }

    /// <summary>
    ///     解析存储键为绝对路径
    ///     <para>键必须是相对标识；解析结果必须落在存储根内</para>
    /// </summary>
    /// <param name="key"></param>
    /// <returns></returns>
    private string ResolvePath(string key)
    {
        if (!FileKeyValidator.TryNormalize(key, out var normalized))
            throw new InvalidOperationException($"非法存储键：{key}");

        var fullPath = Path.GetFullPath(Path.Combine(_rootFolder, normalized));

        //  前缀 containment 校验：root 补尾分隔符，避免 /data/root2 被 /data/root 前缀误判
        var rootFullPath = Path.GetFullPath(_rootFolder);
        var rootWithSeparator = rootFullPath.EndsWith(Path.DirectorySeparatorChar) ? rootFullPath : rootFullPath + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal))
            throw new InvalidOperationException($"存储路径越界，仅允许在存储根目录内（{rootFullPath}）：{key}");

        return fullPath;
    }

    /// <summary>
    ///     创建目标文件（目录不存在时补建）
    /// </summary>
    /// <param name="filePath"></param>
    /// <returns></returns>
    private static Stream CreateFileStream(string filePath)
    {
        try
        {
            return File.Create(filePath);
        }
        catch (DirectoryNotFoundException)
        {
        }

        var directory = Path.GetDirectoryName(filePath);
        if (directory != null)
            DirectoryUtility.CreateIfNotExists(directory);

        return File.Create(filePath);
    }

    /// <summary>
    ///     依据长度与最后修改时间生成 ETag
    /// </summary>
    /// <param name="info"></param>
    /// <returns></returns>
    private static string BuildETag(FileInfo info) => $"{info.Length:x}-{info.LastWriteTimeUtc.Ticks:x}";
}
