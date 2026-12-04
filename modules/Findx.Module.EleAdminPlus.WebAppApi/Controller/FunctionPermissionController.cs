using System.ComponentModel;
using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.Expressions;
using Findx.Module.EleAdminPlus.ServiceDefaults;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.WebAppApi.Dtos.Permission;
using Findx.Module.EleAdminPlus.WebAppApi.Vos.Permission;
using Findx.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Findx.Module.EleAdminPlus.WebAppApi.Controller;

/// <summary>
///     功能角色资源：分布式节点拉取快照、管理员手动刷新缓存
/// </summary>
/// <remarks>
///     仅在 Modules:EleAdminPlus:DatabasePermission:Enabled=true 时可用；
///     未启用时接口返回明确业务码，不触发数据库读取。
/// </remarks>
[ApiController]
[Area("system")]
[Route("api/[area]/function-permission")]
[ApiExplorerSettings(GroupName = "eleAdminPlus"), Tags("System-接口权限资源"), Description("接口权限资源")]
[PreAuthorize, DisableAuditing]
public class FunctionPermissionController : AreaApiControllerBase
{
    private readonly FunctionRoleMappingService _mappingService;
    private readonly IFunctionHandler _functionHandler;
    private readonly IConfiguration _configuration;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="mappingService"></param>
    /// <param name="functionHandler"></param>
    /// <param name="configuration"></param>
    public FunctionPermissionController(FunctionRoleMappingService mappingService, IFunctionHandler functionHandler, IConfiguration configuration)
    {
        _mappingService = mappingService;
        _functionHandler = functionHandler;
        _configuration = configuration;
    }

    /// <summary>
    ///     返回当前内存快照；节点可直接缓存，version 变化时再全量替换
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("resources"), Description("获取功能角色资源快照")]
    public CommonResult<PermissionResourceVo> ResourcesAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled) return CommonResult.Fail<PermissionResourceVo>("permission.disabled", "数据库级接口权限未启用");

        var rows = _mappingService.Rows.Select(x => new PermissionResourceItemVo
        {
            FunctionKey = x.FunctionKey,
            TenantId = x.TenantId,
            RoleCode = x.RoleCode
        }).ToList();

        return CommonResult.Success(new PermissionResourceVo { Version = _mappingService.Version, GeneratedTime = _mappingService.GeneratedTime, Count = rows.Count, Rows = rows });
    }

    /// <summary>
    ///     重新读取 sys_functions/sys_menus/sys_role_menus，全量反算并替换内存缓存
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("refresh"), Description("刷新功能角色资源缓存")]
    public async Task<CommonResult<PermissionRefreshVo>> RefreshAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled) return CommonResult.Fail<PermissionRefreshVo>("permission.disabled", "数据库级接口权限未启用");

        var result = await _mappingService.RebuildAsync(cancellationToken);
        //  功能定义缓存同步刷新，新增/编辑 sys_functions 后无需重启
        await _functionHandler.RefreshCacheAsync(cancellationToken);
        return CommonResult.Success(new PermissionRefreshVo { Version = result.Version, GeneratedTime = result.GeneratedTime, MappedFunctionCount = result.MappedFunctionCount, RowCount = result.RowCount });
    }

    /// <summary>
    ///     分页查询接口功能权限
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("page"), Description("分页查询接口功能权限")]
    public async Task<CommonResult<PageResult<List<FunctionSimplifyVo>>>> PageAsync([FromBody] FunctionPageQueryDto request, CancellationToken cancellationToken)
    {
        if (!IsEnabled) return CommonResult.Fail<PageResult<List<FunctionSimplifyVo>>>("permission.disabled", "数据库级接口权限未启用");

        var pageNo = request.PageNo < 1 ? 1 : request.PageNo;
        var pageSize = Math.Clamp(request.PageSize <= 0 ? 15 : request.PageSize, 1, 200);

        var functionKey = request.FunctionKey?.Trim();
        var name = request.Name?.Trim();
        var area = request.Area?.Trim();
        var controller = request.Controller?.Trim();
        var accessType = request.AccessType;
        var isEnabled = request.IsEnabled;

        var where = PredicateBuilder.New<SysFunctionInfo>()
            .AndIf(!string.IsNullOrWhiteSpace(functionKey), x => x.FunctionKey != null && x.FunctionKey.Contains(functionKey))
            .AndIf(!string.IsNullOrWhiteSpace(name), x => (x.Name != null && x.Name.Contains(name)) || (x.DisplayName != null && x.DisplayName.Contains(name)))
            .AndIf(!string.IsNullOrWhiteSpace(area), x => x.Area != null && x.Area.Contains(area))
            .AndIf(!string.IsNullOrWhiteSpace(controller), x => x.Controller != null && x.Controller.Contains(controller))
            .AndIf(accessType.HasValue, x => x.AccessType == (FunctionAccessType)accessType.Value)
            .AndIf(isEnabled.HasValue, x => x.IsEnabled == isEnabled.Value)
            .Build();

        var repo = GetRepository<SysFunctionInfo, long>();
        var result = await repo.PagedAsync(
            pageNo,
            pageSize,
            where,
            x => new FunctionSimplifyVo
            {
                Id = x.Id,
                FunctionKey = x.FunctionKey,
                Name = x.Name,
                DisplayName = x.DisplayName,
                Area = x.Area,
                Controller = x.Controller,
                Action = x.Action,
                HttpMethod = x.HttpMethod,
                RouteTemplate = x.RouteTemplate,
                IsController = x.IsController,
                AccessType = x.AccessType,
                Roles = x.Roles,
                Authority = x.Authority,
                AuditOperationEnabled = x.AuditOperationEnabled,
                IsLocked = x.IsLocked,
                IsEnabled = x.IsEnabled
            },
            [
                new SortCondition<SysFunctionInfo>("Area"),
                new SortCondition<SysFunctionInfo>("Controller"),
                new SortCondition<SysFunctionInfo>("Action"),
                new SortCondition<SysFunctionInfo>("HttpMethod")
            ],
            cancellationToken: cancellationToken);

        foreach (var row in result.Rows)
            row.AccessTypeName = GetAccessTypeName(row.AccessType);

        return CommonResult.Success(result);
    }

    /// <summary>
    ///     更新接口功能权限并立即重建缓存
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPut("edit"), Description("更新接口功能权限")]
    public async Task<CommonResult> EditAsync([FromBody] FunctionEditDto request, CancellationToken cancellationToken)
    {
        if (!IsEnabled) return CommonResult.Fail("permission.disabled", "数据库级接口权限未启用");
        if (request == null || request.Id <= 0) return CommonResult.Fail("param.error", "功能 Id 不能为空");
        if (!Enum.IsDefined(typeof(FunctionAccessType), request.AccessType)) return CommonResult.Fail("param.error", "访问类型不正确");

        var roles = (request.Roles ?? string.Empty).Trim();
        var authority = (request.Authority ?? string.Empty).Trim();
        if (roles.Length > 1000 || authority.Length > 1000) return CommonResult.Fail("param.error", "角色编码或权限标识长度不能超过 1000");

        var repo = GetRepository<SysFunctionInfo, long>();
        var entity = await repo.GetAsync(request.Id, cancellationToken);
        if (entity == null) return CommonResult.Fail("not.exist", "功能不存在");

        await repo.UpdateColumnsAsync(
            x => new SysFunctionInfo
            {
                AccessType = request.AccessType,
                Roles = roles,
                Authority = authority,
                IsEnabled = request.IsEnabled,
                IsLocked = request.IsLocked
            },
            x => x.Id == request.Id,
            cancellationToken);

        //  功能配置变更后同时刷新角色快照和功能定义缓存，保存后立即进入鉴权
        await _mappingService.RebuildAsync(cancellationToken);
        await _functionHandler.RefreshCacheAsync(cancellationToken);

        return CommonResult.Success("保存成功，权限缓存已刷新");
    }

    /// <summary>
    ///     获取访问类型名称
    /// </summary>
    /// <param name="accessType"></param>
    /// <returns></returns>
    private static string GetAccessTypeName(FunctionAccessType accessType)
    {
        return accessType switch
        {
            FunctionAccessType.Anonymous => "匿名",
            FunctionAccessType.Login => "登录",
            FunctionAccessType.RoleLimit => "角色",
            FunctionAccessType.AuthorityLimit => "权限资源",
            FunctionAccessType.RoleAuthorityLimit => "角色及权限资源",
            _ => "未知"
        };
    }

    /// <summary>
    ///     是否启用数据库级接口权限
    /// </summary>
    private bool IsEnabled => _configuration.GetValue<bool>(EleAdminPlusModule.EnabledConfigKey);
}
