using System.Net;
using System.Net.Http.Headers;
using Findx.DependencyInjection;
using Findx.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace Findx.Extensions.Storage.Minio;

/// <summary>
///     MinIO 文件存储驱动器
///     <para>按存储键读写对象，键的生成与校验由门面 <see cref="IFileStore" /> 负责</para>
///     <para>读取使用预签名地址 + HTTP 流式响应，避免把大文件整段读进内存</para>
/// </summary>
public class MinioStoreDriver : IFileStoreDriver, IFileRangeReader, IFileKeyEnumerator, IFileDirectUrlProvider, IServiceNameAware
{
    private readonly IMinioClient _client;
    private readonly MinioOptions _options;
    private readonly HttpClient _httpClient;
    private readonly ILogger<MinioStoreDriver> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="client"></param>
    /// <param name="options"></param>
    /// <param name="logger"></param>
    public MinioStoreDriver(IMinioClient client, IOptions<MinioOptions> options, ILogger<MinioStoreDriver> logger)
    {
        _client = client;
        _options = options.Value;
        _logger = logger;
        //  流式下载不设总超时，由调用方的 CancellationToken 控制
        _httpClient = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>
    ///     驱动器名称（与 FileStorageType 枚举名一致，供 Findx:Storage:Default 按名解析）
    /// </summary>
    public string Name => nameof(FileStorageType.Minio);

    /// <summary>
    ///     写入对象
    /// </summary>
    /// <param name="key"></param>
    /// <param name="content"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<PutResult> PutAsync(string key, Stream content, CancellationToken cancellationToken = default)
    {
        if (content == null)
            return PutResult.Fail(key, "内容流为空");

        string tempFile = null;
        try
        {
            long length;
            if (content.CanSeek)
            {
                length = content.Length - content.Position;
            }
            else
            {
                //  非可定位流（如请求体）先落临时文件，MinIO 需要明确的对象长度
                tempFile = Path.Combine(Path.GetTempPath(), $"findx-minio-{Guid.NewGuid():N}.tmp");
                await using (var file = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                {
                    await content.CopyToAsync(file, cancellationToken);
                    length = file.Length;
                }

                content = new FileStream(tempFile, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
            }

            await _client.PutObjectAsync(new PutObjectArgs()
                .WithBucket(_options.Bucket)
                .WithObject(key)
                .WithStreamData(content)
                .WithObjectSize(length), cancellationToken);

            var stat = await _client.StatObjectAsync(new StatObjectArgs()
                .WithBucket(_options.Bucket)
                .WithObject(key), cancellationToken);

            return PutResult.Ok(key, length, NormalizeETag(stat?.ETag));
        }
        catch (Exception ex) when (ex is MinioException or IOException or HttpRequestException)
        {
            _logger.LogError(ex, "MinIO 写入失败：{Key}", key);
            return PutResult.Fail(key, ex.Message);
        }
        finally
        {
            if (tempFile != null && File.Exists(tempFile))
            {
                try
                {
                    File.Delete(tempFile);
                }
                catch
                {
                    // ignored
                }
            }
        }
    }

    /// <summary>
    ///     签发短期预签名地址，供浏览器直连对象存储（避免应用层转发流量）
    /// </summary>
    /// <param name="key">存储键</param>
    /// <param name="cancellationToken"></param>
    /// <returns>预签名地址；失败返回 null</returns>
    public async Task<string> TryGetDirectUrlAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _client.PresignedGetObjectAsync(new PresignedGetObjectArgs()
                .WithBucket(_options.Bucket)
                .WithObject(key)
                .WithExpiry(_options.PresignExpirySeconds));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "生成直连地址失败：{Key}", key);
            return null;
        }
    }

    /// <summary>
    ///     读取对象流（不存在返回 null）
    /// </summary>
    /// <param name="key">存储键</param>
    /// <param name="cancellationToken"></param>
    /// <returns>对象流；不存在或不可读返回 null</returns>
    public async Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            //  私有桶：取短期预签名地址后流式读取，不在服务端缓存明文地址
            var url = await _client.PresignedGetObjectAsync(new PresignedGetObjectArgs()
                .WithBucket(_options.Bucket)
                .WithObject(key)
                .WithExpiry(_options.PresignExpirySeconds));

            var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                response.Dispose();
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                var status = response.StatusCode;
                response.Dispose();
                throw new IOException($"MinIO 读取失败（HTTP {status}）：{key}");
            }

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return new ResponseOwnedStream(stream, response);
        }
        catch (MinioException ex)
        {
            _logger.LogWarning(ex, "MinIO 对象不存在或不可读：{Key}", key);
            return null;
        }
    }

    /// <summary>
    ///     按区间读取对象（预签名地址 + Range 请求）
    ///     <para>服务端未返回 206 时回退 null，由上层降级为整段输出</para>
    /// </summary>
    /// <param name="key"></param>
    /// <param name="offset"></param>
    /// <param name="length"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> OpenRangeAsync(string key, long offset, long length, CancellationToken cancellationToken = default)
    {
        if (offset < 0 || length <= 0)
            return null;

        try
        {
            var url = await _client.PresignedGetObjectAsync(new PresignedGetObjectArgs()
                .WithBucket(_options.Bucket)
                .WithObject(key)
                .WithExpiry(_options.PresignExpirySeconds));

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Range = new RangeHeaderValue(offset, offset + length - 1);

            var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode != HttpStatusCode.PartialContent)
            {
                //  对象不存在或服务端不支持 Range，交由上层回退整段
                response.Dispose();
                return null;
            }

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return new ResponseOwnedStream(stream, response);
        }
        catch (Exception ex) when (ex is MinioException or IOException or HttpRequestException)
        {
            _logger.LogWarning(ex, "MinIO 区间读取失败：{Key}", key);
            return null;
        }
    }

    /// <summary>
    ///     读取对象元数据（不存在返回 null）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FileStat> StatAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var stat = await _client.StatObjectAsync(new StatObjectArgs()
                .WithBucket(_options.Bucket)
                .WithObject(key), cancellationToken);

            if (stat == null)
                return null;

            return new FileStat
            {
                Key = key,
                Size = stat.Size,
                ETag = NormalizeETag(stat.ETag),
                //  MinIO 返回 UTC 时间，统一带上偏移，避免条件请求输出错误的 Last-Modified
                LastModified = new DateTimeOffset(stat.LastModified.Kind == DateTimeKind.Utc ? stat.LastModified : stat.LastModified.ToUniversalTime())
            };
        }
        catch (MinioException)
        {
            return null;
        }
    }

    /// <summary>
    ///     列出指定前缀下的对象（孤儿巡检用）
    /// </summary>
    /// <param name="prefix"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<IReadOnlyList<FileKeyEntry>> ListAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var result = new List<FileKeyEntry>();
        var safePrefix = string.IsNullOrWhiteSpace(prefix) ? string.Empty : prefix.Trim().Trim('/').Trim();

        var args = new ListObjectsArgs()
            .WithBucket(_options.Bucket)
            .WithPrefix(safePrefix)
            .WithRecursive(true);

        await foreach (var item in _client.ListObjectsEnumAsync(args, cancellationToken))
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Key))
                continue;

            //  Item.Size 为 ulong；LastModified 为 ISO 字符串，解析失败时按当前时间兜底
            var lastModified = DateTimeOffset.Now;
            if (!string.IsNullOrWhiteSpace(item.LastModified))
                DateTimeOffset.TryParse(item.LastModified, out lastModified);

            result.Add(new FileKeyEntry
            {
                Key = item.Key,
                Size = (long)item.Size,
                LastModified = lastModified
            });
        }

        return result;
    }

    /// <summary>
    ///     删除对象（不存在按成功处理，与 S3 语义一致）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await _client.RemoveObjectAsync(new RemoveObjectArgs()
                .WithBucket(_options.Bucket)
                .WithObject(key), cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is MinioException or IOException or HttpRequestException)
        {
            _logger.LogError(ex, "MinIO 删除失败：{Key}", key);
            return false;
        }
    }

    /// <summary>
    ///     规范化 ETag（去掉引号，统一大写）
    /// </summary>
    /// <param name="etag"></param>
    /// <returns></returns>
    private static string NormalizeETag(string etag)
    {
        if (string.IsNullOrWhiteSpace(etag))
            return null;

        return etag.Trim().Trim('"').ToUpperInvariant();
    }

    /// <summary>
    ///     随流释放底层 HTTP 响应，避免连接泄漏
    /// </summary>
    private sealed class ResponseOwnedStream(Stream inner, HttpResponseMessage response) : Stream
    {
        private bool _disposed;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override int Read(Span<byte> buffer) => inner.Read(buffer);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => inner.ReadAsync(buffer, offset, count, cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => inner.ReadAsync(buffer, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void Flush() => inner.Flush();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                inner.Dispose();
                response.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
