using System.Security.Claims;
using System.Security.Principal;
using Findx.Common;
using Findx.Extensions;

namespace Findx.Security;

/// <summary>
///     身份标识 - 扩展
/// </summary>
public static class ClaimsIdentityExtensions
{
    /// <summary>
    ///     获取指定类型的Claim
    /// </summary>
    /// <param name="identity"></param>
    /// <param name="type"></param>
    /// <returns></returns>
    public static Claim GetClaimFirstOrDefault(this IIdentity identity, string type)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(type);
    }

    /// <summary>
    ///     获取指定类型的Claim值
    /// </summary>
    /// <param name="identity"></param>
    /// <param name="type"></param>
    /// <returns></returns>
    public static string GetClaimValueFirstOrDefault(this IIdentity identity, string type)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(type)?.Value;
    }

    /// <summary>
    ///     获取指定类型的所有Claim值
    /// </summary>
    /// <param name="identity"></param>
    /// <param name="type"></param>
    /// <returns></returns>
    public static IEnumerable<Claim> GetClaims(this IIdentity identity, string type)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? Array.Empty<Claim>()
            : claimsIdentity.Claims.Where(m => m.Type == type);
    }

    /// <summary>
    ///     获取指定类型的所有Claim值
    /// </summary>
    /// <param name="identity"></param>
    /// <param name="type"></param>
    /// <returns></returns>
    public static IEnumerable<string> GetClaimValues(this IIdentity identity, string type)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.Claims.Where(m => m.Type == type).Select(m => m.Value);
    }


    /// <summary>
    ///     获取用户ID
    /// </summary>
    /// <param name="identity"></param>
    public static T GetUserId<T>(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        if (identity is not ClaimsIdentity claimsIdentity) return default;
        var value = claimsIdentity.FindFirst(ClaimTypes.UserId)?.Value;
        return value == null ? default : value.CastTo<T>();
    }

    /// <summary>
    ///     获取用户ID
    /// </summary>
    public static string GetUserId(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(ClaimTypes.UserId)?.Value;
    }

    /// <summary>
    ///     获取用户名
    /// </summary>
    public static string GetUserName(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(ClaimTypes.UserName)?.Value;
    }

    /// <summary>
    ///     获取Email
    /// </summary>
    public static string GetEmail(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(ClaimTypes.Email)?.Value;
    }

    /// <summary>
    ///     获取昵称
    /// </summary>
    public static string GetNickname(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(ClaimTypes.Nickname)?.Value;
    }

    /// <summary>
    ///     获取租户Id
    /// </summary>
    public static string GetTenantId(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(ClaimTypes.TenantId)?.Value;
    }
    
    /// <summary>
    ///     获取租户Id
    /// </summary>
    public static T GetTenantId<T>(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        if (identity is not ClaimsIdentity claimsIdentity) return default;
        var value = claimsIdentity.FindFirst(ClaimTypes.TenantId)?.Value;
        return value == null ? default : value.CastTo<T>();
    }
    
    /// <summary>
    ///     获取机构Id
    /// </summary>
    public static string GetOrgId(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(ClaimTypes.OrgId)?.Value;
    }
    
    /// <summary>
    ///     获取机构Id
    /// </summary>
    public static T GetOrgId<T>(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        if (identity is not ClaimsIdentity claimsIdentity) return default;
        var value = claimsIdentity.FindFirst(ClaimTypes.OrgId)?.Value;
        return value == null ? default : value.CastTo<T>();
    }
    
    /// <summary>
    ///     获取机构名称
    /// </summary>
    public static string GetOrgName(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        return identity is not ClaimsIdentity claimsIdentity ? null : claimsIdentity.FindFirst(ClaimTypes.OrgName)?.Value;
    }

    /// <summary>
    ///     移除指定类型的声明
    /// </summary>
    public static void RemoveClaim(this IIdentity identity, string claimType)
    {
        Check.NotNull(identity, nameof(identity));
        if (identity is not ClaimsIdentity claimsIdentity) return;
        var claim = claimsIdentity.FindFirst(claimType);
        if (claim == null) return;
        claimsIdentity.RemoveClaim(claim);
    }

    /// <summary>
    ///     分隔符
    /// </summary>
    private static readonly char[] Separator = [','];

    /// <summary>
    ///     角色解析缓存：同一请求内多个授权点会重复取角色，按 ClaimsIdentity 实例缓存，避免重复遍历与 Split
    ///     <para>ClaimsIdentity 生命周期结束后由弱引用表自动回收；运行期增删角色 claim 后如需立即生效需自行清理缓存</para>
    /// </summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ClaimsIdentity, List<string>> RolesCache = new();

    /// <summary>
    ///     获取所有角色
    /// </summary>
    public static List<string> GetRoles(this IIdentity identity)
    {
        Check.NotNull(identity, nameof(identity));
        if (identity is not ClaimsIdentity claimsIdentity) return [];
        
        //  ASP.NET 认证中间件会把自定义角色键归一为 System.Security.Claims.ClaimTypes.Role，
        //  因此两种键都要读，避免宿主配置不同导致角色丢失
        return RolesCache.GetValue(claimsIdentity, static ci =>
        {
            var claimTypes = ClaimTypes.Role == System.Security.Claims.ClaimTypes.Role ? new[] { ClaimTypes.Role } : new[] { ClaimTypes.Role, System.Security.Claims.ClaimTypes.Role };
            return claimTypes.SelectMany(ci.FindAll)
                             .SelectMany(m => m.Value.Split(Separator, StringSplitOptions.RemoveEmptyEntries))
                             .Distinct(StringComparer.Ordinal)
                             .ToList();
        });
    }
}