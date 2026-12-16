using System;
using Findx.Playwright.Options;

namespace Findx.Playwright.Session;

/// <summary>
///     StorageState 解析：直接传递路径或 JSON 内容给 BrowserNewContextOptions，不落地普通临时文件
/// </summary>
internal static class PlaywrightStorageStateResolver
{
    /// <summary>
    ///     解析 StorageState：优先 StorageStatePath，其次 StorageStateJson（由 Playwright 直接接收 JSON 内容，不写临时文件）
    /// </summary>
    /// <param name="options"></param>
    /// <returns></returns>
    public static (string StateJson, string StatePath) Resolve(PlaywrightPageOptions options)
    {
        if (options == null)
            return (null, null);

        if (!string.IsNullOrWhiteSpace(options.StorageStatePath))
            return (null, options.StorageStatePath);

        if (!string.IsNullOrWhiteSpace(options.StorageStateJson))
            return (options.StorageStateJson, null);

        return (null, null);
    }
}
