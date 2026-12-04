using System.ComponentModel;
using System.Linq.Expressions;
using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.Expressions;
using Findx.Extensions;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.Shared.ServiceDefaults;
using Findx.Module.EleAdminPlus.Shared.Dtos.UserFile;
using Findx.Module.EleAdminPlus.Shared.Vos.UserFile;
using Findx.Module.EleAdminPlus.WebAppApi.Dtos.UserFile;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Findx.Module.EleAdminPlus.WebAppApi.Controller;

/// <summary>
///     系统-用户文件
/// </summary>
[Area("system")]
[Route("api/[area]/user-file")]
[ApiExplorerSettings(GroupName = "eleAdminPlus"), Tags("系统-用户文件"), Description("系统-用户文件")]
[PreAuthorize, DisableAuditing]
public class SysUserFileController : QueryControllerBase<SysUserFileInfo, UserFileSimplifyVo, UserFilePageQueryDto, long>
{
    private readonly IWorkContext _workContext;
    private readonly IUserFileService _userFileService;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="workContext"></param>
    /// <param name="userFileService"></param>
    public SysUserFileController(IWorkContext workContext, IUserFileService userFileService)
    {
        _workContext = workContext;
        _userFileService = userFileService;
    }

    /// <summary>
    ///     当前登录用户id
    /// </summary>
    private long LoginUserId => _workContext.ContextUser?.UserId ?? 0;

    /// <summary>
    ///     构建查询条件（限定为当前登录用户的文件）
    /// </summary>
    /// <param name="req"></param>
    /// <returns></returns>
    protected override Expression<Func<SysUserFileInfo, bool>> CreateWhereExpression(UserFilePageQueryDto req)
    {
        var baseExp = base.CreateWhereExpression(req);
        var userId = LoginUserId;
        var exp = PredicateBuilder.New<SysUserFileInfo>().And(x => x.UserId == userId);
        return baseExp == null ? exp.Build() : exp.And(baseExp).Build();
    }

    /// <summary>
    ///     构建排序（文件夹优先）
    /// </summary>
    /// <param name="req"></param>
    /// <returns></returns>
    protected override IEnumerable<SortCondition<SysUserFileInfo>> CreateOrderExpression(UserFilePageQueryDto req)
    {
        var orderExp = SortConditionBuilder.New<SysUserFileInfo>();

        if (req.SortField.IsNotNullOrWhiteSpace())
            orderExp.Order(req.SortField, req.SortDirection);

        orderExp.OrderByDescending(x => x.IsDirectory);
        orderExp.OrderByDescending(x => x.Id);

        return orderExp.Build();
    }

    /// <summary>
    ///     分页查询
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [Description("分页查询")]
    public override async Task<CommonResult<PageResult<List<UserFileSimplifyVo>>>> PageAsync(UserFilePageQueryDto req, CancellationToken cancellationToken = default)
    {
        var res = await base.PageAsync(req, cancellationToken);
        await _userFileService.FillFileRefsAsync(res.Data?.Rows, HttpContext.User, HttpContext.Request.Scheme, cancellationToken);
        return res;
    }

    /// <summary>
    ///     列表查询
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [Description("列表查询")]
    public override async Task<CommonResult<List<UserFileSimplifyVo>>> ListAsync(UserFilePageQueryDto req, CancellationToken cancellationToken = default)
    {
        var res = await base.ListAsync(req, cancellationToken);
        await _userFileService.FillFileRefsAsync(res.Data, HttpContext.User, HttpContext.Request.Scheme, cancellationToken);
        return res;
    }

    /// <summary>
    ///     添加用户文件
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("add"), Description("新增")]
    public async Task<CommonResult> AddAsync([FromBody] UserFileSaveDto req, CancellationToken cancellationToken = default)
    {
        return await _userFileService.AddAsync(req, LoginUserId, HttpContext.User, cancellationToken);
    }

    /// <summary>
    ///     修改用户文件
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPut("edit"), Description("编辑")]
    public async Task<CommonResult> UpdateAsync([FromBody] UserFileEditDto req, CancellationToken cancellationToken = default)
    {
        return await _userFileService.UpdateAsync(req, LoginUserId, cancellationToken);
    }

    /// <summary>
    ///     删除用户文件（支持批量）
    /// </summary>
    /// <param name="req"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("delete"), Description("删除")]
    public async Task<CommonResult> RemoveAsync([FromBody] List<long> req, CancellationToken cancellationToken = default)
    {
        return await _userFileService.RemoveAsync(req, LoginUserId, cancellationToken);
    }
}
