using System.ComponentModel;
using System.Threading.Tasks;
using System;
using Findx.Extensions;
using Findx.Modularity;
using Findx.Pdf;
using Findx.Playwright.Abstractions;
using Findx.Playwright.Browser;
using Findx.Playwright.Diagnostics;
using Findx.Playwright.Options;
using Findx.Playwright.Pdf;
using Findx.Playwright.Scraping;
using Findx.Playwright.Screenshot;
using Findx.Playwright.Security;
using Findx.Playwright.Session;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Findx.Playwright;

/// <summary>
///     Findx-Playwright模块
/// </summary>
[Description("Findx-Pdf模块(Playwright)")]
public class PlaywrightModule : StartupModule
{
    /// <summary>
    ///     模块等级
    /// </summary>
    public override ModuleLevel Level => ModuleLevel.Framework;

    /// <summary>
    ///     模块排序
    /// </summary>
    public override int Order => 130;

    /// <summary>
    ///     配置模块服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        var configuration = services.GetConfiguration();
        if (configuration != null)
            services.Configure<PlaywrightOptions>(configuration.GetSection(PlaywrightOptions.SectionName));
        else
            services.AddOptions<PlaywrightOptions>();

        services.TryAddSingleton<IPlaywrightSecretResolver, PlaywrightDefaultSecretResolver>();
        services.TryAddSingleton<PlaywrightConcurrencyGate>();
        services.TryAddSingleton<PlaywrightTelemetry>(sp => new PlaywrightTelemetry(() => sp.GetRequiredService<PlaywrightConcurrencyGate>().ActiveCount));
        services.TryAddSingleton<IPlaywrightBrowserProvider, PlaywrightBrowserProvider>();
        services.TryAddSingleton<IPlaywrightPageSessionFactory, PlaywrightPageSessionFactory>();
        services.TryAddSingleton<IPlaywrightScreenshotRenderer, PlaywrightScreenshotRenderer>();
        services.TryAddSingleton<IPlaywrightPageScraper, PlaywrightPageScraper>();

        services.TryAddSingleton<PlaywrightPdfConverter>();
        services.TryAddSingleton<IPdfConverter>(sp => sp.GetRequiredService<PlaywrightPdfConverter>());
        services.TryAddSingleton<IPlaywrightPdfRenderer>(sp => sp.GetRequiredService<PlaywrightPdfConverter>());

        return services;
    }

    /// <summary>
    ///     启用模块；配置 PreLaunch=true 时后台预启动浏览器
    /// </summary>
    /// <param name="provider"></param>
    public override void UseModule(IServiceProvider provider)
    {
        base.UseModule(provider);

        var options = provider.GetService<IOptions<PlaywrightOptions>>()?.Value;
        if (options?.PreLaunch != true)
            return;

        var browserProvider = provider.GetService<IPlaywrightBrowserProvider>();
        if (browserProvider == null)
            return;

        var logger = provider.GetService<ILogger<PlaywrightModule>>();
        _ = Task.Run(async () =>
        {
            try
            {
                await browserProvider.GetBrowserAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                var message = PlaywrightSensitiveDataRedactor.RedactSecrets(ex.Message, options.Proxy?.Password, options.Proxy?.Username);
                logger?.LogWarning("Pre-launch Playwright browser failed: {Error}", message);
            }
        });
    }
}