using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Diagnostics;
using System;

namespace Findx.Playwright.Diagnostics;

/// <summary>
///     Playwright 指标埋点：基于 System.Diagnostics.Metrics
/// </summary>
public sealed class PlaywrightTelemetry : IDisposable
{
    /// <summary>
    ///     Meter 名称
    /// </summary>
    public const string MeterName = "Findx.Playwright";

    private readonly Meter _meter;
    private readonly Counter<long> _operations;
    private readonly Histogram<double> _duration;
    private readonly Counter<long> _browserLaunches;
    private readonly Counter<long> _browserDisconnected;
    private readonly Counter<long> _timeouts;
    private readonly Counter<long> _captureFailures;
    private readonly Counter<long> _routeFailures;
    private readonly Histogram<double> _queueWait;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="activeCountProvider">当前并发执行数提供者，可为空</param>
    public PlaywrightTelemetry(Func<int> activeCountProvider = null)
    {
        _meter = new Meter(MeterName);
        _operations = _meter.CreateCounter<long>("findx.playwright.operations", description: "Playwright 操作次数");
        _duration = _meter.CreateHistogram<double>("findx.playwright.duration", "ms", "Playwright 操作耗时");
        _browserLaunches = _meter.CreateCounter<long>("findx.playwright.browser.launches", description: "浏览器启动次数");
        _browserDisconnected = _meter.CreateCounter<long>("findx.playwright.browser.disconnected", description: "浏览器断连次数");
        _timeouts = _meter.CreateCounter<long>("findx.playwright.timeouts", description: "Playwright 操作超时次数");
        _captureFailures = _meter.CreateCounter<long>("findx.playwright.capture_failed", description: "响应捕获失败次数");
        _routeFailures = _meter.CreateCounter<long>("findx.playwright.route_failed", description: "请求拦截路由处理失败次数");
        _queueWait = _meter.CreateHistogram<double>("findx.playwright.queue_wait", "ms", "等待并发名额的排队耗时");
        _meter.CreateObservableGauge("findx.playwright.active", () => activeCountProvider?.Invoke() ?? 0, description: "当前并发执行的页面操作数");
    }

    /// <summary>
    ///     记录一次操作
    /// </summary>
    /// <param name="operation">操作类型：pdf / screenshot / scrape / session_create / session 等</param>
    /// <param name="elapsed">耗时</param>
    /// <param name="success">是否成功</param>
    public void RecordOperation(string operation, TimeSpan elapsed, bool success)
    {
        var tags = new TagList { { "operation", operation }, { "outcome", success ? "success" : "failure" } };
        _operations.Add(1, tags);
        _duration.Record(elapsed.TotalMilliseconds, new TagList { { "operation", operation } });
    }

    /// <summary>
    ///     记录一次操作超时
    /// </summary>
    /// <param name="operation"></param>
    public void RecordTimeout(string operation)
    {
        _timeouts.Add(1, new KeyValuePair<string, object>("operation", operation));
    }

    /// <summary>
    ///     记录一次浏览器启动
    /// </summary>
    public void RecordBrowserLaunch()
    {
        _browserLaunches.Add(1);
    }

    /// <summary>
    ///     记录一次浏览器断连
    /// </summary>
    /// <param name="slot">浏览器池槽位索引</param>
    public void RecordBrowserDisconnected(int slot)
    {
        _browserDisconnected.Add(1, new KeyValuePair<string, object>("slot", slot));
    }

    /// <summary>
    ///     记录一次响应捕获失败
    /// </summary>
    /// <param name="reason">失败原因：body_read / handler / max_responses 等</param>
    public void RecordCaptureFailed(string reason)
    {
        _captureFailures.Add(1, new KeyValuePair<string, object>("reason", reason ?? "unknown"));
    }

    /// <summary>
    ///     记录一次请求拦截路由处理失败
    /// </summary>
    /// <param name="reason">失败原因</param>
    public void RecordRouteFailed(string reason)
    {
        _routeFailures.Add(1, new KeyValuePair<string, object>("reason", reason ?? "unknown"));
    }

    /// <summary>
    ///     记录一次并发排队等待耗时
    /// </summary>
    /// <param name="wait">排队耗时</param>
    public void RecordQueueWait(TimeSpan wait)
    {
        _queueWait.Record(wait.TotalMilliseconds);
    }

    /// <summary>
    ///     释放 Meter
    /// </summary>
    public void Dispose()
    {
        _meter.Dispose();
    }
}
