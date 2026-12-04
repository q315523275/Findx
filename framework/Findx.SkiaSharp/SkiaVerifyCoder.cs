
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Findx.Exceptions;
using Findx.Extensions;
using Findx.Imaging;
using Findx.Utilities;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     验证码实现（SkiaSharp 实现）
/// </summary>
public class SkiaVerifyCoder : IVerifyCoder
{
    private static readonly string[] ColorHexArr = { "#0087FF", "#339933", "#FF6666", "#FF9900", "#996600", "#996699", "#339999", "#6666FF", "#0066CC", "#CC3333", "#0099CC", "#003366" };

    private static readonly string[] LightColorHexArr = { "#FFFACD", "#FDF5E6", "#F0FFFF", "#BBFFFF", "#FAFAD2", "#FFE4E1", "#DCDCDC", "#F0E68C" };

    /// <summary>
    ///     干扰线数量
    /// </summary>
    private const int NoiseLineCount = 10;

    private readonly List<SKTypeface> _typefaces = new();

    private readonly ISkTypefaceProvider _typefaceProvider;

    private readonly object _syncRoot = new();

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="typefaceProvider"></param>
    public SkiaVerifyCoder(ISkTypefaceProvider typefaceProvider)
    {
        _typefaceProvider = typefaceProvider;
        InitFonts();
    }

    /// <inheritdoc />
    public Task<byte[]> CreateImageAsync(string text, int width = 120, int height = 50, int fontSize = 32)
    {
        return Task.FromResult(CreateImage(text, width, height, fontSize));
    }

    /// <inheritdoc />
    public Task<Stream> CreateImageStreamAsync(string text, int width = 120, int height = 50, int fontSize = 32)
    {
        return Task.FromResult<Stream>(new MemoryStream(CreateImage(text, width, height, fontSize), false));
    }

    /// <inheritdoc />
    public Task SetFontAsync(string fontFamilyPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var typeface = _typefaceProvider.Create(fontFamilyPath);
        AddTypeface(typeface);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SetFontAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var typeface = _typefaceProvider.Create(stream);
        AddTypeface(typeface);
        return Task.CompletedTask;
    }

    /// <summary>
    ///     获取验证码字符串
    /// </summary>
    /// <param name="length">长度</param>
    /// <param name="codeType">类型</param>
    /// <returns></returns>
    public string GetCode(int length, VerifyCodeType codeType)
    {
        if (length <= 0)
            throw new FindxException("ParamError", "验证码长度必须大于0");

        switch (codeType)
        {
            case VerifyCodeType.Number:
                return GetRandomNums(length);
            default:
                return GetRandomNumsAndLetters(length);
        }
    }

    /// <summary>
    ///     绘制验证码图片
    /// </summary>
    /// <param name="text">验证码文本</param>
    /// <param name="width">图片宽度</param>
    /// <param name="height">图片高度</param>
    /// <param name="fontSize">字号</param>
    /// <returns>PNG 字节数据</returns>
    private byte[] CreateImage(string text, int width, int height, int fontSize)
    {
        if (text.IsNullOrWhiteSpace())
            throw new FindxException("ParamError", "验证码文本不能为空");

        using var bitmap = SkiaTransform.CreateBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            DrawBackground(canvas, width, height);
            DrawChars(canvas, width, height, text, fontSize);
        }

        return SkiaImageFactory.Encode(bitmap, SKEncodedImageFormat.Png);
    }

    /// <summary>
    ///     绘制背景色与中心渐变（普通集成 OCR 无法直接识别）
    /// </summary>
    /// <param name="canvas">画布</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    private static void DrawBackground(SKCanvas canvas, int width, int height)
    {
        canvas.Clear(SKColor.Parse(LightColorHexArr[RandomUtility.RandomInt(0, LightColorHexArr.Length)]));

        var glowColor = SKColor.Parse(LightColorHexArr[RandomUtility.RandomInt(0, LightColorHexArr.Length)]);
        using var shader = SKShader.CreateRadialGradient(
            new SKPoint(width / 2f, height / 2f),
            Math.Max(width, height) * 0.75f,
            new[] { glowColor.WithAlpha(255), glowColor.WithAlpha(0) },
            null,
            SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawRect(0, 0, width, height, paint);
    }

    /// <summary>
    ///     逐字符独立绘制：随机字体、字号、颜色、倾斜角度，并叠加干扰线
    /// </summary>
    /// <param name="canvas">画布</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="text">验证码文本</param>
    /// <param name="fontSize">字号</param>
    private void DrawChars(SKCanvas canvas, int width, int height, string text, int fontSize)
    {
        var typefaces = GetTypefaces();
        if (typefaces.Count == 0)
            throw new FindxException("NotFound", "绘制验证码字体文件加载失败");

        var cellWidth = width / (float)text.Length;
        var cellSize = Math.Min(cellWidth, height);
        var fontSizeMin = Math.Max(1, (int)(fontSize * 0.9));
        var fontSizeMax = Math.Max(fontSizeMin + 1, (int)(fontSize * 1.1));

        for (var index = 0; index < text.Length; index++)
        {
            var typeface = typefaces[RandomUtility.RandomInt(0, typefaces.Count)];
            var randomFontSize = RandomUtility.RandomInt(fontSizeMin, fontSizeMax);
            var color = SKColor.Parse(ColorHexArr[RandomUtility.RandomInt(0, ColorHexArr.Length)]);

            using var font = SkiaTextRenderer.CreateFont(typeface, randomFontSize);
            using var paint = new SKPaint { Color = color, IsAntialias = true };

            using var cell = SkiaTransform.CreateBitmap((int)cellSize, height);
            using (var cellCanvas = new SKCanvas(cell))
            {
                cellCanvas.Clear(SKColors.Transparent);

                //  文字尺寸、位置：单字符水平垂直居中
                var charText = text[index].ToString();
                var charWidth = SkiaTextRenderer.Measure(font, charText);
                var metrics = font.Metrics;
                var lineHeight = metrics.Descent - metrics.Ascent;
                var offsetLeft = (cell.Width - charWidth) / 2f;
                var background = (cell.Height - lineHeight) / 2f - metrics.Ascent;
                cellCanvas.DrawText(charText, offsetLeft, background, SKTextAlign.Left, font, paint);

                //  叠加随机干扰线
                DrawNoiseLines(cellCanvas, cell.Width, cell.Height, color);

                //  随机倾斜（旋转后裁剪到原高度，与 Findx.ImageSharp 的处理一致）
                using var rotated = SkiaTransform.Rotate(cell, RandomUtility.RandomInt(-15, 15));
                using var cropped = SkiaTransform.Crop(rotated, 0, 0, rotated.Width, Math.Min(rotated.Height, height));
                using var rotatedImage = SKImage.FromBitmap(cropped);
                canvas.DrawImage(rotatedImage, new SKRect(index * cellWidth, 0, index * cellWidth + cropped.Width, cropped.Height), SkiaImageFactory.DefaultSampling);
            }
        }
    }

    /// <summary>
    ///     画杂线
    /// </summary>
    /// <param name="canvas">画布</param>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="color">线条颜色</param>
    private static void DrawNoiseLines(SKCanvas canvas, int width, int height, SKColor color)
    {
        var points = new List<SKPoint> { new(0, 0) };
        for (var i = 0; i < NoiseLineCount; i++)
            GetRandomPoint(width, height, 9, points);
        points.Add(new SKPoint(width, height));

        using var paint = new SKPaint { Color = color, StrokeWidth = 1, IsAntialias = true, Style = SKPaintStyle.Stroke };
        canvas.DrawPoints(SKPointMode.Polygon, points.ToArray(), paint);
    }

    /// <summary>
    ///     散随机点（保证与已有点的最小间距）
    /// </summary>
    /// <param name="width">宽度</param>
    /// <param name="height">高度</param>
    /// <param name="minDistance">最小间距</param>
    /// <param name="points">已有点集合</param>
    private static void GetRandomPoint(int width, int height, double minDistance, List<SKPoint> points)
    {
        var random = new Random();
        var newPoint = new SKPoint();
        var retryTimes = 10;

        do
        {
            newPoint = new SKPoint(random.Next(0, width), random.Next(0, height));
            var tooClose = false;
            foreach (var point in points)
            {
                var distance = Math.Sqrt(Math.Pow(point.X - newPoint.X, 2) + Math.Pow(point.Y - newPoint.Y, 2));
                if (distance < minDistance)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
            {
                points.Add(newPoint);
                break;
            }
        } while (retryTimes-- > 0);

        if (retryTimes <= 0)
            points.Add(newPoint);
    }

    /// <summary>
    ///     追加字体（同族同样式只保留一份，避免反复 SetFontAsync 让字体池无限增长）
    /// </summary>
    /// <param name="typeface"></param>
    private void AddTypeface(SKTypeface typeface)
    {
        lock (_syncRoot)
        {
            if (_typefaces.Any(t => t.FamilyName == typeface.FamilyName && t.FontStyle == typeface.FontStyle))
                return;

            _typefaces.Add(typeface);
        }
    }

    /// <summary>
    ///     获取字体池快照
    /// </summary>
    /// <returns></returns>
    private List<SKTypeface> GetTypefaces()
    {
        lock (_syncRoot)
        {
            return new List<SKTypeface>(_typefaces);
        }
    }

    /// <summary>
    ///     初始化字体池（内嵌资源，与操作系统字体无关）
    /// </summary>
    private void InitFonts()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var names = assembly.GetManifestResourceNames();

        if (names.Length == 0)
            throw new FindxException("NotFound", "绘制验证码字体文件加载失败");

        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream == null)
                continue;

            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var typeface = _typefaceProvider.Create(buffer.ToArray());
            _typefaces.Add(typeface);
        }
    }

    /// <summary>
    ///     获取数字随机码
    /// </summary>
    /// <param name="length">长度</param>
    /// <returns></returns>
    private static string GetRandomNums(int length)
    {
        var ints = new int[length];
        for (var i = 0; i < length; i++) ints[i] = RandomUtility.RandomInt(0, 9);
        return ints.ExpandAndToString("");
    }

    /// <summary>
    ///     获取字母+数字随机码（排除易混淆字符 0/1/I/O/l）
    /// </summary>
    /// <param name="length">长度</param>
    /// <returns></returns>
    private static string GetRandomNumsAndLetters(int length)
    {
        const string allChar = "2,3,4,5,6,7,8,9," +
                               "A,B,C,D,E,F,G,H,J,K,M,N,P,Q,R,S,T,U,V,W,X,Y,Z," +
                               "a,b,c,d,e,f,g,h,k,m,n,p,q,r,s,t,u,v,w,x,y,z";
        var allChars = allChar.Split(',');
        var result = new List<string>();
        while (result.Count < length)
        {
            var index = RandomUtility.RandomInt(allChars.Length);
            result.Add(allChars[index]);
        }

        return result.ExpandAndToString("");
    }
}
