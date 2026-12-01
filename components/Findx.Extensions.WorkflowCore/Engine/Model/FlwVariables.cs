using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Engine.Model;

/// <summary>
///     流程变量视图：把标准审批表单字段合成为只读视图供条件求值
///     <para>实例里只持久化整份 <c>__form__</c>，不再平铺字段；求值时临时展开，
///     已有顶层键（业务快照、调用方变量）优先，因此表单同名字段不会覆盖业务值</para>
/// </summary>
public static class FlwVariables
{
    /// <summary>
    ///     合成求值视图：实例变量 + 表单字段（仅补齐缺失的顶层键）
    /// </summary>
    /// <param name="variables">实例变量</param>
    /// <returns>只读求值视图</returns>
    public static Dictionary<string, object> WithForm(IReadOnlyDictionary<string, object> variables)
    {
        var view = new Dictionary<string, object>(StringComparer.Ordinal);
        if (variables == null) return view;

        foreach (var item in variables) view[item.Key] = item.Value;

        if (!variables.TryGetValue(FlwEngineKeys.Form, out var raw) || raw is not IDictionary<string, object> form) return view;

        foreach (var item in form)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || FlwEngineKeys.IsReserved(item.Key)) continue;
            if (view.ContainsKey(item.Key)) continue;
            view[item.Key] = item.Value;
        }
        return view;
    }
}
