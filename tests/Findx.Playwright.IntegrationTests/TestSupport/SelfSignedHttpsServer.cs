using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Findx.Playwright.IntegrationTests.TestSupport;

/// <summary>
///     本地自签名 HTTPS 测试站：用于验证默认拒绝证书错误与来源级例外放行。
///     证书由 C# 生成 PEM；服务端优先通过 python3(ssl) 启动，避免 macOS 上 AppleCrypto 对临时私钥的限制。
/// </summary>
public sealed class SelfSignedHttpsServer : IAsyncDisposable
{
    private const string ServerScript = """
        import http.server, ssl, sys
        cert, key = sys.argv[1], sys.argv[2]
        class H(http.server.BaseHTTPRequestHandler):
            def do_GET(self):
                body = "<html><head><meta charset='utf-8'><title>HTTPS</title></head><body><h1 id='secure'>HTTPS OK</h1></body></html>".encode("utf-8")
                self.send_response(200)
                self.send_header("Content-Type", "text/html; charset=utf-8")
                self.send_header("Content-Length", str(len(body)))
                self.send_header("Connection", "close")
                self.end_headers()
                self.wfile.write(body)
            def log_message(self, *a):
                pass
        httpd = http.server.HTTPServer(("127.0.0.1", 0), H)
        ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        ctx.load_cert_chain(cert, key)
        httpd.socket = ctx.wrap_socket(httpd.socket, server_side=True)
        print(httpd.server_port, flush=True)
        httpd.serve_forever()
        """;

    private readonly string _tempDirectory;
    private readonly Process _pythonProcess;
    private readonly TcpListener _managedListener;
    private readonly X509Certificate2 _managedCertificate;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _acceptLoop;

    public int Port { get; }
    public string BaseUrl => $"https://127.0.0.1:{Port}";
    public const string ExpectedText = "HTTPS OK";

    private SelfSignedHttpsServer(string tempDirectory, Process pythonProcess, int port)
    {
        _tempDirectory = tempDirectory;
        _pythonProcess = pythonProcess;
        Port = port;
    }

    private SelfSignedHttpsServer(string tempDirectory, TcpListener listener, X509Certificate2 certificate, int port)
    {
        _tempDirectory = tempDirectory;
        _managedListener = listener;
        _managedCertificate = certificate;
        Port = port;
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    public static async Task<SelfSignedHttpsServer> StartAsync()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), "findx-pw-https-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        var certPath = Path.Combine(tempDirectory, "cert.pem");
        var keyPath = Path.Combine(tempDirectory, "key.pem");

        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddIpAddress(IPAddress.Loopback);
        san.AddDnsName("localhost");
        request.CertificateExtensions.Add(san.Build());
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        await File.WriteAllTextAsync(certPath, cert.ExportCertificatePem());
        await File.WriteAllTextAsync(keyPath, rsa.ExportPkcs8PrivateKeyPem());

        var scriptPath = Path.Combine(tempDirectory, "https_server.py");
        await File.WriteAllTextAsync(scriptPath, ServerScript);

        // 优先 python3/python 启动（跨平台可用，macOS 上避免 SslStream 临时私钥限制）
        foreach (var python in new[] { "python3", "python" })
        {
            try
            {
                var process = TryStartPython(python, scriptPath, certPath, keyPath);
                if (process == null)
                    continue;
                var lineTask = process.StandardOutput.ReadLineAsync();
                var completed = await Task.WhenAny(lineTask, Task.Delay(10000));
                if (completed == lineTask && int.TryParse((await lineTask)?.Trim(), out var port))
                    return new SelfSignedHttpsServer(tempDirectory, process, port);
                try { if (!process.HasExited) process.Kill(true); } catch { /* ignore */ }
            }
            catch
            {
                // 尝试下一个解释器或内存实现
            }
        }

        // 非 macOS 回退到 .NET SslStream
        if (OperatingSystem.IsMacOS())
            throw new InvalidOperationException("自签名 HTTPS 测试站需要 python3（未在 PATH 中找到或启动失败）");

        var managedCert = X509Certificate2.CreateFromPemFile(certPath, keyPath);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var managedPort = ((IPEndPoint)listener.LocalEndpoint).Port;
        return new SelfSignedHttpsServer(tempDirectory, listener, managedCert, managedPort);
    }

    private static Process TryStartPython(string python, string scriptPath, string certPath, string keyPath)
    {
        var psi = new ProcessStartInfo
        {
            FileName = python,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add(scriptPath);
        psi.ArgumentList.Add(certPath);
        psi.ArgumentList.Add(keyPath);
        Process process;
        try
        {
            process = Process.Start(psi);
        }
        catch
        {
            return null;
        }
        if (process == null)
            return null;
        // 持续读取 stderr，避免管道缓冲区写满阻塞
        _ = process.StandardError.ReadToEndAsync();
        return process;
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _managedListener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
            }
            catch
            {
                break;
            }

            _ = Task.Run(() => HandleManagedAsync(client));
        }
    }

    private async Task HandleManagedAsync(TcpClient client)
    {
        try
        {
            using var _ = client;
            await using var ssl = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
            await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = _managedCertificate,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                ClientCertificateRequired = false
            }, _cts.Token).ConfigureAwait(false);

            var buffer = new byte[8192];
            var received = 0;
            while (received < buffer.Length)
            {
                var read = await ssl.ReadAsync(buffer.AsMemory(received, buffer.Length - received), _cts.Token).ConfigureAwait(false);
                if (read <= 0)
                    break;
                received += read;
                if (Encoding.ASCII.GetString(buffer, 0, received).Contains("\r\n\r\n", StringComparison.Ordinal))
                    break;
            }

            var html = $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>HTTPS</title></head><body><h1 id=\"secure\">{ExpectedText}</h1></body></html>";
            var bodyBytes = Encoding.UTF8.GetBytes(html);
            var headerBytes = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bodyBytes.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            await ssl.WriteAsync(headerBytes, _cts.Token).ConfigureAwait(false);
            await ssl.WriteAsync(bodyBytes, _cts.Token).ConfigureAwait(false);
            await ssl.FlushAsync(_cts.Token).ConfigureAwait(false);
        }
        catch
        {
            // 客户端拒绝证书或提前断开属预期场景
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        if (_pythonProcess != null)
        {
            try { if (!_pythonProcess.HasExited) _pythonProcess.Kill(true); } catch { /* ignore */ }
            try { await _pythonProcess.WaitForExitAsync(new CancellationTokenSource(2000).Token).ConfigureAwait(false); } catch { /* ignore */ }
            _pythonProcess.Dispose();
        }
        if (_managedListener != null)
        {
            try { _managedListener.Stop(); } catch { /* ignore */ }
            try { await Task.WhenAny(_acceptLoop, Task.Delay(1000)).ConfigureAwait(false); } catch { /* ignore */ }
            _managedCertificate?.Dispose();
        }
        try { Directory.Delete(_tempDirectory, recursive: true); } catch { /* ignore */ }
        _cts.Dispose();
    }
}
