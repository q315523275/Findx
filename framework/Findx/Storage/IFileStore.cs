using System.Threading;
using System.Threading.Tasks;

namespace Findx.Storage;

/// <summary>
///     文件写入参数
/// </summary>
public class FilePutOptions
{
    /// <summary>
    ///     逻辑分组（决定存储键前缀），如 storage/default、storage/avatar
    /// </summary>
    public string Group { get; set; } = "storage/default";

    /// <summary>
    ///     扩展名（含点），仅用于拼存储键，不参与任何路径判断
    /// </summary>
    public string Extension { get; set; }

    /// <summary>
    ///     原始文件名，仅作为元数据，不参与存储键
    /// </summary>
    public string PublicName { get; set; }

    /// <summary>
    ///     内容类型，由上层探测后写入元数据
    /// </summary>
    public string ContentType { get; set; }
}

/// <summary>
///     写入后的文件信息
/// </summary>
public class StoredFile
{
    /// <summary>
    ///     存储键（对外不暴露，仅供描述符落库）
    /// </summary>
    public string Key { get; set; }

    /// <summary>
    ///     字节长度
    /// </summary>
    public long Size { get; set; }

    /// <summary>
    ///     内容摘要标识
    /// </summary>
    public string ETag { get; set; }

    /// <summary>
    ///     扩展名（含点）
    /// </summary>
    public string Extension { get; set; }

    /// <summary>
    ///     原始文件名
    /// </summary>
    public string PublicName { get; set; }

    /// <summary>
    ///     写入失败原因（成功时为空；失败时 Key 为空）
    /// </summary>
    public string Error { get; set; }

    /// <summary>
    ///     是否写入成功
    /// </summary>
    public bool IsSuccess => !string.IsNullOrWhiteSpace(Key);
}

/// <summary>
///     文件存储门面
///     <para>唯一生成存储键的位置；对外只接受"键"，不接受任何可直接构造的路径</para>
/// </summary>
public interface IFileStore
{
    /// <summary>
    ///     写入文件并生成存储键
    ///     <para>写入失败返回 <see cref="StoredFile.IsSuccess" /> = false 的结果（Key 为空，Error 为原因），由业务方转成自己的错误码</para>
    /// </summary>
    /// <param name="content"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<StoredFile> PutAsync(Stream content, FilePutOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    ///     读取文件流（键非法或文件不存在返回 null）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    ///     读取文件元数据（键非法或文件不存在返回 null）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<FileStat> StatAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    ///     删除文件（键非法返回 false）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default);
}
