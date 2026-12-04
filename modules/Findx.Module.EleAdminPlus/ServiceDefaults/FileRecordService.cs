using Findx.AspNetCore.Mvc;
using Findx.Data;
using Findx.DependencyInjection;
using Findx.Extensions;
using Findx.Module.EleAdminPlus.Shared.Models;
using Findx.Storage;

namespace Findx.Module.EleAdminPlus.ServiceDefaults;

/// <summary>
///     文件记录删除：先删记录，物理文件尽力删除（失败留给巡检回收）
/// </summary>
public class FileRecordService : IScopeDependency
{
    private readonly IRepository<SysFileInfo, long> _repo;
    private readonly IFileStore _fileStore;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="repo"></param>
    /// <param name="fileStore"></param>
    public FileRecordService(IRepository<SysFileInfo, long> repo, IFileStore fileStore)
    {
        _repo = repo;
        _fileStore = fileStore;
    }

    /// <summary>
    ///     删除文件记录（并清理物理文件）
    /// </summary>
    /// <param name="ids"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<CommonResult> DeleteAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default)
    {
        var list = ids.ToList();

        //  先取出待删除记录的文件路径, 用于清理物理文件
        var paths = await _repo.SelectAsync(x => list.Contains(x.Id), x => x.Path, cancellationToken: cancellationToken);

        var total = await _repo.DeleteAsync(x => list.Contains(x.Id), cancellationToken);

        //  尽力而为删除物理文件, 失败不影响删除结果
        foreach (var path in paths)
        {
            if (path.IsNullOrWhiteSpace())
                continue;

            try
            {
                await _fileStore.DeleteAsync(path, cancellationToken);
            }
            catch
            {
                // ignored
            }
        }

        return CommonResult.Success($"共删除{total}条数据,失败{list.Count - total}条");
    }
}
