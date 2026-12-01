using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Storage;

namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     实例变量里的面板载荷读写：标准审批的动态表单数据
///     <para>表单存在 <c>flw_instance.variable</c> 的保留键下，读写口径必须一致，
///     因此收敛到一处，避免面板与列表各自解析出不同的结构</para>
///     <para>评论不再走这里：它已改为独立表 <c>flw_comment</c>，见 <see cref="Storage.FlwStore" /> 的评论方法</para>
/// </summary>
public static class FlwInstancePayload
{
    /// <summary>
    ///     读取标准审批存放在实例变量中的表单数据
    /// </summary>
    public static Dictionary<string, object> ReadFormData(FlwInstanceInfo instance)
    {
        var variables = FlwJsonHelper.DeserializeVariables(instance?.Variable);
        if (variables.TryGetValue(FlwPanelKeys.Form, out var raw) && raw is Dictionary<string, object> map)
            return map;
        return new Dictionary<string, object>();
    }

    /// <summary>
    ///     标准审批没有业务适配器时，列表标题取表单里第一个有值的字段
    /// </summary>
    public static string SummarizeForm(Dictionary<string, object> formData)
    {
        return formData.Values
                       .Select(x => x is Dictionary<string, object> || x is List<object> ? null : x?.ToString())
                       .FirstOrDefault(x => !x.IsNullOrWhiteSpace());
    }
}
