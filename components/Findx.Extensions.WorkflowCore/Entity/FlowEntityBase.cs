using Findx.Data;
using FreeSql.DataAnnotations;

namespace Findx.Extensions.WorkflowCore.Entity;

/// <summary>
///     实体基类
/// </summary>
public abstract class FlowEntityBase: EntityBase<long>, IFullAudited<long>
{
    //  Id 沿用 EntityBase<long> 的虚属性，这里不要 override：
    //  FreeSql 按声明所在类型解析主键元数据，重写会让主键映射丢失；
    //  主键由 IKeyGenerator<long>（雪花）在插入前生成，不依赖数据库自增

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
    ///     <para>必须允许插入：<c>flw_task_his</c> 是"插入即终态"的表，一条记录写入后不再更新，
    ///     若这里限制为 <c>CanInsert = false</c>，办理人字段永远落不了库，审批记录会显示"未知办理人"</para>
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