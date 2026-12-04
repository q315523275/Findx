using Findx.Extensions;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Security;
using Microsoft.AspNetCore.StaticFiles;
using System.Security.Claims;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     文件访问策略：可见性判定、内容类型推断、不安全内联类型、Base64 解码
/// </summary>
public static class FileAccessPolicy
{
    /// <summary>
    ///     扩展名到内容类型映射
    /// </summary>
    private static readonly FileExtensionContentTypeProvider ContentTypeProvider = new();

    /// <summary>
    ///     判定当前身份是否可读取该文件记录（租户 + 部门）
    ///     <para>已认证为前提，由控制器的鉴权特性保证</para>
    /// </summary>
    /// <param name="record"></param>
    /// <param name="identity"></param>
    /// <returns></returns>
    public static bool CanAccess(SysFileInfo record, ClaimsIdentity identity)
    {
        if (identity is not { IsAuthenticated: true })
            return false;

        //  租户隔离
        var tenantId = identity.GetTenantId();
        if (record.TenantId.HasValue && !tenantId.IsNullOrWhiteSpace() && record.TenantId.Value.ToString() != tenantId)
            return false;

        //  部门隔离：有归属部门的文件仅本部门可见
        if (record.OrgId.HasValue)
        {
            var orgId = identity.GetOrgId();
            if (orgId.IsNullOrWhiteSpace() || orgId != record.OrgId.Value.ToString())
                return false;
        }

        return true;
    }

    /// <summary>
    ///     是否为不可内联输出的内容类型（浏览器会当脚本/样式执行的类型，强制下载避免同源 XSS）
    /// </summary>
    /// <param name="contentType"></param>
    /// <returns></returns>
    public static bool IsUnsafeInline(string contentType)
    {
        if (contentType.IsNullOrWhiteSpace())
            return false;

        return contentType.ToLowerInvariant() switch
        {
            "text/html" or "application/xhtml+xml" or "image/svg+xml" or "text/xml" or "application/xml"
                or "application/javascript" or "text/javascript" or "application/ecmascript"
                or "text/css" => true,
            _ => false
        };
    }

    /// <summary>
    ///     依据扩展名推断内容类型
    /// </summary>
    /// <param name="extension"></param>
    /// <returns></returns>
    public static string ContentTypeOf(string extension)
    {
        if (!extension.IsNullOrWhiteSpace() && ContentTypeProvider.TryGetContentType("file" + extension, out var mediaType))
            return mediaType;
        return "application/octet-stream";
    }

    /// <summary>
    ///     解析 Base64（兼容 data URI 前缀）
    /// </summary>
    /// <param name="base64"></param>
    /// <param name="fileName"></param>
    /// <returns></returns>
    public static (byte[] Bytes, string Extension, string ContentType) DecodeBase64(string base64, string fileName)
    {
        var data = base64;
        string mimeFromUri = null;

        var commaIndex = data.IndexOf(',');
        var head = commaIndex >= 0 ? data[..commaIndex] : data;
        if (head.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            var meta = head[5..];
            var semiIndex = meta.IndexOf(';');
            mimeFromUri = semiIndex >= 0 ? meta[..semiIndex] : meta;
        }

        if (commaIndex >= 0)
            data = data[(commaIndex + 1)..];

        var bytes = Convert.FromBase64String(data);

        var extension = Path.GetExtension(fileName ?? string.Empty);
        if (extension.IsNullOrWhiteSpace() && !mimeFromUri.IsNullOrWhiteSpace())
            extension = MapMimeToExtension(mimeFromUri);

        var contentType = !mimeFromUri.IsNullOrWhiteSpace() ? mimeFromUri : ContentTypeOf(extension);

        return (bytes, extension, contentType);
    }

    /// <summary>
    ///     常见图片 MIME 映射为扩展名
    /// </summary>
    /// <param name="mime"></param>
    /// <returns></returns>
    private static string MapMimeToExtension(string mime) => mime.ToLowerInvariant() switch
    {
        "image/png" => ".png",
        "image/jpeg" => ".jpg",
        "image/jpg" => ".jpg",
        "image/gif" => ".gif",
        "image/bmp" => ".bmp",
        "image/webp" => ".webp",
        "image/tiff" => ".tiff",
        _ => string.Empty
    };
}
