using System.Threading.Tasks;

namespace Findx.Storage;

/// <summary>
///     可按区间读取的存储（断点续传、音视频拖动）
///     <para>对象存储可直接用 Range 请求取片段；本地目录可定位流直接 seek</para>
/// </summary>
public interface IFileRangeReader
{
    /// <summary>
    ///     读取指定区间（长度不足时以实际可用长度为准，读不到返回 null）
    /// </summary>
    /// <param name="key">存储键</param>
    /// <param name="offset">起始偏移（0 基）</param>
    /// <param name="length">期望长度（字节）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<Stream> OpenRangeAsync(string key, long offset, long length, CancellationToken cancellationToken = default);
}
