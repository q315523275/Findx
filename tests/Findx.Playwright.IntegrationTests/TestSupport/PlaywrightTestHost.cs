using Findx.Playwright.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Findx.Playwright.IntegrationTests.TestSupport;

public static class PlaywrightTestHost
{
    public static ServiceProvider BuildProvider(Dictionary<string, string> config = null, Action<PlaywrightOptions> configure = null)
    {
        var values = new Dictionary<string, string>
        {
            ["Findx:Playwright:Headless"] = "true",
            ["Findx:Playwright:DefaultTimeoutMs"] = "15000",
            ["Findx:Playwright:LaunchTimeoutMs"] = "30000",
            ["Findx:Playwright:MaxConcurrency"] = "4",
            ["Findx:Playwright:CloseTimeoutMs"] = "2000"
        };
        if (!string.IsNullOrEmpty(BrowserAvailability.Channel))
            values["Findx:Playwright:Channel"] = BrowserAvailability.Channel;
        else if (!string.IsNullOrEmpty(BrowserAvailability.ExecutablePath))
            values["Findx:Playwright:ExecutablePath"] = BrowserAvailability.ExecutablePath;

        if (config != null)
        {
            foreach (var pair in config)
                values[pair.Key] = pair.Value;
        }

        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        services.AddSingleton<IConfiguration>(configuration);
        new PlaywrightModule().ConfigureServices(services);
        if (configure != null)
            services.Configure(configure);
        return services.BuildServiceProvider();
    }
}
