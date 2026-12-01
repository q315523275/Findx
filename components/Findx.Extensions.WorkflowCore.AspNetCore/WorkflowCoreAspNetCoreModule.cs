using System.ComponentModel;
using Findx.Extensions.WorkflowCore.AspNetCore.Controllers;
using Findx.Modularity;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.DependencyInjection;

namespace Findx.Extensions.WorkflowCore.AspNetCore;

/// <summary>
///     Findx-工作流 Web API 模块
///     <para>核心包只装引擎与存储，控制器单独成包，避免把 Microsoft.AspNetCore.App
///     传染给不需要 HTTP 入口的宿主（控制台作业、调度节点等）</para>
/// </summary>
[Description("Findx-工作流 Web API")]
public class WorkflowCoreAspNetCoreModule: StartupModule
{
    /// <summary>
    ///     模块等级
    /// </summary>
    public override ModuleLevel Level => ModuleLevel.Application;

    /// <summary>
    ///     模块排序（排在 WorkflowCoreModule 之后）
    /// </summary>
    public override int Order => 131;

    /// <summary>
    ///     配置服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        //  显式登记控制器程序集：不依赖 MVC 对"候选程序集"的启发式判断，
        //  包以 NuGet 形式被引用时同样能发现 /api/flw/* 控制器
        services.Configure<ApplicationPartManager>(manager =>
        {
            var assembly = typeof(ModelController).Assembly;
            if (manager.ApplicationParts.OfType<AssemblyPart>().All(x => x.Assembly != assembly))
                manager.ApplicationParts.Add(new AssemblyPart(assembly));
        });

        return base.ConfigureServices(services);
    }
}
