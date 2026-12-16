using System.IO;
using System.Runtime.InteropServices;
using System;
using Microsoft.Extensions.Logging;

namespace Findx.Playwright.Security;

/// <summary>
///     受保护文件/目录权限与清理辅助（Unix 下文件 0600、目录 0700）
/// </summary>
internal static class PlaywrightProtectedFile
{
    private const uint PrivateFileMode = 0x180;      // 0600
    private const uint PrivateDirectoryMode = 0x1C0; // 0700

    [DllImport("libc", SetLastError = true)]
    private static extern int chmod(string pathname, uint mode);

    /// <summary>
    ///     仅供单元测试模拟 chmod 失败的注入点；生产路径为 null，直接调用 libc chmod
    /// </summary>
    internal static Func<string, uint, int> ChmodOverride;

    /// <summary>
    ///     确保目录存在并收紧为受保护权限（Unix 0700）
    /// </summary>
    /// <param name="directory">目录路径</param>
    /// <param name="logger">日志</param>
    /// <param name="context">日志上下文</param>
    /// <param name="throwOnFailure">权限设置失败时是否抛出异常（严格模式用于必须保密的落盘目录）</param>
    public static bool EnsurePrivateDirectory(string directory, ILogger logger = null, string context = null, bool throwOnFailure = false)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return true;

        Directory.CreateDirectory(directory);
        if (OperatingSystem.IsWindows())
            return true;

        var ok = TrySetUnixMode(directory, PrivateDirectoryMode, logger, context ?? "private-directory");
        if (!ok && throwOnFailure)
            throw new UnauthorizedAccessException($"无法为受保护目录设置 Unix 权限（0700），已中止使用：{directory}");
        return ok;
    }

    /// <summary>
    ///     为文件设置受保护权限（Unix 0600），失败时记录明确警告并返回 false
    /// </summary>
    public static bool SetPrivateFileMode(string path, ILogger logger = null, string context = null)
    {
        if (string.IsNullOrEmpty(path) || OperatingSystem.IsWindows())
            return true;
        return TrySetUnixMode(path, PrivateFileMode, logger, context ?? "private-file");
    }

    private static bool TrySetUnixMode(string path, uint mode, ILogger logger, string context)
    {
        try
        {
            var result = ChmodOverride != null ? ChmodOverride(path, mode) : chmod(path, mode);
            if (result == 0)
                return true;

            var errno = Marshal.GetLastWin32Error();
            logger?.LogWarning("设置受保护文件权限失败（{Context}）：{Path} mode={Mode} errno={Errno}", context, path, Convert.ToString(mode, 8), errno);
            return false;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "设置受保护文件权限异常（{Context}）：{Path} mode={Mode}", context, path, Convert.ToString(mode, 8));
            return false;
        }
    }

    public static void TryDelete(string path, ILogger logger = null, string context = null)
    {
        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "清理 Playwright 临时文件失败（{Context}）：{Path}", context ?? "unknown", path);
        }
    }
}
