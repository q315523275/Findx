using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Findx.Extensions.WorkflowCore.Storage;

/// <summary>
///     工作流存储 - 任务操作记录（转办/加签留痕）
/// </summary>
public partial class FlwStore
{
    private static int _operationTableWarned;

    /// <summary>
    ///     记录一次不结束任务的操作（转办 / 加签 / 减签）
    /// </summary>
    /// <param name="task">被操作的活动任务</param>
    /// <param name="action">动作</param>
    /// <param name="actor">操作人</param>
    /// <param name="targetActorId">目标参与者ID（多个用逗号分隔）</param>
    /// <param name="targetActorName">目标参与者名称（多个用逗号分隔）</param>
    /// <param name="comment">说明</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task AddOperationAsync(FlwTaskInfo task, FlwTaskAction action, FlwCreator actor, string targetActorId, string targetActorName, string comment = null, CancellationToken cancellationToken = default)
    {
        if (task == null) return;

        var now = DateTime.Now;
        var operation = new FlwTaskOperationInfo
        {
            InstanceId = task.InstanceId,
            TaskId = task.Id,
            TaskKey = task.TaskKey,
            TaskName = task.TaskName,
            Action = action,
            OperatorId = actor?.Id,
            OperatorName = actor?.Name,
            TargetActorId = targetActorId,
            TargetActorName = targetActorName,
            Comment = comment,
            TenantId = task.TenantId,
            Creator = actor?.Name,
            CreatorId = TryParseLong(actor?.Id),
            CreatedTime = now,
            LastUpdater = actor?.Name,
            LastUpdaterId = TryParseLong(actor?.Id),
            LastUpdatedTime = now
        };

        await InsertAsync(operation, cancellationToken);
    }

    /// <summary>
    ///     记录操作（容错版）：留痕失败不阻断转办 / 加签本身
    ///     <para>转办与加签在写留痕之前就已改写参与者，属主流程动作；留痕是附加的审计旁路。
    ///     宿主若关闭 UseAutoSyncStructure 且未执行 docs/sql/workflow_task_operation.sql，
    ///     表不存在时直接抛出会让原本可用的转办整体不可用，因此降级为「记一次错误日志 + 继续」，
    ///     并用静态标记避免每次操作都刷日志。</para>
    /// </summary>
    /// <param name="task">被操作的活动任务</param>
    /// <param name="action">动作</param>
    /// <param name="actor">操作人</param>
    /// <param name="targetActorId">目标参与者ID</param>
    /// <param name="targetActorName">目标参与者名称</param>
    /// <param name="comment">说明</param>
    /// <param name="cancellationToken">取消标记</param>
    /// <returns>是否成功留痕</returns>
    public async Task<bool> TryAddOperationAsync(FlwTaskInfo task, FlwTaskAction action, FlwCreator actor, string targetActorId, string targetActorName, string comment = null, CancellationToken cancellationToken = default)
    {
        try
        {
            await AddOperationAsync(task, action, actor, targetActorId, targetActorName, comment, cancellationToken);
            return true;
        }
        catch (Exception exception)
        {
            if (Interlocked.Exchange(ref _operationTableWarned, 1) == 0)
            {
                var logger = _serviceProvider.GetService<ILogger<FlwStore>>();
                logger?.LogError(exception,
                    "任务操作留痕写入失败（转办/加签仍已生效）。若为首次部署，请先执行 docs/sql/workflow_task_operation.sql 创建 flw_task_operation 表");
            }
            return false;
        }
    }

    /// <summary>
    ///     追加一条评论（复用操作记录表，用 <see cref="FlwTaskAction.Comment" /> 区分类型）
    ///     <para>评论不属于任务处理动作，因此不写 <c>flw_task_his</c>——那张表每行代表一个已办结任务；
    ///     操作记录表本来就是「过程动作」，转办/加签/评论都是同一类事实，放一起反而少一张表。</para>
    /// </summary>
    /// <param name="instance">流程实例</param>
    /// <param name="task">评论人当时的待办任务（没有则记实例级留言）</param>
    /// <param name="actor">评论人</param>
    /// <param name="content">评论内容</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task AddCommentRecordAsync(FlwInstanceInfo instance, FlwTaskInfo task, FlwCreator actor, string content, CancellationToken cancellationToken = default)
    {
        if (instance is not { Id: > 0 } || string.IsNullOrWhiteSpace(content)) return;

        var now = DateTime.Now;
        await InsertAsync(new FlwTaskOperationInfo
        {
            InstanceId = instance.Id,
            TaskId = task?.Id ?? 0,
            TaskKey = task?.TaskKey ?? instance.CurrentNodeCode,
            TaskName = task?.TaskName ?? instance.CurrentNodeName,
            Action = FlwTaskAction.Comment,
            OperatorId = actor?.Id,
            OperatorName = string.IsNullOrWhiteSpace(actor?.Name) ? "系统" : actor.Name,
            Comment = content.Trim(),
            //  实例表本身没有租户列（租户由全局过滤器接管），有任务时沿用任务的租户
            TenantId = task?.TenantId,
            Creator = actor?.Name,
            CreatorId = TryParseLong(actor?.Id),
            CreatedTime = now,
            LastUpdater = actor?.Name,
            LastUpdaterId = TryParseLong(actor?.Id),
            LastUpdatedTime = now
        }, cancellationToken);
    }

    /// <summary>
    ///     查询实例的评论（按发生顺序）
    /// </summary>
    /// <param name="instanceId">流程实例ID</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<List<FlwTaskOperationInfo>> GetCommentsAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        if (instanceId <= 0) return [];
        var list = await Repo<FlwTaskOperationInfo>()
                         .SelectAsync(x => x.InstanceId == instanceId && x.Action == FlwTaskAction.Comment, cancellationToken: cancellationToken);
        return list.OrderBy(x => x.Id).ToList();
    }

    /// <summary>
    ///     查询实例的操作记录（按发生顺序）
    /// </summary>
    /// <param name="instanceId">流程实例ID</param>
    /// <param name="cancellationToken">取消标记</param>
    public async Task<List<FlwTaskOperationInfo>> GetOperationsAsync(long instanceId, CancellationToken cancellationToken = default)
    {
        if (instanceId <= 0) return [];
        var list = await Repo<FlwTaskOperationInfo>().SelectAsync(x => x.InstanceId == instanceId, cancellationToken: cancellationToken);
        return list.OrderBy(x => x.Id).ToList();
    }
}
