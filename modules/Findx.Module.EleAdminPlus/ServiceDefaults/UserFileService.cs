using System.Linq.Expressions;
using System.Security.Claims;
using Findx.AspNetCore.Mvc;
using Findx.Common;
using Findx.Data;
using Findx.DependencyInjection;
using Findx.Extensions;
using Findx.Module.EleAdminPlus.Shared.Dtos.UserFile;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.Shared.ServiceDefaults;
using Findx.Module.EleAdminPlus.Shared.Vos.UserFile;
using Findx.NewId;
using Findx.Security;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     用户文件空间：文件夹/文件项增删改、租户与用户隔离、访问地址填充
/// </summary>
public class UserFileService : IUserFileService, IScopeDependency
{
    private readonly IKeyGenerator<long> _keyGenerator;
    private readonly IWorkContext _workContext;
    private readonly IRepository<SysUserFileInfo, long> _userFileRepo;
    private readonly IRepository<SysFileInfo, long> _fileRepo;
    private readonly IFileQueryService _fileQuery;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="keyGenerator"></param>
    /// <param name="workContext"></param>
    /// <param name="userFileRepo"></param>
    /// <param name="fileRepo"></param>
    /// <param name="fileQuery"></param>
    public UserFileService(IKeyGenerator<long> keyGenerator, IWorkContext workContext, IRepository<SysUserFileInfo, long> userFileRepo
        , IRepository<SysFileInfo, long> fileRepo, IFileQueryService fileQuery)
    {
        _keyGenerator = keyGenerator;
        _workContext = workContext;
        _userFileRepo = userFileRepo;
        _fileRepo = fileRepo;
        _fileQuery = fileQuery;
    }

    /// <summary>
    ///     新增文件/文件夹
    /// </summary>
    /// <param name="req"></param>
    /// <param name="userId"></param>
    /// <param name="user"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<CommonResult> AddAsync(UserFileSaveDto req, long userId, ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        Check.NotNull(req, nameof(req));

        var parentId = req.ParentId ?? 0;

        //  文件夹同名校验
        if (req.IsDirectory == 1)
        {
            var folderName = req.Name;
            if (await _userFileRepo.ExistAsync(x => x.Name == folderName && x.ParentId == parentId && x.UserId == userId, cancellationToken))
                return CommonResult.Fail("user.file.exists", "文件夹名称已存在");
        }

        //  文件项：路径、大小、类型一律取自文件记录，杜绝前端自填路径（避免越权读取任意键）
        string path = null;
        var name = req.Name;
        if (req.IsDirectory != 1)
        {
            if (req.FileId is not > 0)
                return CommonResult.Fail("user.file.fileId", "请选择已上传的文件");

            var fileInfo = await _fileRepo.GetAsync(req.FileId.Value, cancellationToken);
            if (fileInfo == null || fileInfo.Path.IsNullOrWhiteSpace())
                return CommonResult.Fail("user.file.fileId", "文件记录不存在");

            //  租户隔离：跨租户的文件记录不可挂载
            var tenantId = user.Identity?.GetTenantId();
            if (fileInfo.TenantId.HasValue && !tenantId.IsNullOrWhiteSpace() && fileInfo.TenantId.Value.ToString() != tenantId)
                return CommonResult.Fail("user.file.fileId", "文件记录不存在");

            path = fileInfo.Path;
            if (name.IsNullOrWhiteSpace())
                name = fileInfo.Name;
        }

        var model = new SysUserFileInfo
        {
            Id = _keyGenerator.Create(),
            UserId = userId,
            Name = name,
            IsDirectory = req.IsDirectory,
            ParentId = parentId,
            FileId = req.IsDirectory != 1 ? req.FileId : null,
            Path = path
        };

        model.CheckCreatedTime();
        model.CheckCreationAudited<SysUserFileInfo, long>(user);
        model.CheckTenant(user);

        var res = await _userFileRepo.InsertAsync(model, cancellationToken);
        return res > 0 ? CommonResult.Success("添加成功") : CommonResult.Fail("db.add.error", "添加失败");
    }

    /// <summary>
    ///     修改名称/父目录
    /// </summary>
    /// <param name="req"></param>
    /// <param name="userId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<CommonResult> UpdateAsync(UserFileEditDto req, long userId, CancellationToken cancellationToken = default)
    {
        Check.NotNull(req, nameof(req));

        var old = await _userFileRepo.GetAsync(req.Id, cancellationToken);
        if (old == null || old.UserId != userId)
            return CommonResult.Fail("db.edit.error", "修改失败");

        var newName = req.Name.IsNullOrWhiteSpace() ? null : req.Name;
        var newParentId = req.ParentId;

        //  未提供任何可修改字段
        if (newName == null && newParentId == null)
            return CommonResult.Fail("db.edit.error", "修改失败");

        //  文件夹同名校验
        if (old.IsDirectory == 1)
        {
            var checkName = newName ?? old.Name;
            var checkParent = newParentId ?? old.ParentId;
            var oldId = old.Id;
            if (await _userFileRepo.ExistAsync(x => x.Name == checkName && x.ParentId == checkParent && x.UserId == userId && x.Id != oldId, cancellationToken))
                return CommonResult.Fail("user.file.exists", "文件夹名称已存在");
        }

        var updater = _workContext.ContextUser?.Username ?? string.Empty;
        var now = DateTime.Now;
        var columns = new List<Expression<Func<SysUserFileInfo, bool>>>
        {
            x => x.LastUpdatedTime == now,
            x => x.LastUpdaterId == userId,
            x => x.LastUpdater == updater
        };
        if (newName != null)
            columns.Add(x => x.Name == newName);
        if (newParentId != null)
            columns.Add(x => x.ParentId == newParentId.Value);

        var res = await _userFileRepo.UpdateColumnsAsync(columns, x => x.Id == req.Id && x.UserId == userId, cancellationToken);
        return res > 0 ? CommonResult.Success("修改成功") : CommonResult.Fail("db.edit.error", "修改失败");
    }

    /// <summary>
    ///     删除（支持批量）
    /// </summary>
    /// <param name="ids"></param>
    /// <param name="userId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<CommonResult> RemoveAsync(List<long> ids, long userId, CancellationToken cancellationToken = default)
    {
        Check.NotNull(ids, nameof(ids));

        if (ids.Count == 0)
            return CommonResult.Fail("delete.not.count", "不存在删除数据");

        var total = await _userFileRepo.DeleteAsync(x => ids.Contains(x.Id) && x.UserId == userId, cancellationToken);
        return total > 0 ? CommonResult.Success("删除成功") : CommonResult.Fail("db.delete.error", "删除失败");
    }

    /// <summary>
    ///     批量填充文件大小/类型与访问地址
    ///     <para>只按 FileId 一次性批量查 sys_file_records，不在循环里回查，也不读库里存的地址快照</para>
    /// </summary>
    /// <param name="records"></param>
    /// <param name="user">当前用户身份（null 表示内部调用不过滤）</param>
    /// <param name="requestScheme"></param>
    /// <param name="cancellationToken"></param>
    public async Task FillFileRefsAsync(List<UserFileSimplifyVo> records, ClaimsPrincipal user, string requestScheme, CancellationToken cancellationToken = default)
    {
        if (records == null || records.Count == 0)
            return;

        var ids = records.Where(x => x.FileId.HasValue).Select(x => x.FileId.Value).Distinct().ToList();
        if (ids.Count == 0)
            return;

        var fileRefs = await _fileQuery.GetByIdsAsync(ids, user, requestScheme, cancellationToken);
        var map = fileRefs.ToDictionary(x => x.FileId);

        foreach (var record in records)
        {
            if (!record.FileId.HasValue || !map.TryGetValue(record.FileId.Value, out var fileRef))
                continue;

            record.Size = fileRef.Size;
            record.Length = fileRef.Size / 1024;
            record.ContentType = fileRef.ContentType;
            record.Url = fileRef.Url;
            record.DownloadUrl = fileRef.DownloadUrl;
            record.Thumbnail = fileRef.Thumbnail;
            if (record.Name.IsNullOrWhiteSpace())
                record.Name = fileRef.Name;
        }
    }
}
