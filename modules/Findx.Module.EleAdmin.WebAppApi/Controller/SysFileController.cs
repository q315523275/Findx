using System.ComponentModel;
using Findx.AspNetCore.Mvc;
using Findx.Common;
using Findx.Data;
using Findx.Extensions;
using Findx.Module.EleAdmin.Dtos;
using Findx.Module.EleAdmin.Dtos.File;
using Findx.NewId;
using Findx.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using FileSystemInfo = Findx.Common.FileSystemInfo;

namespace Findx.Module.EleAdmin.Controller;

/// <summary>
///     文件服务
/// </summary>
[Area("system")]
[Route("api/[area]/file")]
[Authorize]
[ApiExplorerSettings(GroupName = "eleAdmin"), Tags("系统-文件"), Description("系统-文件")]
public class SysFileController : AreaApiControllerBase
{
    private readonly IApplicationContext _applicationContext;
    private readonly IKeyGenerator<Guid> _keyGenerator;
    private readonly IFileStore _fileStore;

    /// <summary>
    /// Ctor
    /// </summary>
    /// <param name="keyGenerator"></param>
    /// <param name="applicationContext"></param>
    /// <param name="fileStore"></param>
    public SysFileController(IKeyGenerator<Guid> keyGenerator, IApplicationContext applicationContext, IFileStore fileStore)
    {
        _keyGenerator = keyGenerator;
        _applicationContext = applicationContext;
        _fileStore = fileStore;
    }

    /// <summary>
    /// 文件上传
    /// </summary>
    /// <param name="uploadFileDto"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("uploadFile")]
    [DisableAuditing]
    [Description("文件上传")]
    public async Task<CommonResult> UploadFileAsync([FromForm] UploadFileDto uploadFileDto, CancellationToken cancellationToken)
    {
        // 组合获取文件对象
        if (uploadFileDto.File == null || uploadFileDto.File.Length < 1)
            if (HttpContext.Request.Form.Files.Any())
                uploadFileDto.File = HttpContext.Request.Form.Files[0];
        // 判断是否选择文件
        if (uploadFileDto.File == null || uploadFileDto.File.Length < 1)
            return CommonResult.Fail("4401", "请选择文件!");
        // 文件大小检查
        if (uploadFileDto.File.Length > 1024 * 1024 * 50)
            return CommonResult.Fail("4401", "选择的文件已超过5M限制!");
        // 组装写入参数（存储键由 IFileStore 统一生成，调用方不参与路径拼接）
        var name = uploadFileDto.File.FileName;
        var size = uploadFileDto.File.Length;
        var extension = Path.GetExtension(name);
        var id = _keyGenerator.Create();
        var options = new FilePutOptions { Group = "storage/default", Extension = extension, PublicName = name };

        FileSystemInfo fileInfo;
        // 压缩保存
        await using (var fileStream = uploadFileDto.File.OpenReadStream())
        {
            var stored = await _fileStore.PutAsync(fileStream, options, cancellationToken);
            if (!stored.IsSuccess)
                return CommonResult.Fail("storage.put.error", $"文件保存失败：{stored.Error}");

            fileInfo = new FileSystemInfo(stored.Key, stored.Size, name, id.ToString()) { SaveName = Path.GetFileName(stored.Key) };

            // 替换域名
            fileInfo.Url = Path.Combine(_applicationContext.Uris, fileInfo.Path.SafeString()).NormalizePath();
        }

        return CommonResult.Success(fileInfo);
    }
}