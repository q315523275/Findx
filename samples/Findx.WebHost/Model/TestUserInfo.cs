using System;
using Findx.Data;
using FreeSql.DataAnnotations;

namespace Findx.WebHost.Model;

/// <summary>
///     示例用户实体
/// </summary>
public class TestUserInfo : ISoftDeletable, IEntity<int>
{
    /// <summary>
    ///     主键
    /// </summary>
    [Column(IsIdentity = true, IsPrimary = true)]
    public int Id { get; set; }

    /// <summary>
    ///     删除时间
    /// </summary>
    public DateTime? DeletionTime { get; set; }

    /// <summary>
    ///     是否删除
    /// </summary>
    public bool IsDeleted { get; set; }
    
    /// <summary>
    ///     浅拷贝
    /// </summary>
    /// <returns>副本</returns>
    public object Clone()
    {
        return this.MemberwiseClone();
    }
}