using System.IO;
using System.Threading.Tasks;
using System.Threading;
using System;
using Findx.Playwright.Security;
using Microsoft.Extensions.Logging;

namespace Findx.Playwright.Internal;

/// <summary>
///     原子文件写入：同目录临时文件写完后替换目标文件
/// </summary>
internal static class AtomicFileWriter
{
    /// <summary>
    ///     原子写入全部字节
    /// </summary>
    /// <param name="outputPath">目标文件路径</param>
    /// <param name="bytes">文件内容</param>
    /// <param name="cancellationToken"></param>
    /// <param name="privateFile">是否设置受保护权限（Unix 下 0600）；权限无法保证时删除临时文件并抛出异常</param>
    /// <param name="logger">日志</param>
    /// <param name="context">日志上下文</param>
    public static async Task WriteAllBytesAsync(string outputPath, byte[] bytes, CancellationToken cancellationToken = default, bool privateFile = false, ILogger logger = null, string context = null)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("输出文件路径不能为空", nameof(outputPath));

        var fullPath = Path.GetFullPath(outputPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var tempPath = Path.Combine(directory ?? ".", $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken).ConfigureAwait(false);
            if (privateFile && !PlaywrightProtectedFile.SetPrivateFileMode(tempPath, logger, context ?? "atomic-private-file"))
                throw new UnauthorizedAccessException($"无法为受保护文件设置 Unix 权限（0600），已删除临时文件并中止写入：{fullPath}");
            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            TryDelete(tempPath, logger, context);
            throw;
        }
    }

    private static void TryDelete(string path, ILogger logger = null, string context = null)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "清理原子写入临时文件失败（{Context}）：{Path}", context ?? "atomic", path);
        }
    }
}
