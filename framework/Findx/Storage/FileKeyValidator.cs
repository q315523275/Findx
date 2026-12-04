using System.Text.RegularExpressions;

namespace Findx.Storage;

/// <summary>
///     存储键校验
///     <para>键只能是"相对、分段、无隐藏目录"的标识；拒绝绝对路径、盘符、越级与控制字符</para>
/// </summary>
public static class FileKeyValidator
{
    /// <summary>
    ///     系统生成键的形态：{group}/yyyy/MM/dd/{32 位 GuidN}{扩展名}
    ///     <para>用于孤儿清理等"自动删除"场景，只认系统写入的键，手工放置的文件不会被误删</para>
    /// </summary>
    private static string BuildGeneratedPattern(string group)
    {
        var normalized = (group ?? string.Empty).Trim().Replace('\\', '/').Trim('/');
        return $@"^(?:{Regex.Escape(normalized)})/\d{{4}}/\d{{2}}/\d{{2}}/[0-9a-f]{{32}}(\.[a-z0-9]{{1,10}})?$";
    }

    /// <summary>
    ///     校验并规范化存储键
    /// </summary>
    /// <param name="key"></param>
    /// <param name="normalized">规范化后的键（正斜杠分隔）</param>
    /// <returns></returns>
    public static bool TryNormalize(string key, out string normalized)
    {
        normalized = null;

        if (string.IsNullOrWhiteSpace(key))
            return false;

        if (key.Any(char.IsControl))
            return false;

        var candidate = key.Trim().Replace('\\', '/');

        if (candidate.StartsWith($"/", StringComparison.Ordinal) || candidate.Contains(':'))
            return false;

        var segments = candidate.Split('/');
        var valid = new List<string>(segments.Length);
        foreach (var segment in segments)
        {
            if (segment.Length == 0)
                continue;

            if (segment is "." or "..")
                return false;

            if (segment.StartsWith($".", StringComparison.Ordinal))
                return false;

            valid.Add(segment);
        }

        if (valid.Count == 0)
            return false;

        normalized = string.Join("/", valid);
        return true;
    }

    /// <summary>
    ///     判断键是否是门面按约定生成的形态（{group}/yyyy/MM/dd/{32位 GuidN}{ext}）
    ///     <para>手工拷贝进目录、自定义子目录里的文件不满足该形态，供自动清理类逻辑做二次拦截</para>
    /// </summary>
    /// <param name="key">存储键</param>
    /// <param name="group">期望的键前缀，如 storage/default</param>
    /// <returns></returns>
    public static bool IsGenerated(string key, string group)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(group))
            return false;

        var normalized = key.Replace('\\', '/').Trim('/');
        return Regex.IsMatch(normalized, BuildGeneratedPattern(group), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
