using System.ComponentModel;
using Findx.Extensions.Storage.Minio;
using Findx.Modularity;
using Findx.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;

namespace Findx.Extensions.Storage;

/// <summary>
///     Findx-MinIO 存储组件（配置节 Findx:Storage:Minio）
///     <para>注册 IFileStoreDriver 实现，Name = Minio；把 Findx:Storage:Default 配成 Minio 即切换到对象存储</para>
/// </summary>
[Description("Findx-MinIO存储组件")]
public class MinioStorageModule : StartupModule
{
    /// <summary>
    ///     模块等级
    /// </summary>
    public override ModuleLevel Level => ModuleLevel.Framework;

    /// <summary>
    ///     模块排序（晚于核心模块，确保 IFileStore 门面可解析到本驱动器）
    /// </summary>
    public override int Order => 20;

    /// <summary>
    ///     配置服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        var configuration = services.GetConfiguration();
        services.Configure<MinioOptions>(configuration.GetSection("Findx:Storage:Minio"));

        services.AddSingleton<IMinioClient>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<MinioOptions>>().Value;
            if (string.IsNullOrWhiteSpace(options.Endpoint))
                throw new InvalidOperationException("未配置 Findx:Storage:Minio:Endpoint");

            var builder = new MinioClient()
                .WithEndpoint(options.Endpoint)
                .WithCredentials(options.AccessKey, options.SecretKey);

            if (options.UseSsl)
                builder = builder.WithSSL();

            if (!string.IsNullOrWhiteSpace(options.Region))
                builder = builder.WithRegion(options.Region);

            return builder.Build();
        });

        services.AddSingleton<IFileStoreDriver, MinioStoreDriver>();

        return base.ConfigureServices(services);
    }

    /// <summary>
    ///     初始化：按配置确保桶存在（失败只告警，不阻断启动）
    /// </summary>
    /// <param name="provider"></param>
    public override void UseModule(IServiceProvider provider)
    {
        var options = provider.GetRequiredService<IOptions<MinioOptions>>().Value;
        var logger = provider.GetService<ILogger<MinioStorageModule>>();

        if (options.AutoCreateBucket && !string.IsNullOrWhiteSpace(options.Bucket))
        {
            try
            {
                var client = provider.GetRequiredService<IMinioClient>();
                var exists = client.BucketExistsAsync(new BucketExistsArgs().WithBucket(options.Bucket)).GetAwaiter().GetResult();
                if (!exists)
                {
                    client.MakeBucketAsync(new MakeBucketArgs().WithBucket(options.Bucket)).GetAwaiter().GetResult();
                    logger?.LogInformation("MinIO 桶已创建：{Bucket}", options.Bucket);
                }
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "MinIO 桶检查失败，将在首次写入时重试：{Bucket}", options.Bucket);
            }
        }

        base.UseModule(provider);
    }
}
