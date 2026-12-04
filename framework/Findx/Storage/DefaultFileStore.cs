using System.Threading.Tasks;
using Findx.DependencyInjection;

namespace Findx.Storage;

/// <summary>
///     默认文件存储门面
///     <para>负责生成存储键并委托驱动器落盘；键格式 {group}/{yyyy}/{MM}/{dd}/{随机标识}{扩展名}</para>
/// </summary>
public class DefaultFileStore : IFileStore, IFileRangeReader, IFileDirectUrlProvider
{
    private readonly IFileStoreDriver _driver;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="driver"></param>
    public DefaultFileStore(IFileStoreDriver driver)
    {
        _driver = driver;
    }

    /// <summary>
    ///     从已注册驱动器中选择当前生效的一个
    ///     <para>匹配顺序：配置名 → Folder → 第一个已注册驱动器</para>
    /// </summary>
    /// <param name="drivers">已注册驱动器集合</param>
    /// <param name="defaultName">配置的驱动器名称（Findx:Storage:Default）</param>
    /// <returns>未注册任何驱动器时返回 null</returns>
    public static IFileStoreDriver SelectDriver(IEnumerable<IFileStoreDriver> drivers, string defaultName)
    {
        var candidates = drivers?.Where(x => x != null).ToList();
        if (candidates == null || candidates.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(defaultName))
        {
            var matched = candidates.FirstOrDefault(x => x is IServiceNameAware aware && string.Equals(aware.Name, defaultName, StringComparison.OrdinalIgnoreCase));
            if (matched != null) return matched;
        }

        var folder = candidates.FirstOrDefault(x => x is IServiceNameAware { Name: nameof(FileStorageType.Folder) });
        return folder ?? candidates[0];
    }

    /// <summary>
    ///     写入文件并生成存储键
    ///     <para>写入失败返回 <see cref="StoredFile.IsSuccess" /> = false 的结果（Key 为空，Error 为原因），不抛异常</para>
    /// </summary>
    /// <param name="content"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<StoredFile> PutAsync(Stream content, FilePutOptions options, CancellationToken cancellationToken = default)
    {
        if (content == null) throw new ArgumentNullException(nameof(content));

        options ??= new FilePutOptions();

        var extension = options.Extension?.Trim() ?? string.Empty;
        if (extension.Length > 0 && !extension.StartsWith($".", StringComparison.Ordinal))
            extension = "." + extension;

        var key = BuildKey(options.Group, extension);

        var result = await _driver.PutAsync(key, content, cancellationToken);
        if (result is not { Success: true })
        {
            //  失败不抛异常：由业务方判断 IsSuccess 并转成自己的错误码
            return new StoredFile
            {
                Extension = extension,
                PublicName = options.PublicName,
                Error = result?.Error ?? $"写入失败（{_driver.Name}）"
            };
        }

        return new StoredFile
        {
            Key = key,
            Size = result.Size,
            ETag = result.ETag,
            Extension = extension,
            PublicName = options.PublicName
        };
    }

    /// <summary>
    ///     读取文件流
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken = default)
    {
        if (!FileKeyValidator.TryNormalize(key, out var normalized))
            return null;

        return await _driver.OpenReadAsync(normalized, cancellationToken);
    }

    /// <summary>
    ///     读取指定区间（断点续传）
    ///     <para>驱动器支持区间读取则直接委托（对象存储走 Range 请求）；否则回退到可定位流 seek</para>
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

        if (!FileKeyValidator.TryNormalize(key, out var normalized))
            return null;

        if (_driver is IFileRangeReader rangeReader)
            return await rangeReader.OpenRangeAsync(normalized, offset, length, cancellationToken);

        var stream = await _driver.OpenReadAsync(normalized, cancellationToken);
        if (stream == null)
            return null;

        if (!stream.CanSeek)
        {
            //  驱动器既不支持区间读取、流又不可定位：交由上层回退整段输出
            await stream.DisposeAsync();
            return null;
        }

        stream.Seek(offset, SeekOrigin.Begin);
        return new RangedStream(stream, offset, length);
    }

    /// <summary>
    ///     取对象的短期直连地址（驱动器支持预签名时可用，本地目录返回 null）
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<string> TryGetDirectUrlAsync(string key, CancellationToken cancellationToken = default)
    {
        if (!FileKeyValidator.TryNormalize(key, out var normalized))
            return null;

        if (_driver is IFileDirectUrlProvider provider)
            return await provider.TryGetDirectUrlAsync(normalized, cancellationToken);

        return null;
    }

    /// <summary>
    ///     读取文件元数据
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FileStat> StatAsync(string key, CancellationToken cancellationToken = default)
    {
        if (!FileKeyValidator.TryNormalize(key, out var normalized))
            return null;

        return await _driver.StatAsync(normalized, cancellationToken);
    }

    /// <summary>
    ///     删除文件
    /// </summary>
    /// <param name="key"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        if (!FileKeyValidator.TryNormalize(key, out var normalized))
            return false;

        return await _driver.DeleteAsync(normalized, cancellationToken);
    }

    /// <summary>
    ///     构建存储键
    /// </summary>
    /// <param name="group">逻辑分组（如 storage/default）</param>
    /// <param name="extension">扩展名（含点，可为空）</param>
    /// <returns></returns>
    private static string BuildKey(string group, string extension)
    {
        var normalizedGroup = "storage/default";
        if (!string.IsNullOrWhiteSpace(group))
        {
            var trimmed = group.Trim().Replace('\\', '/').Trim('/');
            if (trimmed.Length > 0 && !trimmed.Contains("..") && !trimmed.Contains(':'))
                normalizedGroup = trimmed;
        }

        var now = DateTime.Now;
        var name = Guid.NewGuid().ToString("N");

        return $"{normalizedGroup}/{now:yyyy}/{now:MM}/{now:dd}/{name}{extension.ToLowerInvariant()}";
    }

    /// <summary>
    ///     只暴露底层流中 [start, start+length) 区间字节的包装流
    /// </summary>
    private sealed class RangedStream(Stream inner, long start, long length) : Stream
    {
        private long _position;
        private bool _disposed;

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => length;

        public override long Position
        {
            get => _position;
            set => Seek(value, SeekOrigin.Begin);
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            var target = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => _position + offset,
                SeekOrigin.End => length + offset,
                _ => throw new ArgumentOutOfRangeException(nameof(origin), "不支持的定位方式")
            };

            if (target < 0 || target > length)
                throw new IOException("区间读取位置越界");

            inner.Seek(start + target, SeekOrigin.Begin);
            _position = target;
            return _position;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var allowed = (int)Math.Min(count, length - _position);
            if (allowed <= 0)
                return 0;

            var read = inner.Read(buffer, offset, allowed);
            _position += read;
            return read;
        }

        public override int Read(Span<byte> buffer)
        {
            var allowed = (int)Math.Min(buffer.Length, length - _position);
            if (allowed <= 0)
                return 0;

            var read = inner.Read(buffer[..allowed]);
            _position += read;
            return read;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var allowed = (int)Math.Min(buffer.Length, length - _position);
            if (allowed <= 0)
                return ValueTask.FromResult(0);

            return ReadInnerAsync(buffer[..allowed], cancellationToken);
        }

        private async ValueTask<int> ReadInnerAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            var read = await inner.ReadAsync(buffer, cancellationToken);
            _position += read;
            return read;
        }

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                _disposed = true;
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
