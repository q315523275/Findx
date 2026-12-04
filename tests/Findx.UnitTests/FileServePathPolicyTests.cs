using Findx.Storage;

namespace Findx.UnitTests;

/// <summary>
///     FileServePathPolicy 回归测试：
///     匿名文件端点只允许白名单前缀内的相对路径，重放 appsettings.json 等部署目录文件必须被拒
/// </summary>
public class FileServePathPolicyTests
{
    private static bool Allow(string path, out string normalized, string prefixes = null)
    {
        return FileServePathPolicy.TryNormalize(path, prefixes, out normalized);
    }

    [Theory]
    //  正常上传路径
    [InlineData("storage/default/2026/12/01/abc.png")]
    [InlineData("storage/avatar/123.jpeg")]
    [InlineData("storage/default/2026/12/01/a b.pdf")]
    //  前缀大小写不敏感，反斜杠归一
    [InlineData("Storage/default/x.png")]
    [InlineData("storage\\default\\2026\\12\\01\\x.png")]
    //  重复分隔符归一后仍是合法路径
    [InlineData("storage//default/x.png")]
    public void Allow_StoragePrefix(string path)
    {
        Assert.True(Allow(path, out var normalized));
        Assert.DoesNotContain("\\", normalized);
    }

    [Theory]
    //  P0 复现路径：部署目录下的配置文件
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Development.json")]
    [InlineData("web.config")]
    //  越级
    [InlineData("../appsettings.json")]
    [InlineData("storage/../../appsettings.json")]
    [InlineData("storage/default/../../../appsettings.json")]
    //  绝对路径与盘符
    [InlineData("/etc/passwd")]
    [InlineData(@"C:\Windows\win.ini")]
    //  隐藏文件
    [InlineData(".env")]
    [InlineData("storage/.git/config")]
    [InlineData("storage")]
    [InlineData("storage/")]
    //  空值
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_NonBusinessPath(string path)
    {
        Assert.False(Allow(path, out var normalized));
        Assert.Null(normalized);
    }

    [Fact]
    public void Prefixes_CustomConfigReplacesDefault()
    {
        //  配置了自定义前缀后，storage 不再放行（白名单收敛）
        Assert.False(Allow("storage/default/x.png", out _, "media"));
        Assert.True(Allow("media/x.png", out var normalized, "media"));
        Assert.Equal("media/x.png", normalized);
    }

    [Fact]
    public void Prefixes_MultipleAndTrimmed()
    {
        var prefixes = FileServePathPolicy.NormalizePrefixes(" /storage/ ; media , uploads ");

        Assert.True(FileServePathPolicy.TryNormalize("media/a.png", prefixes, out _));
        Assert.True(FileServePathPolicy.TryNormalize("storage/a.png", prefixes, out _));
        Assert.False(FileServePathPolicy.TryNormalize("appsettings.json", prefixes, out _));
    }

    [Fact]
    public void Prefixes_EmptyFallsBackToDefault()
    {
        Assert.Equal(new[] { "storage" }, FileServePathPolicy.NormalizePrefixes(null).ToArray());
        Assert.Equal(new[] { "storage" }, FileServePathPolicy.NormalizePrefixes("  ").ToArray());
    }
}
