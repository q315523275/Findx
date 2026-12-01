using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Security;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     功能唯一键构建，保证 store、鉴权、角色缓存使用同一口径
/// </summary>
public static class FunctionKeyBuilder
{
    /// <summary>
    ///     生成稳定键
    /// </summary>
    /// <param name="function"></param>
    /// <returns></returns>
    public static string Build(IFunction function)
    {
        return Findx.Security.FunctionKeyBuilder.Build(function);
    }

    /// <summary>
    ///     生成稳定键（sys_functions 实体重载）
    /// </summary>
    /// <param name="function"></param>
    /// <returns></returns>
    public static string Build(SysFunctionInfo function)
    {
        return function == null
            ? string.Empty
            : Findx.Security.FunctionKeyBuilder.Build(function.Area, function.Controller, function.Action, function.HttpMethod, function.IsController);
    }
}
