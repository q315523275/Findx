using Findx.Common;
using Findx.Messaging;

namespace Findx.Module.EleAdminPlus.Shared.Events;

/// <summary>
///     文件被访问事件（按 ID 读取/下载时发布，供审计与访问统计订阅）
/// </summary>
public sealed class FileAccessedEvent : IApplicationEvent, IAsync
{
    /// <summary>
    ///     文件记录 Id
    /// </summary>
    public long FileId { get; set; }

    /// <summary>
    ///     文件名称
    /// </summary>
    public string FileName { get; set; }

    /// <summary>
    ///     文件存储键
    /// </summary>
    public string FileKey { get; set; }

    /// <summary>
    ///     访问人 Id
    /// </summary>
    public string UserId { get; set; }

    /// <summary>
    ///     访问人
    /// </summary>
    public string UserName { get; set; }

    /// <summary>
    ///     租户 Id
    /// </summary>
    public string TenantId { get; set; }

    /// <summary>
    ///     客户端 IP
    /// </summary>
    public string ClientIp { get; set; }

    /// <summary>
    ///     是否为附件下载（false 表示在线预览）
    /// </summary>
    public bool IsDownload { get; set; }

    /// <summary>
    ///     访问时间
    /// </summary>
    public DateTime AccessedTime { get; set; }
}
