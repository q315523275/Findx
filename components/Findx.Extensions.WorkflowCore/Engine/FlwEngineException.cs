namespace Findx.Extensions.WorkflowCore.Engine;

/// <summary>
///     引擎异常（业务可预期的流程错误：无权限、状态不允许、节点未配置等）
///     <para>由 Controller 捕获后转 <c>CommonResult.Fail</c>，不视为系统故障</para>
/// </summary>
public class FlwEngineException: Exception
{
    /// <summary>
    ///     Ctor
    /// </summary>
    public FlwEngineException(string message): base(message)
    {
    }
}
