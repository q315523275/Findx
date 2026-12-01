using Findx.Data;

namespace Findx.Module.EleAdminPlus.WebAppApi.Dtos.Permission;

/// <summary>
///     分页查询接口功能权限入参
/// </summary>
public partial class FunctionPageQueryDto : IPager
{
    /// <summary>
    ///     页码
    /// </summary>
    public int PageNo { get; set; }

    /// <summary>
    ///     每页数量
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    ///     功能唯一键
    /// </summary>
    public string FunctionKey { get; set; }

    /// <summary>
    ///     功能名称
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    ///     区域
    /// </summary>
    public string Area { get; set; }

    /// <summary>
    ///     控制器
    /// </summary>
    public string Controller { get; set; }

    /// <summary>
    ///     访问类型
    /// </summary>
    public int? AccessType { get; set; }

    /// <summary>
    ///     是否启用
    /// </summary>
    public bool? IsEnabled { get; set; }
}
