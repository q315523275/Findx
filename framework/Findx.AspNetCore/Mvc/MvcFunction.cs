using Findx.Security;

namespace Findx.AspNetCore.Mvc;

/// <summary>
///     功能信息
/// </summary>
public class MvcFunction : FunctionBase
{
    private string _functionKey;

    /// <summary>
    ///     获取 功能唯一键；首次访问时生成并缓存，之后只读
    /// </summary>
    public string FunctionKey => _functionKey ??= FunctionKeyBuilder.Build(this);

    /// <summary>
    ///     获取或设置 显示名称
    /// </summary>
    public string DisplayName { get; set; }

    /// <summary>
    ///     获取或设置 路由访问模版
    /// </summary>
    public string RouteTemplate { get; set; }
}