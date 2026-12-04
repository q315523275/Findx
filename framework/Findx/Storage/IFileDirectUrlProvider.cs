using System.Threading.Tasks;

namespace Findx.Storage;

/// <summary>
///     可生成"直连地址"的存储（对象存储专用）
///     <para>由服务端签发短期预签名地址，浏览器/客户端可直连后端，避免应用层二次转发流量</para>
/// </summary>
public interface IFileDirectUrlProvider
{
    /// <summary>
    ///     取对象的短期直连地址；不支持该能力的驱动器返回 null
    /// </summary>
    /// <param name="key">存储键</param>
    /// <param name="cancellationToken"></param>
    /// <returns>预签名地址，取不到返回 null</returns>
    Task<string> TryGetDirectUrlAsync(string key, CancellationToken cancellationToken = default);
}
