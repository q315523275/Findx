using System.Collections.Generic;
using System;
using Findx.Playwright.Options;

namespace Findx.Playwright.Security;

/// <summary>
///     HTTPS 证书忽略来源级例外策略
/// </summary>
internal static class PlaywrightHttpsPolicy
{
    /// <summary>
    ///     判断目标 URL 是否命中来源级例外；全局开关不生效
    /// </summary>
    public static bool IsIgnored(PlaywrightPageOptions pageOptions, PlaywrightOptions config, string targetUrl, out string rule, out string host)
    {
        rule = null;
        host = ExtractHost(targetUrl) ?? ExtractHost(pageOptions?.BaseUrl);

        if (pageOptions?.IgnoreHTTPSErrors == false)
            return false;

        if (pageOptions?.IgnoreHTTPSErrors == true)
        {
            rule = "PageOptions.IgnoreHTTPSErrors";
            return true;
        }

        if (host == null)
            return false;

        var rules = new List<string>();
        if (config?.IgnoreHTTPSErrorsHosts != null)
            rules.AddRange(config.IgnoreHTTPSErrorsHosts);
        if (pageOptions?.IgnoreHTTPSErrorsHosts != null)
            rules.AddRange(pageOptions.IgnoreHTTPSErrorsHosts);

        foreach (var candidate in rules)
        {
            if (string.IsNullOrWhiteSpace(candidate))
                continue;

            var normalized = candidate.Trim();
            if (MatchRule(host, normalized))
            {
                rule = normalized;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     主机匹配：* 匹配全部；*.example.com 匹配子域；其余精确匹配 host 或 host:port
    /// </summary>
    public static bool MatchRule(string host, string rule)
    {
        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(rule))
            return false;

        if (rule == "*")
            return true;

        // 允许规则带 scheme（如 https://example.com）
        if (rule.IndexOf("://", StringComparison.Ordinal) >= 0 && Uri.TryCreate(rule, UriKind.Absolute, out var uriRule))
        {
            var ruleAuthority = uriRule.IsDefaultPort ? uriRule.Host : $"{uriRule.Host}:{uriRule.Port}";
            return MatchHostOrAuthority(host, uriRule.Host, ruleAuthority);
        }

        if (rule.StartsWith("*.", StringComparison.Ordinal))
        {
            var suffix = rule.Substring(1); // .example.com
            var hostName = StripPort(host);
            return hostName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && hostName.Length > suffix.Length;
        }

        return string.Equals(host, rule, StringComparison.OrdinalIgnoreCase)
               || string.Equals(StripPort(host), rule, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchHostOrAuthority(string host, string ruleHost, string ruleAuthority)
    {
        return string.Equals(host, ruleAuthority, StringComparison.OrdinalIgnoreCase)
               || string.Equals(StripPort(host), ruleHost, StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractHost(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
            return uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";

        return null;
    }

    private static string StripPort(string host)
    {
        if (string.IsNullOrEmpty(host))
            return host;

        // IPv6 字面量保留原样
        if (host.StartsWith("[", StringComparison.Ordinal))
            return host;

        var colon = host.LastIndexOf(':');
        return colon > 0 ? host.Substring(0, colon) : host;
    }
}
