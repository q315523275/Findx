using System;

namespace Findx.Imaging;

/// <summary>
///     图片头解析器
/// </summary>
/// <remarks>
///     直接读取文件头的字节特征（PNG/GIF/BMP/WEBP/JPEG），用于拿到"源图"的透明通道与位深，
///     避免依赖各解码库"解码后像素类型"带来的口径差异。只读头部字节，代价与文件大小无关。
/// </remarks>
public static class ImageHeaderInspector
{
    /// <summary>
    ///     源图是否包含透明通道；无法判断时返回 null
    /// </summary>
    /// <param name="data">图片字节</param>
    public static bool? HasAlpha(byte[] data)
    {
        if (data == null || data.Length < 12)
            return null;

        if (IsPng(data))
            return PngHasAlpha(data);

        if (IsGif(data))
            return GifHasAlpha(data);

        if (IsBmp(data))
            return BitConverter.ToInt16(data, 28) == 32;

        if (IsWebp(data))
            return WebpHasAlpha(data);

        if (IsJpeg(data))
            return false;

        return null;
    }

    /// <summary>
    ///     源图每像素位数；无法判断时返回 null
    /// </summary>
    /// <param name="data">图片字节</param>
    public static int? BitsPerPixel(byte[] data)
    {
        if (data == null || data.Length < 12)
            return null;

        if (IsPng(data))
        {
            var colorType = data[25];
            var bitDepth = data[24];
            var channels = colorType switch
            {
                0 => 1, //  灰度
                2 => 3, //  RGB
                3 => 1, //  索引
                4 => 2, //  灰度 + Alpha
                6 => 4, //  RGBA
                _ => 0
            };
            return channels == 0 ? null : bitDepth * channels;
        }

        if (IsJpeg(data))
            return JpegBitsPerPixel(data);

        if (IsGif(data))
            return 8;

        if (IsBmp(data))
        {
            var bpp = BitConverter.ToInt16(data, 28);
            return bpp > 0 ? bpp : null;
        }

        if (IsWebp(data))
            return WebpHasAlpha(data) ? 32 : 24;

        return null;
    }

    /// <summary>
    ///     是否 PNG
    /// </summary>
    public static bool IsPng(byte[] data) =>
        data.Length > 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47;

    /// <summary>
    ///     是否 GIF
    /// </summary>
    public static bool IsGif(byte[] data) =>
        data.Length > 6 && data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46;

    /// <summary>
    ///     是否 BMP
    /// </summary>
    public static bool IsBmp(byte[] data) =>
        data.Length > 30 && data[0] == 0x42 && data[1] == 0x4D;

    /// <summary>
    ///     是否 WEBP
    /// </summary>
    public static bool IsWebp(byte[] data) =>
        data.Length > 12 && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46
        && data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50;

    /// <summary>
    ///     是否 JPEG
    /// </summary>
    public static bool IsJpeg(byte[] data) =>
        data.Length > 3 && data[0] == 0xFF && data[1] == 0xD8;

    private static bool PngHasAlpha(byte[] data)
    {
        var colorType = data[25];
        if (colorType is 4 or 6)
            return true;

        //  调色板图可能带 tRNS 透明表
        return colorType == 3 && IndexOf(data, "tRNS"u8.ToArray(), 8, Math.Min(data.Length, 8192)) >= 0;
    }

    private static bool GifHasAlpha(byte[] data)
    {
        //  图形控制扩展 0x21 0xF9，第 4 字节 bit0 为透明标志
        for (var i = 0; i + 4 < data.Length; i++)
            if (data[i] == 0x21 && data[i + 1] == 0xF9 && (data[i + 4] & 0x01) == 0x01)
                return true;

        return false;
    }

    private static bool WebpHasAlpha(byte[] data)
    {
        //  带扩展头的 WEBP（VP8X）第 15 字节 bit4 表示 Alpha；无损/有损扩展块 ALPH 也表示 Alpha
        if (IndexOf(data, "VP8X"u8.ToArray(), 12, Math.Min(data.Length, 64)) is var vp8x && vp8x >= 0 && vp8x + 4 < data.Length)
            return (data[vp8x + 8] & 0x10) == 0x10;
        if (IndexOf(data, "ALPH"u8.ToArray(), 12, Math.Min(data.Length, 4096)) >= 0)
            return true;

        return false;
    }

    private static int? JpegBitsPerPixel(byte[] data)
    {
        //  扫描 SOFn 段拿精度与通道数
        var i = 2;
        while (i + 9 < data.Length)
        {
            if (data[i] != 0xFF)
            {
                i++;
                continue;
            }

            var marker = data[i + 1];

            //  填充字节 / 转义字节 / 无长度标记（SOI、EOI、RSTn）
            if (marker is 0xFF or 0x00)
            {
                i++;
                continue;
            }

            if (marker is >= 0xD0 and <= 0xD9)
            {
                i += 2;
                continue;
            }

            //  SOF0~SOF15，排除 DHT(0xC4) / JPG(0xC8) / DAC(0xCC)
            if (marker is >= 0xC0 and <= 0xCF && marker is not 0xC4 and not 0xC8 and not 0xCC)
                return data[i + 4] * data[i + 9];

            var length = (data[i + 2] << 8) | data[i + 3];
            if (length < 2)
                return null;

            i += 2 + length;
        }

        return null;
    }

    private static int IndexOf(byte[] data, byte[] pattern, int start, int end)
    {
        if (pattern.Length == 0 || end - start < pattern.Length)
            return -1;

        var last = end - pattern.Length;
        for (var i = Math.Max(0, start); i <= last; i++)
        {
            var matched = true;
            for (var j = 0; j < pattern.Length; j++)
            {
                if (data[i + j] != pattern[j])
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
                return i;
        }

        return -1;
    }
}
