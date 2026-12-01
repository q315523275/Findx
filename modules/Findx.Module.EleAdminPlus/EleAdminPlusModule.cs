using System.ComponentModel;
using Findx.AspNetCore.Mvc;
using Findx.Extensions;
using Findx.Modularity;
using Findx.Module.EleAdminPlus.ServiceDefaults;
using Findx.Security;
using Findx.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using AspNetAuthorizationOptions = Microsoft.AspNetCore.Authorization.AuthorizationOptions;

namespace Findx.Module.EleAdminPlus;

/// <summary>
///     EleAdminPlus 数据库级接口权限模块。
///     默认关闭；仅在配置 Modules:EleAdminPlus:DatabasePermission:Enabled=true 时启用。
/// </summary>
/// <remarks>
///     启用后：
///     1. sys_functions 取代内存功能存储，功能配置可通过数据库维护；
///     2. Roles/Authority 在启动或手动刷新时反算成内存角色缓存，鉴权期只读缓存；
///     3. 把 FunctionRequirement 加入 DefaultPolicy，确保 [PreAuthorize(Authority)] 真正执行功能权限校验。
/// </remarks>
[Description("EleAdminPlus-数据库级接口权限")]
[DependsOnModules(typeof(MvcFunctionModule))]
public class EleAdminPlusModule : StartupModule
{
    /// <summary>
    ///     启用开关，缺省为 false
    /// </summary>
    public const string EnabledConfigKey = "Modules:EleAdminPlus:DatabasePermission:Enabled";

    /// <summary>
    ///     模块等级
    /// </summary>
    public override ModuleLevel Level => ModuleLevel.Application;

    /// <summary>
    ///     模块顺序：必须晚于 MvcFunctionModule(14)
    /// </summary>
    public override int Order => 500;

    /// <summary>
    ///     配置服务
    /// </summary>
    public override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        //  控制器在未启用时也要能被解析，因此缓存服务始终注册；但不会自动重建
        services.AddSingleton<FunctionRoleMappingService>();

        var configuration = services.GetConfiguration();
        if (!configuration.GetValue<bool>(EnabledConfigKey))
            return services;

        //  Findx 的 [PreAuthorize(Authority)] 只带 Authority 元数据，不设置 Policy，
        //  ASP.NET 会落到 DefaultPolicy；必须把 FunctionRequirement 加进默认策略，
        //  否则带 token 的请求只校验“已登录”，数据库级权限不会执行。
        services.Configure<AspNetAuthorizationOptions>(options =>
        {
            options.DefaultPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new FunctionRequirement())
                .Build();
        });

        services.Replace(ServiceDescriptor.Singleton<IFunctionStore<MvcFunction>, EleAdminPlusMvcFunctionStore>());
        services.Replace(ServiceDescriptor.Scoped<IFunctionAuthorization, EleAdminPlusFunctionAuthorization>());
        return services;
    }
}
