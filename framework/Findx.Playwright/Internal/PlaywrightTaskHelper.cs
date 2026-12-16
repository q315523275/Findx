using System.Threading.Tasks;
using System.Threading;

namespace Findx.Playwright.Internal;

internal static class PlaywrightTaskHelper
{
    public static void Observe(Task task)
    {
        if (task == null)
            return;

        _ = task.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }
}
