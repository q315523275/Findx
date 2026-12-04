using System;
using Findx.Exceptions;
using Findx.Imaging;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     图片变换（缩放、裁剪、旋转、翻转）
/// </summary>
internal static class SkiaTransform
{
    /// <summary>
    ///     创建位图
    /// </summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="background">背景色，为空则透明</param>
    /// <returns></returns>
    public static SKBitmap CreateBitmap(int width, int height, SKColor? background = null)
    {
        var info = new SKImageInfo(Math.Max(1, width), Math.Max(1, height), SKColorType.Bgra8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        bitmap.Erase(background ?? SKColors.Transparent);
        return bitmap;
    }

    /// <summary>
    ///     缩放
    /// </summary>
    /// <remarks>
    ///     各模式语义与 ImageSharp 保持一致（Findx.ImageSharp 中 <see cref="ImageResizeMode.None"/> 映射到 ImageSharp 的默认值 Crop）：
    ///     Stretch=拉伸到目标尺寸；Max=等比缩放且完整放入目标框；Min=等比缩放且填满目标框；Crop=等比缩放后居中裁剪到目标尺寸；
    ///     Pad=等比缩小后居中留透明边；BoxPad=等比缩小后居中留白底边。
    /// </remarks>
    /// <param name="source">源位图</param>
    /// <param name="width">目标宽度，0 表示按高度等比推算</param>
    /// <param name="height">目标高度，0 表示按宽度等比推算</param>
    /// <param name="mode">缩放模式</param>
    /// <returns>新的位图，调用方负责释放</returns>
    public static SKBitmap Resize(SKBitmap source, int width, int height, ImageResizeMode mode)
    {
        if (source == null)
            throw new FindxException("ParamError", "图片不能为空");

        if (width <= 0 && height <= 0)
            return source.Copy();

        var sw = source.Width;
        var sh = source.Height;
        var tw = width > 0 ? width : Math.Max(1, (int)Math.Round(sw * (double)height / sh));
        var th = height > 0 ? height : Math.Max(1, (int)Math.Round(sh * (double)width / sw));
        var draw = GetDrawSize(sw, sh, width, height, mode);

        switch (mode)
        {
            case ImageResizeMode.Stretch:
                return DrawScaled(source, tw, th, 0, 0, draw.Width, draw.Height);

            case ImageResizeMode.Max:
            case ImageResizeMode.Min:
                return DrawScaled(source, draw.Width, draw.Height, 0, 0, draw.Width, draw.Height);

            case ImageResizeMode.Crop:
            case ImageResizeMode.None:
            {
                //  等比放大到刚好覆盖目标框，再居中裁剪
                var offsetX = (tw - draw.Width) / 2;
                var offsetY = (th - draw.Height) / 2;
                return DrawScaled(source, tw, th, offsetX, offsetY, draw.Width, draw.Height);
            }

            case ImageResizeMode.Pad:
            case ImageResizeMode.BoxPad:
            {
                //  等比缩小到完整放入目标框，再居中留边（Pad 透明边，BoxPad 白底边）
                var offsetX = (tw - draw.Width) / 2;
                var offsetY = (th - draw.Height) / 2;
                return DrawScaled(source, tw, th, offsetX, offsetY, draw.Width, draw.Height, mode == ImageResizeMode.BoxPad ? SKColors.White : null);
            }

            default:
                throw new FindxException("Unsupported", $"图片缩放模式{mode}不支持");
        }
    }

    /// <summary>
    ///     将源图按指定模式直接绘制到画布的目标位置（一次采样完成缩放，不产生中间位图）
    /// </summary>
    /// <remarks>
    ///     Pad/BoxPad 需要独立画布承载留边，这里不支持，调用方应回退到 <see cref="Resize"/> 再合成。
    /// </remarks>
    /// <param name="canvas">目标画布</param>
    /// <param name="source">源位图</param>
    /// <param name="x">目标左上角 X</param>
    /// <param name="y">目标左上角 Y</param>
    /// <param name="width">目标宽度，0 表示按高度等比推算</param>
    /// <param name="height">目标高度，0 表示按宽度等比推算</param>
    /// <param name="mode">缩放模式</param>
    /// <param name="paint">绘制画笔（可为空）</param>
    public static void DrawResized(SKCanvas canvas, SKBitmap source, int x, int y, int width, int height, ImageResizeMode mode, SKPaint paint = null)
    {
        if (source == null)
            throw new FindxException("ParamError", "图片不能为空");

        if (mode is ImageResizeMode.Pad or ImageResizeMode.BoxPad)
            throw new FindxException("Unsupported", "DrawResized 不支持留边模式，请先 Resize 再合成");

        using var image = SKImage.FromBitmap(source);

        if (width <= 0 && height <= 0)
        {
            canvas.DrawImage(image, new SKRect(x, y, x + source.Width, y + source.Height), SkiaImageFactory.CopySampling, paint);
            return;
        }

        var sw = source.Width;
        var sh = source.Height;
        var tw = width > 0 ? width : Math.Max(1, (int)Math.Round(sw * (double)height / sh));
        var th = height > 0 ? height : Math.Max(1, (int)Math.Round(sh * (double)width / sw));
        var draw = GetDrawSize(sw, sh, width, height, mode);

        switch (mode)
        {
            case ImageResizeMode.Stretch:
                canvas.DrawImage(image, new SKRect(0, 0, sw, sh), new SKRect(x, y, x + tw, y + th), SkiaImageFactory.DefaultSampling, paint);
                return;

            case ImageResizeMode.Max:
            case ImageResizeMode.Min:
                canvas.DrawImage(image, new SKRect(0, 0, sw, sh), new SKRect(x, y, x + draw.Width, y + draw.Height), SkiaImageFactory.DefaultSampling, paint);
                return;

            case ImageResizeMode.Crop:
            case ImageResizeMode.None:
            {
                var offsetX = (tw - draw.Width) / 2;
                var offsetY = (th - draw.Height) / 2;
                var restore = canvas.Save();
                canvas.ClipRect(new SKRect(x, y, x + tw, y + th));
                canvas.DrawImage(image, new SKRect(0, 0, sw, sh), new SKRect(x + offsetX, y + offsetY, x + offsetX + draw.Width, y + offsetY + draw.Height), SkiaImageFactory.DefaultSampling, paint);
                canvas.RestoreToCount(restore);
                return;
            }

            default:
                throw new FindxException("Unsupported", $"图片缩放模式{mode}不支持");
        }
    }

    /// <summary>
    ///     计算源图在缩放结果中的实际绘制尺寸（不含留边、裁剪后的画布尺寸）
    /// </summary>
    /// <remarks>
    ///     与 <see cref="Resize"/> 使用同一套几何规则，供解码阶段判断"按目标尺寸预解码"的采样源大小。
    /// </remarks>
    /// <param name="sourceWidth">源图宽</param>
    /// <param name="sourceHeight">源图高</param>
    /// <param name="width">目标宽度，0 表示按高度等比推算</param>
    /// <param name="height">目标高度，0 表示按宽度等比推算</param>
    /// <param name="mode">缩放模式</param>
    /// <returns>源图被绘制的宽度与高度</returns>
    public static SKSizeI GetDrawSize(int sourceWidth, int sourceHeight, int width, int height, ImageResizeMode mode)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0)
            throw new FindxException("ParamError", "源图尺寸必须大于0");

        var tw = width > 0 ? width : Math.Max(1, (int)Math.Round(sourceWidth * (double)height / sourceHeight));
        var th = height > 0 ? height : Math.Max(1, (int)Math.Round(sourceHeight * (double)width / sourceWidth));
        var scaleW = (double)tw / sourceWidth;
        var scaleH = (double)th / sourceHeight;

        double scale;
        switch (mode)
        {
            case ImageResizeMode.Stretch:
                return new SKSizeI(tw, th);
            case ImageResizeMode.Max:
            case ImageResizeMode.Pad:
            case ImageResizeMode.BoxPad:
                //  完整放入目标框
                scale = Math.Min(scaleW, scaleH);
                break;
            case ImageResizeMode.Min:
            case ImageResizeMode.Crop:
            case ImageResizeMode.None:
                //  覆盖目标框（None 与 ImageSharp 默认值一致，等同 Crop）
                scale = Math.Max(scaleW, scaleH);
                break;
            default:
                throw new FindxException("Unsupported", $"图片缩放模式{mode}不支持");
        }

        return new SKSizeI(Math.Max(1, (int)Math.Round(sourceWidth * scale)), Math.Max(1, (int)Math.Round(sourceHeight * scale)));
    }

    /// <summary>
    ///     把源图绘制到指定尺寸的画布上
    /// </summary>
    /// <param name="source">源位图</param>
    /// <param name="canvasWidth">画布宽</param>
    /// <param name="canvasHeight">画布高</param>
    /// <param name="x">绘制起点X</param>
    /// <param name="y">绘制起点Y</param>
    /// <param name="width">绘制宽度</param>
    /// <param name="height">绘制高度</param>
    /// <param name="background">背景色</param>
    /// <returns>新的位图，调用方负责释放</returns>
    private static SKBitmap DrawScaled(SKBitmap source, int canvasWidth, int canvasHeight, int x, int y, int width, int height, SKColor? background = null)
    {
        var target = CreateBitmap(canvasWidth, canvasHeight, background);
        using var image = SKImage.FromBitmap(source);
        using var canvas = new SKCanvas(target);
        canvas.DrawImage(image, new SKRect(x, y, x + width, y + height), SkiaImageFactory.DefaultSampling);
        return target;
    }

    /// <summary>
    ///     指定区域裁剪
    /// </summary>
    /// <param name="source">源位图</param>
    /// <param name="x">X坐标</param>
    /// <param name="y">Y坐标</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <returns>新的位图，调用方负责释放</returns>
    public static SKBitmap Crop(SKBitmap source, int x, int y, int width, int height)
    {
        if (source == null)
            throw new FindxException("ParamError", "图片不能为空");
        if (width <= 0 || height <= 0)
            throw new FindxException("ParamError", "裁剪宽度与高度必须大于0");

        //  超出边界部分自动裁剪掉
        var left = Math.Max(0, x);
        var top = Math.Max(0, y);
        var right = Math.Min(source.Width, x + width);
        var bottom = Math.Min(source.Height, y + height);

        if (right <= left || bottom <= top)
            throw new FindxException("Unsupported", "裁剪区域超出图片范围");

        var target = CreateBitmap(right - left, bottom - top);
        using var image = SKImage.FromBitmap(source);
        using var canvas = new SKCanvas(target);
        canvas.DrawImage(image, new SKRect(left, top, right, bottom), new SKRect(0, 0, right - left, bottom - top), SkiaImageFactory.CopySampling);

        return target;
    }

    /// <summary>
    ///     旋转（画布自动扩展以完整容纳旋转后的图像）
    /// </summary>
    /// <param name="source">源位图</param>
    /// <param name="degrees">旋转角度（顺时针为正）</param>
    /// <returns>新的位图，调用方负责释放</returns>
    public static SKBitmap Rotate(SKBitmap source, float degrees)
    {
        if (source == null)
            throw new FindxException("ParamError", "图片不能为空");
        if (Math.Abs(degrees % 360) < 0.001f)
            return source.Copy();

        var radians = degrees * Math.PI / 180;
        var cos = Math.Abs(Math.Cos(radians));
        var sin = Math.Abs(Math.Sin(radians));
        var width = (int)Math.Ceiling(source.Width * cos + source.Height * sin);
        var height = (int)Math.Ceiling(source.Width * sin + source.Height * cos);

        var target = CreateBitmap(width, height);
        using var image = SKImage.FromBitmap(source);
        using var canvas = new SKCanvas(target);
        canvas.Translate(width / 2f, height / 2f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        canvas.DrawImage(image, 0, 0, SkiaImageFactory.CopySampling);

        return target;
    }

    /// <summary>
    ///     翻转
    /// </summary>
    /// <param name="source">源位图</param>
    /// <param name="flipMode">翻转方式</param>
    /// <returns>新的位图，调用方负责释放</returns>
    public static SKBitmap Flip(SKBitmap source, ImageFlipMode flipMode)
    {
        if (source == null)
            throw new FindxException("ParamError", "图片不能为空");

        //  先校验模式再分配位图，避免非法枚举值抛出时留下未释放的原生位图
        if (flipMode is not (ImageFlipMode.Horizontal or ImageFlipMode.Vertical))
            throw new FindxException("Unsupported", $"图片翻转模式{flipMode}不支持");

        var target = CreateBitmap(source.Width, source.Height);
        using var image = SKImage.FromBitmap(source);
        using var canvas = new SKCanvas(target);

        if (flipMode == ImageFlipMode.Horizontal)
        {
            canvas.Translate(source.Width, 0);
            canvas.Scale(-1, 1);
        }
        else
        {
            canvas.Translate(0, source.Height);
            canvas.Scale(1, -1);
        }

        canvas.DrawImage(image, 0, 0, SkiaImageFactory.CopySampling);
        return target;
    }
}
