using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.Extensions;
using Findx.Module.EleAdminPlus.Shared.Dtos.File;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.Shared.ServiceDefaults;
using Findx.Module.EleAdminPlus.ServiceDefaults;
using Findx.Module.EleAdminPlus.WebAppApi.Dtos.File;
using Findx.Module.EleAdminPlus.WebAppApi.Services;
using Findx.Module.EleAdminPlus.WebAppApi.Vos.File;
using Findx.Utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Findx.Module.EleAdminPlus.WebAppApi.Controller;

/// <summary>
///     系统-文件
///     <para>只负责端点、参数兜底与结果返回；上传、内容读取、缩略图、记录删除由服务承接</para>
/// </summary>
[Area("system")]
[Route("api/[area]/file")]
[ApiExplorerSettings(GroupName = "eleAdminPlus"), Tags("系统-文件"), Description("系统-文件")]
[PreAuthorize, DisableAuditing]
public class SysFileController : QueryControllerBase<SysFileInfo, FileSimplifyDto, FilePageQueryDto, long>
{
    private readonly IFileUploadService _uploadService;
    private readonly FileContentService _contentService;
    private readonly FileThumbnailService _thumbnailService;
    private readonly FileRecordService _recordService;
    private readonly FileUrlBuilder _urlBuilder;
    private readonly IFileQueryService _queryService;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="uploadService"></param>
    /// <param name="contentService"></param>
    /// <param name="thumbnailService"></param>
    /// <param name="recordService"></param>
    /// <param name="urlBuilder"></param>
    /// <param name="queryService"></param>
    public SysFileController(IFileUploadService uploadService, FileContentService contentService, FileThumbnailService thumbnailService
        , FileRecordService recordService, FileUrlBuilder urlBuilder, IFileQueryService queryService)
    {
        _uploadService = uploadService;
        _contentService = contentService;
        _thumbnailService = thumbnailService;
        _recordService = recordService;
        _urlBuilder = urlBuilder;
        _queryService = queryService;
    }

    /// <summary>
    ///     分页查询（地址按记录 Id 实时构建，不返回库里的历史快照）
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [Description("分页查询")]
    public override async Task<CommonResult<PageResult<List<FileSimplifyDto>>>> PageAsync(FilePageQueryDto req, CancellationToken cancellationToken = default)
    {
        var res = await base.PageAsync(req, cancellationToken);
        FillUrls(res.Data?.Rows);
        return res;
    }

    /// <summary>
    ///     列表查询
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [Description("列表查询")]
    public override async Task<CommonResult<List<FileSimplifyDto>>> ListAsync(FilePageQueryDto req, CancellationToken cancellationToken = default)
    {
        var res = await base.ListAsync(req, cancellationToken);
        FillUrls(res.Data);
        return res;
    }

    /// <summary>
    ///     文件上传
    /// </summary>
    /// <param name="uploadFileDto"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("upload"), Description("上传")]
    public async Task<CommonResult> UploadAsync([FromForm] UploadFileDto uploadFileDto, CancellationToken cancellationToken)
    {
        //  兼容未声明 file 字段的表单：从请求表单取第一个文件
        var file = uploadFileDto.File;
        if ((file == null || file.Length < 1) && HttpContext.Request.Form.Files.Any())
            file = HttpContext.Request.Form.Files[0];

        if (file == null || file.Length < 1)
            return CommonResult.Fail("4401", "请选择文件!");

        var name = file.FileName;
        await using var stream = file.OpenReadStream();
        return await _uploadService.UploadAsync(stream, file.Length, name, Path.GetExtension(name), file.ContentType
            , HttpContext.User, HttpContext.Request.Scheme, cancellationToken);
    }

    /// <summary>
    ///     上传 Base64 文件
    /// </summary>
    /// <param name="uploadBase64Dto"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("upload/base64"), Description("上传Base64")]
    public async Task<CommonResult> UploadBase64Async([FromForm] UploadBase64Dto uploadBase64Dto, CancellationToken cancellationToken)
    {
        if (uploadBase64Dto == null || uploadBase64Dto.Base64.IsNullOrWhiteSpace())
            return CommonResult.Fail("4401", "请选择文件!");

        byte[] bytes;
        string extension;
        string contentType;
        try
        {
            var decoded = FileAccessPolicy.DecodeBase64(uploadBase64Dto.Base64, uploadBase64Dto.FileName);
            bytes = decoded.Bytes;
            extension = decoded.Extension;
            contentType = decoded.ContentType;
        }
        catch (FormatException)
        {
            return CommonResult.Fail("4401", "Base64 数据格式错误!");
        }

        if (bytes.Length < 1)
            return CommonResult.Fail("4401", "请选择文件!");

        var name = !uploadBase64Dto.FileName.IsNullOrWhiteSpace() ? uploadBase64Dto.FileName : $"base64{extension}";
        await using var stream = new MemoryStream(bytes);
        return await _uploadService.UploadAsync(stream, bytes.Length, name, extension, contentType
            , HttpContext.User, HttpContext.Request.Scheme, cancellationToken);
    }

    /// <summary>
    ///     按 Id 集合批量取文件引用信息（业务存 Id 数组后用它回填地址）
    ///     <para>返回地址按当前请求实时计算，不返回库里的历史快照；缺失或不可见的 Id 会被跳过</para>
    /// </summary>
    /// <param name="ids">文件记录 Id 集合，单次上限 200</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>文件引用列表，保持传入顺序</returns>
    [HttpPost("refs"), Description("批量取文件引用")]
    public async Task<CommonResult<List<FileRefDto>>> RefsAsync([FromBody, CollectionSize(Min = 1)] List<long> ids, CancellationToken cancellationToken = default)
    {
        if (ids is { Count: > 200 })
            return CommonResult.Fail<List<FileRefDto>>("file.refs.limit", "单次最多查询 200 个文件");

        var list = await _queryService.GetByIdsAsync(ids ?? [], HttpContext.User, HttpContext.Request.Scheme, cancellationToken);
        return CommonResult.Success(list);
    }

    /// <summary>
    ///     预览文件（匿名，仅白名单前缀）
    /// </summary>
    /// <param name="path"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("preview/{**path}"), Description("预览")]
    [AllowAnonymous]
    public async Task<IActionResult> PreviewAsync(string path, CancellationToken cancellationToken = default)
    {
        return await _contentService.PreviewAsync(path, false, HttpContext, cancellationToken);
    }
        
    /// <summary>
    ///     查看缩略图（匿名，仅白名单前缀）
    /// </summary>
    /// <param name="path"></param>
    /// <param name="width">缩略图宽度</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("thumbnail/{**path}"), Description("缩略图")]
    [AllowAnonymous]
    public async Task<IActionResult> ThumbnailAsync(string path, [FromQuery] int? width, CancellationToken cancellationToken = default)
    {
        return await _thumbnailService.GetAsync(path, width, HttpContext, cancellationToken);
    }
    
    /// <summary>
    ///     下载原文件（匿名，仅白名单前缀）
    /// </summary>
    /// <param name="path"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("download/{**path}"), Description("下载")]
    [AllowAnonymous]
    public async Task<IActionResult> DownloadAsync(string path, CancellationToken cancellationToken = default)
    {
        return await _contentService.PreviewAsync(path, true, HttpContext, cancellationToken);
    }

    /// <summary>
    ///     按记录Id读取原文件（鉴权访问，支持 ETag 条件请求与 Range 断点续传）
    /// </summary>
    /// <param name="id">文件记录Id</param>
    /// <param name="download">true 作为附件下载，false 在线预览</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("{id:long}"), Description("按ID读取")]
    public async Task<IActionResult> ReadAsync(long id, [FromQuery] bool download, CancellationToken cancellationToken = default)
    {
        return await _contentService.ReadByIdAsync(id, download, HttpContext, cancellationToken);
    }

    /// <summary>
    ///     删除文件记录（并清理物理文件）
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("delete"), Description("删除")]
    public virtual async Task<CommonResult> DeleteAsync([FromBody] [MinLength(1)] List<long> request, CancellationToken cancellationToken = default)
    {
        return await _recordService.DeleteAsync(request, cancellationToken);
    }

    /// <summary>
    ///     详情（同样按记录 Id 实时构建地址）
    /// </summary>
    /// <param name="id"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [Description("详情")]
    public override async Task<CommonResult<FileSimplifyDto>> Detail(long id, CancellationToken cancellationToken = default)
    {
        var res = await base.Detail(id, cancellationToken);
        if (res.Data != null) FillUrls([res.Data]);
        return res;
    }

    /// <summary>
    ///     填充访问地址：展示地址走匿名 preview（可直接渲染），下载地址走 Id 端点，均实时构建、忽略库内快照
    /// </summary>
    /// <param name="rows"></param>
    private void FillUrls(List<FileSimplifyDto> rows)
    {
        if (rows == null)
            return;

        var scheme = HttpContext.Request.Scheme;
        foreach (var row in rows)
        {
            row.Url = _urlBuilder.Endpoint("preview", row.Path, scheme);
            row.DownloadUrl = _urlBuilder.Record(row.Id, true, scheme);
            var extension = Path.GetExtension(!row.Name.IsNullOrWhiteSpace() ? row.Name : row.Path);
            row.Thumbnail = FileUtility.IsImage(extension) ? _urlBuilder.Endpoint("thumbnail", row.Path, scheme) : null;
        }
    }
}
