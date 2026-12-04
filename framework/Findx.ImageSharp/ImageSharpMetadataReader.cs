using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Findx.Exceptions;
using Findx.Imaging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

namespace Findx.ImageSharp;

/// <summary>
///     图片元数据读取器（ImageSharp 实现）
/// </summary>
/// <remarks>
///     ImageSharp 的 <c>Identify</c> 只给尺寸与格式、不提供通道信息，因此这里完整解码一次以拿到精确的
///     透明通道、位深与帧数；需要"只看图头"的极致性能时请使用 Findx.SkiaSharp 的实现。
/// </remarks>
public sealed class ImageSharpMetadataReader : IImageMetadataReader
{
    /// <summary>
    ///     读取图片元数据
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<ImageMetadataDto> ReadMetadataAsync(byte[] imageByte, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (imageByte is not { Length: > 0 })
            throw new FindxException("ParamError", "图片数据不能为空");

        using var memory = new MemoryStream(imageByte, false);
        using var image = await Image.LoadAsync(memory, cancellationToken);
        return ToMetadata(image, imageByte);
    }

    /// <summary>
    ///     读取图片元数据
    /// </summary>
    /// <param name="imageStream">图片流</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<ImageMetadataDto> ReadMetadataAsync(Stream imageStream, CancellationToken cancellationToken = default)
    {
        if (imageStream == null)
            throw new FindxException("ParamError", "图片流不能为空");

        var bytes = await ReadAllBytesAsync(imageStream, cancellationToken);
        using var memory = new MemoryStream(bytes, false);
        using var image = await Image.LoadAsync(memory, cancellationToken);
        return ToMetadata(image, bytes);
    }

    private static async Task<byte[]> ReadAllBytesAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (stream.CanSeek)
            stream.Position = 0;

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private static ImageMetadataDto ToMetadata(Image image, byte[] data)
    {
        var format = image.Metadata.DecodedImageFormat?.Name?.ToUpperInvariant() ?? "UNKNOWN";
        var orientation = 1;
        IExifValue<ushort>? exifOrientation = null;
        if (image.Metadata.ExifProfile?.TryGetValue(ExifTag.Orientation, out exifOrientation) == true && exifOrientation?.Value is { } value)
            orientation = value;
        return new ImageMetadataDto(
            image.Width,
            image.Height,
            format,
            image.Metadata.DecodedImageFormat?.DefaultMimeType ?? "application/octet-stream",
            data.Length,
            ImageHeaderInspector.HasAlpha(data) ?? image.PixelType.AlphaRepresentation is not PixelAlphaRepresentation.None,
            ImageHeaderInspector.BitsPerPixel(data) ?? image.PixelType.BitsPerPixel,
            image.Frames.Count,
            orientation
        );
    }
}
