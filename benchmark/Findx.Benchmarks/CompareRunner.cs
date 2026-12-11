using System.Diagnostics;
using Findx.Data;
using FreeSql;

namespace Findx.Benchmarks;

/// <summary>
///     快速对照：交替测量「原生 FreeSql」与「Findx 仓储」，并附一组噪声对照
///     <para>BenchmarkDotNet 适合出正式数据，但它跑一轮要几分钟；这里给 CI/本地改动后随手一跑的口径</para>
///     <para>两种模式都必须保证两侧产生同一条 SQL、同一个结果集，否则比的是数据量差异而非包装层开销</para>
/// </summary>
public static class CompareRunner
{
    private const int Warmup = 3000;
    private const int Iterations = 20000;

    /// <summary>
    ///     执行对照并打印结果表
    /// </summary>
    public static void Run()
    {
        using var host = BenchHost.Create();
        var freeSql = host.FreeSql;
        var repository = host.Repository;
        var sorts = new List<SortCondition<BenchEntity>>
        {
            new() { Conditions = a => a.Id, SortDirection = System.ComponentModel.ListSortDirection.Ascending }
        };

        Console.WriteLine($"Findx.FreeSql 包装层对照（迭代 {Iterations}，预热 {Warmup}）");
        Console.WriteLine($"FreeSql {typeof(IFreeSql).Assembly.GetName().Version}  .NET {Environment.Version}");
        Console.WriteLine();

        for (var i = 0; i < Warmup; i++)
        {
            freeSql.Select<BenchEntity>().Where(a => a.Id == 137).First();
            repository.Select(a => a.Id == 137);
        }

        Compare("主键取单条", repository,
            () => freeSql.Select<BenchEntity>().Where(a => a.Id == 137).First(),
            _ => repository.Select(a => a.Id == 137)[0]);

        Compare("Top20 列表", repository,
            () => freeSql.Select<BenchEntity>().Where(a => a.Age > 25).OrderBy(a => a.Id).Limit(20).ToList(),
            _ => repository.Top(20, a => a.Age > 25, sorts));

        Compare("分页 1/20（含 Count）", repository,
            () =>
            {
                var list = freeSql.Select<BenchEntity>().Where(a => a.Age > 25).OrderBy(a => a.Id).Count(out var total).Page(1, 20).ToList();
                return list.Count + (int)total;
            },
            _ =>
            {
                var page = repository.Paged(1, 20, a => a.Age > 25, sorts);
                return page.Rows.Count + (int)page.TotalRows;
            });

        Compare("条件计数", repository,
            () => freeSql.Select<BenchEntity>().Where(a => a.Age > 25).Count(),
            _ => repository.Count(a => a.Age > 25));

        Compare("噪声对照（原生连续两次）", repository,
            () => freeSql.Select<BenchEntity>().Where(a => a.Age > 25).OrderBy(a => a.Id).Limit(20).ToList(),
            _ => freeSql.Select<BenchEntity>().Where(a => a.Age > 25).OrderBy(a => a.Id).Limit(20).ToList());

        CompareWrite(host, "单条插入", "单条更新");

        Console.WriteLine($"仓储 Scoped 解析（每请求一次）：每次 {MeasureResolve(host):F2} µs");
        Console.WriteLine();
        Console.WriteLine("读：两侧同 SQL 同结果集，差值应落在噪声区间；写：仓储侧含时间/审计字段填充。");
    }

    private static void CompareWrite(BenchHost host, string insertTitle, string updateTitle)
    {
        var freeSql = host.FreeSql;
        var repository = host.Repository;

        host.Seed();
        var raw = new List<double>();
        var wrapped = new List<double>();
        var watch = new Stopwatch();
        for (var i = 0; i < Iterations; i++)
        {
            var rawEntity = new BenchEntity { Id = host.NextId(), Name = "raw", Age = 30, CreateTime = DateTime.Now };
            watch.Restart();
            freeSql.Insert(rawEntity).ExecuteAffrows();
            watch.Stop();
            raw.Add(watch.Elapsed.TotalMicroseconds);

            var repoEntity = new BenchEntity { Id = host.NextId(), Name = "repo", Age = 30, CreateTime = DateTime.Now };
            watch.Restart();
            repository.Insert(repoEntity);
            watch.Stop();
            wrapped.Add(watch.Elapsed.TotalMicroseconds);
        }

        Print(insertTitle, raw, wrapped);

        host.Seed();
        raw.Clear();
        wrapped.Clear();
        for (var i = 0; i < Iterations; i++)
        {
            var rawEntity = new BenchEntity { Id = i % 500 + 1, Name = "raw", Age = 31, CreateTime = DateTime.Now };
            watch.Restart();
            freeSql.Update<BenchEntity>().SetSource(rawEntity).ExecuteAffrows();
            watch.Stop();
            raw.Add(watch.Elapsed.TotalMicroseconds);

            var repoEntity = new BenchEntity { Id = i % 500 + 1, Name = "repo", Age = 31, CreateTime = DateTime.Now };
            watch.Restart();
            repository.Update(repoEntity);
            watch.Stop();
            wrapped.Add(watch.Elapsed.TotalMicroseconds);
        }

        Print(updateTitle, raw, wrapped);
    }

    private static void Compare(string title, IRepository<BenchEntity, long> repository, Func<object> raw, Func<IRepository<BenchEntity, long>, object> wrapped)
    {
        // 交替执行，避免两次独立循环被机器负载漂移影响
        var a = new List<double>();
        var b = new List<double>();
        var watch = new Stopwatch();
        for (var i = 0; i < Iterations; i++)
        {
            watch.Restart();
            raw();
            watch.Stop();
            a.Add(watch.Elapsed.TotalMicroseconds);

            watch.Restart();
            wrapped(repository);
            watch.Stop();
            b.Add(watch.Elapsed.TotalMicroseconds);
        }

        Print(title, a, b);
    }

    private static void Print(string title, List<double> raw, List<double> wrapped)
    {
        var rawMean = raw.Average();
        var wrappedMean = wrapped.Average();
        Console.WriteLine(title);
        Console.WriteLine($"  原生 FreeSql：均值 {rawMean,9:F2} µs   P95 {Percentile(raw, 0.95),9:F2} µs");
        Console.WriteLine($"  Findx 仓储 ：均值 {wrappedMean,9:F2} µs   P95 {Percentile(wrapped, 0.95),9:F2} µs");
        Console.WriteLine($"  差值 {wrappedMean - rawMean,+9:F2} µs   相对 {(wrappedMean - rawMean) / rawMean * 100,+7:F1}%");
        Console.WriteLine();
    }

    private static double MeasureResolve(BenchHost host)
    {
        var watch = new Stopwatch();
        var total = 0.0;
        for (var i = 0; i < Iterations; i++)
        {
            watch.Restart();
            _ = host.Repository;
            watch.Stop();
            total += watch.Elapsed.TotalMicroseconds;
        }

        return total / Iterations;
    }

    private static double Percentile(List<double> values, double percentile)
    {
        var sorted = values.OrderBy(x => x).ToList();
        var index = (int)Math.Ceiling(percentile * sorted.Count) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
    }
}
