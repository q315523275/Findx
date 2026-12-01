using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.NewId;
using Findx.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     数据库版 MvcFunctionStore：
///     启动时把代码扫描出的功能与 sys_functions 合并，运行时从数据库读取，
///     后台修改 AccessType/Roles/Authority/IsEnabled/IsLocked 后无需改代码即可生效。
/// </summary>
public class EleAdminPlusMvcFunctionStore : IFunctionStore<MvcFunction>
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IKeyGenerator<long> _keyGenerator;
    private readonly ILogger<EleAdminPlusMvcFunctionStore> _logger;
    private readonly FunctionRoleMappingService _mappingService;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="scopeFactory"></param>
    /// <param name="keyGenerator"></param>
    /// <param name="logger"></param>
    /// <param name="mappingService"></param>
    public EleAdminPlusMvcFunctionStore(IServiceScopeFactory scopeFactory, IKeyGenerator<long> keyGenerator, ILogger<EleAdminPlusMvcFunctionStore> logger, FunctionRoleMappingService mappingService)
    {
        _scopeFactory = scopeFactory;
        _keyGenerator = keyGenerator;
        _logger = logger;
        _mappingService = mappingService;
    }

    /// <summary>
    ///     同步功能信息至 sys_functions
    /// </summary>
    /// <param name="functions"></param>
    /// <param name="cancellationToken"></param>
    public async Task SyncToDatabaseAsync(List<MvcFunction> functions, CancellationToken cancellationToken = default)
    {
        if (functions == null || functions.Count == 0) return;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRepository<SysFunctionInfo, long>>();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();

        await using var uow = await uowManager.GetEntityUnitOfWorkAsync<SysFunctionInfo>(true, true, cancellationToken);
        repo.WithUnitOfWork(uow);

        try
        {
            var existing = await repo.SelectAsync(cancellationToken: cancellationToken);
            var map = new Dictionary<string, SysFunctionInfo>(StringComparer.Ordinal);
            var toDeleteIds = new List<long>();

            //  业务唯一键是 FunctionKey：保留第一行，历史重复行直接物理删除
            foreach (var row in existing)
            {
                if (string.IsNullOrWhiteSpace(row.FunctionKey) || !map.TryAdd(row.FunctionKey, row))
                    toDeleteIds.Add(row.Id);
            }

            var toInsert = new List<SysFunctionInfo>();
            var toUpdate = new List<SysFunctionInfo>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var function in functions.Where(x => x != null))
            {
                var key = function.FunctionKey;
                if (string.IsNullOrWhiteSpace(key) || !seen.Add(key)) continue;

                if (!map.TryGetValue(key, out var row))
                {
                    row = new SysFunctionInfo
                    {
                        Id = _keyGenerator.Create(),
                        FunctionKey = key,
                        Name = function.Name,
                        DisplayName = function.DisplayName,
                        Area = function.Area,
                        Controller = function.Controller,
                        Action = function.Action,
                        HttpMethod = function.HttpMethod,
                        RouteTemplate = function.RouteTemplate,
                        IsController = function.IsController,
                        AccessType = function.AccessType,
                        Roles = function.Roles,
                        Authority = function.Authority,
                        AuditOperationEnabled = function.AuditOperationEnabled,
                        IsEnabled = true
                    };
                    toInsert.Add(row);
                    map[key] = row;
                    continue;
                }

                if (ApplyCodeFields(row, function)) toUpdate.Add(row);
            }

            //  代码中已不存在的功能直接物理删除，后台维护的 AccessType/Roles/Authority 等字段不受影响
            foreach (var row in map.Values.Where(x => !seen.Contains(x.FunctionKey)))
                toDeleteIds.Add(row.Id);

            if (toInsert.Count > 0)
                await repo.InsertAsync(toInsert, cancellationToken);
            if (toUpdate.Count > 0)
                await repo.UpdateAsync(toUpdate.Distinct().ToList(), cancellationToken: cancellationToken);
            if (toDeleteIds.Count > 0)
                await repo.DeleteAsync(x => toDeleteIds.Contains(x.Id), cancellationToken);

            await uow.CommitAsync(cancellationToken);
            _logger.LogInformation("平台功能权限同步完成：新增 {Inserted}，更新 {Updated}，删除 {Deleted}", toInsert.Count, toUpdate.Count, toDeleteIds.Count);
        }
        catch
        {
            await uow.RollbackAsync(cancellationToken);
            throw;
        }


        //  sys_functions 变更后立即反算角色映射，保证鉴权快照与最新功能配置一致
        await _mappingService.RebuildAsync(cancellationToken);
    }

    /// <summary>
    ///     从 sys_functions 读取功能信息
    /// </summary>
    public async Task<List<MvcFunction>> QueryFromDatabaseAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var repo = scope.ServiceProvider.GetRequiredService<IRepository<SysFunctionInfo, long>>();
        var rows = await repo.SelectAsync(x => x.IsEnabled, cancellationToken: cancellationToken);
        return rows.Select(ToMvcFunction).ToList();
    }

    /// <summary>
    ///     代码扫描字段覆盖到数据库行；后台维护的 AccessType/Roles/Authority/IsEnabled/IsLocked 不覆盖
    /// </summary>
    private static bool ApplyCodeFields(SysFunctionInfo row, MvcFunction function)
    {
        var changed = false;

        //  显式逐项比较，避免反射；只更新代码扫描可确定的字段
        if (row.Name != function.Name) { row.Name = function.Name; changed = true; }
        if (row.DisplayName != function.DisplayName) { row.DisplayName = function.DisplayName; changed = true; }
        if (row.Area != function.Area) { row.Area = function.Area; changed = true; }
        if (row.Controller != function.Controller) { row.Controller = function.Controller; changed = true; }
        if (row.Action != function.Action) { row.Action = function.Action; changed = true; }
        if (row.HttpMethod != function.HttpMethod) { row.HttpMethod = function.HttpMethod; changed = true; }
        if (row.RouteTemplate != function.RouteTemplate) { row.RouteTemplate = function.RouteTemplate; changed = true; }
        if (row.IsController != function.IsController) { row.IsController = function.IsController; changed = true; }

        return changed;
    }

    private static MvcFunction ToMvcFunction(SysFunctionInfo row)
    {
        return new MvcFunction
        {
            Id = row.Id,
            Name = row.Name,
            DisplayName = row.DisplayName,
            Area = row.Area,
            Controller = row.Controller,
            Action = row.Action,
            HttpMethod = row.HttpMethod,
            RouteTemplate = row.RouteTemplate,
            IsController = row.IsController,
            AccessType = row.AccessType,
            Roles = row.Roles,
            Authority = row.Authority,
            AuditOperationEnabled = row.AuditOperationEnabled,
            IsLocked = row.IsLocked
        };
    }
}
