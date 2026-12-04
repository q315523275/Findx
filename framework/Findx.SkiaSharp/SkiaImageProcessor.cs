
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Findx.Exceptions;
using Findx.Imaging;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     图片处理器（SkiaSharp 实现）
/// </summary>
public sealed class SkiaImageProcessor : IImageProcessor
{
    /// <summary>
    ///     遮罩底衬的额外留白，避免字形墨迹超出字宽导致文字压边
    /// </summary>
    private const int OverlayPadding = 2;

    private readonly ISkTypefaceProvider _typefaceProvider;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="typefaceProvider"></param>
    public SkiaImageProcessor(ISkTypefaceProvider typefaceProvider)
    {
        _typefaceProvider = typefaceProvider;
    }

    #region 尺寸调整

    /// <summary>
    ///     尺寸缩放
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="imageResizeDto">缩放参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> ResizeAsync(byte[] imageByte, ImageResizeDto imageResizeDto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (imageResizeDto == null)
            throw new FindxException("ParamError", "缩放参数不能为空");

        //  先只读图头拿尺寸与格式，再按目标尺寸解码，避免大图先解全尺寸再重采样
        SkiaImageFactory.ReadInfo(imageByte, out var width, out var height, out var format);

        if (!SkiaImageFactory.CanResize(SkiaImageFactory.GetMimeType(format)))
            throw new FindxException("Unsupported", "图片格式不支持");

        //  原图不大于目标尺寸时不缩放：把小图"放大"再重编码只会白烧 CPU，还会把文件撑大
        if (CanSkipResize(width, height, imageResizeDto))
            return Task.FromResult(imageByte);

        EnsureResizeMode(imageResizeDto.Mode);

        var drawSize = SkiaTransform.GetDrawSize(width, height, imageResizeDto.Width, imageResizeDto.Height, imageResizeDto.Mode);
        using var source = SkiaImageFactory.LoadScaled(imageByte, drawSize.Width, drawSize.Height);
        using var bitmap = SkiaTransform.Resize(source.Bitmap, imageResizeDto.Width, imageResizeDto.Height, imageResizeDto.Mode);
        return Task.FromResult(SkiaImageFactory.Encode(bitmap, source.Format));
    }

    /// <summary>
    ///     尺寸调整
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="imageResizeDto">缩放参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> ResizeAsync(Stream imageStream, ImageResizeDto imageResizeDto, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await ResizeAsync(bytes, imageResizeDto, cancellationToken);
        return new MemoryStream(result, false);
    }

    /// <summary>
    ///     目标尺寸不小于原图时无需缩放（仅对等比/限制类模式生效，裁剪与填充类模式仍需执行）
    /// </summary>
    /// <param name="width">原图宽</param>
    /// <param name="height">原图高</param>
    /// <param name="imageResizeDto">缩放参数</param>
    /// <returns></returns>
    private static bool CanSkipResize(int width, int height, ImageResizeDto imageResizeDto)
    {
        if (imageResizeDto.Mode is not (ImageResizeMode.None or ImageResizeMode.Stretch or ImageResizeMode.Min or ImageResizeMode.Max))
            return false;

        var widthOk = imageResizeDto.Width <= 0 || width <= imageResizeDto.Width;
        var heightOk = imageResizeDto.Height <= 0 || height <= imageResizeDto.Height;
        return widthOk && heightOk;
    }

    /// <summary>
    ///     校验缩放模式（Default 等未定义模式不支持，与 Findx.ImageSharp 行为一致）
    /// </summary>
    /// <param name="mode"></param>
    private static void EnsureResizeMode(ImageResizeMode mode)
    {
        switch (mode)
        {
            case ImageResizeMode.None:
            case ImageResizeMode.Stretch:
            case ImageResizeMode.BoxPad:
            case ImageResizeMode.Min:
            case ImageResizeMode.Max:
            case ImageResizeMode.Crop:
            case ImageResizeMode.Pad:
                return;
            default:
                throw new FindxException("Unsupported", $"图片缩放模式{mode}不支持");
        }
    }

    #endregion

    #region 指定区域裁剪

    /// <summary>
    ///     指定区域裁剪
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="imageCropDto">裁剪参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> CropAsync(byte[] imageByte, ImageCropDto imageCropDto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (imageCropDto == null)
            throw new FindxException("ParamError", "裁剪参数不能为空");

        using var source = SkiaImageFactory.Load(imageByte);

        if (!SkiaImageFactory.CanResize(SkiaImageFactory.GetMimeType(source.Format)))
            throw new FindxException("Unsupported", "图片格式不支持裁剪");

        using var bitmap = SkiaTransform.Crop(source.Bitmap, imageCropDto.X, imageCropDto.Y, imageCropDto.Width, imageCropDto.Height);
        return Task.FromResult(SkiaImageFactory.Encode(bitmap, source.Format));
    }

    /// <summary>
    ///     指定区域裁剪
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="imageCropDto">裁剪参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> CropAsync(Stream imageStream, ImageCropDto imageCropDto, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await CropAsync(bytes, imageCropDto, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 图片压缩

    /// <summary>
    ///     图片压缩
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="quality">压缩比率：范围 (0~100] 的数字</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> CompressAsync(byte[] imageByte, int quality = 75, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = SkiaImageFactory.Load(imageByte);
        var mimeType = SkiaImageFactory.GetMimeType(source.Format);

        if (!SkiaImageFactory.CanCompress(mimeType))
            throw new FindxException("Unsupported", "图片格式不支持压缩");

        EnsureQuality(mimeType, quality);

        //  PNG 忽略 quality，统一走最高压缩级别
        var bytes = SkiaImageFactory.Encode(source.Bitmap, source.Format, quality, source.Format == SKEncodedImageFormat.Png);
        return Task.FromResult(bytes);
    }

    /// <summary>
    ///     图片压缩
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="quality">压缩比率：范围 (0~100] 的数字</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> CompressAsync(Stream imageStream, int quality = 75, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await CompressAsync(bytes, quality, cancellationToken);
        return new MemoryStream(result, false);
    }

    /// <summary>
    ///     校验压缩比率（PNG 不使用该参数，与 Findx.ImageSharp 保持一致不做校验）
    /// </summary>
    /// <param name="mimeType"></param>
    /// <param name="quality"></param>
    private static void EnsureQuality(string mimeType, int quality)
    {
        if (mimeType == Findx.Utilities.MimeTypeUtility.Image.Png)
            return;

        if (quality is < 1 or > 100)
            throw new FindxException("ParamError", "压缩比率必须是 1-100 之间的数字");
    }

    #endregion

    #region 图片灰化

    /// <summary>
    ///     图片灰色化
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> GrayAsync(byte[] imageByte, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = SkiaImageFactory.Load(imageByte);

        if (!SkiaImageFactory.CanResize(SkiaImageFactory.GetMimeType(source.Format)))
            throw new FindxException("Unsupported", "图片格式不支持灰色化");

        using var grayed = SkiaBitmapExtensions.ToGrayCopy(source.Bitmap);
        return Task.FromResult(SkiaImageFactory.Encode(grayed, source.Format));
    }

    /// <summary>
    ///     图片灰色化
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> GrayAsync(Stream imageStream, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await GrayAsync(bytes, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 黑白二值化处理

    /// <summary>
    ///     图片二值化
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="threshold">阀值</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> BinaryAsync(byte[] imageByte, int threshold = 180, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = SkiaImageFactory.Load(imageByte);

        if (!SkiaImageFactory.CanResize(SkiaImageFactory.GetMimeType(source.Format)))
            throw new FindxException("Unsupported", "图片格式不支持二值化");

        using var binary = SkiaBitmapExtensions.ToBinaryCopy(source.Bitmap, threshold);
        return Task.FromResult(SkiaImageFactory.Encode(binary, source.Format));
    }

    /// <summary>
    ///     图片二值化
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="threshold">阀值</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> BinaryAsync(Stream imageStream, int threshold = 180, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await BinaryAsync(bytes, threshold, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 旋转

    /// <summary>
    ///     图片旋转
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="degrees">旋转角度（顺时针为正）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> RotateAsync(byte[] imageByte, float degrees, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = SkiaImageFactory.Load(imageByte);

        if (!SkiaImageFactory.CanResize(SkiaImageFactory.GetMimeType(source.Format)))
            throw new FindxException("Unsupported", "图片格式不支持旋转");

        using var bitmap = SkiaTransform.Rotate(source.Bitmap, degrees);
        return Task.FromResult(SkiaImageFactory.Encode(bitmap, source.Format));
    }

    /// <summary>
    ///     图片旋转
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="degrees">旋转角度（顺时针为正）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> RotateAsync(Stream imageStream, float degrees, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await RotateAsync(bytes, degrees, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 翻转

    /// <summary>
    ///     图片翻转
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="imageFlipMode">翻转方式</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> FlipAsync(byte[] imageByte, ImageFlipMode imageFlipMode, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = SkiaImageFactory.Load(imageByte);

        if (!SkiaImageFactory.CanResize(SkiaImageFactory.GetMimeType(source.Format)))
            throw new FindxException("Unsupported", "图片格式不支持翻转");

        using var bitmap = SkiaTransform.Flip(source.Bitmap, imageFlipMode);
        return Task.FromResult(SkiaImageFactory.Encode(bitmap, source.Format));
    }

    /// <summary>
    ///     图片翻转
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="imageFlipMode">翻转方式</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> FlipAsync(Stream imageStream, ImageFlipMode imageFlipMode, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await FlipAsync(bytes, imageFlipMode, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 合并图片

    /// <summary>
    ///     合并图片
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="mergeImageByte">合并图片字节数组</param>
    /// <param name="mergeImageDto">合并图片参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> MergeImageAsync(byte[] imageByte, byte[] mergeImageByte, MergeImageDto mergeImageDto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (mergeImageDto == null)
            throw new FindxException("ParamError", "合并图片参数不能为空");

        using var mergeImage = SkiaImageFactory.Load(mergeImageByte);

        SKBitmap mergeBitmap = mergeImage.Bitmap;
        var needDispose = false;
        try
        {
            var mode = mergeImageDto.ResizeMode;
            var needResize = mergeImageDto.Width > 0 || mergeImageDto.Height > 0;
            var directDraw = false;
            if (needResize)
            {
                if (!SkiaImageFactory.CanResize(SkiaImageFactory.GetMimeType(mergeImage.Format)))
                    throw new FindxException("Unsupported", "图片格式不支持缩放");

                EnsureResizeMode(mode);

                //  一次性调用场景下不预缩放：除留边模式外直接按目标尺寸采样绘制，省掉一张中间位图
                directDraw = mode is not (ImageResizeMode.Pad or ImageResizeMode.BoxPad);
                if (!directDraw)
                {
                    mergeBitmap = SkiaTransform.Resize(mergeImage.Bitmap, mergeImageDto.Width, mergeImageDto.Height, mode);
                    needDispose = true;
                }
            }

            using var source = SkiaImageFactory.Load(imageByte);
            using var bitmap = SkiaTransform.CreateBitmap(source.Width, source.Height);
            using (var canvas = new SKCanvas(bitmap))
            using (var baseImage = SKImage.FromBitmap(source.Bitmap))
            using (var overlayImage = SKImage.FromBitmap(mergeBitmap))
            using (var paint = new SKPaint { Color = SKColors.White.WithAlpha(ToAlpha(mergeImageDto.Opacity)), IsAntialias = true })
            {
                canvas.DrawImage(baseImage, new SKRect(0, 0, source.Width, source.Height), SkiaImageFactory.CopySampling);
                if (directDraw)
                    SkiaTransform.DrawResized(canvas, mergeBitmap, mergeImageDto.X, mergeImageDto.Y, mergeImageDto.Width, mergeImageDto.Height, mode, paint);
                else
                    canvas.DrawImage(overlayImage, new SKRect(mergeImageDto.X, mergeImageDto.Y, mergeImageDto.X + mergeBitmap.Width, mergeImageDto.Y + mergeBitmap.Height), SkiaImageFactory.CopySampling, paint);
            }

            return Task.FromResult(SkiaImageFactory.Encode(bitmap, source.Format));
        }
        finally
        {
            if (needDispose) mergeBitmap.Dispose();
        }
    }

    /// <summary>
    ///     合并图片
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="mergeImageStream">合并图片数据流</param>
    /// <param name="mergeImageDto">合并图片参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> MergeImageAsync(Stream imageStream, Stream mergeImageStream, MergeImageDto mergeImageDto, CancellationToken cancellationToken = default)
    {
        var imageBytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var mergeImageBytes = await SkiaImageFactory.ReadAllBytesAsync(mergeImageStream, cancellationToken);
        var result = await MergeImageAsync(imageBytes, mergeImageBytes, mergeImageDto, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 绘制多行文本

    /// <summary>
    ///     绘制多行文本
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="text">文本内容</param>
    /// <param name="drawTextDto">文本参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> DrawTextAsync(byte[] imageByte, string text, DrawTextDto drawTextDto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (drawTextDto == null)
            throw new FindxException("ParamError", "文本参数不能为空");

        using var source = SkiaImageFactory.Load(imageByte);

        var typeface = SkiaTextRenderer.ResolveTypeface(_typefaceProvider, drawTextDto.FontFamily, drawTextDto.FontFamilyPath, drawTextDto.FontStyle, text);
        using var font = SkiaTextRenderer.CreateFont(typeface, drawTextDto.FontSize);
        using var paint = SkiaTextRenderer.CreatePaint(drawTextDto, typeface);

        var lines = SkiaTextRenderer.Layout(font, text, drawTextDto.WrappingLength);
        var textWidth = SkiaTextRenderer.MeasureWidth(font, lines);
        var textHeight = SkiaTextRenderer.MeasureHeight(font, lines.Count, drawTextDto.LineSpacing);
        var italic = SkiaTextRenderer.NeedSynthesizeItalic(typeface, drawTextDto.FontStyle);

        using var bitmap = DrawOnCopy(source, (canvas, image) =>
        {
            if (drawTextDto.UseOverlay)
            {
                var overlayWidth = textWidth + drawTextDto.X * 2 + OverlayPadding;
                var overlayHeight = textHeight + drawTextDto.Y * 2 + OverlayPadding;

                using var overlayPaint = new SKPaint
                {
                    Color = SkiaTextRenderer.ParseColor(drawTextDto.OverlayColor, "#000000").WithAlpha(ToAlpha(drawTextDto.OverlayOpacity)),
                    IsAntialias = true
                };
                canvas.DrawRect(drawTextDto.OverlayX, drawTextDto.OverlayY, overlayWidth, overlayHeight, overlayPaint);

                SkiaTextRenderer.DrawLines(canvas, lines, font, paint, drawTextDto.OverlayX + drawTextDto.X, drawTextDto.OverlayY + drawTextDto.Y, drawTextDto.LineSpacing, italic);
            }
            else
            {
                SkiaTextRenderer.DrawLines(canvas, lines, font, paint, drawTextDto.X, drawTextDto.Y, drawTextDto.LineSpacing, italic);
            }
        });

        return Task.FromResult(SkiaImageFactory.Encode(bitmap, source.Format));
    }

    /// <summary>
    ///     绘制多行文本
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="text">文本内容</param>
    /// <param name="drawTextDto">文本参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> DrawTextAsync(Stream imageStream, string text, DrawTextDto drawTextDto, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await DrawTextAsync(bytes, text, drawTextDto, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 图片水印

    /// <summary>
    ///     图片水印
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="watermarkImageByte">水印图片字节数组</param>
    /// <param name="location">水印位置：0=不使用 1=左上 2=中上 3=右上 4=中左 5=中中 6=中右 7=下左 8=下中 9=下右</param>
    /// <param name="opacity">水印透明度：[0.0, 1.0]</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> ImageWatermarkAsync(byte[] imageByte, byte[] watermarkImageByte, int location, float opacity, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var source = SkiaImageFactory.Load(imageByte);
        using var watermark = SkiaImageFactory.Load(watermarkImageByte);

        var point = GetWatermarkPoint(location, source.Width, source.Height, watermark.Width, watermark.Height);

        using var bitmap = DrawOnCopy(source, (canvas, image) =>
        {
            using var watermarkImage = SKImage.FromBitmap(watermark.Bitmap);
            using var paint = new SKPaint { Color = SKColors.White.WithAlpha(ToAlpha(opacity)), IsAntialias = true };
            canvas.DrawImage(watermarkImage, new SKRect(point.X, point.Y, point.X + watermark.Width, point.Y + watermark.Height), SkiaImageFactory.CopySampling, paint);
        });

        return Task.FromResult(SkiaImageFactory.Encode(bitmap, source.Format));
    }

    /// <summary>
    ///     图片水印
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="watermarkImageStream">水印图片数据流</param>
    /// <param name="location">水印位置：0=不使用 1=左上 2=中上 3=右上 4=中左 5=中中 6=中右 7=下左 8=下中 9=下右</param>
    /// <param name="opacity">水印透明度：[0.0, 1.0]</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> ImageWatermarkAsync(Stream imageStream, Stream watermarkImageStream, int location, float opacity, CancellationToken cancellationToken = default)
    {
        var imageBytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var watermarkBytes = await SkiaImageFactory.ReadAllBytesAsync(watermarkImageStream, cancellationToken);
        var result = await ImageWatermarkAsync(imageBytes, watermarkBytes, location, opacity, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 文字水印

    /// <summary>
    ///     文字水印
    /// </summary>
    /// <param name="imageByte">图片字节数组</param>
    /// <param name="text">水印文字</param>
    /// <param name="location">水印位置：0=不使用 1=左上 2=中上 3=右上 4=中左 5=中中 6=中右 7=下左 8=下中 9=下右</param>
    /// <param name="drawTextDto">文本参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<byte[]> LetterWatermarkAsync(byte[] imageByte, string text, int location, DrawTextDto drawTextDto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (drawTextDto == null)
            throw new FindxException("ParamError", "文本参数不能为空");

        using var source = SkiaImageFactory.Load(imageByte);

        var typeface = SkiaTextRenderer.ResolveTypeface(_typefaceProvider, drawTextDto.FontFamily, drawTextDto.FontFamilyPath, drawTextDto.FontStyle, text);
        using var font = SkiaTextRenderer.CreateFont(typeface, drawTextDto.FontSize);
        using var paint = SkiaTextRenderer.CreatePaint(drawTextDto, typeface);

        var lines = SkiaTextRenderer.Layout(font, text, drawTextDto.WrappingLength);
        var textWidth = SkiaTextRenderer.MeasureWidth(font, lines);
        var textHeight = SkiaTextRenderer.MeasureHeight(font, lines.Count, drawTextDto.LineSpacing);
        var italic = SkiaTextRenderer.NeedSynthesizeItalic(typeface, drawTextDto.FontStyle);

        using var bitmap = DrawOnCopy(source, (canvas, image) =>
        {
            if (drawTextDto.UseOverlay)
            {
                var overlayWidth = textWidth + drawTextDto.X * 2 + OverlayPadding;
                var overlayHeight = textHeight + drawTextDto.Y * 2 + OverlayPadding;
                var point = GetWatermarkPoint(location, source.Width, source.Height, (int)overlayWidth, (int)overlayHeight);

                using var overlayPaint = new SKPaint
                {
                    Color = SkiaTextRenderer.ParseColor(drawTextDto.OverlayColor, "#000000").WithAlpha(ToAlpha(drawTextDto.OverlayOpacity)),
                    IsAntialias = true
                };
                canvas.DrawRect(point.X, point.Y, overlayWidth, overlayHeight, overlayPaint);

                SkiaTextRenderer.DrawLines(canvas, lines, font, paint, point.X + drawTextDto.X, point.Y + drawTextDto.Y, drawTextDto.LineSpacing, italic);
            }
            else
            {
                var point = GetWatermarkPoint(location, source.Width, source.Height, (int)textWidth, (int)textHeight);
                SkiaTextRenderer.DrawLines(canvas, lines, font, paint, point.X, point.Y, drawTextDto.LineSpacing, italic);
            }
        });

        return Task.FromResult(SkiaImageFactory.Encode(bitmap, source.Format));
    }

    /// <summary>
    ///     文字水印
    /// </summary>
    /// <param name="imageStream">图片数据流</param>
    /// <param name="text">水印文字</param>
    /// <param name="location">水印位置：0=不使用 1=左上 2=中上 3=右上 4=中左 5=中中 6=中右 7=下左 8=下中 9=下右</param>
    /// <param name="drawTextDto">文本参数</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> LetterWatermarkAsync(Stream imageStream, string text, int location, DrawTextDto drawTextDto, CancellationToken cancellationToken = default)
    {
        var bytes = await SkiaImageFactory.ReadAllBytesAsync(imageStream, cancellationToken);
        var result = await LetterWatermarkAsync(bytes, text, location, drawTextDto, cancellationToken);
        return new MemoryStream(result, false);
    }

    #endregion

    #region 内部方法

    /// <summary>
    ///     在原图副本上执行绘制，返回新位图
    /// </summary>
    /// <param name="source">源图片</param>
    /// <param name="draw">绘制动作</param>
    /// <returns>新的位图，调用方负责释放</returns>
    private static SKBitmap DrawOnCopy(SkiaImage source, Action<SKCanvas, SKImage> draw)
    {
        var bitmap = SkiaTransform.CreateBitmap(source.Width, source.Height);
        try
        {
            using var image = SKImage.FromBitmap(source.Bitmap);
            using var canvas = new SKCanvas(bitmap);
            canvas.DrawImage(image, new SKRect(0, 0, source.Width, source.Height), SkiaImageFactory.CopySampling);
            draw(canvas, image);
            return bitmap;
        }
        catch
        {
            //  绘制回调抛出时不能把已分配的原生位图漏掉
            bitmap.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     获取水印位置
    /// </summary>
    /// <param name="location">0=不使用 1=左上 2=中上 3=右上 4=中左 5=中中 6=中右 7=下左 8=下中 9=下右</param>
    /// <param name="originWidth">原图宽</param>
    /// <param name="originHeight">原图高</param>
    /// <param name="watermarkWidth">水印宽</param>
    /// <param name="watermarkHeight">水印高</param>
    /// <returns></returns>
    private static SKPointI GetWatermarkPoint(int location, int originWidth, int originHeight, int watermarkWidth, int watermarkHeight)
    {
        var point = new SKPointI();
        switch (location)
        {
            case 1:
                point.X = (int)(originWidth * 0.01f);
                point.Y = (int)(originHeight * 0.01f);
                break;
            case 2:
                point.X = (originWidth - watermarkWidth) / 2;
                point.Y = (int)(originHeight * 0.01f);
                break;
            case 3:
                point.X = (int)(originWidth * 0.99f - watermarkWidth);
                point.Y = (int)(originHeight * 0.01f);
                break;
            case 4:
                point.X = (int)(originWidth * 0.01f);
                point.Y = (originHeight - watermarkHeight) / 2;
                break;
            case 5:
                point.X = (originWidth - watermarkWidth) / 2;
                point.Y = (originHeight - watermarkHeight) / 2;
                break;
            case 6:
                point.X = (int)(originWidth * 0.99f - watermarkWidth);
                point.Y = (originHeight - watermarkHeight) / 2;
                break;
            case 7:
                point.X = (int)(originWidth * 0.01f);
                point.Y = (int)(originHeight * 0.99f - watermarkHeight);
                break;
            case 8:
                point.X = (originWidth - watermarkWidth) / 2;
                point.Y = (int)(originHeight * 0.99f - watermarkHeight);
                break;
            case 9:
                point.X = (int)(originWidth * 0.99f - watermarkWidth);
                point.Y = (int)(originHeight * 0.99f - watermarkHeight);
                break;
            default:
                point.X = 0;
                point.Y = 0;
                break;
        }

        return point;
    }

    /// <summary>
    ///     透明度转 Alpha 通道值
    /// </summary>
    /// <param name="opacity">透明度 [0.0, 1.0]</param>
    /// <returns></returns>
    private static byte ToAlpha(float opacity)
    {
        var value = opacity switch
        {
            < 0f => 0f,
            > 1f => 1f,
            _ => opacity
        };
        return (byte)Math.Round(value * 255);
    }

    #endregion
}
