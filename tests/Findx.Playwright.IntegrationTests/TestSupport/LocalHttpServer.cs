using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Findx.Playwright.IntegrationTests.TestSupport;

/// <summary>
///     本地可控测试站：不依赖公网，覆盖列表、动态 XHR、慢响应、大响应、Cookie 等场景
/// </summary>
public sealed class LocalHttpServer : IAsyncDisposable
{
    private readonly HttpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;

    public int Port { get; }
    public string BaseUrl => $"http://127.0.0.1:{Port}";
    public int ApiItemsRequestCount;

    public static string ListHtml =>
        """
        <!DOCTYPE html>
        <html><head><meta charset="utf-8"><title>标讯列表</title></head>
        <body>
          <h1 id="page-title">标讯列表</h1>
          <ul id="rows">
            <li class="row" data-id="101"><a class="title" href="/detail/101">滁州智慧园区建设项目招标公告</a><span class="org">滁州市公共资源交易中心</span><span class="date">2026-12-01</span></li>
            <li class="row" data-id="102"><a class="title" href="/detail/102">天长市人民医院设备采购公告</a><span class="org">天长市人民医院</span><span class="date">2026-12-02</span></li>
            <li class="row" data-id="103"><a class="title" href="/detail/103">明光市道路养护工程招标公告</a><span class="org">明光市交通局</span><span class="date">2026-12-03</span></li>
          </ul>
        </body></html>
        """;

    public static string DynamicHtml =>
        """
        <!DOCTYPE html>
        <html><head><meta charset="utf-8"><title>动态加载</title></head>
        <body>
          <h1 id="page-title">动态加载页面</h1>
          <div id="app">loading</div>
          <script>
            window.addEventListener('load', function () {
              fetch('/api/items')
                .then(function (r) { return r.json(); })
                .then(function (d) { document.getElementById('app').textContent = JSON.stringify(d); });
            });
          </script>
        </body></html>
        """;

    public const string ItemsJson = "{\"items\":[{\"id\":1,\"title\":\"标讯A\"},{\"id\":2,\"title\":\"标讯B\"}]}";

    public LocalHttpServer()
    {
        Port = GetFreePort();
        _listener = new HttpListener();
        _listener.Prefixes.Add(BaseUrl + "/");
        _listener.Start();
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    private static int GetFreePort()
    {
        var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        var port = ((IPEndPoint)tcp.LocalEndpoint).Port;
        tcp.Stop();
        return port;
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleAsync(context));
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        try
        {
            var path = context.Request.Url?.AbsolutePath ?? "/";
            switch (path)
            {
                case "/html":
                    await WriteHtmlAsync(context.Response, "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>静态页</title></head><body><h1 id=\"title\">Hello Playwright</h1></body></html>").ConfigureAwait(false);
                    break;
                case "/list":
                    await WriteHtmlAsync(context.Response, ListHtml).ConfigureAwait(false);
                    break;
                case "/dynamic":
                    await WriteHtmlAsync(context.Response, DynamicHtml).ConfigureAwait(false);
                    break;
                case "/api/items":
                    Interlocked.Increment(ref ApiItemsRequestCount);
                    await WriteJsonAsync(context.Response, ItemsJson).ConfigureAwait(false);
                    break;
                case "/big-page":
                    await WriteHtmlAsync(context.Response, DynamicHtml.Replace("/api/items", "/api/big")).ConfigureAwait(false);
                    break;
                case "/api/big":
                    // 使用 chunked 传输（不声明 Content-Length），用于验证读取后的超限判定与 PersistToFile 路径
                    await WriteChunkedJsonAsync(context.Response, "{\"data\":\"" + new string('x', 200_000) + "\"}").ConfigureAwait(false);
                    break;
                case "/two-big-page":
                    await WriteHtmlAsync(context.Response,
                        """
                        <!DOCTYPE html><html><head><meta charset="utf-8"><title>双大响应</title></head><body>
                        <script>
                          window.addEventListener('load', function () {
                            Promise.all([
                              fetch('/api/part-a').then(function (r) { return r.text(); }),
                              fetch('/api/part-b').then(function (r) { return r.text(); })
                            ]);
                          });
                        </script></body></html>
                        """).ConfigureAwait(false);
                    break;
                case "/api/part-a":
                    await WriteJsonAsync(context.Response, "{\"data\":\"" + new string('a', 8000) + "\"}").ConfigureAwait(false);
                    break;
                case "/api/part-b":
                    await WriteJsonAsync(context.Response, "{\"data\":\"" + new string('b', 8000) + "\"}").ConfigureAwait(false);
                    break;
                case "/huge-header-page":
                    await WriteHtmlAsync(context.Response,
                        """
                        <!DOCTYPE html><html><head><meta charset="utf-8"><title>超大声明响应</title></head><body>
                        <script>
                          window.addEventListener('load', function () {
                            fetch('/api/huge-header').then(function (r) { return r.text(); }).catch(function () {});
                          });
                        </script></body></html>
                        """).ConfigureAwait(false);
                    break;
                case "/api/huge-header":
                    await WriteHugeDeclaredResponseAsync(context.Response).ConfigureAwait(false);
                    break;
                case "/slow-page":
                    await Task.Delay(4000).ConfigureAwait(false);
                    await WriteHtmlAsync(context.Response, "<!DOCTYPE html><html><body><h1 id=\"title\">Slow</h1></body></html>").ConfigureAwait(false);
                    break;
                case "/cookie":
                    await WriteHtmlAsync(context.Response,
                        """
                        <!DOCTYPE html><html><head><meta charset="utf-8"><title>Cookie</title></head>
                        <body><div id="c"></div><script>document.getElementById('c').textContent = document.cookie || 'empty';</script></body></html>
                        """).ConfigureAwait(false);
                    break;
                default:
                    await WriteHtmlAsync(context.Response, "<!DOCTYPE html><html><body>not found</body></html>", 404).ConfigureAwait(false);
                    break;
            }
        }
        catch
        {
            try { context.Response.Abort(); } catch { /* ignore */ }
        }
    }

    /// <summary>
    ///     声明 500MB Content-Length 但只发送少量正文并保持连接：用于验证捕获层在调用 BodyAsync 之前根据 Content-Length 早期拒绝
    /// </summary>
    private static async Task WriteHugeDeclaredResponseAsync(HttpListenerResponse response)
    {
        try
        {
            response.StatusCode = 200;
            response.ContentType = "application/json; charset=utf-8";
            response.ContentLength64 = 500_000_000;
            response.Headers["Cache-Control"] = "no-store";
            var prefix = Encoding.UTF8.GetBytes("{\"data\":\"");
            await response.OutputStream.WriteAsync(prefix, 0, prefix.Length).ConfigureAwait(false);
            await response.OutputStream.FlushAsync().ConfigureAwait(false);
            await Task.Delay(8000).ConfigureAwait(false);
        }
        finally
        {
            try { response.Abort(); } catch { /* ignore */ }
        }
    }

    private static async Task WriteHtmlAsync(HttpListenerResponse response, string html, int statusCode = 200)
    {
        await WriteBytesAsync(response, Encoding.UTF8.GetBytes(html), "text/html; charset=utf-8", statusCode).ConfigureAwait(false);
    }

    private static async Task WriteJsonAsync(HttpListenerResponse response, string json, int statusCode = 200)
    {
        await WriteBytesAsync(response, Encoding.UTF8.GetBytes(json), "application/json; charset=utf-8", statusCode).ConfigureAwait(false);
    }

    private static async Task WriteChunkedJsonAsync(HttpListenerResponse response, string json)
    {
        response.StatusCode = 200;
        response.ContentType = "application/json; charset=utf-8";
        response.SendChunked = true;
        response.Headers["Cache-Control"] = "no-store";
        var bytes = Encoding.UTF8.GetBytes(json);
        await response.OutputStream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
        response.OutputStream.Close();
    }

    private static async Task WriteBytesAsync(HttpListenerResponse response, byte[] bytes, string contentType, int statusCode)
    {
        response.StatusCode = statusCode;
        response.ContentType = contentType;
        response.ContentLength64 = bytes.Length;
        response.Headers["Cache-Control"] = "no-store";
        await response.OutputStream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
        response.OutputStream.Close();
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try { _listener.Stop(); } catch { /* ignore */ }
        try { _listener.Close(); } catch { /* ignore */ }
        try { await Task.WhenAny(_acceptLoop, Task.Delay(1000)).ConfigureAwait(false); } catch { /* ignore */ }
        _cts.Dispose();
    }
}
