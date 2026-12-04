using System.Text;
using Findx.DependencyInjection;
using Findx.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Findx.UnitTests;

/// <summary>
///     DefaultFileStore 回归测试：键只在这里生成，非法键一律不进入驱动器
/// </summary>
public class DefaultFileStoreTests : IDisposable
{
    private readonly string _root;
    private readonly DefaultFileStore _store;
    private readonly FileSystemStoreDriver _driver;

    public DefaultFileStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "findx-file-store-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Findx:Storage:Folder:DefaultFolder"] = _root })
            .Build();

        _driver = new FileSystemStoreDriver(null, NullLogger<FileSystemStoreDriver>.Instance, config);
        _store = new DefaultFileStore(_driver);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, true);
        }
        catch
        {
            //  清理失败不影响测试结论
        }
    }

    [Fact]
    public async Task Put_GeneratesKeyUnderGroupWithDateSegments()
    {
        var stored = await _store.PutAsync(new MemoryStream(new byte[] { 1, 2, 3, 4 }),
            new FilePutOptions { Group = "storage/avatar", Extension = ".PNG", PublicName = "me.png" });

        Assert.StartsWith("storage/avatar/", stored.Key);
        Assert.EndsWith(".png", stored.Key);
        Assert.Matches(@"storage/avatar/\d{4}/\d{2}/\d{2}/[0-9a-f]{32}\.png", stored.Key);
        Assert.Equal(4, stored.Size);
        Assert.False(string.IsNullOrWhiteSpace(stored.ETag));
        Assert.Equal("me.png", stored.PublicName);
        Assert.True(File.Exists(Path.Combine(_root, stored.Key.Replace('/', Path.DirectorySeparatorChar))));
    }

    [Fact]
    public async Task Put_ExtensionWithoutDot_Normalized()
    {
        var stored = await _store.PutAsync(new MemoryStream(new byte[] { 1 }),
            new FilePutOptions { Group = "storage/default", Extension = "jpg" });

        Assert.EndsWith(".jpg", stored.Key);
    }

    [Fact]
    public async Task Put_GroupWithTraversalOrScheme_FallsBackToDefault()
    {
        var traversal = await _store.PutAsync(new MemoryStream(new byte[] { 1 }),
            new FilePutOptions { Group = "../../etc", Extension = ".txt" });
        Assert.StartsWith("storage/default/", traversal.Key);

        var scheme = await _store.PutAsync(new MemoryStream(new byte[] { 1 }),
            new FilePutOptions { Group = "http://evil", Extension = ".txt" });
        Assert.StartsWith("storage/default/", scheme.Key);
    }

    [Fact]
    public async Task Put_ThenOpenRead_Roundtrip()
    {
        var stored = await _store.PutAsync(new MemoryStream(new byte[] { 5, 6, 7 }),
            new FilePutOptions { Group = "storage/default", Extension = ".bin" });

        await using var stream = await _store.OpenReadAsync(stored.Key);
        Assert.NotNull(stream);

        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        Assert.Equal(new byte[] { 5, 6, 7 }, ms.ToArray());
    }

    [Fact]
    public async Task OpenRead_IllegalKey_ReturnsNull()
    {
        Assert.Null(await _store.OpenReadAsync("../outside.txt"));
        Assert.Null(await _store.OpenReadAsync("/etc/passwd"));
        Assert.Null(await _store.OpenReadAsync("storage/.hidden"));
        Assert.Null(await _store.OpenReadAsync(null));
    }

    [Fact]
    public async Task Delete_IllegalKey_ReturnsFalse()
    {
        Assert.False(await _store.DeleteAsync("../outside.txt"));
    }

    [Fact]
    public async Task LegacyKey_ReadableAndDeletableWithoutMigration()
    {
        //  历史数据的键形如 storage/default/2026/12/01/xxx.png，字符集合法，迁移前后同键可用
        const string legacyKey = "storage/default/2026/12/01/legacyabc.png";
        await _driver.PutAsync(legacyKey, new MemoryStream(new byte[] { 1, 2 }));

        var stat = await _store.StatAsync(legacyKey);
        Assert.NotNull(stat);
        Assert.Equal(2, stat.Size);

        Assert.True(await _store.DeleteAsync(legacyKey));
        Assert.Null(await _store.StatAsync(legacyKey));
    }

    [Fact]
    public async Task Put_DriverFails_ReturnsFailureResult()
    {
        var store = new DefaultFileStore(new AlwaysFailDriver());
        var stored = await store.PutAsync(new MemoryStream(new byte[] { 1 }), new FilePutOptions { Extension = ".png", PublicName = "a.png" });

        Assert.False(stored.IsSuccess);
        Assert.Null(stored.Key);
        Assert.Equal("boom", stored.Error);
        Assert.Equal(".png", stored.Extension);
        Assert.Equal("a.png", stored.PublicName);
    }

    // ---------- 区间读取 ----------

    [Fact]
    public async Task OpenRangeAsync_FolderDriver_ReturnsSlice()
    {
        var stored = await _store.PutAsync(new MemoryStream(Encoding.UTF8.GetBytes("0123456789")),
            new FilePutOptions { Group = "storage/default", Extension = ".txt" });

        await using var slice = await _store.OpenRangeAsync(stored.Key, 3, 4);
        Assert.NotNull(slice);
        Assert.Equal(4, slice.Length);

        using var ms = new MemoryStream();
        await slice.CopyToAsync(ms);
        Assert.Equal("3456", Encoding.UTF8.GetString(ms.ToArray()));
    }

    [Fact]
    public async Task OpenRangeAsync_IllegalKey_ReturnsNull()
    {
        Assert.Null(await _store.OpenRangeAsync("../outside.bin", 0, 10));
        Assert.Null(await _store.OpenRangeAsync("storage/a.bin", -1, 10));
        Assert.Null(await _store.OpenRangeAsync("storage/a.bin", 0, 0));
    }

    [Fact]
    public async Task OpenRangeAsync_NonSeekableDriver_ReturnsNull()
    {
        var store = new DefaultFileStore(new NonSeekableDriver());
        Assert.Null(await store.OpenRangeAsync("storage/a.bin", 0, 10));
    }

    // ---------- 直连地址（对象存储 302） ----------

    [Fact]
    public async Task TryGetDirectUrl_DriverSupportsPresign_ReturnsUrl()
    {
        var store = new DefaultFileStore(new DirectUrlDriver());
        Assert.Equal("https://minio/bucket/storage/a.png?X-Amz-Signature=x", await store.TryGetDirectUrlAsync("storage/a.png"));
    }

    [Fact]
    public async Task TryGetDirectUrl_LocalDriver_ReturnsNull()
    {
        Assert.Null(await _store.TryGetDirectUrlAsync("storage/default/2026/12/03/a.png"));
    }

    [Fact]
    public async Task TryGetDirectUrl_IllegalKey_ReturnsNull()
    {
        var store = new DefaultFileStore(new DirectUrlDriver());
        Assert.Null(await store.TryGetDirectUrlAsync("../outside.png"));
    }

    // ---------- 系统键形态（孤儿清理前置拦截） ----------

    [Theory]
    [InlineData("storage/default/2026/12/03/0123456789abcdef0123456789abcdef.png", "storage/default", true)]
    [InlineData("storage/default/2026/12/03/0123456789abcdef0123456789abcdef", "storage/default", true)]
    [InlineData("storage/default/2026/12/03/0123456789abcdef0123456789abcdef.PNG", "storage/default", true)]
    [InlineData("storage/default/manual/a.png", "storage/default", false)]
    [InlineData("storage/default/2026/12/03/notaguid.png", "storage/default", false)]
    [InlineData("storage/other/2026/12/03/0123456789abcdef0123456789abcdef.png", "storage/default", false)]
    public void IsGenerated_OnlyAcceptsSystemKeyShape(string key, string group, bool expected)
    {
        Assert.Equal(expected, FileKeyValidator.IsGenerated(key, group));
    }

    // ---------- 驱动器按名选择 ----------

    [Fact]
    public void SelectDriver_MatchesConfiguredName()
    {
        var folder = new NamedDriver("Folder");
        var minio = new NamedDriver("Minio");

        Assert.Same(minio, DefaultFileStore.SelectDriver(new IFileStoreDriver[] { folder, minio }, "Minio"));
        Assert.Same(minio, DefaultFileStore.SelectDriver(new IFileStoreDriver[] { folder, minio }, "minio"));
    }

    [Fact]
    public void SelectDriver_UnknownName_FallsBackToFolder()
    {
        var folder = new NamedDriver("Folder");
        var minio = new NamedDriver("Minio");

        Assert.Same(folder, DefaultFileStore.SelectDriver(new IFileStoreDriver[] { minio, folder }, "Aliyun"));
        Assert.Same(folder, DefaultFileStore.SelectDriver(new IFileStoreDriver[] { minio, folder }, null));
    }

    [Fact]
    public void SelectDriver_NoFolder_FallsBackToFirst()
    {
        var minio = new NamedDriver("Minio");
        Assert.Same(minio, DefaultFileStore.SelectDriver(new IFileStoreDriver[] { minio }, "Folder"));
    }

    [Fact]
    public void SelectDriver_Empty_ReturnsNull()
    {
        Assert.Null(DefaultFileStore.SelectDriver(null, "Folder"));
        Assert.Null(DefaultFileStore.SelectDriver(Array.Empty<IFileStoreDriver>(), "Folder"));
    }

    private sealed class NamedDriver : IFileStoreDriver, IServiceNameAware
    {
        public NamedDriver(string name) => Name = name;

        public string Name { get; }

        public Task<PutResult> PutAsync(string key, Stream content, CancellationToken cancellationToken = default)
            => Task.FromResult(PutResult.Ok(key, 0, null));

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(null);

        public Task<FileStat?> StatAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<FileStat?>(null);

        public Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }

    private sealed class DirectUrlDriver : IFileStoreDriver, IFileDirectUrlProvider
    {
        public string Name => "DirectUrl";

        public Task<PutResult> PutAsync(string key, Stream content, CancellationToken cancellationToken = default)
            => Task.FromResult(PutResult.Ok(key, 0, null));

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(null);

        public Task<FileStat?> StatAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<FileStat?>(null);

        public Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<string?> TryGetDirectUrlAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>($"https://minio/bucket/{key}?X-Amz-Signature=x");
    }

    private sealed class NonSeekableDriver : IFileStoreDriver
    {
        public string Name => "NonSeekable";

        public Task<PutResult> PutAsync(string key, Stream content, CancellationToken cancellationToken = default)
            => Task.FromResult(PutResult.Ok(key, 0, null));

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(new NonSeekableStream(new byte[] { 1, 2, 3 }));

        public Task<FileStat?> StatAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<FileStat?>(null);

        public Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }

    private sealed class AlwaysFailDriver : IFileStoreDriver
    {
        public string Name => "Fail";

        public Task<PutResult> PutAsync(string key, Stream content, CancellationToken cancellationToken = default)
            => Task.FromResult(PutResult.Fail(key, "boom"));

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(null);

        public Task<FileStat?> StatAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult<FileStat?>(null);

        public Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }

    private sealed class NonSeekableStream : Stream
    {
        private readonly MemoryStream _inner;

        public NonSeekableStream(byte[] data) => _inner = new MemoryStream(data);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
