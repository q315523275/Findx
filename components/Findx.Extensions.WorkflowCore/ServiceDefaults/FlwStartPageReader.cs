using Findx.Data;
using Findx.Extensions.WorkflowCore.Dtos.Component;
using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;

namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     发起审批页读取：统计 + 最近使用 + 按分组的可发起流程 + 业务单据候选
/// </summary>
public sealed class FlwStartPageReader
{
    private readonly IRepository<FlwProcessInfo, long> _processRepo;
    private readonly FlwStore _store;
    private readonly FlwTaskListReader _taskListReader;
    private readonly FlwBusinessAdapterRegistry _adapters;

    /// <summary>
    ///     Ctor
    /// </summary>
    public FlwStartPageReader(IRepository<FlwProcessInfo, long> processRepo, FlwStore store,
        FlwTaskListReader taskListReader, FlwBusinessAdapterRegistry adapters)
    {
        _processRepo = processRepo;
        _store = store;
        _taskListReader = taskListReader;
        _adapters = adapters;
    }

    /// <summary>
    ///     发起审批页：统计 + 最近使用 + 按分组的流程列表
    /// </summary>
    public async Task<FlwStartPageDto> GetStartPageAsync(FlwCreator actor, CancellationToken cancellationToken = default)
    {
        var result = new FlwStartPageDto { Counts = await _taskListReader.GetCountAsync(actor, cancellationToken) };

        //  子流程只能由主流程的 CallProcess 节点调用，不能从发起页独立发起
        var processes = await _processRepo.SelectAsync(
            x => x.Status == 1 && x.Type != ProcessType.Child, cancellationToken: cancellationToken);
        if (processes == null || processes.Count == 0) return result;

        var ordered = processes.OrderBy(x => x.Sort).ThenBy(x => x.Id).ToList();
        foreach (var group in ordered.GroupBy(x => x.GroupName.IsNullOrWhiteSpace() ? "未分组" : x.GroupName))
        {
            result.Groups.Add(new FlwProcessGroupDto
            {
                GroupName = group.Key,
                Processes = group.Select(ToOption).ToList()
            });
        }

        //  最近使用：我最近发起的流程（按流程编码去重），只取有界的一段再筛选
        var userId = long.TryParse(actor?.Id, out var id) ? id : 0;
        if (userId > 0)
        {
            var recentKeys = await _store.QueryRecentProcessKeysAsync(userId, 4, cancellationToken);
            result.Recent = ordered.Where(x => recentKeys.Contains(x.Code)).Select(ToOption).ToList();
        }

        return result;
    }

    /// <summary>
    ///     可发起的业务单据候选（发起审批页选择业务单据用）
    /// </summary>
    public Task<List<FlwBusinessInfo>> GetStartCandidatesAsync(string businessType, string keyword, int top = 20,
        CancellationToken cancellationToken = default)
    {
        var adapter = _adapters.Get(businessType);
        if (adapter == null) return Task.FromResult(new List<FlwBusinessInfo>());

        return adapter.GetStartCandidatesAsync(keyword, top, cancellationToken);
    }

    private static FlwProcessOptionDto ToOption(FlwProcessInfo process)
    {
        return new FlwProcessOptionDto
        {
            Id = process.Id,
            Code = process.Code,
            Name = process.Name,
            Icon = process.Icon,
            Comments = process.Comments,
            BusinessType = process.BusinessType
        };
    }
}
