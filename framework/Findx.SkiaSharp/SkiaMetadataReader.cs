using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Findx.Exceptions;
using Findx.Imaging;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     图片元数据读取器（SkiaSharp 实现）
/// </summary>
/// <remarks>
///     基于 <see cref="SKCodec"/> 只解析图头，不解码像素，因此对超大图也是常数级开销。
/// </remarks>
public sealed class SkiaMetadataReader : IImageMetadataReader
{
    /// <summary>
    ///     读取图片元数据
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<ImageMetadataDto> ReadMetadataAsync(byte[] imageByte, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (imageByte is not { Length: > 0 })
            throw new FindxException("ParamError", "图片数据不能为空");

        using var stream = new SKMemoryStream(imageByte);
        using var codec = SkiaImageFactory.CreateCodec(stream);
        return Task.FromResult(ToMetadata(codec, imageByte));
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

        //  SKCodec 需要可回退的随机访问，流先整体读入内存
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        return await ReadMetadataAsync(bytes, cancellationToken);
    }

    private static ImageMetadataDto ToMetadata(SKCodec codec, byte[] data)
    {
        var format = codec.EncodedFormat;

        //  透明通道与位深按源图头解析，避免解码器输出格式（BGRA8888）覆盖真实口径
        var hasAlpha = ImageHeaderInspector.HasAlpha(data)
                       ?? codec.Info.AlphaType is not SKAlphaType.Opaque and not SKAlphaType.Unknown;
        var bitsPerPixel = ImageHeaderInspector.BitsPerPixel(data) ?? codec.Info.BytesPerPixel * 8;

        return new ImageMetadataDto(
            codec.Info.Width,
            codec.Info.Height,
            format.ToString().ToUpperInvariant(),
            SkiaImageFactory.GetMimeType(format),
            data.Length,
            hasAlpha,
            bitsPerPixel,
            Math.Max(1, codec.FrameCount),
            (int)codec.EncodedOrigin
        );
    }
}
