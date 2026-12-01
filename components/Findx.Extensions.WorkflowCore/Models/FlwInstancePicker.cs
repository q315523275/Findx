using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;

namespace Findx.Extensions.WorkflowCore.Models;

/// <summary>
///     业务锚点对应实例的选取规则：在途优先，其次取最新
///     <para>一张单据可能有多轮审批（被拒后重新发起），列表与面板都要稳定地选出一条，
///     规则收敛在此避免各处排序口径不一致</para>
/// </summary>
public static class FlwInstancePicker
{
    /// <summary>
    ///     从候选实例中取一条：审批中优先，其次按 Id 倒序
    /// </summary>
    /// <param name="candidates"></param>
    /// <returns></returns>
    public static FlwInstanceInfo Active(IEnumerable<FlwInstanceInfo> candidates)
    {
        return candidates?.Where(x => x != null).OrderByDescending(x => x.InstanceState == FlwInstanceState.Running).ThenByDescending(x => x.Id).FirstOrDefault();
    }
}
