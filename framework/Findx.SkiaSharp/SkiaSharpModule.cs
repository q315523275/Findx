using System.ComponentModel;
using Findx.Imaging;
using Findx.Modularity;
using Microsoft.Extensions.DependencyInjection;

namespace Findx.SkiaSharp;

/// <summary>
///     Findx-图像处理(SkiaSharp)组件模块
/// </summary>
[Description("Findx-图像处理(SkiaSharp)组件模块")]
public class SkiaSharpModule : StartupModule
{
    /// <summary>
    ///     模块等级
    /// </summary>
    public override ModuleLevel Level => ModuleLevel.Framework;

    /// <summary>
    ///     模块排序
    /// </summary>
    public override int Order => 60;

    /// <summary>
    ///     配置模块服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISkTypefaceProvider, SkTypefaceProvider>();
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
        services.AddSingleton<IImageMetadataReader, SkiaMetadataReader>();
        services.AddSingleton<IVerifyCoder, SkiaVerifyCoder>();

        return services;
    }
}
