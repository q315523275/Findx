namespace Findx.Module.EleAdminPlus.Shared.Dtos.File;

/// <summary>
///     文件引用信息（业务存 JSONB 时只存 FileId，其余字段读取时由服务补齐）
/// </summary>
public class FileRefDto
{
    /// <summary>
    ///     文件记录Id（唯一稳定锚点）
    /// </summary>
    public long FileId { get; set; }

    /// <summary>
    ///     文件名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     文件大小(字节)
    /// </summary>
    public long Size { get; set; }

    /// <summary>
    ///     内容类型
    /// </summary>
    public string ContentType { get; set; }

    /// <summary>
    ///     扩展名
    /// </summary>
    public string Extension { get; set; }

    /// <summary>
    ///     预览地址（按 Id 现算，不落库）
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    ///     下载地址（按 Id 现算，不落库）
    /// </summary>
    public string DownloadUrl { get; set; }

    /// <summary>
    ///     缩略图地址（仅图片有值）
    /// </summary>
    public string Thumbnail { get; set; }
}
