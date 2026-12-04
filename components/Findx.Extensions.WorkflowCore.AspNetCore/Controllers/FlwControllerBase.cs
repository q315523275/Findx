using System.ComponentModel;
using Findx.AspNetCore.Mvc;
using Findx.Extensions.WorkflowCore.Engine.Business;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Security;
using ClaimTypes = System.Security.Claims.ClaimTypes;

namespace Findx.Extensions.WorkflowCore.AspNetCore.Controllers;

/// <summary>
///     工作流控制器基类
/// </summary>
[Description("工作流控制器基类")]
public abstract class FlwControllerBase: AreaApiControllerBase
{
    /// <summary>
    ///     工作上下文
    /// </summary>
    protected readonly ICurrentUser CurrentUser;

    /// <summary>
    ///     Ctor
    /// </summary>
    /// <param name="currentUser"></param>
    protected FlwControllerBase(ICurrentUser currentUser)
    {
        CurrentUser = currentUser;
    }

    /// <summary>
    ///     当前操作人
    /// </summary>
    protected FlwCreator CurrentActor =>
        new()
        {
            Id = CurrentUser?.UserId,
            Name = CurrentUser?.Nickname ?? CurrentUser?.UserName,
            DeptId = CurrentUser?.FindClaimValue(Findx.Security.ClaimTypes.OrgId),
            RoleIds = ResolveRoleIds()
        };

    /// <summary>
    ///     解析当前用户的角色编码。
    ///     <para>JWT 把多角色放进单个 role 声明（逗号分隔），而认证组件不一定把它映射成
    ///     <c>ClaimTypes.Role</c>；只读 <c>CurrentUser.Roles</c> 会得到空集合，导致按角色指派的节点无人可办</para>
    /// </summary>
    private List<string> ResolveRoleIds()
    {
        var roles = CurrentUser?.Roles?.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        if (roles is { Count: > 0 }) return roles;

        var raw = CurrentUser?.FindClaim("role")?.Value ?? CurrentUser?.FindClaim(ClaimTypes.Role)?.Value;
        if (string.IsNullOrWhiteSpace(raw)) return [];

        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
                  .Select(x => x.Trim())
                  .Where(x => x.Length > 0)
                  .Distinct()
                  .ToList();
    }

    /// <summary>
    ///     把业务单据字段并入流程变量（发起审批时调用）
    ///     <para>业务字段是发起时的只读快照，属于条件分支的权威值：同名 key 一律以业务快照覆盖，
    ///     调用方显式传值与表单字段都不能改写它，避免"用户改表单字段就换审批路径"</para>
    /// </summary>
    /// <param name="variables">流程变量（就地修改）</param>
    /// <param name="businessType">业务类型标识</param>
    /// <param name="businessId">业务主键</param>
    /// <param name="cancellationToken">取消标记</param>
    protected async Task MergeBusinessVariablesAsync(Dictionary<string, object> variables, string businessType, long businessId, CancellationToken cancellationToken = default)
    {
        if (variables == null || string.IsNullOrWhiteSpace(businessType) || businessId <= 0) return;

        var adapter = GetRequiredService<FlwBusinessAdapterRegistry>().Get(businessType);
        if (adapter == null) return;

        var fields = await adapter.GetVariablesAsync(businessId, cancellationToken);
        if (fields == null) return;

        foreach (var item in fields)
        {
            if (string.IsNullOrWhiteSpace(item.Key)) continue;
            variables[item.Key] = item.Value;
        }
    }

    /// <summary>
    ///     清理外部传入的流程变量：丢弃 <c>__</c> 前缀的引擎保留键
    ///     <para>保留键（<c>__form__</c> / <c>__join__xxx</c> / <c>__branches__xxx</c>）只能由服务端写入，
    ///     客户端提交的同名键会篡改分支与汇聚判定，统一在入口剥离</para>
    /// </summary>
    /// <param name="variables">请求中的变量</param>
    /// <returns>可安全并入实例变量的副本</returns>
    protected static Dictionary<string, object> SanitizeVariables(Dictionary<string, object> variables)
    {
        var result = new Dictionary<string, object>(StringComparer.Ordinal);
        if (variables == null || variables.Count == 0) return result;

        foreach (var item in variables)
        {
            if (string.IsNullOrWhiteSpace(item.Key)) continue;
            if (FlwEngineKeys.IsReserved(item.Key) && !FlwEngineKeys.IsClientVariable(item.Key)) continue;
            result[item.Key] = item.Value;
        }
        return result;
    }
}
