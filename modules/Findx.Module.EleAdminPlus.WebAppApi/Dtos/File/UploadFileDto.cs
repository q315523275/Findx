using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Findx.Module.EleAdminPlus.WebAppApi.Dtos.File;

/// <summary>
/// 上传Dto
/// </summary>
public class UploadFileDto
{
    /// <summary>
    /// 文件信息
    /// </summary>
    [Required]
    public IFormFile File { set; get; }
}