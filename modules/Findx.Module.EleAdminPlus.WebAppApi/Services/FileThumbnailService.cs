using Findx.Caching;
using Findx.DependencyInjection;
using Findx.Extensions;
using Findx.Imaging;
using Findx.Module.EleAdminPlus.ServiceDefaults;
using Findx.Module.EleAdminPlus.Shared.Options;
using Findx.Setting;
using Findx.Storage;
using Findx.Utilities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Findx.Module.EleAdminPlus.WebAppApi.Services;

/// <summary>
///     缩略图：条件请求、派生图缓存、宽度收敛与缩放
/// </summary>
public class FileThumbnailService : IScopeDependency
{
    private readonly ICache _cache;
    private readonly IImageProcessor _imageProcessor;
    private readonly ImageOptions _imageOptions;
    private readonly FileContentService _contentService;

    /// <summary>
    ///     匿名端点允许服务的前缀白名单（默认 storage）
    /// </summary>
    private readonly IReadOnlyList<string> _servePrefixes;

    /// <summary>
    ///     默认缩略图宽度
    /// </summary>
    private readonly int _thumbnailWidth;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="cache"></param>
    /// <param name="imageProcessor"></param>
    /// <param name="contentService"></param>
    /// <param name="settingProvider"></param>
    public FileThumbnailService(ICache cache, IImageProcessor imageProcessor, FileContentService contentService, ISettingProvider settingProvider)
    {
        _cache = cache;
        _imageProcessor = imageProcessor;
        _contentService = contentService;
        _imageOptions = settingProvider.GetObject<ImageOptions>("Findx:Storage:Image");
        _thumbnailWidth = settingProvider.GetValue<int?>("Findx:Storage:Thumbnail:Width") ?? 200;
        _servePrefixes = FileServePathPolicy.NormalizePrefixes(settingProvider.GetValue<string>("Findx:Storage:Folder:ServePrefixes"));
    }

    /// <summary>
    ///     读取缩略图（非图片、路径非法、文件缺失一律 404）
    /// </summary>
    /// <param name="path">请求路径</param>
    /// <param name="width">期望宽度</param>
    /// <param name="context">当前请求上下文</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<IActionResult> GetAsync(string path, int? width, HttpContext context, CancellationToken cancellationToken = default)
    {
        if (!FileServePathPolicy.TryNormalize(path, _servePrefixes, out var safePath))
            return NotFound();

        var extension = Path.GetExtension(safePath);
        if (!FileUtility.IsImage(extension))
            return NotFound();

        var stat = await _contentService.StatAsync(safePath, cancellationToken);
        if (stat == null)
            return NotFound();

        //  宽度收敛到合理区间，避免超大尺寸打爆内存
        var targetWidth = Math.Clamp(width is > 0 ? width.Value : _thumbnailWidth, 16, 2048);
        var contentType = FileAccessPolicy.ContentTypeOf(extension);
        var etagHeader = stat.ETag.IsNullOrWhiteSpace() ? null : new EntityTagHeaderValue($"\"{stat.ETag.Trim('\"')}\"");
        if (etagHeader != null)
            context.Response.Headers.ETag = etagHeader.ToString();

        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.CacheControl = "public, max-age=86400";

        //  条件请求：同一源文件版本直接 304，省掉缩放
        var ifNoneMatch = context.Request.Headers.IfNoneMatch.ToString();
        if (etagHeader != null && ifNoneMatch.Contains(etagHeader.Tag.ToString()))
            return new StatusCodeResult(StatusCodes.Status304NotModified);

        //  派生图按 源键 + 宽度 + 源 ETag 缓存，源文件变化即自然失效
        var cacheKey = $"findx:thumbnail:{safePath}:{targetWidth}:{stat.ETag}";
        var cached = _cache.Get<byte[]>(cacheKey);
        if (cached is { Length: > 0 })
            return new FileContentResult(cached, contentType);

        await using var source = await _contentService.OpenAsync(safePath, cancellationToken);
        if (source == null)
            return NotFound();

        await using var resized = await _imageProcessor.ResizeAsync(source, new ImageResizeDto(targetWidth, 0, _imageOptions.ResizeMode), cancellationToken);

        using var handle = Pool.MemoryStream.Get(out var buffer);
        await resized.CopyToAsync(buffer, cancellationToken);

        var bytes = buffer.ToArray();
        await _cache.TryAddAsync(cacheKey, bytes, TimeSpan.FromHours(24), cancellationToken);

        return new FileContentResult(bytes, contentType);
    }

    /// <summary>
    ///     404 结果
    /// </summary>
    private static IActionResult NotFound() => new StatusCodeResult(StatusCodes.Status404NotFound);
}
