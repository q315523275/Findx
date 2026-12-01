using Findx.Data;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     功能角色缓存服务：
///     启动/刷新时把 sys_functions 的 Roles、Authority 反算成“租户 + 角色编码”映射，
///     结果只放内存缓存；鉴权只读快照，不再每个请求查菜单，也不写库。
/// </summary>
public sealed class FunctionRoleMappingService
{
    private static readonly string[] EmptyRoleCodes = [];

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<FunctionRoleMappingService> _logger;

    private volatile Snapshot _snapshot = Snapshot.Empty;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="scopeFactory"></param>
    /// <param name="logger"></param>
    public FunctionRoleMappingService(IServiceScopeFactory scopeFactory, ILogger<FunctionRoleMappingService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>
    ///     当前快照版本
    /// </summary>
    public long Version => _snapshot.Version;

    /// <summary>
    ///     当前快照生成时间
    /// </summary>
    public DateTimeOffset GeneratedTime => _snapshot.GeneratedTime;

    /// <summary>
    ///     当前快照行，供分布式资源接口返回
    /// </summary>
    public IReadOnlyList<FunctionRoleRow> Rows => _snapshot.Rows;

    /// <summary>
    ///     查询接口在指定租户下允许的角色编码；找不到租户专属映射时回退全局(0)映射
    /// </summary>
    public string[] GetRoleCodes(string functionKey, long tenantId)
    {
        if (string.IsNullOrWhiteSpace(functionKey)) return EmptyRoleCodes;

        if (_snapshot.RoleCodes.TryGetValue(BuildCacheKey(tenantId, functionKey), out var roleCodes))
            return roleCodes;

        if (tenantId != 0 && _snapshot.RoleCodes.TryGetValue(BuildCacheKey(0, functionKey), out roleCodes))
            return roleCodes;

        return EmptyRoleCodes;
    }

    /// <summary>
    ///     全量反算并替换内存缓存；启动同步后和手动刷新时调用
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<FunctionRoleRefreshResult> RebuildAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        
        var functionRepo = scope.ServiceProvider.GetRequiredService<IRepository<SysFunctionInfo, long>>();
        var menuRepo = scope.ServiceProvider.GetRequiredService<IRepository<SysMenuInfo, long>>();
        var roleMenuRepo = scope.ServiceProvider.GetRequiredService<IRepository<SysRoleMenuInfo, long>>();
        var roleRepo = scope.ServiceProvider.GetRequiredService<IRepository<SysRoleInfo, long>>();

        var functions = await functionRepo.SelectAsync(x => x.IsEnabled, cancellationToken: cancellationToken);
        var menus = await menuRepo.SelectAsync(x => !x.IsDeleted, cancellationToken: cancellationToken);
        var roleMenus = await roleMenuRepo.SelectAsync(cancellationToken: cancellationToken);
        var roles = await roleRepo.SelectAsync(cancellationToken: cancellationToken);

        var menuById = menus.Where(x => x.Id > 0).ToDictionary(x => x.Id, x => x);
        var roleById = roles.Where(x => x.Id > 0).ToDictionary(x => x.Id, x => x);

        //  角色编码只在所属租户内匹配；角色编码相同但租户不同的编码不会混用
        var roleCodeMap = new Dictionary<long, Dictionary<string, List<string>>>();
        foreach (var role in roles)
        {
            if (string.IsNullOrWhiteSpace(role.Code)) continue;

            var tenantId = role.TenantId ?? 0;
            if (!roleCodeMap.TryGetValue(tenantId, out var codeMap))
            {
                codeMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                roleCodeMap[tenantId] = codeMap;
            }

            AddRole(codeMap, role.Code, role.Code);
        }

        //  Authority -> 角色编码：以 sys_role_menus 的实际租户为准
        var authorityRoleMap = new Dictionary<long, Dictionary<string, List<string>>>();
        foreach (var roleMenu in roleMenus)
        {
            var role = roleById.GetValueOrDefault(roleMenu.RoleId);
            var menu = menuById.GetValueOrDefault(roleMenu.MenuId);
            //  Authority 从菜单/按钮读取（目录不录入权限），且是单个权限标识，不再按分隔符拆分
            if (role == null || menu == null || string.IsNullOrWhiteSpace(menu.Authority) || string.IsNullOrWhiteSpace(role.Code)) continue;

            var tenantId = roleMenu.TenantId.GetValueOrDefault() != 0 ? roleMenu.TenantId.Value : role.TenantId ?? 0;
            if (!authorityRoleMap.TryGetValue(tenantId, out var authorityMap))
            {
                authorityMap = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                authorityRoleMap[tenantId] = authorityMap;
            }

            AddRole(authorityMap, menu.Authority.Trim(), role.Code);
        }

        var snapshotRoleCodes = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var snapshotRows = new List<FunctionRoleRow>();
        var mappedFunctionCount = 0;

        foreach (var function in functions)
        {
            var functionKey = FunctionKeyBuilder.Build(function);
            if (string.IsNullOrWhiteSpace(functionKey)) continue;

            var roleSets = ResolveRoleSets(function, roleCodeMap, authorityRoleMap);
            if (roleSets.Count == 0) continue;

            mappedFunctionCount++;
            foreach (var (tenantId, roleCodes) in roleSets)
            {
                if (roleCodes.Count == 0) continue;

                var orderedRoleCodes = roleCodes.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
                snapshotRoleCodes[BuildCacheKey(tenantId, functionKey)] = orderedRoleCodes;
                foreach (var roleCode in orderedRoleCodes)
                {
                    snapshotRows.Add(new FunctionRoleRow
                    {
                        FunctionKey = functionKey,
                        TenantId = tenantId,
                        RoleCode = roleCode
                    });
                }
            }
        }

        var generatedTime = DateTimeOffset.UtcNow;
        var version = generatedTime.Ticks;
        _snapshot = new Snapshot
        {
            Version = version,
            GeneratedTime = generatedTime,
            RoleCodes = snapshotRoleCodes,
            Rows = snapshotRows
        };

        _logger.LogInformation("功能角色缓存重建完成：功能 {MappedFunctions} 个，映射行 {Rows} 行，版本 {Version}", mappedFunctionCount, snapshotRows.Count, version);

        return new FunctionRoleRefreshResult
        {
            Version = version,
            GeneratedTime = generatedTime,
            MappedFunctionCount = mappedFunctionCount,
            RowCount = snapshotRows.Count
        };
    }

    /// <summary>
    ///     按 AccessType 反算角色编码集合；RoleAuthorityLimit 取角色与权限资源的交集
    /// </summary>
    /// <param name="function"></param>
    /// <param name="roleCodeMap"></param>
    /// <param name="authorityRoleMap"></param>
    /// <returns></returns>
    private static Dictionary<long, HashSet<string>> ResolveRoleSets(SysFunctionInfo function, Dictionary<long, Dictionary<string, List<string>>> roleCodeMap, Dictionary<long, Dictionary<string, List<string>>> authorityRoleMap)
    {
        var roleSets = ResolveByRoleCodes(function.Roles, roleCodeMap);
        var authoritySets = ResolveByAuthorities(function.Authority, authorityRoleMap);

        switch (function.AccessType)
        {
            case FunctionAccessType.RoleLimit:
                return roleSets;

            case FunctionAccessType.AuthorityLimit:
                return authoritySets;

            case FunctionAccessType.RoleAuthorityLimit:
            {
                //  基类语义是“角色限制 AND 权限资源限制”，缓存计算时直接取交集
                var intersection = new Dictionary<long, HashSet<string>>();
                foreach (var (tenantId, roleCodes) in roleSets)
                {
                    if (!authoritySets.TryGetValue(tenantId, out var authorityRoleCodes)) continue;
                    var both = roleCodes.Where(x => authorityRoleCodes.Contains(x, StringComparer.OrdinalIgnoreCase)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (both.Count > 0) intersection[tenantId] = both;
                }

                return intersection;
            }

            default:
                return [];
        }
    }

    private static Dictionary<long, HashSet<string>> ResolveByRoleCodes(string roleCodes, Dictionary<long, Dictionary<string, List<string>>> roleCodeMap)
    {
        var result = new Dictionary<long, HashSet<string>>();
        foreach (var roleCode in SplitList(roleCodes))
        {
            foreach (var (tenantId, codeMap) in roleCodeMap)
            {
                if (!codeMap.TryGetValue(roleCode, out var mappedCodes)) continue;
                if (!result.TryGetValue(tenantId, out var set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    result[tenantId] = set;
                }

                foreach (var mappedCode in mappedCodes) set.Add(mappedCode);
            }
        }

        return result;
    }

    private static Dictionary<long, HashSet<string>> ResolveByAuthorities(string authorities, Dictionary<long, Dictionary<string, List<string>>> authorityRoleMap)
    {
        var result = new Dictionary<long, HashSet<string>>();
        foreach (var authority in SplitList(authorities))
        {
            foreach (var (tenantId, authorityMap) in authorityRoleMap)
            {
                if (!authorityMap.TryGetValue(authority, out var roleCodes)) continue;
                if (!result.TryGetValue(tenantId, out var set))
                {
                    set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    result[tenantId] = set;
                }

                foreach (var roleCode in roleCodes) set.Add(roleCode);
            }
        }

        return result;
    }

    private static void AddRole(Dictionary<string, List<string>> map, string key, string roleCode)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(roleCode)) return;
        if (!map.TryGetValue(key, out var roleCodes))
        {
            roleCodes = [];
            map[key] = roleCodes;
        }

        if (roleCodes.Any(x => string.Equals(x, roleCode, StringComparison.OrdinalIgnoreCase))) return;
        roleCodes.Add(roleCode);
    }

    private static IEnumerable<string> SplitList(string value)
    {
        return (value ?? string.Empty)
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string BuildCacheKey(long tenantId, string functionKey)
    {
        return $"{tenantId}|{functionKey}";
    }

    private sealed class Snapshot
    {
        public static readonly Snapshot Empty = new()
        {
            Version = 0,
            GeneratedTime = DateTimeOffset.MinValue,
            RoleCodes = new Dictionary<string, string[]>(StringComparer.Ordinal),
            Rows = []
        };

        public long Version { get; init; }
        public DateTimeOffset GeneratedTime { get; init; }
        public Dictionary<string, string[]> RoleCodes { get; init; }
        public List<FunctionRoleRow> Rows { get; init; }
    }
}

/// <summary>
///     一行功能-租户-角色编码映射
/// </summary>
public sealed class FunctionRoleRow
{
    /// <summary>
    ///     功能唯一键
    /// </summary>
    public string FunctionKey { get; init; }

    /// <summary>
    ///     租户 Id
    /// </summary>
    public long TenantId { get; init; }

    /// <summary>
    ///     角色编码
    /// </summary>
    public string RoleCode { get; init; }
}

/// <summary>
///     缓存刷新结果
/// </summary>
public sealed class FunctionRoleRefreshResult
{
    /// <summary>
    ///     快照版本
    /// </summary>
    public long Version { get; init; }

    /// <summary>
    ///     快照生成时间
    /// </summary>
    public DateTimeOffset GeneratedTime { get; init; }

    /// <summary>
    ///     有映射的功能数
    /// </summary>
    public int MappedFunctionCount { get; init; }

    /// <summary>
    ///     映射行数
    /// </summary>
    public int RowCount { get; init; }
}
