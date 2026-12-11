using Findx.Data;
using FreeSql.DataAnnotations;

namespace Findx.Benchmarks;

/// <summary>
///     基准测试实体
///     <para>用独立表名，避免与业务表撞名；字段刻意保持简单，让测量结果聚焦在仓储包装层而非映射开销</para>
/// </summary>
[Table(Name = "findx_bench_entity")]
public class BenchEntity : IEntity<long>
{
    /// <summary>
    ///     主键
    ///     <para>插入基准里由调用方显式赋值，避免 identity 回填引入额外往返差异</para>
    /// </summary>
    [Column(IsPrimary = true)]
    public long Id { get; set; }

    /// <summary>
    ///     名称
    /// </summary>
    [Column(StringLength = 64)]
    public string Name { get; set; }

    /// <summary>
    ///     年龄（用于条件过滤）
    /// </summary>
    public int Age { get; set; }

    /// <summary>
    ///     创建时间
    /// </summary>
    public DateTime CreateTime { get; set; }

    /// <summary>
    ///     克隆
    /// </summary>
    /// <returns></returns>
    public object Clone()
    {
        return MemberwiseClone();
    }
}
