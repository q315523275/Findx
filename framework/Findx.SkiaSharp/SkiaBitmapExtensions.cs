using Findx.Exceptions;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     位图扩展
/// </summary>
public static class SkiaBitmapExtensions
{
    /// <summary>
    ///     灰度矩阵（0.3R + 0.59G + 0.11B，保留 Alpha）
    /// </summary>
    private static readonly float[] GrayColorMatrix =
    {
        0.30f, 0.59f, 0.11f, 0, 0,
        0.30f, 0.59f, 0.11f, 0, 0,
        0.30f, 0.59f, 0.11f, 0, 0,
        0, 0, 0, 1, 0
    };

    /// <summary>
    ///     图像灰度处理
    /// </summary>
    /// <remarks>原地修改并返回入参位图，遵循 Findx.ImageSharp 中 ToGray 的使用习惯</remarks>
    /// <param name="bitmap">位图</param>
    /// <returns></returns>
    public static SKBitmap ToGray(this SKBitmap bitmap)
    {
        if (bitmap == null)
            throw new FindxException("ParamError", "图片不能为空");

        //  先复制一份作为采样源，避免在同一块像素上边读边写
        using var copy = bitmap.Copy();
        using var image = SKImage.FromBitmap(copy);
        using var canvas = new SKCanvas(bitmap);
        //  SKPaint 不接管 ColorFilter 的句柄，必须单独释放，否则每次灰度都会泄漏一个原生 filter
        using var filter = SKColorFilter.CreateColorMatrix(GrayColorMatrix);
        using var paint = new SKPaint { ColorFilter = filter };

        canvas.Clear(SKColors.Transparent);
        canvas.DrawImage(image, new SKRect(0, 0, bitmap.Width, bitmap.Height), SkiaImageFactory.CopySampling, paint);

        return bitmap;
    }

    /// <summary>
    ///     返回灰度副本（一次绘制完成，避免 ToGray 的"复制 + 再绘制"两趟像素拷贝）
    /// </summary>
    /// <param name="bitmap">源位图</param>
    /// <returns>新的灰度位图，调用方负责释放</returns>
    public static SKBitmap ToGrayCopy(SKBitmap bitmap)
    {
        if (bitmap == null)
            throw new FindxException("ParamError", "图片不能为空");

        var target = SkiaTransform.CreateBitmap(bitmap.Width, bitmap.Height);
        using var image = SKImage.FromBitmap(bitmap);
        using var canvas = new SKCanvas(target);
        using var filter = SKColorFilter.CreateColorMatrix(GrayColorMatrix);
        using var paint = new SKPaint { ColorFilter = filter };

        canvas.DrawImage(image, new SKRect(0, 0, bitmap.Width, bitmap.Height), SkiaImageFactory.CopySampling, paint);
        return target;
    }

    /// <summary>
    ///     返回二值化副本
    /// </summary>
    /// <remarks>
    ///     不透明位图（JPEG 等）走指针原地阈值：只做一次 memcpy，无 SKColor 数组往返；
    ///     带透明度位图回退为"灰度 + SKColor 数组替换"，与旧实现逐像素语义一致。
    /// </remarks>
    /// <param name="bitmap">源位图</param>
    /// <param name="threshold">阈值</param>
    /// <returns>新的二值位图，调用方负责释放</returns>
    public static SKBitmap ToBinaryCopy(SKBitmap bitmap, int threshold = 180)
    {
        if (bitmap == null)
            throw new FindxException("ParamError", "图片不能为空");

        if (bitmap.ColorType != SKColorType.Bgra8888 || bitmap.AlphaType != SKAlphaType.Opaque)
        {
            var grayed = ToGrayCopy(bitmap);
            var pixels = grayed.Pixels;
            for (var i = 0; i < pixels.Length; i++)
            {
                var color = pixels[i];
                var gray = (int)(color.Red * 0.3 + color.Green * 0.59 + color.Blue * 0.11);
                pixels[i] = gray < threshold ? SKColors.Black : SKColors.White;
            }

            grayed.Pixels = pixels;
            return grayed;
        }

        //  不透明位图：直接复制后按 B/G/R 通道算灰度并写回 0/255，省掉一次 SKColor[] 全量往返
        var target = bitmap.Copy();
        var width = target.Width;
        var height = target.Height;
        var rowBytes = target.RowBytes;

        unsafe
        {
            var basePtr = (byte*)target.GetPixels();
            if (basePtr == null)
            {
                target.Dispose();
                throw new FindxException("Unsupported", "图片像素读取失败");
            }

            //  单线程逐行处理：1080P 约 2~4ms，避免 Parallel.For 在高并发时抢占线程池
            for (var y = 0; y < height; y++)
            {
                var row = basePtr + (long)y * rowBytes;
                for (var x = 0; x < width; x++)
                {
                    var offset = x * 4;
                    var b = row[offset];
                    var g = row[offset + 1];
                    var r = row[offset + 2];
                    var value = (byte)((int)(r * 0.3 + g * 0.59 + b * 0.11) < threshold ? 0 : 255);
                    row[offset] = value;
                    row[offset + 1] = value;
                    row[offset + 2] = value;
                    row[offset + 3] = 255;
                }
            }
        }

        return target;
    }

    /// <summary>
    ///     黑白二值化
    /// </summary>
    /// <remarks>先灰度化再按阈值替换为纯黑/纯白，输出不保留原图透明度</remarks>
    /// <param name="bitmap">位图</param>
    /// <param name="threshold">阈值，默认 180</param>
    /// <returns></returns>
    public static SKBitmap ToBinary(this SKBitmap bitmap, int threshold = 180)
    {
        if (bitmap == null)
            throw new FindxException("ParamError", "图片不能为空");

        bitmap.ToGray();

        var pixels = bitmap.Pixels;
        for (var i = 0; i < pixels.Length; i++)
        {
            var color = pixels[i];
            var gray = (int)(color.Red * 0.3 + color.Green * 0.59 + color.Blue * 0.11);
            pixels[i] = gray < threshold ? SKColors.Black : SKColors.White;
        }

        bitmap.Pixels = pixels;
        return bitmap;
    }

    /// <summary>
    ///     编码为字节数组
    /// </summary>
    /// <param name="bitmap">位图</param>
    /// <param name="format">编码格式</param>
    /// <param name="quality">质量，范围 1-100，仅对 JPEG/WEBP 生效</param>
    /// <returns></returns>
    public static byte[] EncodeToBytes(this SKBitmap bitmap, SKEncodedImageFormat format, int quality = SkiaImageFactory.DefaultQuality)
    {
        return SkiaImageFactory.Encode(bitmap, format, quality);
    }
}
