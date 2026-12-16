using System.Runtime.InteropServices;

namespace Findx.Playwright.IntegrationTests.TestSupport;

public static class BrowserAvailability
{
    public static string Channel { get; } = ResolveChannel();
    public static string ExecutablePath { get; } = ResolveExecutablePath();

    public static bool IsAvailable => !string.IsNullOrEmpty(Channel) || !string.IsNullOrEmpty(ExecutablePath) || HasPlaywrightBrowserCache();

    private static string ResolveChannel()
    {
        var env = Environment.GetEnvironmentVariable("FINX_PLAYWRIGHT_TEST_CHANNEL");
        if (!string.IsNullOrWhiteSpace(env))
            return env.Trim();
        if (File.Exists("/Applications/Google Chrome.app/Contents/MacOS/Google Chrome")
            || File.Exists(@"C:\Program Files\Google\Chrome\Application\chrome.exe")
            || File.Exists(@"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe")
            || File.Exists("/usr/bin/google-chrome")
            || File.Exists("/usr/bin/google-chrome-stable"))
            return "chrome";
        return null;
    }

    private static string ResolveExecutablePath()
    {
        var env = Environment.GetEnvironmentVariable("FINX_PLAYWRIGHT_TEST_EXECUTABLE");
        return string.IsNullOrWhiteSpace(env)
            ? null
            : env.Trim();
    }

    private static bool HasPlaywrightBrowserCache()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] dirs =
        {
            Path.Combine(home, ".cache", "ms-playwright"),
            Path.Combine(home, "Library", "Caches", "ms-playwright"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ms-playwright")
        };
        foreach (var dir in dirs)
        {
            if (!Directory.Exists(dir))
                continue;
            if (Directory.EnumerateDirectories(dir, "chromium-*").Any())
                return true;
        }
        return false;
    }
}

/// <summary>
///     缺少可用 Chromium 时自动 Skip 的事实测试（CI 请执行 playwright.ps1 install chromium 或使用 Channel=chrome）
/// </summary>
public sealed class BrowserFactAttribute : FactAttribute
{
    public BrowserFactAttribute()
    {
        if (!BrowserAvailability.IsAvailable)
            Skip = "未找到可用 Chromium/Chrome：请执行 playwright.ps1 install chromium，或设置 FINX_PLAYWRIGHT_TEST_CHANNEL=chrome / FINX_PLAYWRIGHT_TEST_EXECUTABLE";
    }
}
