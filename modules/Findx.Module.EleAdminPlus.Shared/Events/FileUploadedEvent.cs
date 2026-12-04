using Findx.Common;
using Findx.Messaging;
using Findx.Module.EleAdminPlus.Shared.Models;

namespace Findx.Module.EleAdminPlus.Shared.Events;

/// <summary>
///     文件上传成功事件
/// </summary>
public sealed class FileUploadedEvent: IApplicationEvent, IAsync
{
    /// <summary>
    ///     Ctor
    /// </summary>
    public FileUploadedEvent() { }

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="fileInfo"></param>
    /// <param name="fileUrl">文件对外地址（由 FileUrlBuilder 现算，实体不再存快照）</param>
    public FileUploadedEvent(SysFileInfo fileInfo, string fileUrl)
    {
        FileId = fileInfo.Id;
        FileName = fileInfo.Name;
        FileLength = fileInfo.Length;
        FileKey = fileInfo.Path;
        FileUrl = fileUrl;
        
        FileType = fileInfo.FileType;
        FileTypeId = fileInfo.FileTypeId;
        FileTypeName = fileInfo.FileTypeName;
        
        OrgId = fileInfo.OrgId;
        OrgName = fileInfo.OrgName;
        Creator = fileInfo.Creator;
        CreatorId = fileInfo.CreatorId;
        CreatedTime = fileInfo.CreatedTime;
    }

    /// <summary>
    ///     文件Id
    /// </summary>
    public long FileId { get; set; }
    
    /// <summary>
    ///     文件名称
    /// </summary>
    public string FileName { get; set; }

    /// <summary>
    ///     文件存储键（形如 storage/default/2026/12/02/xxx.png，可直接用于 IFileStore 读写）
    /// </summary>
    public string FileKey { get; set; }

    /// <summary>
    ///     文件大小(kb)
    /// </summary>
    public long FileLength { get; set; }
    
    /// <summary>
    ///     文件网址
    /// </summary>
    public string FileUrl { get; set; }
    
    
    /// <summary>
    ///     文件类型
    /// </summary>
    public int FileType { get; set; }
    
    /// <summary>
    ///     文件类型Id
    /// </summary>
    public long? FileTypeId { get; set; }
    
    /// <summary>
    ///     文件类型Id名称
    /// </summary>
    public string FileTypeName { get; set; }
    
    /// <summary>
    ///     机构Id
    /// </summary>
    public long? OrgId { get; set; }
    
    /// <summary>
    ///     机构名称
    /// </summary>
    public string OrgName { get; set; }
    
    /// <summary>
    ///     创建人
    /// </summary>
    public long? CreatorId { get; set; }

    /// <summary>
    ///     创建人
    /// </summary>
    public string Creator { get; set; }

    /// <summary>
    ///     创建时间
    /// </summary>
    public DateTime? CreatedTime { get; set; }
}