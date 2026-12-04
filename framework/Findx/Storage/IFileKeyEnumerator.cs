using System.Threading.Tasks;

namespace Findx.Storage;

/// <summary>
///     存储中的对象条目
/// </summary>
public class FileKeyEntry
{
    /// <summary>
    ///     存储键
    /// </summary>
    public string Key { get; set; }

    /// <summary>
    ///     字节长度
    /// </summary>
    public long Size { get; set; }

    /// <summary>
    ///     最后修改时间
    /// </summary>
    public DateTimeOffset LastModified { get; set; }
}

/// <summary>
///     可枚举存储键的驱动器（孤儿文件巡检用）
/// </summary>
public interface IFileKeyEnumerator
{
    /// <summary>
    ///     列出指定前缀下的全部对象
    /// </summary>
    /// <param name="prefix">键前缀，如 storage/default</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<IReadOnlyList<FileKeyEntry>> ListAsync(string prefix, CancellationToken cancellationToken = default);
}
