using Findx.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Findx.UnitTests;

/// <summary>
///     FileSystemStoreDriver 回归测试：
///     只接受相对键，越界/绝对/隐藏一律拒绝；写入落在存储根内
/// </summary>
public class FileSystemStoreDriverTests : IDisposable
{
    private readonly string _baseDir;
    private readonly string _root;
    private readonly string _outside;

    public FileSystemStoreDriverTests()
    {
        _baseDir = Path.Combine(Path.GetTempPath(), "findx-store-driver-" + Guid.NewGuid().ToString("N"));
        _root = Path.Combine(_baseDir, "root");
        _outside = Path.Combine(_baseDir, "outside.txt");
        Directory.CreateDirectory(_root);
        File.WriteAllText(_outside, "outside-secret");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_baseDir, true);
        }
        catch
        {
            //  清理失败不影响测试结论
        }
    }

    private FileSystemStoreDriver CreateDriver(int? maxScanEntries = null)
    {
        var builder = new Builder()
            .WithSetting("Findx:Storage:Folder:DefaultFolder", _root);
        if (maxScanEntries.HasValue)
            builder.WithSetting("Findx:Storage:Orphan:MaxScanEntries", maxScanEntries.Value.ToString());

        var config = builder.Build();

        return new FileSystemStoreDriver(null, NullLogger<FileSystemStoreDriver>.Instance, config);
    }

    private sealed class Builder
    {
        private readonly Dictionary<string, string?> _settings = new();

        public Builder WithSetting(string key, string value)
        {
            _settings[key] = value;
            return this;
        }

        public IConfiguration Build() => new ConfigurationBuilder()
            .AddInMemoryCollection(_settings)
            .Build();
    }

    // ---------- 写入 ----------

    [Fact]
    public async Task Put_InsideRoot_WritesUnderRoot()
    {
        var driver = CreateDriver();
        var result = await driver.PutAsync("storage/default/2026/12/02/a.txt", new MemoryStream(new byte[] { 1, 2, 3 }));

        Assert.True(result.Success);
        Assert.Equal(3, result.Size);
        Assert.True(File.Exists(Path.Combine(_root, "storage", "default", "2026", "12", "02", "a.txt")));
    }

    [Fact]
    public async Task Put_ParentTraversal_Fails()
    {
        var driver = CreateDriver();
        var result = await driver.PutAsync("../escape.txt", new MemoryStream(new byte[] { 9 }));

        Assert.False(result.Success);
        Assert.False(File.Exists(Path.Combine(_baseDir, "escape.txt")));
    }

    [Fact]
    public async Task Put_AbsolutePath_Fails()
    {
        var driver = CreateDriver();
        var result = await driver.PutAsync(Path.Combine(_baseDir, "escape.txt"), new MemoryStream(new byte[] { 9 }));

        Assert.False(result.Success);
        Assert.False(File.Exists(Path.Combine(_baseDir, "escape.txt")));
    }

    // ---------- 读取 ----------

    [Fact]
    public async Task OpenRead_Roundtrip_ContentMatches()
    {
        var driver = CreateDriver();
        await driver.PutAsync("storage/a.bin", new MemoryStream(new byte[] { 7, 8, 9 }));

        await using var stream = await driver.OpenReadAsync("storage/a.bin");
        Assert.NotNull(stream);

        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        Assert.Equal(new byte[] { 7, 8, 9 }, ms.ToArray());
    }

    [Fact]
    public async Task OpenRead_ParentTraversal_ReturnsNull()
    {
        var driver = CreateDriver();
        Assert.Null(await driver.OpenReadAsync("../outside.txt"));
    }

    [Fact]
    public async Task OpenRead_AbsolutePath_ReturnsNull()
    {
        var driver = CreateDriver();
        Assert.Null(await driver.OpenReadAsync(_outside));
    }

    [Fact]
    public async Task OpenRead_Missing_ReturnsNull()
    {
        var driver = CreateDriver();
        Assert.Null(await driver.OpenReadAsync("storage/not-exists.txt"));
    }

    [Fact]
    public async Task SiblingDirectoryWithSamePrefix_IsRejected()
    {
        //  root 的兄弟目录 root2 不得因字符串前缀相似被放行
        var siblingDir = _root + "2";
        Directory.CreateDirectory(siblingDir);
        File.WriteAllText(Path.Combine(siblingDir, "f.txt"), "x");

        var driver = CreateDriver();
        Assert.Null(await driver.OpenReadAsync("../root2/f.txt"));
    }

    // ---------- 枚举（孤儿巡检） ----------

    [Fact]
    public async Task List_ReturnsOnlyFilesUnderPrefix_AndSkipsHidden()
    {
        var driver = CreateDriver();
        await driver.PutAsync("storage/default/2026/12/02/a.txt", new MemoryStream(new byte[] { 1, 2 }));
        await driver.PutAsync("storage/avatar/me.jpg", new MemoryStream(new byte[] { 3 }));

        var hiddenDir = Path.Combine(_root, "storage", "default");
        File.WriteAllText(Path.Combine(hiddenDir, ".keep"), "x");

        var list = await driver.ListAsync("storage/default");

        Assert.Single(list);
        Assert.Equal("storage/default/2026/12/02/a.txt", list[0].Key);
        Assert.Equal(2, list[0].Size);
    }

    [Fact]
    public async Task List_StopsAtMaxScanEntries_WhenConfigured()
    {
        var driver = CreateDriver(2);
        await driver.PutAsync("storage/default/2026/12/02/a.txt", new MemoryStream(new byte[] { 1 }));
        await driver.PutAsync("storage/default/2026/12/02/b.txt", new MemoryStream(new byte[] { 1 }));
        await driver.PutAsync("storage/default/2026/12/02/c.txt", new MemoryStream(new byte[] { 1 }));

        var list = await driver.ListAsync("storage/default");

        Assert.Equal(2, list.Count);
    }

    [Fact]
    public async Task List_SkipsInaccessibleSubDirectory()
    {
        if (OperatingSystem.IsWindows())
            return;

        var driver = CreateDriver();
        await driver.PutAsync("storage/default/2026/12/02/a.txt", new MemoryStream(new byte[] { 1 }));

        var locked = Path.Combine(_root, "storage", "default", "locked");
        Directory.CreateDirectory(locked);
        await File.WriteAllTextAsync(Path.Combine(locked, "b.txt"), "x");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            //  不可读子目录不能中断整次扫描
            var list = await driver.ListAsync("storage/default");
            Assert.Single(list);
            Assert.Equal("storage/default/2026/12/02/a.txt", list[0].Key);
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    // ---------- 元数据 ----------

    [Fact]
    public async Task Stat_AfterPut_ReturnsSizeAndETag()
    {
        var driver = CreateDriver();
        await driver.PutAsync("storage/b.txt", new MemoryStream(new byte[] { 1, 2 }));

        var stat = await driver.StatAsync("storage/b.txt");
        Assert.NotNull(stat);
        Assert.Equal(2, stat.Size);
        Assert.False(string.IsNullOrWhiteSpace(stat.ETag));
    }

    // ---------- 删除 ----------

    [Fact]
    public async Task Delete_Existing_ReturnsTrueAndRemoves()
    {
        var driver = CreateDriver();
        await driver.PutAsync("storage/c.txt", new MemoryStream(new byte[] { 1 }));

        Assert.True(await driver.DeleteAsync("storage/c.txt"));
        Assert.Null(await driver.OpenReadAsync("storage/c.txt"));
    }

    [Fact]
    public async Task Delete_Missing_ReturnsFalse()
    {
        var driver = CreateDriver();
        Assert.False(await driver.DeleteAsync("storage/not-exists.txt"));
    }
}
