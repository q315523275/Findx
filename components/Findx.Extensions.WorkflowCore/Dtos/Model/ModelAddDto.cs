using Findx.Data;
using Findx.Extensions.WorkflowCore.Enums;

namespace Findx.Extensions.WorkflowCore.Dtos.Model;

/// <summary>
///     模型添加参数Dto
/// </summary>
public class ModelAddDto: IRequest
{
    /// <summary>
    ///     流程编码
    /// </summary>
    public string Code { get; set; }
    
    /// <summary>
    ///     流程名称
    /// </summary>
    public string Name { get; set; }
    
    /// <summary>
    ///     流程图标地址
    /// </summary>
    public string Icon { get; set; }
    
    /// <summary>
    ///     流程类型
    /// </summary>
    public ProcessType Type { get; set; }
    
    /// <summary>
    ///     实例地址
    /// </summary>
    public string InstanceUrl { get; set; }

    /// <summary>
    ///     业务类型标识（外挂业务单据时填写，如 pms.order）
    /// </summary>
    public string BusinessType { get; set; }

    /// <summary>
    ///     流程级表单定义 JSON（对接动态表单时使用）
    /// </summary>
    public string FormSchema { get; set; }

    /// <summary>
    ///     流程模型定义 JSON（发布前会做完整校验）
    /// </summary>
    public string ModelContent { get; set; }
    
    /// <summary>
    ///     使用范围 0:全员 1:指定人员(业务关联) 2:均不可提交
    /// </summary>
    public int UseScope { get; set; }
    
    /// <summary>
    ///     流程状态 0:不可用 1:可用 2:历史版本
    /// </summary>
    public int Status { get; set; }
    
    /// <summary>
    ///     排序号
    /// </summary>
    public int Sort { get; set; }
    
    /// <summary>
    ///     分组名称（发起审批页按分组展示）
    /// </summary>
    public string GroupName { get; set; }
    
    /// <summary>
    ///     流程版本
    /// </summary>
    public int Version { get; set; }
    
    /// <summary>
    ///     备注说明
    /// </summary>
    public string Comments { get; set; }
}