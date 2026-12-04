using System.ComponentModel;
using Findx.Extensions;
using Findx.Modularity;
using Findx.Module.EleAdminPlus.Shared.Const;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Findx.Module.EleAdminPlus.WebAppApi;

/// <summary>
///     EleAdminPlus-文件上传模块
///     <para>上传体积上限可通过 Findx:Storage:Upload:MaxSizeMb 配置，默认 50MB</para>
///     <para>同步放宽 multipart 解析与 Kestrel 请求体上限，避免业务判空前先被框架 413 拦掉</para>
/// </summary>
[Description("EleAdminPlus-文件上传")]
public class EleAdminPlusFileModule : StartupModule
{
    /// <summary>
    ///     上传体积上限配置键（单位 MB）
    /// </summary>
    public const string MaxSizeMbConfigKey = FileStorageConst.UploadMaxSizeMbConfigKey;

    /// <summary>
    ///     默认上限（MB）
    /// </summary>
    public const int DefaultMaxSizeMb = FileStorageConst.DefaultUploadMaxSizeMb;

    /// <summary>
    ///     模块等级
    /// </summary>
    public override ModuleLevel Level => ModuleLevel.Application;

    /// <summary>
    ///     模块顺序
    /// </summary>
    public override int Order => 501;

    /// <summary>
    ///     配置服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        var configuration = services.GetConfiguration();
        var maxSizeMb = configuration?.GetValue<int?>(MaxSizeMbConfigKey) ?? DefaultMaxSizeMb;
        if (maxSizeMb <= 0)
            maxSizeMb = DefaultMaxSizeMb;

        var maxBytes = (long)maxSizeMb * 1024 * 1024;
        //  请求体上限：base64 文本约为字节数 4/3，再留 multipart 边界开销
        var bodyLimit = maxBytes * 2;

        services.Configure<FormOptions>(options =>
        {
            if (options.MultipartBodyLengthLimit < bodyLimit)
                options.MultipartBodyLengthLimit = bodyLimit;
        });

        services.Configure<KestrelServerOptions>(options =>
        {
            if (options.Limits.MaxRequestBodySize is null || options.Limits.MaxRequestBodySize < bodyLimit)
                options.Limits.MaxRequestBodySize = bodyLimit;
        });

        return services;
    }
}
