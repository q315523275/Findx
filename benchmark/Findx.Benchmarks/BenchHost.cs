using Findx.Data;
using Findx.FreeSql;
using FreeSql;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Findx.Benchmarks;

/// <summary>
///     基准运行环境：一个 IFreeSql、一个最小 DI 容器、一张独立基准表
///     <para>连接串从环境变量 <c>FINDBENCH_PG</c> 读取，例：<c>Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres;Password=***</c></para>
/// </summary>
public sealed class BenchHost : IDisposable
{
    /// <summary>
    ///     连接串环境变量名
    /// </summary>
    public const string ConnectionVariable = "FINDBENCH_PG";

    /// <summary>
    ///     种子行数，索引命中路径用
    /// </summary>
    public const int SeedRows = 500;

    private readonly ServiceProvider _root;
    private readonly IServiceScope _scope;
    private long _nextId = 100000;

    private BenchHost(string connectionString)
    {
        FreeSql = new FreeSqlBuilder()
            .UseConnectionString(DataType.PostgreSQL, connectionString)
            .UseAutoSyncStructure(true)
            .Build();

        var options = new FreeSqlOptions
        {
            Primary = "main",
            // 与生产常用配置对齐：开启插入/更新时间与审计字段填充，这是包装层唯一会改实体状态的地方
            CheckInsert = true,
            CheckUpdate = true,
            DataSource = new Dictionary<string, FreeSqlConnectionConfig>
            {
                ["main"] = new() { ConnectionString = connectionString, DbType = DataType.PostgreSQL }
            }
        };

        var client = new FreeSqlClient(options);
        client.RegisterSource("main", FreeSql);

        var services = new ServiceCollection();
        services.AddSingleton(FreeSql);
        services.AddSingleton(client);
        services.AddSingleton<IOptionsMonitor<FreeSqlOptions>>(new FixedOptionsMonitor(options));
        services.AddScoped(typeof(IRepository<,>), typeof(RepositoryWithTypedId<,>));
        _root = services.BuildServiceProvider();
        _scope = _root.CreateScope();

        // 显式建表：AutoSyncStructure 只在首次使用实体时触发，Seed 走的是裸 SQL
        FreeSql.CodeFirst.SyncStructure<BenchEntity>();
        Seed();
    }

    /// <summary>
    ///     原生 FreeSql 实例（对照组）
    /// </summary>
    public IFreeSql FreeSql { get; }

    /// <summary>
    ///     Findx 仓储（实验组），按 Scoped 解析，等价于一次请求取一次
    /// </summary>
    public IRepository<BenchEntity, long> Repository => _scope.ServiceProvider.GetRequiredService<IRepository<BenchEntity, long>>();

    /// <summary>
    ///     创建运行环境；缺少连接串时给出可操作提示
    /// </summary>
    public static BenchHost Create()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"未设置环境变量 {ConnectionVariable}，无法运行基准。示例：" + Environment.NewLine +
                $"  export {ConnectionVariable}=\"Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres;Password=***\"" + Environment.NewLine +
                "基准会自行创建并以 findx_bench_entity 为名的表，运行结束后删除。");

        return new BenchHost(connectionString);
    }

    /// <summary>
    ///     重建种子数据（写基准每轮开始前调用）
    /// </summary>
    public void Seed()
    {
        FreeSql.Ado.ExecuteNonQuery("DELETE FROM findx_bench_entity");
        var rows = Enumerable.Range(1, SeedRows)
            .Select(i => new BenchEntity { Id = i, Name = $"name-{i}", Age = 20 + i % 30, CreateTime = DateTime.Now })
            .ToList();
        FreeSql.Insert(rows).ExecuteAffrows();
    }

    /// <summary>
    ///     生成一个不与种子数据冲突的主键
    /// </summary>
    public long NextId()
    {
        return Interlocked.Increment(ref _nextId);
    }

    /// <summary>
    ///     释放资源并删除基准表
    /// </summary>
    public void Dispose()
    {
        try
        {
            FreeSql.Ado.ExecuteNonQuery("DROP TABLE IF EXISTS findx_bench_entity");
        }
        catch
        {
            // 清理失败不影响基准结论
        }

        _scope.Dispose();
        _root.Dispose();
        FreeSql.Dispose();
    }

    /// <summary>
    ///     固定值选项监视器：基准不需要热更新
    /// </summary>
    private sealed class FixedOptionsMonitor : IOptionsMonitor<FreeSqlOptions>
    {
        private readonly FreeSqlOptions _value;

        public FixedOptionsMonitor(FreeSqlOptions value)
        {
            _value = value;
        }

        public FreeSqlOptions CurrentValue => _value;

        public FreeSqlOptions Get(string name)
        {
            return _value;
        }

        public IDisposable OnChange(Action<FreeSqlOptions, string> listener)
        {
            return new NoopDisposable();
        }

        private sealed class NoopDisposable : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
