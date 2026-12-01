using Findx.Data;
using Findx.Security;
using FreeSql.DataAnnotations;

namespace Findx.Module.EleAdminPlus.Shared.Models;

/// <summary>
///     接口功能权限元数据（与 sys_menus 同库，供数据库级接口授权使用）
/// </summary>
[Table(Name = "sys_functions")]
[Index("uk_sys_function_key", "FunctionKey", true)]
[EntityExtension(DataSource = "system")]
public class SysFunctionInfo : EntityBase<long>
{
    /// <summary>
    ///     功能唯一键（区域+控制器+Action+HttpMethod）
    /// </summary>
    [Column(StringLength = 400)]
    public string FunctionKey { get; set; }

    /// <summary>
    ///     功能名称
    /// </summary>
    [Column(StringLength = 500)]
    public string Name { get; set; }

    /// <summary>
    ///     显示名称
    /// </summary>
    [Column(StringLength = 500)]
    public string DisplayName { get; set; }

    /// <summary>
    ///     区域
    /// </summary>
    [Column(StringLength = 200)]
    public string Area { get; set; }

    /// <summary>
    ///     控制器
    /// </summary>
    [Column(StringLength = 200)]
    public string Controller { get; set; }

    /// <summary>
    ///     Action
    /// </summary>
    [Column(StringLength = 200)]
    public string Action { get; set; }

    /// <summary>
    ///     HTTP 方法
    /// </summary>
    [Column(StringLength = 20)]
    public string HttpMethod { get; set; }

    /// <summary>
    ///     路由模板
    /// </summary>
    [Column(StringLength = 500)]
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
    ///     限定角色（逗号分隔，兼容角色编码/名称）
    /// </summary>
    [Column(StringLength = 1000)]
    public string Roles { get; set; }

    /// <summary>
    ///     限定权限资源（逗号或分号分隔）
    /// </summary>
    [Column(StringLength = 1000)]
    public string Authority { get; set; }

    /// <summary>
    ///     是否启用操作审计
    /// </summary>
    public bool AuditOperationEnabled { get; set; }

    /// <summary>
    ///     是否锁定（锁定后任何用户不可访问）
    /// </summary>
    public bool IsLocked { get; set; }

    /// <summary>
    ///     是否启用（禁用后接口按无功能信息处理，即拒绝）
    /// </summary>
    public bool IsEnabled { get; set; } = true;
}
