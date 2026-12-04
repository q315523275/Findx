using Findx.Utilities;

namespace Findx.UnitTests;

/// <summary>
///     UrlUtility 回归测试：
///     Host 三种形态（绝对/协议相对/裸主机）都要能拼出合法绝对地址，且不产生反斜杠
/// </summary>
public class UrlUtilityTests
{
    [Theory]
    //  绝对地址，尾斜杠与相对路径前斜杠都要收敛成单斜杠
    [InlineData("https://erp.example.com/", "api/system/file/preview/x.png", "http", "https://erp.example.com/api/system/file/preview/x.png")]
    //  裸主机，按当前请求协议补齐
    [InlineData("127.0.0.1:8899", "api/system/file/1", "http", "http://127.0.0.1:8899/api/system/file/1")]
    [InlineData("127.0.0.1:8899", "api/system/file/1", "https", "https://127.0.0.1:8899/api/system/file/1")]
    //  协议相对（部署默认值），按当前请求协议补齐
    [InlineData("//erp.example.com", "api/x", "https", "https://erp.example.com/api/x")]
    [InlineData("//erp.example.com", "api/x", "http", "http://erp.example.com/api/x")]
    //  Windows 风格反斜杠必须转成正斜杠
    [InlineData("https://erp.example.com", "api\\system\\file\\x.png", "https", "https://erp.example.com/api/system/file/x.png")]
    //  Host 为空时退化为根相对地址
    [InlineData("", "api/system/file/preview/x.png", "http", "/api/system/file/preview/x.png")]
    [InlineData(null, "api/x", "http", "/api/x")]
    //  请求协议缺失回落 http
    [InlineData("erp.example.com", "api/x", null, "http://erp.example.com/api/x")]
    //  大小写协议归一
    [InlineData("HTTPS://erp.example.com", "api/x", null, "HTTPS://erp.example.com/api/x")]
    public void Combine_ShouldBuildAbsoluteUrl(string host, string relative, string scheme, string expected)
    {
        Assert.Equal(expected, UrlUtility.Combine(host, relative, scheme));
    }

    [Fact]
    public void Combine_ShouldNotContainBackslash()
    {
        Assert.DoesNotContain("\\", UrlUtility.Combine("https://erp.example.com", "api\\system\\file\\a.png"));
    }
}
