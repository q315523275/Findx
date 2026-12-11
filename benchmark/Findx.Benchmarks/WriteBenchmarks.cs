using BenchmarkDotNet.Attributes;
using Findx.Data;
using FreeSql;

namespace Findx.Benchmarks;

/// <summary>
///     写路径：原生 FreeSql 与 Findx 仓储对照
///     <para>仓储侧开启了 CheckInsert / CheckUpdate，因此会额外填充 CreatedTime / UpdatedTime 与审计字段，这是包装层的真实成本</para>
/// </summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 5, invocationCount: 100)]
public class WriteBenchmarks
{
    private BenchHost _host;
    private IFreeSql _freeSql;
    private IRepository<BenchEntity, long> _repository;

    [GlobalSetup]
    public void Setup()
    {
        _host = BenchHost.Create();
        _freeSql = _host.FreeSql;
        _repository = _host.Repository;
        _host.Seed();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _host.Dispose();
    }

    /// <summary>
    ///     原生：单条插入
    /// </summary>
    [Benchmark(Baseline = true)]
    public int Raw_Insert()
    {
        var entity = new BenchEntity { Id = _host.NextId(), Name = "raw", Age = 30, CreateTime = DateTime.Now };
        return _freeSql.Insert(entity).ExecuteAffrows();
    }

    /// <summary>
    ///     仓储：单条插入（含时间与审计字段填充）
    /// </summary>
    [Benchmark]
    public int Repository_Insert()
    {
        var entity = new BenchEntity { Id = _host.NextId(), Name = "repo", Age = 30, CreateTime = DateTime.Now };
        return _repository.Insert(entity);
    }

    /// <summary>
    ///     原生：按实体整行更新
    /// </summary>
    [Benchmark]
    public int Raw_Update()
    {
        var entity = new BenchEntity { Id = 7, Name = "raw", Age = 31, CreateTime = DateTime.Now };
        return _freeSql.Update<BenchEntity>().SetSource(entity).ExecuteAffrows();
    }

    /// <summary>
    ///     仓储：按实体整行更新（含更新时间与审计字段填充）
    /// </summary>
    [Benchmark]
    public int Repository_Update()
    {
        var entity = new BenchEntity { Id = 7, Name = "repo", Age = 31, CreateTime = DateTime.Now };
        return _repository.Update(entity);
    }
}
