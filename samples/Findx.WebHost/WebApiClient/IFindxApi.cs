using System.Threading.Tasks;
using Findx.WebApiClient;
using WebApiClientCore.Attributes;

namespace Findx.WebHost.WebApiClient;

/// <summary>
///     示例 WebApi 客户端
/// </summary>
[WebApiClient("http://Findx.WebHost:8888", UseDiscovery = true, Timeout = 0, Retry = 0, FallbackMessage = "降级策略", FallbackStatus = 200, DurationOfBreak = "5s", ExceptionsAllowedBeforeBreaking = 5)]
public interface IFindxApi
{
    /// <summary>
    ///     获取应用信息
    /// </summary>
    /// <returns>应用信息</returns>
    [HttpGet("/applicationInfo")]
    Task<string> ApplicationInfo();

    /// <summary>
    ///     触发异常
    /// </summary>
    /// <returns>异常信息</returns>
    [HttpGet("/exception")]
    Task<string> Exception();

    /// <summary>
    ///     触发超时
    /// </summary>
    /// <returns>超时信息</returns>
    [HttpGet("/exception/timeout")]
    Task<string> Timeout();
}
