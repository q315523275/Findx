using System.ComponentModel;
using System.ComponentModel.DataAnnotations.Schema;
using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Entity;

/// <summary>
///     历史流程实例表
/// </summary>
[Table("flw_instance_his")]
[Description("历史流程实例表")]
public class FlwHisInstanceInfo: FlwInstanceInfo
{
    /// <summary>
    ///     状态 0:审批中 1:审批通过 2:审批拒绝 3:撤销审批 4:超时结束 5:强制终止
    /// </summary>
    public int Status { get; set; }
    
    /// <summary>
    ///     结束时间
    /// </summary>
    public DateTime? EndTime { get; set; }
    
    /// <summary>
    ///     处理耗时
    /// </summary>
    public decimal Duration { get; set; }
}