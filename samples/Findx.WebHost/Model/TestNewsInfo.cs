using System;
using Findx.Data;
using FreeSql.DataAnnotations;

namespace Findx.WebHost.Model;

/// <summary>
///     示例新闻实体
/// </summary>
public class TestNewsInfo : EntityBase<int>, IExtraObject, IRequest<int>, IResponse
{
    /// <summary>
    ///     主键
    /// </summary>
    [Column(IsIdentity = true, IsPrimary = true)]
    public override int Id { get; set; }

    /// <summary>
    ///     标题
    /// </summary>
    public string Title { get; set; }
    
    /// <summary>
    ///     作者
    /// </summary>
    public string Author { get; set; }
    
    /// <summary>
    ///     正文
    /// </summary>
    public string Content { get; set; }
    
    /// <summary>
    ///     状态
    /// </summary>
    public int Status { get; set; }

    /// <summary>
    ///     扩展属性
    /// </summary>
    public string ExtraProperties { get; set; }
    
    /// <summary>
    ///     创建时间
    /// </summary>
    [Column(Name = "CreationTime")]
    public DateTime? CreatedTime { get; set; }

    /// <summary>
    ///     创建人编号
    /// </summary>
    [Column(Name = "CreatorId")]
    public Guid? CreatorId { get; set; }

    /// <summary>
    ///     最后修改时间
    /// </summary>
    [Column(Name = "LastModificationTime")]
    public DateTime? LastUpdatedTime { get; set; }

    /// <summary>
    ///     最后修改人编号
    /// </summary>
    [Column(Name = "LastModifierId")]
    public Guid? LastUpdaterId { get; set; }
}