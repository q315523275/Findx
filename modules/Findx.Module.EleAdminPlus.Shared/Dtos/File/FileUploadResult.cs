namespace Findx.Module.EleAdminPlus.Shared.Dtos.File;

/// <summary>
///     文件上传结果
/// </summary>
public class FileUploadResult
{
    /// <summary>
    ///     文件记录 Id（后续按 ID 读取/下载、关联业务都靠它）
    /// </summary>
    public long FileId { get; set; }

    /// <summary>
    ///     文件记录 Id 的字符串形式（前端 Schema 里 Id 常为字符串，避免精度丢失）
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    ///     原始文件名
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     原始文件名（与 Name 同值）
    /// </summary>
    public string FileName { get; set; }

    /// <summary>
    ///     存储键，形如 storage/default/2026/12/03/xxx.png，落库用
    /// </summary>
    public string Path { get; set; }

    /// <summary>
    ///     实际写入存储的字节数（图片缩放/压缩后）
    /// </summary>
    public long Size { get; set; }

    /// <summary>
    ///     匿名直链，可给 &lt;img&gt; / &lt;a&gt; 直接引用（不能带令牌）
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    ///     鉴权下载地址（按记录 Id，支持断点续传）
    /// </summary>
    public string DownloadUrl { get; set; }

    /// <summary>
    ///     缩略图地址（仅图片有值，可追加 width 参数）
    /// </summary>
    public string Thumbnail { get; set; }
}
