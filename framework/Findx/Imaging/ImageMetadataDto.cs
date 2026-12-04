using System.Text.Json.Serialization;

namespace Findx.Imaging;

/// <summary>
///     图片元数据
/// </summary>
/// <remarks>
///     只读取图头，不解码全图；字段口径在 Findx.ImageSharp 与 Findx.SkiaSharp 两个实现之间保持一致。
/// </remarks>
public class ImageMetadataDto
{
    /// <summary>
    ///     Ctor
    /// </summary>
    [JsonConstructor]
    public ImageMetadataDto()
    {
    }

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="width">宽度（像素，未按 EXIF 方向旋转）</param>
    /// <param name="height">高度（像素，未按 EXIF 方向旋转）</param>
    /// <param name="format">格式名（JPEG/PNG/WEBP/GIF/BMP/TIFF 等，统一大写）</param>
    /// <param name="mimeType">MIME 类型</param>
    /// <param name="byteLength">文件字节数</param>
    /// <param name="hasAlpha">是否含透明通道</param>
    /// <param name="bitsPerPixel">每像素位数</param>
    /// <param name="frames">帧数（静态图为 1）</param>
    /// <param name="orientation">EXIF 方向 1~8，无该信息时为 1</param>
    public ImageMetadataDto(int width, int height, string format, string mimeType, long byteLength, bool hasAlpha, int bitsPerPixel, int frames, int orientation)
    {
        Width = width;
        Height = height;
        Format = format;
        MimeType = mimeType;
        ByteLength = byteLength;
        HasAlpha = hasAlpha;
        BitsPerPixel = bitsPerPixel;
        Frames = frames;
        Orientation = orientation;
    }

    /// <summary>
    ///     宽度（像素，未按 EXIF 方向旋转）
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    ///     高度（像素，未按 EXIF 方向旋转）
    /// </summary>
    public int Height { get; set; }

    /// <summary>
    ///     格式名（JPEG/PNG/WEBP/GIF/BMP/TIFF 等，统一大写）
    /// </summary>
    public string Format { get; set; }

    /// <summary>
    ///     MIME 类型
    /// </summary>
    public string MimeType { get; set; }

    /// <summary>
    ///     文件字节数
    /// </summary>
    public long ByteLength { get; set; }

    /// <summary>
    ///     是否含透明通道
    /// </summary>
    public bool HasAlpha { get; set; }

    /// <summary>
    ///     每像素位数
    /// </summary>
    public int BitsPerPixel { get; set; }

    /// <summary>
    ///     帧数（静态图为 1）
    /// </summary>
    public int Frames { get; set; }

    /// <summary>
    ///     是否动图（帧数大于 1）
    /// </summary>
    public bool IsAnimated => Frames > 1;

    /// <summary>
    ///     EXIF 方向 1~8，无该信息时为 1
    /// </summary>
    public int Orientation { get; set; }
}
