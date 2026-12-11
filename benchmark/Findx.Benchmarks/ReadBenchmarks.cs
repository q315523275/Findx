using BenchmarkDotNet.Attributes;
using Findx.Data;
using FreeSql;

namespace Findx.Benchmarks;

/// <summary>
///     读路径：原生 FreeSql 与 Findx 仓储的同 SQL 对照
///     <para>每组两行必须产生完全相同的 SQL 与结果集，否则比的是数据量而不是包装层</para>
/// </summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 5, invocationCount: 200)]
public class ReadBenchmarks
{
    private BenchHost _host;
    private IFreeSql _freeSql;
    private IRepository<BenchEntity, long> _repository;
    private List<SortCondition<BenchEntity>> _sorts;

    [GlobalSetup]
    public void Setup()
    {
        _host = BenchHost.Create();
        _freeSql = _host.FreeSql;
        _repository = _host.Repository;
        _sorts =
        [
            new SortCondition<BenchEntity> { Conditions = a => a.Id, SortDirection = System.ComponentModel.ListSortDirection.Ascending }
        ];

        // 预热：让表达式编译、实体元数据、连接池全部就绪，避免首个样本把成本算进来
        for (var i = 0; i < 200; i++)
        {
            _freeSql.Select<BenchEntity>().Where(a => a.Id == 137).First();
            _repository.Select(a => a.Id == 137);
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _host.Dispose();
    }

    /// <summary>
    ///     原生：按主键取单条
    /// </summary>
    [Benchmark(Baseline = true)]
    public BenchEntity Raw_PointQuery()
    {
        return _freeSql.Select<BenchEntity>().Where(a => a.Id == 137).First();
    }

    /// <summary>
    ///     仓储：按主键取单条
    /// </summary>
    [Benchmark]
    public BenchEntity Repository_PointQuery()
    {
        return _repository.Select(a => a.Id == 137)[0];
    }

    /// <summary>
    ///     原生：Top20 列表
    /// </summary>
    [Benchmark]
    public List<BenchEntity> Raw_Top20()
    {
        return _freeSql.Select<BenchEntity>().Where(a => a.Age > 25).OrderBy(a => a.Id).Limit(20).ToList();
    }

    /// <summary>
    ///     仓储：Top20 列表
    /// </summary>
    [Benchmark]
    public List<BenchEntity> Repository_Top20()
    {
        return _repository.Top(20, a => a.Age > 25, _sorts);
    }

    /// <summary>
    ///     原生：分页（含总数）
    /// </summary>
    [Benchmark]
    public int Raw_Paged()
    {
        var list = _freeSql.Select<BenchEntity>().Where(a => a.Age > 25).OrderBy(a => a.Id).Count(out var total).Page(1, 20).ToList();
        return list.Count + (int)total;
    }

    /// <summary>
    ///     仓储：分页（含总数）
    /// </summary>
    [Benchmark]
    public int Repository_Paged()
    {
        var page = _repository.Paged(1, 20, a => a.Age > 25, _sorts);
        return page.Rows.Count + (int)page.TotalRows;
    }

    /// <summary>
    ///     原生：条件计数
    /// </summary>
    [Benchmark]
    public long Raw_Count()
    {
        return _freeSql.Select<BenchEntity>().Where(a => a.Age > 25).Count();
    }

    /// <summary>
    ///     仓储：条件计数
    /// </summary>
    [Benchmark]
    public long Repository_Count()
    {
        return _repository.Count(a => a.Age > 25);
    }
}
