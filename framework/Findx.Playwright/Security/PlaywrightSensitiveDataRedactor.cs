using System.Collections.Generic;
using System.Text;
using System;

namespace Findx.Playwright.Security;

/// <summary>
///     日志脱敏辅助：对 URL 查询参数中的敏感字段值做掩码
/// </summary>
public static class PlaywrightSensitiveDataRedactor
{
    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "token", "access_token", "refresh_token", "id_token", "key", "apikey", "api_key",
        "secret", "password", "passwd", "pwd", "auth", "authorization", "sign", "signature",
        "session", "sessionid", "ticket", "code"
    };

    /// <summary>
    ///     对 URL 查询参数中的敏感字段值做掩码，保留 URL 结构与其它参数
    /// </summary>
    /// <param name="url"></param>
    /// <returns></returns>
    public static string RedactUrl(string url)
    {
        if (string.IsNullOrEmpty(url))
            return url;

        var queryIndex = url.IndexOf('?');
        if (queryIndex < 0)
            return url;

        var fragmentIndex = url.IndexOf('#', queryIndex + 1);
        var queryEnd = fragmentIndex >= 0 ? fragmentIndex : url.Length;
        var query = url.Substring(queryIndex + 1, queryEnd - queryIndex - 1);
        if (query.Length == 0)
            return url;

        var builder = new StringBuilder(url.Length);
        builder.Append(url, 0, queryIndex + 1);

        var parts = query.Split('&');
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0)
                builder.Append('&');

            var pair = parts[i];
            var eqIndex = pair.IndexOf('=');
            if (eqIndex <= 0)
            {
                builder.Append(pair);
                continue;
            }

            var key = pair.Substring(0, eqIndex);
            var decodedKey = Uri.UnescapeDataString(key);
            if (SensitiveKeys.Contains(decodedKey))
                builder.Append(key).Append("=***");
            else
                builder.Append(pair);
        }

        if (fragmentIndex >= 0)
            builder.Append(url, fragmentIndex, url.Length - fragmentIndex);

        return builder.ToString();
    }

    /// <summary>
    ///     对文本中的敏感秘密值做掩码（如代理密码）
    /// </summary>
    /// <param name="text"></param>
    /// <param name="secrets"></param>
    /// <returns></returns>
    public static string RedactSecrets(string text, params string[] secrets)
    {
        if (string.IsNullOrEmpty(text) || secrets == null || secrets.Length == 0)
            return text;

        var result = text;
        foreach (var secret in secrets)
        {
            if (!string.IsNullOrEmpty(secret))
                result = result.Replace(secret, "***");
        }
        return result;
    }
}
