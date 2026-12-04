
namespace Findx.Utilities;

/// <summary>
///     URL 拼接工具
/// </summary>
public static class UrlUtility
{
    /// <summary>
    ///     拼接站点地址与相对路径
    ///     <para>兼容三种 Host 配置：绝对地址（https://a.com）、协议相对（//a.com）、裸主机（a.com:80）</para>
    ///     <para>协议相对与裸主机按当前请求协议补齐，缺失协议时回落 http</para>
    ///     <para>统一输出正斜杠，避免 Windows 下 Path.Combine 产生反斜杠导致 URL 非法</para>
    /// </summary>
    /// <param name="host">站点地址</param>
    /// <param name="relative">相对路径（如 api/system/file/preview/xxx.png）</param>
    /// <param name="requestScheme">当前请求协议（http/https）</param>
    /// <returns></returns>
    public static string Combine(string host, string relative, string requestScheme = null)
    {
        var rel = (relative ?? string.Empty).Replace('\\', '/').Trim('/');
        var baseHost = (host ?? string.Empty).Trim().TrimEnd('/');

        var scheme = string.IsNullOrWhiteSpace(requestScheme) ? "http" : requestScheme.Trim().TrimEnd(':').ToLowerInvariant();

        if (baseHost.StartsWith("//"))
            baseHost = $"{scheme}:{baseHost}";
        else if (baseHost.Length > 0 && !baseHost.Contains("://"))
            baseHost = $"{scheme}://{baseHost}";

        if (baseHost.Length == 0)
            return rel.Length == 0 ? string.Empty : $"/{rel}";

        return rel.Length == 0 ? baseHost : $"{baseHost}/{rel}";
    }
}
