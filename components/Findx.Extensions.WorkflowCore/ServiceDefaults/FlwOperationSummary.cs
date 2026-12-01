using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;

namespace Findx.Extensions.WorkflowCore.ServiceDefaults;

/// <summary>
///     任务操作记录的时间轴文案：把转办/加签留痕翻译成审批记录里的一行
///     <para>审批中心的时间轴按 <see cref="Dtos.Component.FlwTimelineActorDto.Action" /> 渲染动作文案，
///     转办(3)/加签(4)/减签(5) 前端已有对应文案，因此留痕只需要产出参与人 + 动作即可，无需前端改动</para>
/// </summary>
public static class FlwOperationSummary
{
    /// <summary>
    ///     生成一行留痕文案
    /// </summary>
    /// <param name="operation">操作记录</param>
    /// <returns>形如「转给 张三」「加签 李四、王五」；操作人另由 ActorName 承载</returns>
    public static string Describe(FlwTaskOperationInfo operation)
    {
        if (operation == null) return string.Empty;

        var target = string.IsNullOrWhiteSpace(operation.TargetActorName) ? null : operation.TargetActorName.Trim();
        var prefix = operation.Action switch
        {
            FlwTaskAction.Transfer => "转给",
            FlwTaskAction.AddSign => "加签",
            FlwTaskAction.ReduceSign => "减签",
            _ => operation.Action.ToString()
        };

        var text = target == null ? prefix : $"{prefix} {target}";
        return string.IsNullOrWhiteSpace(operation.Comment) ? text : $"{text}；{operation.Comment.Trim()}";
    }
}
