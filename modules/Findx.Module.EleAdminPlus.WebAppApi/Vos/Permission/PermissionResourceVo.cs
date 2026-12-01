namespace Findx.Module.EleAdminPlus.WebAppApi.Vos.Permission;

/// <summary>
///     功能角色资源快照，供分布式节点拉取
/// </summary>
public class PermissionResourceVo
{
    /// <summary>
    ///     快照版本
    /// </summary>
    public long Version { get; set; }

    /// <summary>
    ///     快照生成时间
    /// </summary>
    public DateTimeOffset GeneratedTime { get; set; }

    /// <summary>
    ///     映射行数
    /// </summary>
    public int Count { get; set; }

    /// <summary>
    ///     映射明细
    /// </summary>
    public List<PermissionResourceItemVo> Rows { get; set; } = [];
}

/// <summary>
///     一行功能-租户-角色编码映射
/// </summary>
public class PermissionResourceItemVo
{
    /// <summary>
    ///     功能唯一键
    /// </summary>
    public string FunctionKey { get; set; }

    /// <summary>
    ///     租户 Id
    /// </summary>
    public long TenantId { get; set; }

    /// <summary>
    ///     角色编码
    /// </summary>
    public string RoleCode { get; set; }
}

/// <summary>
///     功能角色刷新结果
/// </summary>
public class PermissionRefreshVo
{
    /// <summary>
    ///     快照版本
    /// </summary>
    public long Version { get; set; }

    /// <summary>
    ///     快照生成时间
    /// </summary>
    public DateTimeOffset GeneratedTime { get; set; }

    /// <summary>
    ///     有映射的功能数
    /// </summary>
    public int MappedFunctionCount { get; set; }

    /// <summary>
    ///     映射行数
    /// </summary>
    public int RowCount { get; set; }
}
