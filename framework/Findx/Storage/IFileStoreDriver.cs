using System.Threading.Tasks;

namespace Findx.Storage;

/// <summary>
///     文件存储对象元数据
/// </summary>
public class FileStat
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
    ///     内容摘要标识（长度+最后修改时间派生，用于条件请求与缓存校验）
    /// </summary>
    public string ETag { get; set; }

    /// <summary>
    ///     最后修改时间
    /// </summary>
    public DateTimeOffset LastModified { get; set; }
}

/// <summary>
///     写入结果
/// </summary>
public class PutResult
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
    ///     内容摘要标识
    /// </summary>
    public string ETag { get; set; }

    /// <summary>
    ///     是否写入成功
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    ///     失败原因（成功时为空）
    /// </summary>
    public string Error { get; set; }

    /// <summary>
    ///     构造成功结果
    /// </summary>
    public static PutResult Ok(string key, long size, string etag) => new() { Key = key, Size = size, ETag = etag, Success = true };

    /// <summary>
    ///     构造失败结果
    /// </summary>
    public static PutResult Fail(string key, string error) => new() { Key = key, Error = error, Success = false };
}

/// <summary>
///     文件存储驱动器
///     <para>只做 key 到字节的读写，不生成 key、不拼 URL、不做对象序列化</para>
///     <para>key 由上层 <see cref="IFileStore" /> 产生，驱动器只负责落到具体后端（本地目录 / MinIO / OSS 等）</para>
/// </summary>
public interface IFileStoreDriver
{
    /// <summary>
    ///     驱动器名称（与服务工厂按名解析保持一致，如 Folder / Minio）
    /// </summary>
    string Name { get; }

    /// <summary>
    ///     写入文件
    /// </summary>
    /// <param name="key">已生成的存储键</param>
    /// <param name="content">内容流（驱动器负责读完，不负责关闭）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<PutResult> PutAsync(string key, Stream content, CancellationToken cancellationToken = default);

    /// <summary>
    ///     读取文件流（不存在返回 null）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    ///     读取文件元数据（不存在返回 null）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<FileStat> StatAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    ///     删除文件
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default);
}
