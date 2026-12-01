using Findx.Data;
using FreeSql.DataAnnotations;

namespace Findx.Module.EleAdminPlus.Shared.Models;

/// <summary>
///     实体基类
/// </summary>
public class SysEntityBase: EntityBase<long>, IFullAudited<long>
{
    /// <summary>
    ///     创建人
    /// </summary>
    [Column(CanInsert = true, CanUpdate = false, Position = -6)]
    public string Creator { get; set; }
    
    /// <summary>
    ///     创建人Id
    /// </summary>
    [Column(CanInsert = true, CanUpdate = false, Position = -5)]
    public long? CreatorId { get; set; }
    
    /// <summary>
    ///     创建时间
    /// </summary>
    [Column(CanInsert = true, CanUpdate = false, Position = -4)]
    public DateTime? CreatedTime { get; set; }
    
    /// <summary>
    ///     更新人
    /// </summary>
    [Column(CanInsert = true, CanUpdate = true, Position = -3)]
    public string LastUpdater { get; set; }

    /// <summary>
    ///     更新人Id
    /// </summary>
    [Column(CanInsert = true, CanUpdate = true, Position = -2)]
    public long? LastUpdaterId { get; set; }

    /// <summary>
    ///     更新时间
    /// </summary>
    [Column(CanInsert = true, CanUpdate = true, Position = -1)]
    public DateTime? LastUpdatedTime { get; set; }
}