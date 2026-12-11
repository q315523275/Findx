using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;

namespace Findx.Benchmarks;

/// <summary>
///     基准入口
///     <para><c>dotnet run -c Release</c>：BenchmarkDotNet 全量（正式数据，耗时较长）</para>
///     <para><c>dotnet run -c Release -- --compare</c>：快速对照，秒级出表，适合改动后自检</para>
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Any(a => a is "--compare" or "-c"))
        {
            try
            {
                CompareRunner.Run();
                return 0;
            }
            catch (InvalidOperationException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 2;
            }
        }

        if (args.Any(a => a is "--help" or "-h"))
        {
            PrintHelp();
            return 0;
        }

        try
        {
            // 先探一次连接，缺环境变量时直接给提示，而不是让 BenchmarkDotNet 抛一屏堆栈
            using (BenchHost.Create())
            {
            }
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        // FreeSql 及其数据库驱动的 NuGet 程序集不带优化标记，BDN 的优化校验会直接拒绝运行；
        // 这里显式放行，仅关闭该策略，不影响测量口径
        var config = DefaultConfig.Instance.WithOptions(ConfigOptions.DisableOptimizationsValidator);
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        return 0;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Findx.FreeSql 基准");
        Console.WriteLine();
        Console.WriteLine($"  需要环境变量 {BenchHost.ConnectionVariable}（PostgreSQL 连接串）");
        Console.WriteLine();
        Console.WriteLine("  dotnet run -c Release                    BenchmarkDotNet 全量");
        Console.WriteLine("  dotnet run -c Release -- --compare       快速对照（秒级）");
        Console.WriteLine("  dotnet run -c Release -- --filter *Read* 只跑读基准");
        Console.WriteLine();
        Console.WriteLine("基准自建 findx_bench_entity 表，结束时删除。");
    }
}
