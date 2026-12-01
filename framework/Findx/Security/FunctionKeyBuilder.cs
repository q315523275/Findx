using System;

namespace Findx.Security;

/// <summary>
///     功能唯一键构建：控制器级 C|area|controller；方法级 A|area|controller|action|method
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
        return function == null
            ? string.Empty
            : Build(function.Area, function.Controller, function.Action, function.HttpMethod, function.IsController);
    }

    /// <summary>
    ///     按功能字段生成稳定键
    /// </summary>
    /// <param name="areaValue"></param>
    /// <param name="controllerValue"></param>
    /// <param name="actionValue"></param>
    /// <param name="httpMethod"></param>
    /// <param name="isController"></param>
    /// <returns></returns>
    public static string Build(string areaValue, string controllerValue, string actionValue, string httpMethod, bool isController)
    {
        var area = areaValue?.Trim().ToLowerInvariant() ?? string.Empty;
        var controller = controllerValue?.Trim().ToLowerInvariant() ?? string.Empty;
        if (isController)
            return $"C|{area}|{controller}";

        var action = actionValue?.Trim().ToLowerInvariant() ?? string.Empty;
        var method = httpMethod?.Trim().ToUpperInvariant() ?? string.Empty;
        return $"A|{area}|{controller}|{action}|{method}";
    }
}
