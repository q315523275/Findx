using Findx.Extensions.WorkflowCore.Entity;

namespace Findx.Extensions.WorkflowCore.Models;

/// <summary>
///     生效流程选取规则：同一编码（或同一业务类型）只取一条可用版本
///     <para>此前"同编码取最高版本"在 Store、PanelService、ModelController 各写一遍，
///     规则一变要改多处，这里收敛为唯一实现</para>
/// </summary>
public static class FlwProcessPicker
{
    /// <summary>
    ///     从候选集中取一条生效流程：只认 Status=1，按版本、再按 Id 倒序取第一条
    /// </summary>
    /// <param name="candidates"></param>
    /// <returns></returns>
    public static FlwProcessInfo Published(IEnumerable<FlwProcessInfo> candidates)
    {
        return candidates?.Where(x => x is { Status: 1 }).OrderByDescending(x => x.Version).ThenByDescending(x => x.Id).FirstOrDefault();
    }
}
