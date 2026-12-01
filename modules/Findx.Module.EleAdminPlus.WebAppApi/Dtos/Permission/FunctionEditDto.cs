using System.ComponentModel.DataAnnotations;
using Findx.Security;

namespace Findx.Module.EleAdminPlus.WebAppApi.Dtos.Permission;

/// <summary>
///     更新接口功能权限入参
/// </summary>
public partial class FunctionEditDto
{
    /// <summary>
    ///     功能 Id
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    ///     访问类型
    /// </summary>
    public FunctionAccessType AccessType { get; set; }

    /// <summary>
    ///     限定角色编码，逗号分隔
    /// </summary>
    [StringLength(1000)]
    public string Roles { get; set; }

    /// <summary>
    ///     限定权限标识，逗号或分号分隔
    /// </summary>
    [StringLength(1000)]
    public string Authority { get; set; }

    /// <summary>
    ///     是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    ///     是否锁定
    /// </summary>
    public bool IsLocked { get; set; }
}
