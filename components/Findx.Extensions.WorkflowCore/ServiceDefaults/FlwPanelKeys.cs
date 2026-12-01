using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     审批面板层读写的流程变量键
///     <para>这些数据寄存在实例变量里，键名跨 Controller / Service / DTO 三处使用，集中在此避免拼错</para>
/// </summary>
public static class FlwPanelKeys
{
    /// <summary>
    ///     标准审批的动态表单数据
    /// </summary>
    public const string Form = FlwEngineKeys.Form;
}
