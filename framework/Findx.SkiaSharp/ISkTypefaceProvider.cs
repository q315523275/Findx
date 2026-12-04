using System.IO;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     字体访问器（SkiaSharp 字体对象）
/// </summary>
/// <remarks>
///     返回的 <see cref="SKTypeface"/> 由访问器统一持有并缓存，调用方<b>不要</b> Dispose，否则会破坏后续使用。
/// </remarks>
public interface ISkTypefaceProvider
{
    /// <summary>
    ///     从字体文件创建字体
    /// </summary>
    /// <param name="filePath">字体文件路径</param>
    /// <returns></returns>
    SKTypeface Create(string filePath);

    /// <summary>
    ///     从字体数据流创建字体
    /// </summary>
    /// <param name="stream">字体数据流</param>
    /// <returns></returns>
    SKTypeface Create(Stream stream);

    /// <summary>
    ///     从字体字节数据创建字体
    /// </summary>
    /// <param name="fontData">字体字节数据</param>
    /// <returns></returns>
    SKTypeface Create(byte[] fontData);

    /// <summary>
    ///     获取已创建的字体
    /// </summary>
    /// <param name="fontFamily">字体族名称</param>
    /// <param name="typeface">字体对象</param>
    /// <returns></returns>
    bool TryGet(string fontFamily, out SKTypeface typeface);

    /// <summary>
    ///     匹配系统字体（带缓存），未命中时返回系统默认字体
    /// </summary>
    /// <param name="fontFamily">字体族名称</param>
    /// <param name="fontStyle">字体样式</param>
    /// <returns></returns>
    SKTypeface Match(string fontFamily, SKFontStyle fontStyle);

    /// <summary>
    ///     匹配包含指定字符的系统字体（带缓存），用于中文等字形的自动回退
    /// </summary>
    /// <param name="fontFamily">优先使用的字体族名称</param>
    /// <param name="codePoint">字符编码</param>
    /// <returns></returns>
    SKTypeface MatchCharacter(string fontFamily, int codePoint);
}
