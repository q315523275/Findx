namespace Findx.Storage;

/// <summary>
///     匿名文件服务路径策略
///     <para>
///         用于 Preview / Download / Thumbnail 这类免鉴权端点：只允许白名单前缀内的相对路径，
///         拒绝绝对路径、盘符、越级（..）、隐藏文件（. 开头）与控制字符，避免通过存储根目录读到
///         appsettings.json、证书、密钥等部署目录下的非业务文件。
///     </para>
/// </summary>
public static class FileServePathPolicy
{
    /// <summary>
    ///     默认允许前缀（上传文件统一落在 storage 下）
    /// </summary>
    public const string DefaultAllowedPrefixes = "storage";

    /// <summary>
    ///     解析配置的允许前缀集合
    ///     <para>支持逗号/分号分隔，自动去掉首尾斜杠、统一小写；为空时回退默认值</para>
    /// </summary>
    /// <param name="configured">配置值，如 "storage,media"</param>
    /// <returns>规范化后的前缀集合</returns>
    public static IReadOnlyList<string> NormalizePrefixes(string configured)
    {
        var source = string.IsNullOrWhiteSpace(configured) ? DefaultAllowedPrefixes : configured;

        var prefixes = source.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
                             .Select(x => x.Trim().Trim('/', '\\').Replace('\\', '/').ToLowerInvariant())
                             .Select(x => string.Join("/", x.Split('/').Where(s => s.Length > 0)))
                             .Where(x => x.Length > 0)
                             .Distinct()
                             .ToList();

        return prefixes.Count > 0 ? prefixes : [DefaultAllowedPrefixes];
    }

    /// <summary>
    ///     校验并规范化匿名服务路径
    /// </summary>
    /// <param name="path">请求路径（相对存储根目录）</param>
    /// <param name="allowedPrefixes">允许的路径前缀集合</param>
    /// <param name="normalizedPath">通过校验后的规范化相对路径（正斜杠分隔）</param>
    /// <returns>是否允许对外服务</returns>
    public static bool TryNormalize(string path, IReadOnlyList<string> allowedPrefixes, out string normalizedPath)
    {
        normalizedPath = null;

        if (string.IsNullOrWhiteSpace(path))
            return false;

        //  控制字符：GET 路由一般不会带，但存储层拼接前一律拒绝
        if (path.Any(char.IsControl))
            return false;

        var candidate = path.Trim().Replace('\\', '/');

        //  绝对路径 / 盘符 / UNC：路由参数应为相对路径
        if (candidate.StartsWith($"/", StringComparison.Ordinal) || candidate.Contains(":"))
            return false;

        //  逐段校验：拒绝空段、"."、".." 与隐藏文件/目录（.env、.git、.DS_Store 等）
        var segments = candidate.Split('/');
        var validSegments = new List<string>(segments.Length);
        foreach (var segment in segments)
        {
            if (segment.Length == 0)
                continue;

            if (segment is "." or "..")
                return false;

            if (segment.StartsWith($".", StringComparison.Ordinal))
                return false;

            validSegments.Add(segment);
        }

        if (validSegments.Count < 2)
            return false;

        var joined = string.Join("/", validSegments);
        var lower = joined.ToLowerInvariant();

        var allowed = allowedPrefixes.Count > 0 ? allowedPrefixes : NormalizePrefixes(null);
        foreach (var prefix in allowed)
        {
            if (lower.StartsWith(prefix + "/", StringComparison.Ordinal))
            {
                normalizedPath = joined;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     校验并规范化匿名服务路径（便捷重载，内部按默认前缀解析配置值）
    /// </summary>
    /// <param name="path">请求路径</param>
    /// <param name="configuredPrefixes">配置的前缀字符串，为空走默认 storage</param>
    /// <param name="normalizedPath">规范化后的相对路径</param>
    /// <returns>是否允许对外服务</returns>
    public static bool TryNormalize(string path, string configuredPrefixes, out string normalizedPath)
    {
        return TryNormalize(path, NormalizePrefixes(configuredPrefixes), out normalizedPath);
    }
}
