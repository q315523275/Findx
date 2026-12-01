using Microsoft.AspNetCore.Authorization;

namespace Findx.AspNetCore.Mvc;

/// <summary>
///     预授权属性,继承AuthorizeAttribute
/// </summary>
public class PreAuthorizeAttribute : AuthorizeAttribute
{
    /// <summary>
    ///     初始化一个<see cref="PreAuthorizeAttribute"/>类型的实例
    /// </summary>
    public PreAuthorizeAttribute()
    {
        Policy ??= PreAuthorize.Policy;
    }
    
    /// <summary>
    ///     初始化一个<see cref="PreAuthorizeAttribute"/>类型的实例
    /// </summary>
    /// <param name="policy"></param>
    public PreAuthorizeAttribute(string policy)
    {
        Policy = policy ?? PreAuthorize.Policy;
    }
    
    /// <summary>
    ///     权限资源
    /// </summary>
    public string Authority { set; get; }
}

/// <summary>
///     预授权属性
/// </summary>
public static class PreAuthorize
{
    /// <summary>
    ///     授权策略名称
    /// </summary>
    public const string Policy = "FindxPolicy";
}