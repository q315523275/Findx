using Findx.DependencyInjection;
using Findx.Extensions;
using Findx.Setting;
using Findx.Utilities;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     文件服务访问地址构建
///     <para>统一处理 Host 三种写法（绝对地址 / //host / 裸 host:port）与路由前缀，控制器不再各自拼 URL</para>
/// </summary>
public class FileUrlBuilder : IScopeDependency
{
    /// <summary>
    ///     文件服务路由前缀
    /// </summary>
    private const string RoutePrefix = "api/system/file";

    /// <summary>
    ///     配置的对外 Host，未配置时退化为当前主机名与端口
    /// </summary>
    private readonly string _host;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="applicationContext"></param>
    /// <param name="settingProvider"></param>
    public FileUrlBuilder(IApplicationContext applicationContext, ISettingProvider settingProvider)
    {
        _host = settingProvider.GetValue<string>("Findx:Storage:Folder:Host")
                ?? $"//{HostUtility.ResolveHostAddress(HostUtility.ResolveHostName())}:{applicationContext.Port}";
    }

    /// <summary>
    ///     构建文件服务端点地址（如 preview / thumbnail / download）
    /// </summary>
    /// <param name="action">端点名</param>
    /// <param name="path">存储键</param>
    /// <param name="requestScheme">当前请求协议（Host 为 // 开头时用于补全）</param>
    /// <returns></returns>
    public string Endpoint(string action, string path, string requestScheme = null)
    {
        return UrlUtility.Combine(_host, $"{RoutePrefix}/{action}/{path.SafeString()}", requestScheme);
    }

    /// <summary>
    ///     构建按记录 Id 访问的地址（鉴权端点）
    /// </summary>
    /// <param name="id">记录 Id</param>
    /// <param name="download">是否附件下载</param>
    /// <param name="requestScheme">当前请求协议</param>
    /// <returns></returns>
    public string Record(long id, bool download = false, string requestScheme = null)
    {
        var url = UrlUtility.Combine(_host, $"{RoutePrefix}/{id}", requestScheme);
        return download ? $"{url}?download=true" : url;
    }
}
