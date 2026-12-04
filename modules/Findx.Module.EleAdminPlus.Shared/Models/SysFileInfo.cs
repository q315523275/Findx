using Findx.Data;
using FreeSql.DataAnnotations;

namespace Findx.Module.EleAdminPlus.Shared.Models;

/// <summary>
///     文件记录信息表
/// </summary>
[Table(Name = "sys_file_records")]
[Index("idx_sys_file_records_path", "Path")]
[EntityExtension(DataSource = "system")]
public class SysFileInfo: SysEntityBase, IDataDepartment<long>, ISoftDeletable
{
    /// <summary>
    ///     字典id
    /// </summary>
    [Column(IsPrimary = true)]
    public override long Id { get; set; }
    
    /// <summary>
    ///     文件名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     文件路径
    /// </summary>
    public string Path { get; set; }
    
    /// <summary>
    ///     文件大小(kb，由 Size 推导，保留供旧前端与报表使用)
    /// </summary>
    public long Length { get; set; }

    /// <summary>
    ///     文件字节长度（写入存储后的实际大小，缩放/压缩后以此为准）
    /// </summary>
    public long Size { get; set; }
    
    /// <summary>
    ///     内容类型
    /// </summary>
    public string ContentType { get; set; }
    
    /// <summary>
    ///     扩展名称
    /// </summary>
    public string Extension { get; set; }
    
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
    ///     租户ID（用于业务数据隔离）
    /// </summary>
    public long? TenantId { get; set; }
    
    /// <summary>
    ///     是否删除
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    ///     删除时间
    /// </summary>
    public DateTime? DeletionTime { get; set; }
}