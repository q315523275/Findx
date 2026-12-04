
using System;
using System.Collections.Generic;
using Findx.Exceptions;
using Findx.Extensions;
using Findx.Imaging;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     文本排版与绘制
/// </summary>
internal static class SkiaTextRenderer
{
    /// <summary>
    ///     斜体合成倾斜系数（字体本身无斜体字形时使用）
    /// </summary>
    private const float ItalicSkew = -0.25f;

    /// <summary>
    ///     解析字体：字体池 -&gt; 字体文件 -&gt; 系统字体
    /// </summary>
    /// <param name="typefaceProvider">字体访问器</param>
    /// <param name="fontFamily">字体族名称</param>
    /// <param name="fontFamilyPath">字体文件路径</param>
    /// <param name="fontStyle">字体样式</param>
    /// <param name="text">待绘制文本（用于字形覆盖检测）</param>
    /// <returns></returns>
    public static SKTypeface ResolveTypeface(ISkTypefaceProvider typefaceProvider, string fontFamily, string fontFamilyPath, FontStyle fontStyle, string text)
    {
        var family = fontFamily.SafeString();
        if (typefaceProvider.TryGet(family, out var typeface))
            return typeface;

        //  字体池未命中，优先使用调用方指定的字体文件
        if (!fontFamilyPath.IsNullOrWhiteSpace())
            return typefaceProvider.Create(fontFamilyPath);

        //  最终回退到系统字体（Skia 匹配不到时返回系统默认字体，不会抛异常）
        var matched = typefaceProvider.Match(family.IsNullOrWhiteSpace() ? "Arial" : family, ConvertFontStyle(fontStyle));
        return EnsureGlyphCoverage(typefaceProvider, matched, family.IsNullOrWhiteSpace() ? "Arial" : family, text);
    }

    /// <summary>
    ///     字形覆盖检测：默认系统字体（如 Arial）缺少中文字形时，自动切换到包含该字形的系统字体
    /// </summary>
    /// <param name="typefaceProvider">字体访问器</param>
    /// <param name="typeface">已匹配的字体</param>
    /// <param name="fontFamily">优先字体族名称</param>
    /// <param name="text">文本</param>
    /// <returns></returns>
    private static SKTypeface EnsureGlyphCoverage(ISkTypefaceProvider typefaceProvider, SKTypeface typeface, string fontFamily, string text)
    {
        if (string.IsNullOrEmpty(text))
            return typeface;

        using var font = new SKFont(typeface);
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch) || char.IsControl(ch) || font.ContainsGlyph(ch))
                continue;

            var fallback = typefaceProvider.MatchCharacter(fontFamily, ch);
            return ContainsGlyph(fallback, ch) ? fallback : typeface;
        }

        return typeface;
    }

    private static bool ContainsGlyph(SKTypeface typeface, char ch)
    {
        using var font = new SKFont(typeface);
        return font.ContainsGlyph(ch);
    }

    /// <summary>
    ///     创建字体
    /// </summary>
    /// <param name="typeface">字体对象</param>
    /// <param name="fontSize">字号</param>
    /// <returns></returns>
    public static SKFont CreateFont(SKTypeface typeface, float fontSize)
    {
        return new SKFont(typeface, fontSize <= 0 ? 12 : fontSize)
        {
            Edging = SKFontEdging.Antialias,
            Subpixel = false
        };
    }

    /// <summary>
    ///     创建画笔
    /// </summary>
    /// <param name="drawTextDto">文本参数</param>
    /// <param name="typeface">字体对象（用于判断是否需要合成粗体/斜体）</param>
    /// <returns></returns>
    public static SKPaint CreatePaint(DrawTextDto drawTextDto, SKTypeface typeface)
    {
        var paint = new SKPaint
        {
            Color = ParseColor(drawTextDto.FontColor, "#000000"),
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };

        //  字体文件不带粗体字形时，用描边+填充模拟粗体
        if (NeedSynthesizeBold(typeface, drawTextDto.FontStyle))
        {
            paint.Style = SKPaintStyle.StrokeAndFill;
            paint.StrokeWidth = Math.Max(1f, drawTextDto.FontSize * 0.03f);
        }

        return paint;
    }

    /// <summary>
    ///     是否需要合成斜体
    /// </summary>
    /// <param name="typeface">字体对象</param>
    /// <param name="fontStyle">字体样式</param>
    /// <returns></returns>
    public static bool NeedSynthesizeItalic(SKTypeface typeface, FontStyle fontStyle)
    {
        return fontStyle is FontStyle.Italic or FontStyle.BoldItalic && typeface.FontStyle.Slant == SKFontStyleSlant.Upright;
    }

    /// <summary>
    ///     是否需要合成粗体
    /// </summary>
    /// <param name="typeface">字体对象</param>
    /// <param name="fontStyle">字体样式</param>
    /// <returns></returns>
    private static bool NeedSynthesizeBold(SKTypeface typeface, FontStyle fontStyle)
    {
        return fontStyle is FontStyle.Bold or FontStyle.BoldItalic && typeface.FontStyle.Weight < (int)SKFontStyleWeight.SemiBold;
    }

    /// <summary>
    ///     解析颜色
    /// </summary>
    /// <param name="hex">十六进制色值</param>
    /// <param name="defaultHex">默认色值</param>
    /// <returns></returns>
    public static SKColor ParseColor(string hex, string defaultHex)
    {
        var value = hex.IsNullOrWhiteSpace() ? defaultHex : hex;
        try
        {
            return SKColor.Parse(value);
        }
        catch (Exception)
        {
            throw new FindxException("ParamError", $"颜色值格式错误:{value}");
        }
    }

    /// <summary>
    ///     文本换行排版
    /// </summary>
    /// <param name="font">字体</param>
    /// <param name="text">文本内容</param>
    /// <param name="wrappingLength">换行宽度，小于等于0表示不换行</param>
    /// <returns>逐行文本</returns>
    public static List<string> Layout(SKFont font, string text, float wrappingLength)
    {
        if (text == null)
            text = string.Empty;

        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (wrappingLength <= 0 || paragraph.Length == 0)
            {
                lines.Add(paragraph);
                continue;
            }

            var lineStart = 0;
            var lastSpace = -1;
            for (var i = 0; i < paragraph.Length; i++)
            {
                var ch = paragraph[i];
                if (ch == ' ')
                    lastSpace = i;

                var width = Measure(font, paragraph.Substring(lineStart, i - lineStart + 1));
                if (width <= wrappingLength || i == lineStart)
                    continue;

                //  优先在空白处分行，无空白（如中文）则按字符分行
                var breakIndex = lastSpace >= lineStart ? lastSpace + 1 : i;
                lines.Add(paragraph.Substring(lineStart, breakIndex - lineStart).TrimEnd());
                lineStart = breakIndex;
                lastSpace = -1;
                i = breakIndex - 1;
            }

            if (lineStart < paragraph.Length)
                lines.Add(paragraph.Substring(lineStart).TrimEnd());
        }

        return lines;
    }

    /// <summary>
    ///     测量文本宽度
    /// </summary>
    /// <param name="font">字体</param>
    /// <param name="text">文本</param>
    /// <returns></returns>
    public static float Measure(SKFont font, string text)
    {
        return string.IsNullOrEmpty(text) ? 0 : font.MeasureText(text, out _);
    }

    /// <summary>
    ///     测量多行文本块宽度
    /// </summary>
    /// <param name="font">字体</param>
    /// <param name="lines">逐行文本</param>
    /// <returns></returns>
    public static float MeasureWidth(SKFont font, IReadOnlyList<string> lines)
    {
        var width = 0f;
        foreach (var line in lines)
            width = Math.Max(width, Measure(font, line));
        return width;
    }

    /// <summary>
    ///     行高
    /// </summary>
    /// <param name="font">字体</param>
    /// <param name="lineSpacing">行间距倍数</param>
    /// <returns></returns>
    public static float GetLineHeight(SKFont font, float lineSpacing)
    {
        var metrics = font.Metrics;
        var height = metrics.Descent - metrics.Ascent;
        if (height <= 0)
            height = font.Size * 1.2f;
        return height * (lineSpacing <= 0 ? 1f : lineSpacing);
    }

    /// <summary>
    ///     测量多行文本块高度
    /// </summary>
    /// <param name="font">字体</param>
    /// <param name="lineCount">行数</param>
    /// <param name="lineSpacing">行间距倍数</param>
    /// <returns></returns>
    public static float MeasureHeight(SKFont font, int lineCount, float lineSpacing)
    {
        return GetLineHeight(font, lineSpacing) * Math.Max(1, lineCount);
    }

    /// <summary>
    ///     绘制多行文本
    /// </summary>
    /// <param name="canvas">画布</param>
    /// <param name="lines">逐行文本</param>
    /// <param name="font">字体</param>
    /// <param name="paint">画笔</param>
    /// <param name="x">左上角X坐标</param>
    /// <param name="y">左上角Y坐标</param>
    /// <param name="lineSpacing">行间距倍数</param>
    /// <param name="italic">是否合成斜体</param>
    public static void DrawLines(SKCanvas canvas, IReadOnlyList<string> lines, SKFont font, SKPaint paint, float x, float y, float lineSpacing, bool italic)
    {
        var metrics = font.Metrics;
        var lineHeight = GetLineHeight(font, lineSpacing);

        for (var i = 0; i < lines.Count; i++)
        {
            //  DrawText 以基线定位，文本块左上角需减去 ascent（Skia 中 ascent 为负值）
            var baseline = y + i * lineHeight - metrics.Ascent;

            if (italic)
            {
                canvas.Save();
                canvas.Translate(x, baseline);
                canvas.Skew(ItalicSkew, 0);
                canvas.DrawText(lines[i], 0, 0, SKTextAlign.Left, font, paint);
                canvas.Restore();
            }
            else
            {
                canvas.DrawText(lines[i], x, baseline, SKTextAlign.Left, font, paint);
            }
        }
    }

    /// <summary>
    ///     转换字体样式
    /// </summary>
    /// <param name="fontStyle">Findx 字体样式</param>
    /// <returns></returns>
    public static SKFontStyle ConvertFontStyle(FontStyle fontStyle)
    {
        return fontStyle switch
        {
            FontStyle.Bold => new SKFontStyle(SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright),
            FontStyle.Italic => new SKFontStyle(SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Italic),
            FontStyle.BoldItalic => new SKFontStyle(SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Italic),
            _ => new SKFontStyle(SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
        };
    }
}
