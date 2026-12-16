using System.Threading.Tasks;
using Findx.Playwright.Options;
using Microsoft.Playwright;

namespace Findx.Playwright.Scraping;

/// <summary>
///     页面加载后的通用等待逻辑
/// </summary>
internal static class PlaywrightPageWaiter
{
    /// <summary>
    ///     等待选择器出现与网络空闲
    /// </summary>
    /// <param name="page"></param>
    /// <param name="options"></param>
    /// <param name="timeout"></param>
    /// <returns></returns>
    public static async Task WaitAfterLoadAsync(IPage page, PlaywrightPageOptions options, int timeout)
    {
        if (!string.IsNullOrWhiteSpace(options.WaitSelector))
        {
            await page.WaitForSelectorAsync(options.WaitSelector, new PageWaitForSelectorOptions { Timeout = timeout }).ConfigureAwait(false);
        }

        if (options.WaitForNetworkIdle)
        {
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle, new PageWaitForLoadStateOptions { Timeout = timeout }).ConfigureAwait(false);
        }
    }
}