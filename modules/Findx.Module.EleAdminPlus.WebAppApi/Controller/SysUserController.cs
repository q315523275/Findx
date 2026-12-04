using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Text.Json;
using Findx.AspNetCore.Mvc;
using Findx.AspNetCore.Mvc.Filters;
using Findx.Data;
using Findx.Extensions;
using Findx.Expressions;
using Findx.Module.EleAdminPlus.Mvc.Filters;
using Findx.Module.EleAdminPlus.Shared.Enums;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.Shared.ServiceDefaults;
using Findx.Module.EleAdminPlus.WebAppApi.Dtos.User;
using Findx.Module.EleAdminPlus.WebAppApi.Vos.User;
using Findx.NewId;
using Findx.Utilities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Findx.Module.EleAdminPlus.WebAppApi.Controller;

/// <summary>
///     系统-用户
/// </summary>
[Area("system")]
[Route("api/[area]/user")]
[ApiExplorerSettings(GroupName = "eleAdminPlus"), Tags("系统-用户"), Description("系统-用户")]
[PreAuthorize, DisableAuditing]
public class SysUserController : CrudControllerBase<SysUserInfo, UserSimplifyVo, UserAddDto, UserEditDto, UserPageQueryDto, long, long>
{
    private readonly IKeyGenerator<long> _keyGenerator;
    private readonly IWorkContext _workContext;
    private readonly IOptions<JsonOptions> _jsonOptions;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="keyGenerator"></param>
    /// <param name="workContext"></param>
    /// <param name="jsonOptions"></param>
    public SysUserController(IKeyGenerator<long> keyGenerator, IWorkContext workContext, IOptions<JsonOptions> jsonOptions)
    {
        _keyGenerator = keyGenerator;
        _workContext = workContext;
        _jsonOptions = jsonOptions;
    }

    /// <summary>
    ///     构建数据范围表达式
    /// </summary>
    /// <param name="defaultWhere"></param>
    /// <returns></returns>
    private Expression<Func<SysUserInfo, bool>> BuildDataScopeWhereExpression(Expression<Func<SysUserInfo, bool>> defaultWhere)
    {
        var user = _workContext.ContextUser;
        var exp = PredicateBuilder.New<SysUserInfo>()
                                  .AndIf(_workContext.DataScope is DataScope.Custom, x => _workContext.OrgIds.Contains(x.OrgId.Value))
                                  .AndIf(_workContext.DataScope is DataScope.Subs, x => _workContext.OrgIds.Contains(x.OrgId.Value))
                                  .AndIf(_workContext.DataScope is DataScope.Department, x => x.OrgId == user.OrgId.Value)
                                  .AndIf(_workContext.DataScope is DataScope.Oneself, x => x.Id == user.UserId);
        return defaultWhere == null ? exp.Build() : exp.And(defaultWhere).Build();
    }
    
    /// <summary>
    ///     分页查询
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [DataScopeLimiter, IpAddressLimiter]
    [Description("分页查询")]
    public override async Task<CommonResult<PageResult<List<UserSimplifyVo>>>> PageAsync(UserPageQueryDto request, CancellationToken cancellationToken = default)
    {
        var repo = GetRepository<SysUserInfo, long>();
        var roleRepo = GetRepository<SysUserRoleInfo, long>();
        
        var whereExpression = BuildDataScopeWhereExpression(CreateWhereExpression(request));
        var orderByExpression = CreateOrderExpression(request);

        var res = await repo.PagedAsync<UserSimplifyVo>(request.PageNo, request.PageSize, whereExpression, sortConditions: orderByExpression, cancellationToken: cancellationToken);
        var ids = res.Rows.Select(x => x.Id).Distinct();
        var roles = await roleRepo.SelectAsync(x => x.RoleInfo.Id == x.RoleId && ids.Contains(x.UserId), cancellationToken: cancellationToken);
        foreach (var item in res.Rows)
            item.Roles = roles.Where(x => x.UserId == item.Id && x.RoleInfo != null).Select(x => new UserRoleSimplifyVo { Id = x.RoleInfo.Id, Code = x.RoleInfo.Code, Name = x.RoleInfo.Name });
        
        return CommonResult.Success(res);
    }

    /// <summary>
    ///     列表查询
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [DataScopeLimiter, IpAddressLimiter]
    [Description("列表查询")]
    public override async Task<CommonResult<List<UserSimplifyVo>>> ListAsync(UserPageQueryDto request, CancellationToken cancellationToken = new())
    {
        var repo = GetRepository<SysUserInfo, long>();

        var whereExpression = BuildDataScopeWhereExpression(CreateWhereExpression(request));
        var orderByExpression = CreateOrderExpression(request);

        var res = await repo.TopAsync<UserSimplifyVo>(request.PageSize, whereExpression, sortConditions: orderByExpression, cancellationToken: cancellationToken);
        
        return CommonResult.Success(res);
    }

    /// <summary>
    ///     修改状态
    /// </summary>
    /// <param name="req"></param>
    /// <returns></returns>
    [HttpPut("status"), Description("修改状态")]
    public async Task<CommonResult> StatusAsync([FromBody] UpdateStatusDto req)
    {
        var repo = GetRepository<SysUserInfo, long>();
        await repo.UpdateColumnsAsync(x => new SysUserInfo { Status = req.Status }, x => x.Id == req.Id);
        return CommonResult.Success();
    }

    /// <summary>
    ///     修改密码
    /// </summary>
    /// <param name="req"></param>
    /// <returns></returns>
    [HttpPut("password"), Description("修改密码")]
    public async Task<CommonResult> PasswordAsync([FromBody] UpdatePasswordDto req)
    {
        var repo = GetRepository<SysUserInfo, long>();
        var pwd = EncryptUtility.Md5By32(req.Password);
        await repo.UpdateColumnsAsync(x => new SysUserInfo { Password = pwd }, x => x.Id == req.Id);
        return CommonResult.Success();
    }

    /// <summary>
    ///     判断是否存在
    /// </summary>
    /// <param name="field"></param>
    /// <param name="value"></param>
    /// <param name="id"></param>
    /// <returns></returns>
    [HttpGet("existence"), Description("检查是否存在")]
    public async Task<CommonResult> ExistenceAsync([Required] string field, [Required] string value, long id)
    {
        var filterGroup = new FilterGroup
        {
            Logic = FilterOperate.And,
            Filters = [
                new FilterCondition { Field = field, Value = value, Operator = FilterOperate.Equal },
                new FilterCondition { Field = "Id", Value = id.ToString(), Operator = FilterOperate.NotEqual }
            ]
        };
        var whereExp = LambdaExpressionParser.ParseConditions<SysUserInfo>(filterGroup);
        var repo = GetRepository<SysUserInfo, long>();
        return await repo.ExistAsync(whereExp) ? CommonResult.Success() : CommonResult.Fail("404", "账号不存在");
    }

    /// <summary>
    ///     详情查询后
    /// </summary>
    /// <param name="model"></param>
    /// <param name="simplifyVo"></param>
    /// <returns></returns>
    protected override Task DetailAfterAsync(SysUserInfo model, UserSimplifyVo simplifyVo)
    {
        var roleRepo = GetRepository<SysUserRoleInfo, long>();
        var roles = roleRepo.Select(x => x.RoleInfo.Id == x.RoleId && x.UserId == model.Id);
        simplifyVo.Roles = roles.Where(x => x.RoleInfo != null).Select(x => new UserRoleSimplifyVo { Id = x.RoleInfo.Id, Code = x.RoleInfo.Code, Name = x.RoleInfo.Name });
        return Task.CompletedTask;
    }
    
    /// <summary>
    ///     插入前
    /// </summary>
    /// <param name="model"></param>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    protected override async Task AddBeforeAsync(SysUserInfo model, UserAddDto req, CancellationToken cancellationToken = default)
    {
        if (!req.Password.IsNullOrWhiteSpace())
            model.Password = EncryptUtility.Md5By32(req.Password);
        model.RoleJson = JsonSerializer.Serialize(req.Roles, options: _jsonOptions.Value.JsonSerializerOptions);
        await base.AddBeforeAsync(model, req, cancellationToken);
    }

    /// <summary>
    ///     插入
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [Transactional(EntityType = typeof(SysUserInfo))]
    [Description("新增用户")]
    public override Task<CommonResult> AddAsync(UserAddDto request, CancellationToken cancellationToken = default)
    {
        return base.AddAsync(request, cancellationToken);
    }

    /// <summary>
    ///     插入后
    /// </summary>
    /// <param name="model"></param>
    /// <param name="req"></param>
    /// <param name="result"></param>
    /// <param name="cancellationToken"></param>
    protected override async Task AddAfterAsync(SysUserInfo model, UserAddDto req, int result, CancellationToken cancellationToken = default)
    {
        if (result > 0)
        {
            var userRoleRepo = UnitOfWork.GetRepository<SysUserRoleInfo, long>();
            var list = req.Roles.Select(x => new SysUserRoleInfo { Id = _keyGenerator.Create(), RoleId = x.Id, UserId = model.Id });
            await userRoleRepo.DeleteAsync(x => x.UserId == model.Id, cancellationToken);
            await userRoleRepo.InsertAsync(list, cancellationToken);
        }
        await base.AddAfterAsync(model, req, result, cancellationToken);
    }

    /// <summary>
    ///     编辑前
    /// </summary>
    /// <param name="model"></param>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    protected override Task EditBeforeAsync(SysUserInfo model, UserEditDto request, CancellationToken cancellationToken = default)
    {
        model.RoleJson = JsonSerializer.Serialize(request.Roles, options: _jsonOptions.Value.JsonSerializerOptions);
        return base.EditBeforeAsync(model, request, cancellationToken);
    }

    /// <summary>
    ///     编辑
    /// </summary>
    /// <param name="request"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [Transactional(EntityType = typeof(SysUserInfo))]
    [Description("编辑用户")]
    public override Task<CommonResult> EditAsync(UserEditDto request, CancellationToken cancellationToken = default)
    {
        return base.EditAsync(request, cancellationToken);
    }

    /// <summary>
    ///     编辑后
    /// </summary>
    /// <param name="model"></param>
    /// <param name="req"></param>
    /// <param name="result"></param>
    /// <param name="cancellationToken"></param>
    protected override async Task EditAfterAsync(SysUserInfo model, UserEditDto req, int result, CancellationToken cancellationToken = default)
    {
        if (result > 0)
        {
            var userRoleRepo = UnitOfWork.GetRepository<SysUserRoleInfo, long>();
            var list = req.Roles.Select(x => new SysUserRoleInfo { Id = _keyGenerator.Create(), RoleId = x.Id, UserId = model.Id });
            await userRoleRepo.DeleteAsync(x => x.UserId == model.Id, cancellationToken);
            await userRoleRepo.InsertAsync(list, cancellationToken);
        }
        await base.EditAfterAsync(model, req, result, cancellationToken);
    }
}