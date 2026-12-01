namespace Findx.Net.IP;

/// <summary>
///     IP地理定位占位实现（未接入真实 IP 库时的默认实现，安全返回"未知"而非抛异常）
/// </summary>
public class NullIpGeolocation : IIpGeolocation
{
    private readonly ILogger<NullIpGeolocation> _logger;

    /// <summary>
    ///     Ctor
    /// </summary>
    public NullIpGeolocation(ILogger<NullIpGeolocation> logger)
    {
        _logger = logger;
    }

    /// <summary>
    ///     获取IP的文本位置描述
    /// </summary>
    /// <param name="ipAddress">IP地址</param>
    /// <returns>固定返回 null，表示位置未知</returns>
    public string GetLocationTextByIp(string ipAddress)
    {
        _logger.LogDebug("IP地理定位未配置实现，返回未知位置: {IpAddress}", ipAddress);
        return null;
    }

    /// <summary>
    ///     批量获取IP的文本位置描述
    /// </summary>
    /// <param name="ipAddresses">IP地址集合</param>
    /// <returns>固定返回空字典</returns>
    public Dictionary<string, string> BatchGetLocationText(IEnumerable<string> ipAddresses)
    {
        _logger.LogDebug("IP地理定位未配置实现，批量返回空结果");
        return new Dictionary<string, string>();
    }

    /// <summary>
    ///     获取IP的结构化位置信息
    /// </summary>
    /// <param name="ipAddress">IP地址</param>
    /// <returns>固定返回 null，表示位置未知</returns>
    public IpGeolocationVo GetLocationByIp(string ipAddress)
    {
        _logger.LogDebug("IP地理定位未配置实现，返回未知位置: {IpAddress}", ipAddress);
        return null;
    }

    /// <summary>
    ///     批量获取IP的结构化位置信息
    /// </summary>
    /// <param name="ipAddresses">IP地址集合</param>
    /// <returns>固定返回空字典</returns>
    public Dictionary<string, IpGeolocationVo> BatchGetLocation(IEnumerable<string> ipAddresses)
    {
        _logger.LogDebug("IP地理定位未配置实现，批量返回空结果");
        return new Dictionary<string, IpGeolocationVo>();
    }
}