using System.Security.Claims;
using Findx.Data;
using Findx.Module.EleAdminPlus.Shared.Dtos.UserFile;
using Findx.Module.EleAdminPlus.Shared.Vos.UserFile;

namespace Findx.Module.EleAdminPlus.Shared.ServiceDefaults;

/// <summary>
///     用户文件空间服务
/// </summary>
public interface IUserFileService
{
    /// <summary>
    ///     新增文件/文件夹
    /// </summary>
    /// <param name="req"></param>
    /// <param name="userId">当前用户 Id</param>
    /// <param name="user">当前用户身份（审计与租户字段来源）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<CommonResult> AddAsync(UserFileSaveDto req, long userId, ClaimsPrincipal user, CancellationToken cancellationToken = default);

    /// <summary>
    ///     修改名称/父目录
    /// </summary>
    /// <param name="req"></param>
    /// <param name="userId">当前用户 Id</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<CommonResult> UpdateAsync(UserFileEditDto req, long userId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     批量删除
    /// </summary>
    /// <param name="ids"></param>
    /// <param name="userId">当前用户 Id</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<CommonResult> RemoveAsync(List<long> ids, long userId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     批量填充文件大小/类型与访问地址（按 FileId 批量查文件记录）
    /// </summary>
    /// <param name="records"></param>
    /// <param name="user">当前用户身份（null 表示内部调用不过滤）</param>
    /// <param name="requestScheme">当前请求协议（Host 为 // 开头时用于补全）</param>
    /// <param name="cancellationToken"></param>
    Task FillFileRefsAsync(List<UserFileSimplifyVo> records, ClaimsPrincipal user, string requestScheme, CancellationToken cancellationToken = default);
}
