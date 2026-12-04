using System.Security.Claims;
using Findx.Data;

namespace Findx.Module.EleAdminPlus.Shared.ServiceDefaults;

/// <summary>
///     文件上传服务（与 HTTP 解耦：入参是流与元数据，表单解析留给控制器）
/// </summary>
public interface IFileUploadService
{
    /// <summary>
    ///     上传并落库，返回 FileUploadResult
    /// </summary>
    /// <param name="source">内容流</param>
    /// <param name="size">已知字节数（-1 表示未知，跳过上限校验）</param>
    /// <param name="fileName">原始文件名</param>
    /// <param name="extension">扩展名（含点，允许为空）</param>
    /// <param name="contentType">内容类型</param>
    /// <param name="fileType">业务文件类型</param>
    /// <param name="fileTypeId">业务文件类型 Id</param>
    /// <param name="fileTypeName">业务文件类型名称</param>
    /// <param name="user">当前用户身份（审计与部门字段来源）</param>
    /// <param name="requestScheme">当前请求协议（用于补全对外地址）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<CommonResult> UploadAsync(Stream source, long size, string fileName, string extension, string contentType, int fileType, long? fileTypeId
        , string fileTypeName, ClaimsPrincipal user, string requestScheme, CancellationToken cancellationToken = default);
}
