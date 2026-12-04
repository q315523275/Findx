using System.ComponentModel;
using System.Linq;
using System.Security.Principal;
using Findx.DependencyInjection;
using Findx.Extensions;
using Findx.Modularity;
using Findx.Security;
using Findx.Serialization;
using Findx.Threading;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Findx.AspNetCore;

/// <summary>
///     Findx-AspNetCore模块
/// </summary>
[Description("Findx-AspNetCore模块")]
public class AspNetCoreModule : StartupModule
{
    /// <summary>
    ///     等级
    /// </summary>
    public override ModuleLevel Level => ModuleLevel.Application;

    /// <summary>
    ///     排序
    /// </summary>
    public override int Order => 10;

    /// <summary>
    ///     配置服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        services.AddMemoryCache();

        services.AddHttpContextAccessor();
        services.TryAddScoped<IPrincipal>(provider => provider.GetService<IHttpContextAccessor>()?.HttpContext?.User);
        services.TryAddScoped<ICurrentUser, CurrentUser>();
        services.TryAddSingleton<IThreadCurrentClientIpAccessor, HttpContextClientIpAccessor>();

        services.TryAddSingleton<IScopedServiceResolver, HttpContextServiceScopeResolver>();

        services.Replace<ICancellationTokenProvider, HttpContextCancellationTokenProvider>(ServiceLifetime.Singleton);

        //  关闭模型自动化验证,实现自控
        services.Configure<ApiBehaviorOptions>(opts => opts.SuppressModelStateInvalidFilter = true);

        //  雪花 Id(long) 统一按字符串输出，避免 JS 超过 2^53 精度丢失；宿主已注册时不重复添加
        services.Configure<JsonOptions>(options =>
        {
            if (!options.JsonSerializerOptions.Converters.Any(x => x is LongStringJsonConverter))
                options.JsonSerializerOptions.Converters.Insert(0, new LongStringJsonConverter());
        });

        return services;
    }
}