using System.Threading;
using System.Threading.Tasks;
using Findx.Jobs.Client;
using Findx.Jobs.Common;

namespace Findx.WebHost.Jobs;

/// <summary>
///     test job
/// </summary>
[Job(Cron = "*/3 * * * * ?", Name = "演示自动任务")]
public class TestJob: IJob
{
    /// <summary>
    ///     执行任务
    /// </summary>
    /// <param name="context">任务上下文</param>
    /// <param name="cancellationToken"></param>
    /// <returns>执行结果</returns>
    public Task<JobResult> RunAsync(JobExecuteContext context, CancellationToken cancellationToken = default)
    {
        //Console.WriteLine(DateTime.Now);
        return Task.FromResult(JobResult.Success);
    }
}
