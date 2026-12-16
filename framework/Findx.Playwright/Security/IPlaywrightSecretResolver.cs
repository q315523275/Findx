namespace Findx.Playwright.Security;

/// <summary>
///     Playwright 秘密解析扩展点：代理凭据、请求头等敏感配置值在注入前先经过解析
/// </summary>
public interface IPlaywrightSecretResolver
{
    /// <summary>
    ///     解析配置中的值，返回真实秘密；默认实现支持 env:VARIABLE_NAME，其余原样返回
    /// </summary>
    /// <param name="value">配置值或秘密引用</param>
    /// <returns></returns>
    string Resolve(string value);
}

/// <summary>
///     默认秘密解析器：支持 env: 环境变量引用，其余按字面值返回
/// </summary>
public sealed class PlaywrightDefaultSecretResolver : IPlaywrightSecretResolver
{
    /// <summary>
    ///     解析配置值
    /// </summary>
    /// <param name="value"></param>
    /// <returns></returns>
    public string Resolve(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        const string prefix = "env:";
        if (value.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
        {
            var name = value.Substring(prefix.Length).Trim();
            var resolved = System.Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(resolved))
                throw new System.InvalidOperationException($"未找到环境变量秘密引用：{value}");
            return resolved;
        }

        return value;
    }
}
