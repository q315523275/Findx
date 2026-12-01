using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.ServiceDefaults;
using Xunit;

namespace Findx.UnitTests;

/// <summary>
///     留痕文案测试：审批中心时间轴按动作值渲染，文案必须与动作一致，
///     否则转办记录会显示成「同意」这类误导性内容
/// </summary>
public class WorkflowCoreOperationSummaryTests
{
    [Fact]
    public void Describe_Transfer_ShowsTarget()
    {
        var operation = new FlwTaskOperationInfo
        {
            Action = FlwTaskAction.Transfer,
            OperatorName = "张三",
            TargetActorName = "李四"
        };

        Assert.Equal("转给 李四", FlwOperationSummary.Describe(operation));
    }

    [Fact]
    public void Describe_AddSign_JoinsMultipleTargets()
    {
        var operation = new FlwTaskOperationInfo
        {
            Action = FlwTaskAction.AddSign,
            TargetActorName = "李四,王五"
        };

        Assert.Equal("加签 李四,王五", FlwOperationSummary.Describe(operation));
    }

    [Fact]
    public void Describe_ReduceSign_ShowsPrefix()
    {
        var operation = new FlwTaskOperationInfo
        {
            Action = FlwTaskAction.ReduceSign,
            TargetActorName = "李四"
        };

        Assert.Equal("减签 李四", FlwOperationSummary.Describe(operation));
    }

    [Fact]
    public void Describe_WithComment_AppendsComment()
    {
        var operation = new FlwTaskOperationInfo
        {
            Action = FlwTaskAction.Transfer,
            TargetActorName = "李四",
            Comment = "休假交接"
        };

        Assert.Equal("转给 李四；休假交接", FlwOperationSummary.Describe(operation));
    }

    [Fact]
    public void Describe_WithoutTarget_KeepsPrefixOnly()
    {
        var operation = new FlwTaskOperationInfo { Action = FlwTaskAction.Transfer };

        Assert.Equal("转给", FlwOperationSummary.Describe(operation));
    }

    [Fact]
    public void Describe_NullOperation_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, FlwOperationSummary.Describe(null));
    }
}
