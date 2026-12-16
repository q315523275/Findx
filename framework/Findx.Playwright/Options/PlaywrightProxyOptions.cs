namespace Findx.Playwright.Options;

/// <summary>
///     浏览器代理配置
/// </summary>
public class PlaywrightProxyOptions
{
    /// <summary>
    ///     代理服务器地址，如 http://127.0.0.1:7890
    /// </summary>
    public string Server { get; set; }

    /// <summary>
    ///     不走代理的地址列表，逗号分隔
    /// </summary>
    public string Bypass { get; set; }

    /// <summary>
    ///     代理用户名
    /// </summary>
    public string Username { get; set; }

    /// <summary>
    ///     代理密码
    /// </summary>
    public string Password { get; set; }
}