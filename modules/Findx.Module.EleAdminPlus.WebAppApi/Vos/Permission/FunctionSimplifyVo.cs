using Findx.Security;

namespace Findx.Module.EleAdminPlus.WebAppApi.Vos.Permission;

/// <summary>
///     接口功能权限列表项
/// </summary>
public partial class FunctionSimplifyVo
{
    /// <summary>
    ///     功能 Id
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    ///     功能唯一键
    /// </summary>
    public string FunctionKey { get; set; }

    /// <summary>
    ///     功能名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     显示名称
    /// </summary>
    public string DisplayName { get; set; }

    /// <summary>
    ///     区域
    /// </summary>
    public string Area { get; set; }

    /// <summary>
    ///     控制器
    /// </summary>
    public string Controller { get; set; }

    /// <summary>
    ///     Action
    /// </summary>
    public string Action { get; set; }

    /// <summary>
    ///     HTTP 方法
    /// </summary>
    public string HttpMethod { get; set; }

    /// <summary>
    ///     路由模板
    /// </summary>
    public string RouteTemplate { get; set; }

    /// <summary>
    ///     是否控制器级功能
    /// </summary>
    public bool IsController { get; set; }

    /// <summary>
    ///     访问类型
    /// </summary>
    public FunctionAccessType AccessType { get; set; }

    /// <summary>
    ///     访问类型名称
    /// </summary>
    public string AccessTypeName { get; set; }

    /// <summary>
    ///     限定角色编码
    /// </summary>
    public string Roles { get; set; }

    /// <summary>
    ///     限定权限标识
    /// </summary>
    public string Authority { get; set; }

    /// <summary>
    ///     是否启用操作审计
    /// </summary>
    public bool AuditOperationEnabled { get; set; }

    /// <summary>
    ///     是否锁定
    /// </summary>
    public bool IsLocked { get; set; }

    /// <summary>
    ///     是否启用
    /// </summary>
    public bool IsEnabled { get; set; }
}
