using System.ComponentModel;
using Findx.Caching;
using Findx.Data;
using Findx.DependencyInjection;
using Findx.Email;
using Findx.Events;
using Findx.Exceptions;
using Findx.Extensions;
using Findx.Locks;
using Findx.Mapping;
using Findx.Messaging;
using Findx.Modularity;
using Findx.Net.IP;
using Findx.NewId;
using Findx.Notifications;
using Findx.Reflection;
using Findx.RulesEngine;
using Findx.Security;
using Findx.Serialization;
using Findx.Setting;
using Findx.Sms;
using Findx.Storage;
using Findx.Threading;
using Findx.Tracing;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SequentialGuidGenerator = Findx.NewId.SequentialGuidGenerator;

namespace Findx;

/// <summary>
///     Findx-基础模块
/// </summary>
[Description("Findx-基础模块")]
public class FindxCoreModule : StartupModule
{
    /// <summary>
    ///     等级
    /// </summary>
    public override ModuleLevel Level => ModuleLevel.Framework;

    /// <summary>
    ///     排序
    ///     模块启动顺序，模块启动的顺序先按级别启动，同一级别内部再按此顺序启动，
    /// </summary>
    public override int Order => 1;

    /// <summary>
    ///     注册服务
    /// </summary>
    /// <param name="services"></param>
    /// <returns></returns>
    public override IServiceCollection ConfigureServices(IServiceCollection services)
    {
        ServiceLocator.SetServiceCollection(services);
        
        var configuration = services.GetConfiguration();

        // 应用基础
        services.Configure<ApplicationOptions>(configuration.GetSection("Findx:Application"));

        // 配置
        services.AddSingleton<ISettingProvider, DefaultSettingProvider>();
        services.AddSingleton<ISettingValueProvider, ConfigurationSettingValueProvider>();

        // 缓存
        services.AddSingleton<ICache, InMemoryCache>();
        services.TryAddSingleton<ICacheFactory, CacheFactory>();
        services.TryAddSingleton<ICacheKeyGenerator, StringCacheKeyGenerator>();

        // 注入模块
        services.AddScoped<ScopedDictionary>();

        // 事件总线
        services.AddScoped<IEventBus, EventBus>();
        
        // 工作单元
        services.AddScoped<IUnitOfWorkManager, NullUnitOfWorkManager>();

        // Entity、Domain
        // services.TryAddSingleton<IEntityFinder, EntityFinder>();
        // services.TryAddSingleton<IDomainEventsDispatcher, DomainEventsDispatcher>();

        // 邮件
        services.AddSingleton<IEmailSender, DefaultEmailSender>();
        services.Configure<EmailSenderOptions>(configuration.GetSection("Findx:Email"));

        // 映射配置
        services.Configure<MappingOptions>(configuration.GetSection("Findx:Mapping"));

        // 异常通知
        services.AddSingleton<IExceptionNotifier, ExceptionNotifier>();
        services.AddSingleton<IExceptionSubscriber, NullExceptionSubscriber>();

        //  锁：默认进程内锁改为 SemaphoreSlim 实现（释放即唤醒、无缓存淘汰）；
        //  最后注册的 ILock 为默认实现，Redis 模块启用后会覆盖为 RedisLock。
        services.AddSingleton<ILock, LocalLock>();
        services.AddSingleton<ILockFactory, LockFactory>();

        // 反射查询器
        services.AddSingleton<IMethodInfoFinder, PublicInstanceMethodInfoFinder>();

        // 进程消息
        services.AddScoped<IMessageBroker, MessageBroker>();
        // services.AddScoped<IMessageDispatcher, MessageDispatcher>();
        services.AddSingleton<IApplicationEventPublisher, ApplicationEventPublisher>();

        // 序列化
        services.AddSingleton<IJsonSerializer, SystemTextJsonSerializer>();
        services.AddSingleton<IObjectSerializer, SystemTextByteSerializer>();

        // 短信
        services.AddSingleton<ISmsSender, NullSmsSender>();

        // 用户通知（通道实现由扩展包替换，未接入时落到空实现）
        services.AddSingleton<IUserNotifier, NullUserNotifier>();

        // 存储：驱动器（按 Name 解析，便于后续接入 MinIO 等引擎）+ 默认门面（唯一生成存储键的位置）
        services.AddSingleton<IFileStoreDriver, FileSystemStoreDriver>();
        services.AddSingleton<IFileStore>(provider =>
        {
            //  Findx:Storage:Default 指定默认驱动器名称（未配置时落本地目录），驱动器按 IServiceNameAware.Name 匹配
            var defaultName = provider.GetService<IConfiguration>()?.GetValue<string>("Findx:Storage:Default") ?? nameof(FileStorageType.Folder);
            var driver = DefaultFileStore.SelectDriver(provider.GetServices<IFileStoreDriver>(), defaultName);

            if (driver == null)
                throw new InvalidOperationException("未注册任何文件存储驱动器，请注册 IFileStoreDriver 实现后再使用 IFileStore");

            return new DefaultFileStore(driver);
        });

        // 线程取消通知
        services.AddSingleton<ICancellationTokenProvider, NullCancellationTokenProvider>();

        // 默认跟踪标识提供程序
        services.Configure<CorrelationIdOptions>(configuration.GetSection("Findx:CorrelationId"));
        services.AddSingleton<ICorrelationIdProvider, DefaultCorrelationIdProvider>();
        
        // 应用上下文
        services.AddSingleton<IApplicationContext, ApplicationContext>();

        // 有序Guid
        services.Configure<SequentialGuidOptions>(configuration.GetSection("Findx:SequentialGuid"));
        services.AddSingleton<IGuidGenerator, SequentialGuidGenerator>();

        // 主键生成器
        services.AddSingleton<IKeyGenerator<long>, SnowflakeKeyGenerator>();
        services.AddSingleton<IKeyGenerator<Guid>, GuidKeyGenerator>();

        // 功能权限
        services.AddScoped<IFunctionAuthorization, FunctionAuthorization>();

        // 审计配置
        services.Configure<AuditingOptions>(configuration.GetSection("Findx:Auditing"));
        services.AddScoped<IApplicationEventHandler<AuditEntityEvent>, AuditEntityEventHandler>();
        services.AddSingleton<IAuditEntityReport, DefaultAuditEntityReport>();

        // 规则引擎工厂
        services.AddSingleton<IRulesEngineFactory, RulesEngineFactory>();
        
        // IP地理服务
        services.AddSingleton<IIpGeolocation, NullIpGeolocation>();
            
        return services;
    }

    /// <summary>
    ///     启用模块
    /// </summary>
    /// <param name="provider"></param>
    public override void UseModule(IServiceProvider provider)
    {
        ServiceLocator.SetApplicationServiceProvider(provider);
        base.UseModule(provider);
    }
}