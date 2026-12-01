using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Engine.Runtime;
using Findx.Extensions.WorkflowCore.Enums;

namespace Findx.UnitTests;

/// <summary>
///     审批流转判定测试：P0-1 中"会签何时才允许推进"的另一半契约
///     <para>会签节点尚有他人未办完时，必须停在当前节点（Wait），不能跟着或签一起放行</para>
/// </summary>
public class WorkflowCorePerformDecisionTests
{
    [Theory]
    [InlineData(2, FlwNodeOutcome.Wait)]
    [InlineData(1, FlwNodeOutcome.Wait)]
    [InlineData(0, FlwNodeOutcome.Advance)]
    public void Decide_Countersign_WaitsUntilAllHandled(int remaining, FlwNodeOutcome expected)
    {
        Assert.Equal(expected, FlwPerformDecision.Decide(FlwPerformType.Countersign, remaining, 0));
    }

    [Theory]
    [InlineData(3, FlwNodeOutcome.Advance)]
    [InlineData(1, FlwNodeOutcome.Advance)]
    [InlineData(0, FlwNodeOutcome.Advance)]
    public void Decide_OrSign_AdvancesImmediately(int remaining, FlwNodeOutcome expected)
    {
        Assert.Equal(expected, FlwPerformDecision.Decide(FlwPerformType.OrSign, remaining, 0));
    }

    [Fact]
    public void Decide_SequenceSignWithQueue_PassesToNextActor()
    {
        Assert.Equal(FlwNodeOutcome.NextSequence, FlwPerformDecision.Decide(FlwPerformType.SequenceSign, 0, 2));
    }

    [Fact]
    public void Decide_SequenceSignQueueEmpty_Advances()
    {
        Assert.Equal(FlwNodeOutcome.Advance, FlwPerformDecision.Decide(FlwPerformType.SequenceSign, 0, 0));
    }

    [Theory]
    [InlineData(0, FlwNodeOutcome.Advance)]
    [InlineData(1, FlwNodeOutcome.Wait)]
    public void Decide_Single_FollowsRemainingCount(int remaining, FlwNodeOutcome expected)
    {
        Assert.Equal(expected, FlwPerformDecision.Decide(FlwPerformType.Single, remaining, 0));
    }
}
