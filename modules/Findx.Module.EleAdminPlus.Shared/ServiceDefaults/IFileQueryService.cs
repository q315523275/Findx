using System.Security.Claims;
using Findx.Module.EleAdminPlus.Shared.Dtos.File;

namespace Findx.Module.EleAdminPlus.Shared.ServiceDefaults;

/// <summary>
///     文件信息查询服务：按文件 Id 集合批量取元数据与访问地址
///     <para>业务把文件引用存成 Id 数组/JSONB 后，读取时用本服务回填，不要落库地址</para>
/// </summary>
public interface IFileQueryService
{
    /// <summary>
    ///     按 Id 集合查询文件信息（保持传入顺序，缺失/不可见的 Id 会被跳过）
    /// </summary>
    /// <param name="ids">文件记录 Id 集合</param>
    /// <param name="user">当前用户身份；为 null 表示内部调用，不做租户/部门过滤</param>
    /// <param name="requestScheme">当前请求协议（用于补全对外地址）</param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    Task<List<FileRefDto>> GetByIdsAsync(IReadOnlyCollection<long> ids, ClaimsPrincipal user, string requestScheme, CancellationToken cancellationToken = default);
}
