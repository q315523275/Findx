using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Findx.Exceptions;
using Findx.Extensions;
using SkiaSharp;

namespace Findx.SkiaSharp;

/// <summary>
///     字体访问器
/// </summary>
/// <remarks>
///     <para>SkiaSharp 的 <see cref="SKTypeface"/> 是原生句柄对象，本类统一持有全部创建/匹配的字体实例并长期缓存：</para>
///     <para>1. 按文件路径/字体族名称缓存，避免重复加载导致的句柄与内存持续增长；</para>
///     <para>2. 调用方只借用，不负责 Dispose。</para>
/// </remarks>
public class SkTypefaceProvider : ISkTypefaceProvider
{
    /// <summary>
    ///     字体文件路径 -&gt; 字体
    /// </summary>
    private readonly ConcurrentDictionary<string, SKTypeface> _fileCache = new();

    /// <summary>
    ///     字体族名称(小写) -&gt; 字体
    /// </summary>
    private readonly ConcurrentDictionary<string, SKTypeface> _familyCache = new();

    /// <summary>
    ///     系统字体匹配缓存，key = 字体族|字重|倾斜
    /// </summary>
    private readonly ConcurrentDictionary<string, SKTypeface> _matchCache = new();

    /// <summary>
    ///     字体数据哈希 -&gt; 字体（按内容去重，避免同一份字体字节被反复解析出新的原生句柄）
    /// </summary>
    private readonly ConcurrentDictionary<string, SKTypeface> _dataCache = new();

    /// <summary>
    ///     字体数据缓存的写入锁（GetOrAdd 的工厂可能并发执行，会多造出原生字体）
    /// </summary>
    private readonly object _syncRoot = new();

    /// <inheritdoc />
    public SKTypeface Create(string filePath)
    {
        if (filePath.IsNullOrWhiteSpace())
            throw new FindxException("ParamError", "字体文件路径不能为空");

        var fullPath = Path.GetFullPath(filePath);
        return _fileCache.GetOrAdd(fullPath, path =>
        {
            if (!File.Exists(path))
                throw new FindxException("NotFound", $"字体文件不存在:{path}");

            var typeface = SKTypeface.FromFile(path);
            if (typeface == null)
                throw new FindxException("Unsupported", $"字体文件解析失败:{path}");

            _familyCache.TryAdd(NormalizeFamily(typeface.FamilyName), typeface);
            return typeface;
        });
    }

    /// <inheritdoc />
    public SKTypeface Create(Stream stream)
    {
        if (stream == null)
            throw new FindxException("ParamError", "字体数据流不能为空");

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Create(buffer.ToArray());
    }

    /// <inheritdoc />
    public SKTypeface Create(byte[] fontData)
    {
        if (fontData is not { Length: > 0 })
            throw new FindxException("ParamError", "字体数据不能为空");

        //  按字体内容哈希去重：重复 SetFontAsync 同一份字体时复用同一个原生 typeface
        var key = Convert.ToHexString(SHA256.HashData(fontData));
        if (_dataCache.TryGetValue(key, out var cached))
            return cached;

        lock (_syncRoot)
        {
            if (_dataCache.TryGetValue(key, out cached))
                return cached;

            //  Skia 从 SKData 解析字体，data 需在 typeface 生命周期内保持有效（Skia 内部会引用计数）
            using var data = SKData.CreateCopy(fontData);
            var typeface = SKTypeface.FromData(data);
            if (typeface == null)
                throw new FindxException("Unsupported", "字体数据解析失败");

            _familyCache.TryAdd(NormalizeFamily(typeface.FamilyName), typeface);
            _dataCache[key] = typeface;
            return typeface;
        }
    }

    /// <inheritdoc />
    public bool TryGet(string fontFamily, out SKTypeface typeface)
    {
        typeface = null;
        if (fontFamily.IsNullOrWhiteSpace())
            return false;

        return _familyCache.TryGetValue(NormalizeFamily(fontFamily), out typeface);
    }

    /// <inheritdoc />
    public SKTypeface Match(string fontFamily, SKFontStyle fontStyle)
    {
        var family = fontFamily.IsNullOrWhiteSpace() ? "Arial" : fontFamily;
        var key = $"{NormalizeFamily(family)}|{fontStyle.Weight}|{fontStyle.Slant}";

        return _matchCache.GetOrAdd(key, _ =>
        {
            //  先按"族名+样式"匹配系统字体；未命中时退化到族名匹配；最终兜底系统默认字体
            var typeface = SKFontManager.Default.MatchFamily(family, fontStyle)
                           ?? SKFontManager.Default.MatchFamily(family)
                           ?? SKTypeface.Default;
            return typeface;
        });
    }

    /// <inheritdoc />
    public SKTypeface MatchCharacter(string fontFamily, int codePoint)
    {
        var family = fontFamily.IsNullOrWhiteSpace() ? "Arial" : fontFamily;
        var key = $"char|{NormalizeFamily(family)}|{codePoint}";

        return _matchCache.GetOrAdd(key, _ =>
        {
            //  优先同族字体，其次系统内任意包含该字符的字体
            var typeface = SKFontManager.Default.MatchCharacter(family, codePoint)
                           ?? SKFontManager.Default.MatchCharacter(codePoint)
                           ?? SKTypeface.Default;
            return typeface;
        });
    }

    private static string NormalizeFamily(string fontFamily)
    {
        return fontFamily.Trim().ToLowerInvariant();
    }

    /// <summary>
    ///     当前已缓存的字体（调试/诊断用）
    /// </summary>
    public string[] GetLoadedFontFamilies()
    {
        return _familyCache.Keys.ToArray();
    }
}
