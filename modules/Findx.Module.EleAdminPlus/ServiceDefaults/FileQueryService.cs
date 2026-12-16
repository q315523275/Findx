using System.Security.Claims;
using Findx.Data;
using Findx.DependencyInjection;
using Findx.Extensions;
using Findx.Module.EleAdminPlus.Shared.Dtos.File;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Module.EleAdminPlus.Shared.ServiceDefaults;
using Findx.Setting;
using Findx.Utilities;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     文件信息查询：批量 IN 查 sys_file_records，按 Id 顺序组装引用信息与访问地址
///     <para>Url 走匿名 preview（前端可直接渲染 img src），DownloadUrl 走带鉴权的 Id 端点</para>
/// </summary>
public class FileQueryService : IFileQueryService, IScopeDependency
{
    private readonly IRepository<SysFileInfo, long> _repo;
    private readonly FileUrlBuilder _urlBuilder;

    /// <summary>
    ///     可见性校验配置（租户/机构是否校验）
    /// </summary>
    private readonly FileAccessOptions _accessOptions;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="repo"></param>
    /// <param name="urlBuilder"></param>
    /// <param name="settingProvider"></param>
    public FileQueryService(IRepository<SysFileInfo, long> repo, FileUrlBuilder urlBuilder, ISettingProvider settingProvider)
    {
        _repo = repo;
        _urlBuilder = urlBuilder;
        _accessOptions = FileAccessOptions.FromSetting(settingProvider);
    }

    /// <summary>
    ///     按 Id 集合查询文件信息（保持传入顺序，缺失/不可见的 Id 会被跳过）
    /// </summary>
    /// <param name="ids"></param>
    /// <param name="user"></param>
    /// <param name="requestScheme"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<FileRefDto>> GetByIdsAsync(IReadOnlyCollection<long> ids, ClaimsPrincipal user, string requestScheme, CancellationToken cancellationToken = default)
    {
        if (ids == null || ids.Count == 0)
            return [];

        var idList = ids.Distinct().ToList();
        var records = await _repo.SelectAsync(x => idList.Contains(x.Id), cancellationToken: cancellationToken);

        //  可见性：传了身份就按配置过滤（默认租户+机构），与按 Id 读取端点口径一致
        var visible = new Dictionary<long, SysFileInfo>();
        foreach (var record in records)
        {
            if (user != null && !FileAccessPolicy.CanAccess(record, user.Identity as ClaimsIdentity, _accessOptions))
                continue;

            visible[record.Id] = record;
        }

        //  按传入顺序输出，重复 Id 只出一次
        var result = new List<FileRefDto>(visible.Count);
        var emitted = new HashSet<long>();
        foreach (var id in ids)
        {
            if (!visible.TryGetValue(id, out var record) || !emitted.Add(id))
                continue;

            var extension = !record.Extension.IsNullOrWhiteSpace() ? record.Extension : Path.GetExtension(record.Path);
            result.Add(new FileRefDto
            {
                FileId = record.Id,
                Name = record.Name,
                Size = record.Size,
                ContentType = record.ContentType,
                Extension = extension,
                Url = _urlBuilder.Endpoint("preview", record.Path, requestScheme),
                DownloadUrl = _urlBuilder.Record(record.Id, true, requestScheme),
                Thumbnail = FileUtility.IsImage(extension) ? _urlBuilder.Endpoint("thumbnail", record.Path, requestScheme) : null
            });
        }

        return result;
    }
}
