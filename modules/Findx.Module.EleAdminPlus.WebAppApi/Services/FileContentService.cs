using Findx.AspNetCore.Extensions;
using Findx.Data;
using Findx.DependencyInjection;
using Findx.Events;
using Findx.Extensions;
using Findx.Module.EleAdminPlus.Shared.Events;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.ServiceDefaults;
using Findx.Security;
using Findx.Setting;
using Findx.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Findx.Module.EleAdminPlus.WebAppApi.Services;

/// <summary>
///     文件内容读取：元数据/流容错、Range 断点续传、条件请求、访问事件
/// </summary>
public class FileContentService : IScopeDependency
{
    private readonly IFileStore _fileStore;
    private readonly IRepository<SysFileInfo, long> _repo;
    private readonly IEventBus _eventBus;

    /// <summary>
    ///     匿名端点允许服务的前缀白名单（默认 storage）
    /// </summary>
    private readonly IReadOnlyList<string> _servePrefixes;

    /// <summary>
    ///     匿名预览是否直接 302 到对象存储预签名地址
    /// </summary>
    private readonly bool _redirectPreview;

    /// <summary>
    ///     按 Id 读取时的可见性校验配置（租户/机构是否校验）
    /// </summary>
    private readonly FileAccessOptions _accessOptions;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="fileStore"></param>
    /// <param name="repo"></param>
    /// <param name="eventBus"></param>
    /// <param name="settingProvider"></param>
    public FileContentService(IFileStore fileStore, IRepository<SysFileInfo, long> repo, IEventBus eventBus, ISettingProvider settingProvider)
    {
        _fileStore = fileStore;
        _repo = repo;
        _eventBus = eventBus;
        _servePrefixes = FileServePathPolicy.NormalizePrefixes(settingProvider.GetValue<string>("Findx:Storage:Folder:ServePrefixes"));
        _redirectPreview = settingProvider.GetValue<bool?>("Findx:Storage:Minio:RedirectPreview") ?? false;
        _accessOptions = FileAccessOptions.FromSetting(settingProvider);
    }

    /// <summary>
    ///     匿名预览/下载：白名单路径 + 304/直连/流式输出
    /// </summary>
    /// <param name="path">请求路径</param>
    /// <param name="attachment">是否作为附件下载</param>
    /// <param name="context">当前请求上下文</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<IActionResult> PreviewAsync(string path, bool attachment, HttpContext context, CancellationToken cancellationToken = default)
    {
        //  匿名端点: 仅允许白名单前缀内的相对路径(默认 storage), 阻断 appsettings.json 等部署目录文件
        if (!FileServePathPolicy.TryNormalize(path, _servePrefixes, out var safePath))
            return NotFound();

        var stat = await StatAsync(safePath, cancellationToken);
        var contentType = FileAccessPolicy.ContentTypeOf(Path.GetExtension(safePath));

        //  预览默认内联输出；可被浏览器当作脚本执行的类型强制下载，避免上传 HTML/SVG 造成同源 XSS
        var forceDownload = !attachment && FileAccessPolicy.IsUnsafeInline(contentType);

        //  对象存储直连：预览（非强制下载）且驱动器支持预签名时直接 302，应用不再转发字节
        if (!attachment && !forceDownload && _redirectPreview && _fileStore is IFileDirectUrlProvider provider)
        {
            var directUrl = await provider.TryGetDirectUrlAsync(safePath, cancellationToken);
            if (!directUrl.IsNullOrWhiteSpace())
                return new RedirectResult(directUrl);
        }

        var stream = await OpenAsync(safePath, cancellationToken);
        if (stream == null)
            return NotFound();

        //  禁止浏览器按内容嗅探改写类型
        context.Response.Headers.XContentTypeOptions = "nosniff";

        //  键由 Guid 生成、内容不可变：允许浏览器长时间缓存，条件请求由 FileStreamResult 依据 ETag/LastModified 处理
        context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";

        var fileName = Path.GetFileName(safePath);
        if (attachment)
        {
            var record = await _repo.FirstAsync(x => x.Path == safePath.NormalizePath(), cancellationToken);
            if (record != null && !record.Name.IsNullOrWhiteSpace())
                fileName = record.Name;
        }

        return new FileStreamResult(stream, contentType)
        {
            EnableRangeProcessing = false,
            LastModified = stat?.LastModified,
            EntityTag = stat?.ETag.IsNullOrWhiteSpace() == false ? new EntityTagHeaderValue($"\"{stat.ETag.Trim('\"')}\"") : null,
            FileDownloadName = (attachment ? fileName : null) ?? string.Empty
        };
    }

    /// <summary>
    ///     按记录 Id 读取原文件（鉴权访问，支持 ETag 条件请求与 Range 断点续传）
    ///     <para>文件键只存在于服务端记录中，对外不再暴露可自由拼接的路径</para>
    /// </summary>
    /// <param name="id">文件记录 Id</param>
    /// <param name="download">true 作为附件下载</param>
    /// <param name="context">当前请求上下文</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<IActionResult> ReadByIdAsync(long id, bool download, HttpContext context, CancellationToken cancellationToken = default)
    {
        var record = await _repo.GetAsync(id, cancellationToken);
        if (record == null || record.IsDeleted || record.Path.IsNullOrWhiteSpace())
            return NotFound();

        //  越权一律按"不存在"返回，避免通过状态码探测他人文件
        if (!FileAccessPolicy.CanAccess(record, context.User.Identity as System.Security.Claims.ClaimsIdentity, _accessOptions))
            return NotFound();

        var key = record.Path;
        var stat = await StatAsync(key, cancellationToken);
        if (stat == null)
            return NotFound();

        var extension = !record.Extension.IsNullOrWhiteSpace() ? record.Extension : Path.GetExtension(key);
        var contentType = !record.ContentType.IsNullOrWhiteSpace() ? record.ContentType : FileAccessPolicy.ContentTypeOf(extension);
        var fileName = !record.Name.IsNullOrWhiteSpace() ? record.Name : Path.GetFileName(key);
        //  预览默认内联；HTML/SVG 等可执行类型强制下载，避免同源脚本执行
        var asAttachment = download || FileAccessPolicy.IsUnsafeInline(contentType);

        context.Response.Headers.CacheControl = "private, max-age=300";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.AcceptRanges = "bytes";

        //  Range：驱动器支持区间读取（对象存储走 Range 请求）才返回 206，不支持则降级整段 200
        var rangeHeader = context.Request.Headers.Range.ToString();
        if (!rangeHeader.IsNullOrWhiteSpace() && TryParseRange(rangeHeader, stat.Size, out var rangeStart, out var rangeLength))
        {
            var rangeStream = await OpenRangeAsync(key, rangeStart, rangeLength, cancellationToken);
            if (rangeStream != null)
            {
                context.Response.StatusCode = StatusCodes.Status206PartialContent;
                context.Response.ContentLength = rangeLength;
                context.Response.Headers.ContentRange = $"bytes {rangeStart}-{rangeStart + rangeLength - 1}/{stat.Size}";

                await PublishAccessAsync(record, asAttachment, context, cancellationToken);

                return new FileStreamResult(rangeStream, contentType) { EnableRangeProcessing = false };
            }
        }

        var stream = await OpenAsync(key, cancellationToken);
        if (stream == null)
            return NotFound();

        //  条件请求(304)由 FileStreamResult 依据 EntityTag/LastModified 处理；Range 已在上方自行处理
        var result = new FileStreamResult(stream, contentType)
        {
            EnableRangeProcessing = false,
            LastModified = stat.LastModified,
            EntityTag = stat.ETag.IsNullOrWhiteSpace() ? null : new EntityTagHeaderValue($"\"{stat.ETag.Trim('\"')}\""),
            FileDownloadName = (asAttachment ? fileName : null) ?? string.Empty
        };

        await PublishAccessAsync(record, asAttachment, context, cancellationToken);

        return result;
    }

    /// <summary>
    ///     读取存储元数据（键非法或文件缺失返回 null，异常不冒泡到端点）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FileStat> StatAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _fileStore.StatAsync(key, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    ///     打开存储文件流
    ///     <para>键非法、目录、无权限等一律按"文件不存在"处理，避免匿名端点把异常抛成 500</para>
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> OpenAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _fileStore.OpenReadAsync(key, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    ///     按区间打开存储流（不支持区间读取的驱动器返回 null）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="offset"></param>
    /// <param name="length"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> OpenRangeAsync(string key, long offset, long length, CancellationToken cancellationToken = default)
    {
        if (_fileStore is not IFileRangeReader rangeReader)
            return null;

        try
        {
            return await rangeReader.OpenRangeAsync(key, offset, length, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    ///     解析单区间 Range 头（多区间不支持，交由调用方降级整段）
    ///     <para>支持 bytes=start-end / bytes=start- / bytes=-suffix</para>
    /// </summary>
    /// <param name="header"></param>
    /// <param name="size"></param>
    /// <param name="start"></param>
    /// <param name="length"></param>
    /// <returns></returns>
    public static bool TryParseRange(string header, long size, out long start, out long length)
    {
        start = 0;
        length = 0;

        if (size <= 0 || header.IsNullOrWhiteSpace())
            return false;

        var value = header.Trim();
        if (!value.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
            return false;

        var spec = value[6..];
        if (spec.Contains(','))
            return false;

        var parts = spec.Split('-');
        if (parts.Length != 2)
            return false;

        //  后缀区间：bytes=-N
        if (parts[0].IsNullOrWhiteSpace())
        {
            if (!long.TryParse(parts[1], out var suffix) || suffix <= 0)
                return false;

            suffix = Math.Min(suffix, size);
            start = size - suffix;
            length = suffix;
            return true;
        }

        if (!long.TryParse(parts[0], out start) || start < 0 || start >= size)
            return false;

        if (parts[1].IsNullOrWhiteSpace())
        {
            length = size - start;
            return true;
        }

        if (!long.TryParse(parts[1], out var end) || end < start)
            return false;

        end = Math.Min(end, size - 1);
        length = end - start + 1;
        return true;
    }

    /// <summary>
    ///     发布文件访问事件（审计订阅方消费，发布失败不影响响应）
    /// </summary>
    /// <param name="record"></param>
    /// <param name="isDownload"></param>
    /// <param name="context"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    private async Task PublishAccessAsync(SysFileInfo record, bool isDownload, HttpContext context, CancellationToken cancellationToken)
    {
        try
        {
            var identity = context.User.Identity;
            await _eventBus.PublishAsync(new FileAccessedEvent
            {
                AccessedTime = DateTime.Now,
                ClientIp = context.GetClientIp(),
                FileId = record.Id,
                FileKey = record.Path,
                FileName = record.Name,
                IsDownload = isDownload,
                TenantId = identity?.GetTenantId(),
                UserId = identity?.GetUserId(),
                UserName = identity?.Name
            }, cancellationToken);
        }
        catch
        {
            // ignored
        }
    }

    /// <summary>
    ///     404 结果
    /// </summary>
    private static IActionResult NotFound() => new StatusCodeResult(StatusCodes.Status404NotFound);
}
