namespace Findx.Extensions.WorkflowCore.Engine;

/// <summary>
///     任务通知扩展点：提醒与超时的消息下发给宿主自己的渠道（站内信、企微、邮件等）
/// </summary>
public interface IFlwTaskNotifier
{
    /// <summary>
    ///     通知
    /// </summary>
    /// <param name="context">通知上下文</param>
    /// <param name="cancellationToken">取消令牌</param>
    Task NotifyAsync(FlwTaskNotifyContext context, CancellationToken cancellationToken = default);
}
