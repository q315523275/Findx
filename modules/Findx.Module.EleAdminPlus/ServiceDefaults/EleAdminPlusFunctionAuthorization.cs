using System.Security.Claims;
using System.Security.Principal;
using Findx.Security;
using Microsoft.Extensions.Configuration;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     数据库版接口授权：功能角色由 FunctionRoleMappingService 预先反算并缓存，
///     请求期只做“当前用户角色编码”和“功能允许角色编码”的内存比对，不再查菜单/角色表。
///     超管角色直接放行。
/// </summary>
public class EleAdminPlusFunctionAuthorization : FunctionAuthorizationBase
{
    private readonly FunctionRoleMappingService _mappingService;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="configuration"></param>
    /// <param name="mappingService"></param>
    public EleAdminPlusFunctionAuthorization(IConfiguration configuration, FunctionRoleMappingService mappingService) : base(configuration)
    {
        _mappingService = mappingService;
    }

    /// <summary>
    ///     权限检查核心：匿名/登录直接走基类语义，其余类型统一按缓存角色编码比对
    /// </summary>
    /// <param name="function"></param>
    /// <param name="principal"></param>
    /// <returns></returns>
    protected override AuthorizationStatus AuthorizeCore(IFunction function, IPrincipal principal)
    {
        if (function == null) return AuthorizationStatus.NoFound;
        if (function.IsLocked) return AuthorizationStatus.Locked;
        if (function.AccessType == FunctionAccessType.Anonymous) return AuthorizationStatus.Ok;
        if (principal?.Identity?.IsAuthenticated != true) return AuthorizationStatus.Unauthorized;
        if (function.AccessType == FunctionAccessType.Login) return AuthorizationStatus.Ok;

        //  只有角色/权限资源类功能需要角色集合；未知类型按无功能处理
        if (function.AccessType is not (FunctionAccessType.RoleLimit or FunctionAccessType.AuthorityLimit or FunctionAccessType.RoleAuthorityLimit))
            return AuthorizationStatus.NoFound;
        
        //  获取角色编码
        var roles = GetRoles(principal);
        if (roles.Count == 0) return AuthorizationStatus.Forbidden;
        
        //  超管直通，避免菜单权限未配置时把平台运维锁死
        if (IsSuperRole(roles)) return AuthorizationStatus.Ok;
        
        //  获取租户ID
        var tenantId = GetTenantId(principal);
        
        var requiredRoleCodes = _mappingService.GetRoleCodes(function.FunctionKey, tenantId);
        if (requiredRoleCodes.Length == 0) return AuthorizationStatus.Forbidden;

        foreach (var role in roles)
        {
            foreach (var requiredRoleCode in requiredRoleCodes)
            {
                if (string.Equals(role, requiredRoleCode, StringComparison.OrdinalIgnoreCase))
                    return AuthorizationStatus.Ok;
            }
        }

        return AuthorizationStatus.Forbidden;
    }

    /// <summary>
    ///     判断超管角色：统一按角色编码比较
    /// </summary>
    /// <param name="roles"></param>
    /// <returns></returns>
    private bool IsSuperRole(List<string> roles)
    {
        return roles.Any(x => string.Equals(x, SuperRoleName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     读取租户声明
    /// </summary>
    /// <param name="principal"></param>
    /// <returns></returns>
    private static long GetTenantId(IPrincipal principal)
    {
        return principal.Identity is not ClaimsIdentity identity ? 0 : identity.GetTenantId<long>();
    }

    /// <summary>
    ///     读取角色编码
    /// </summary>
    /// <param name="principal"></param>
    /// <returns></returns>
    private static List<string> GetRoles(IPrincipal principal)
    {
        return principal.Identity is not ClaimsIdentity identity ? [] : identity.GetRoles();
    }
}
