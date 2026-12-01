using Findx.Data;

namespace Findx.Extensions.WorkflowCore.Dtos.Instance;

/// <summary>
///     实例分页查询
/// </summary>
public class InstancePageQueryDto: IRequest
{
    /// <summary>
    ///     页码
    /// </summary>
    public int PageNo { get; set; } = 1;

    /// <summary>
    ///     每页条数
    /// </summary>
    public int PageSize { get; set; } = 20;

    /// <summary>
    ///     流程编码
    /// </summary>
    public string ProcessKey { get; set; }

    /// <summary>
    ///     业务编码
    /// </summary>
    public string BusinessCode { get; set; }

    /// <summary>
    ///     实例状态
    /// </summary>
    public int? InstanceState { get; set; }
}
