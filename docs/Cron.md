# Cron

> 归属：`Findx` 核心（`CronUtility`）｜ 目标框架：`net6.0` / `net8.0` / `net10.0` ｜ 使用方：`Findx` 内存调度、`Findx.Extensions.Scheduler`

CronUtility，内置调度任务中使用

> 使用示例

```js
/// <summary>
///     任务计数
/// </summary>
public void Increment(DateTimeOffset dateTimeOffset)
{
    TryCount++;
    IsRunning = false;
    LastRunTime = NextRunTime;
    if (IsSingle)
    {
        NextRunTime = null;
    }
    else if (FixedDelay > 0)
    {
        NextRunTime = dateTimeOffset.AddSeconds(FixedDelay);
    }
    else if (!string.IsNullOrWhiteSpace(CronExpress))
    {
        NextRunTime = CronUtility.GetNextOccurrence(CronExpress, dateTimeOffset);
    }
}
```
