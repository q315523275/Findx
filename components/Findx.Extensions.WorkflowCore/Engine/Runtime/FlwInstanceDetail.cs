using Findx.Extensions.WorkflowCore.Entity;

namespace Findx.Extensions.WorkflowCore.Engine.Runtime;

/// <summary>
///     实例详情
/// </summary>
public class FlwInstanceDetail
{
    /// <summary>
    ///     活动实例
    /// </summary>
    public FlwInstanceInfo Instance { get; set; }

    /// <summary>
    ///     活动任务
    /// </summary>
    public List<FlwTaskInfo> ActiveTasks { get; set; }

    /// <summary>
    ///     历史任务
    /// </summary>
    public List<FlwHisTaskInfo> HisTasks { get; set; }
}
