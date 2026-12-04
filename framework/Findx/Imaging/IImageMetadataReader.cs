using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Findx.Imaging;

/// <summary>
///     图片元数据读取器
/// </summary>
/// <remarks>
///     只解析图头（尺寸/格式/通道/帧数/方向），不做像素解码，适合上传前置校验、列表页展示图片信息等场景。
///     流所有权契约：<c>Stream</c> 入参由调用方负责 Dispose（读取器不接管）。
/// </remarks>
public interface IImageMetadataReader
{
    /// <summary>
    ///     读取图片元数据
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<ImageMetadataDto> ReadMetadataAsync(byte[] imageByte, CancellationToken cancellationToken = default);

    /// <summary>
    ///     读取图片元数据
    /// </summary>
    /// <param name="imageStream">图片流</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<ImageMetadataDto> ReadMetadataAsync(Stream imageStream, CancellationToken cancellationToken = default);
}
