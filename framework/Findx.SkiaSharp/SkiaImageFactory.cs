using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Findx.Exceptions;
using Findx.Extensions;
using Findx.Utilities;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     解码后的图片（位图 + 原始编码格式）
/// </summary>
internal readonly struct SkiaImage : IDisposable
{
    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="bitmap">位图（Bgra8888/Premul）</param>
    /// <param name="format">原始编码格式</param>
    public SkiaImage(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        Bitmap = bitmap;
        Format = format;
    }

    /// <summary>
    ///     位图
    /// </summary>
    public SKBitmap Bitmap { get; }

    /// <summary>
    ///     原始编码格式
    /// </summary>
    public SKEncodedImageFormat Format { get; }

    /// <summary>
    ///     宽度
    /// </summary>
    public int Width => Bitmap.Width;

    /// <summary>
    ///     高度
    /// </summary>
    public int Height => Bitmap.Height;

    /// <inheritdoc />
    public void Dispose()
    {
        Bitmap?.Dispose();
    }
}

/// <summary>
///     图片解码/编码工厂
/// </summary>
internal static class SkiaImageFactory
{
    /// <summary>
    ///     非压缩类操作的默认编码质量
    /// </summary>
    public const int DefaultQuality = 75;

    /// <summary>
    ///     默认采样方式（Mitchell 立方采样，缩放质量与锐度平衡）
    /// </summary>
    /// <summary>
    ///     PNG 压缩使用的 zlib 级别：级别 9 在大图上要 1s 以上，级别 6 只要约 1/5 的时间、体积仅大 1~2%
    /// </summary>
    public static readonly int PngZlibLevel = 6;

    public static readonly SKSamplingOptions DefaultSampling = new(SKCubicResampler.Mitchell);

    /// <summary>
    ///     1:1 拷贝/翻转/灰度用最近邻采样：像素级精确，且避免对等尺寸绘制做无意义的三次卷积
    /// </summary>
    public static readonly SKSamplingOptions CopySampling = new(SKFilterMode.Nearest, SKMipmapMode.None);

    /// <summary>
    ///     解码图片
    /// </summary>
    /// <param name="data">图片字节数据</param>
    /// <returns></returns>
    public static SkiaImage Load(byte[] data)
    {
        if (data is not { Length: > 0 })
            throw new FindxException("ParamError", "图片数据不能为空");

        using var stream = new SKMemoryStream(data);
        using var codec = CreateCodec(stream);
        return Decode(codec, codec.Info.Width, codec.Info.Height);
    }

    /// <summary>
    ///     按目标尺寸解码：让解码器直接输出接近目标的像素，避免先解全尺寸大图再重采样
    /// </summary>
    /// <remarks>
    ///     仅在目标明显小于原图（比例 &lt; 0.7）时启用，并按目标 2 倍请求，保证缩放时仍有足够采样源；
    ///     解码器不支持的缩放下自动回退为全尺寸解码，行为与原实现一致。
    /// </remarks>
    /// <param name="data">图片字节数据</param>
    /// <param name="width">目标绘制宽度</param>
    /// <param name="height">目标绘制高度</param>
    /// <returns></returns>
    public static SkiaImage LoadScaled(byte[] data, int width, int height)
    {
        if (data is not { Length: > 0 })
            throw new FindxException("ParamError", "图片数据不能为空");

        using var stream = new SKMemoryStream(data);
        using var codec = CreateCodec(stream);

        var originalWidth = codec.Info.Width;
        var originalHeight = codec.Info.Height;

        if (width <= 0 || height <= 0)
            return Decode(codec, originalWidth, originalHeight);

        var ratio = Math.Max((float)width / originalWidth, (float)height / originalHeight);
        if (ratio >= 0.7f)
            return Decode(codec, originalWidth, originalHeight);

        //  按目标 2 倍请求解码尺寸，避免解码结果小于目标后又要放大
        var requestScale = Math.Min(1f, ratio * 2f);
        var scaledSize = codec.GetScaledDimensions(requestScale);

        if (scaledSize.Width <= 0 || scaledSize.Height <= 0 ||
            scaledSize.Width < width || scaledSize.Height < height ||
            scaledSize.Width > originalWidth || scaledSize.Height > originalHeight)
            return Decode(codec, originalWidth, originalHeight);

        var info = new SKImageInfo(scaledSize.Width, scaledSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());

        if (result != SKCodecResult.Success)
        {
            //  该编码器不支持这个缩放级别（InvalidScale 等），退回全尺寸解码
            bitmap.Dispose();
            return Decode(codec, originalWidth, originalHeight);
        }

        return new SkiaImage(bitmap, codec.EncodedFormat);
    }

    /// <summary>
    ///     仅读取图片头部信息（尺寸与格式），不解码像素
    /// </summary>
    /// <param name="data">图片字节数据</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="format">编码格式</param>
    public static void ReadInfo(byte[] data, out int width, out int height, out SKEncodedImageFormat format)
    {
        if (data is not { Length: > 0 })
            throw new FindxException("ParamError", "图片数据不能为空");

        using var stream = new SKMemoryStream(data);
        using var codec = CreateCodec(stream);
        width = codec.Info.Width;
        height = codec.Info.Height;
        format = codec.EncodedFormat;
    }

    /// <summary>
    ///     解码图片
    /// </summary>
    /// <param name="stream">图片数据流</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public static async Task<SkiaImage> LoadAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (stream == null)
            throw new FindxException("ParamError", "图片数据流不能为空");

        return Load(await ReadAllBytesAsync(stream, cancellationToken));
    }

    /// <summary>
    ///     读取流全部字节
    /// </summary>
    /// <param name="stream"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public static async Task<byte[]> ReadAllBytesAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (stream == null)
            throw new FindxException("ParamError", "图片数据流不能为空");

        //  读入缓冲走 Findx 内存流池（RecyclableMemoryStreamManager），避免大图反复扩张临时缓冲
        using var handle = Pool.MemoryStream.Get(out var buffer);
        await stream.CopyToAsync(buffer, 81920, cancellationToken);
        return buffer.ToArray();
    }

    internal static SKCodec CreateCodec(SKStream stream)
    {
        var codec = SKCodec.Create(stream);
        if (codec == null)
            throw new FindxException("Unsupported", "图片格式不支持");
        return codec;
    }

    private static SkiaImage Decode(SKCodec codec, int width, int height)
    {
        //  统一解码为 Bgra8888 + Premul，保证后续绘制/像素处理的行为一致
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());

        if (result != SKCodecResult.Success)
        {
            bitmap.Dispose();
            throw new FindxException("Unsupported", $"图片解码失败:{result}");
        }

        return new SkiaImage(bitmap, codec.EncodedFormat);
    }

    /// <summary>
    ///     获取格式对应的 MIME 类型
    /// </summary>
    /// <param name="format"></param>
    /// <returns></returns>
    public static string GetMimeType(SKEncodedImageFormat format)
    {
        return format switch
        {
            SKEncodedImageFormat.Jpeg => MimeTypeUtility.Image.Jpeg,
            SKEncodedImageFormat.Png => MimeTypeUtility.Image.Png,
            SKEncodedImageFormat.Gif => MimeTypeUtility.Image.Gif,
            SKEncodedImageFormat.Bmp => MimeTypeUtility.Image.Bmp,
            SKEncodedImageFormat.Webp => MimeTypeUtility.Image.Webp,
            SKEncodedImageFormat.Ico => "image/x-icon",
            _ => "application/octet-stream"
        };
    }

    /// <summary>
    ///     是否支持缩放类处理（灰度/二值化/旋转/翻转/裁剪/水印/合并）
    /// </summary>
    /// <param name="mimeType"></param>
    /// <returns></returns>
    public static bool CanResize(string mimeType)
    {
        return mimeType switch
        {
            MimeTypeUtility.Image.Jpeg => true,
            MimeTypeUtility.Image.Png => true,
            MimeTypeUtility.Image.Gif => true,
            MimeTypeUtility.Image.Bmp => true,
            MimeTypeUtility.Image.Webp => true,
            _ => false
        };
    }

    /// <summary>
    ///     是否支持压缩
    /// </summary>
    /// <param name="mimeType"></param>
    /// <returns></returns>
    public static bool CanCompress(string mimeType)
    {
        return mimeType switch
        {
            MimeTypeUtility.Image.Jpeg => true,
            MimeTypeUtility.Image.Png => true,
            MimeTypeUtility.Image.Webp => true,
            _ => false
        };
    }

    /// <summary>
    ///     目标编码格式
    /// </summary>
    /// <remarks>SkiaSharp 仅支持 JPEG/PNG/WEBP 编码，GIF/BMP 等格式统一输出 PNG</remarks>
    /// <param name="sourceFormat"></param>
    /// <returns></returns>
    public static SKEncodedImageFormat GetEncodeFormat(SKEncodedImageFormat sourceFormat)
    {
        return sourceFormat switch
        {
            SKEncodedImageFormat.Jpeg => SKEncodedImageFormat.Jpeg,
            SKEncodedImageFormat.Webp => SKEncodedImageFormat.Webp,
            _ => SKEncodedImageFormat.Png
        };
    }

    /// <summary>
    ///     编码位图
    /// </summary>
    /// <param name="bitmap">位图</param>
    /// <param name="sourceFormat">原图格式（决定输出格式）</param>
    /// <param name="quality">质量，范围 1-100，仅对 JPEG/WEBP 生效</param>
    /// <param name="bestPngCompression">PNG 是否使用最高压缩级别</param>
    /// <returns></returns>
    public static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat sourceFormat, int quality = DefaultQuality, bool bestPngCompression = false)
    {
        if (bitmap == null)
            throw new FindxException("ParamError", "图片位图不能为空");

        var format = GetEncodeFormat(sourceFormat);
        using var image = SKImage.FromBitmap(bitmap);

        SKData data = null;
        try
        {
            switch (format)
            {
                case SKEncodedImageFormat.Png:
                    //  SkiaSharp 的 PNG 编码选项入口在 SKPixmap 上，SKImage.Encode 不支持指定压缩级别
                    if (bestPngCompression)
                    {
                        using var pixmap = bitmap.PeekPixels();
                        data = pixmap == null
                            ? image.Encode(SKEncodedImageFormat.Png, 100)
                            : pixmap.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.AllFilters, PngZlibLevel));
                    }
                    else
                    {
                        data = image.Encode(SKEncodedImageFormat.Png, 100);
                    }

                    break;
                case SKEncodedImageFormat.Webp:
                    data = image.Encode(SKEncodedImageFormat.Webp, quality);
                    break;
                default:
                    data = image.Encode(SKEncodedImageFormat.Jpeg, quality);
                    break;
            }

            if (data == null || data.Size <= 0)
                throw new FindxException("Unsupported", "图片编码失败");

            return data.ToArray();
        }
        finally
        {
            data?.Dispose();
        }
    }
}
