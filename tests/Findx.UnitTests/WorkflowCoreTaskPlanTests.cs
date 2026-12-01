using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.UnitTests;

/// <summary>
///     节点建任务计划测试：P0-1「会签等于或签」的验收标准
///     <para>背景：会签语义为"所有参与者全部完成才流转"，此前引擎对 N 个办理人只建 1 个任务，
///     任何一人同意即归档整个任务并推进，退化成或签。这里锁住"会签必须每人一个任务"的契约。</para>
/// </summary>
public class WorkflowCoreTaskPlanTests
{
    private static FlwNodeModel Node(FlwPerformType performType)
    {
        return new FlwNodeModel
        {
            NodeKey = "n1",
            NodeName = "审批",
            Type = FlwNodeType.Approval,
            Props = new FlwNodeProps { PerformType = performType }
        };
    }

    private static List<FlwTaskActorInfo> Actors(params string[] ids)
    {
        return ids.Select(id => new FlwTaskActorInfo
        {
            ActorId = id,
            ActorName = $"用户{id}",
            ActorType = FlwActorType.User,
            Weight = 1
        }).ToList();
    }

    [Fact]
    public void Build_Countersign_ThreeActors_EachActorGetsOwnTask()
    {
        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.Countersign), Actors("1", "2", "3"));

        Assert.Equal(3, plan.TaskGroups.Count);
        Assert.All(plan.TaskGroups, group => Assert.Single(group));
        Assert.Equal(new[] { "1", "2", "3" }, plan.TaskGroups.Select(g => g[0].ActorId));
        Assert.Empty(plan.QueuedActors);
    }

    [Fact]
    public void Build_Countersign_SingleActor_OneTask()
    {
        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.Countersign), Actors("1"));

        Assert.Single(plan.TaskGroups);
        Assert.Single(plan.TaskGroups[0]);
    }

    [Fact]
    public void Build_OrSign_ThreeActors_OneSharedTask()
    {
        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.OrSign), Actors("1", "2", "3"));

        Assert.Single(plan.TaskGroups);
        Assert.Equal(3, plan.TaskGroups[0].Count);
        Assert.Empty(plan.QueuedActors);
    }

    [Fact]
    public void Build_Single_ThreeActors_OneSharedTask()
    {
        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.Single), Actors("1", "2", "3"));

        Assert.Single(plan.TaskGroups);
        Assert.Equal(3, plan.TaskGroups[0].Count);
    }

    [Fact]
    public void Build_SequenceSign_ThreeActors_FirstTaskPlusQueue()
    {
        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.SequenceSign), Actors("1", "2", "3"));

        Assert.Single(plan.TaskGroups);
        Assert.Single(plan.TaskGroups[0]);
        Assert.Equal("1", plan.TaskGroups[0][0].ActorId);
        Assert.Equal(new[] { "2", "3" }, plan.QueuedActors.Select(x => x.ActorId));
    }

    [Fact]
    public void Build_SequenceSign_SingleActor_NoQueue()
    {
        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.SequenceSign), Actors("1"));

        Assert.Single(plan.TaskGroups);
        Assert.Empty(plan.QueuedActors);
    }

    [Fact]
    public void Build_NoActors_EmptyPlan()
    {
        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.Countersign), new List<FlwTaskActorInfo>());

        Assert.True(plan.IsEmpty);
        Assert.Empty(plan.QueuedActors);
    }

    [Fact]
    public void Build_NullActors_EmptyPlan()
    {
        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.Single), null);

        Assert.True(plan.IsEmpty);
    }

    [Fact]
    public void Build_Countersign_DoesNotMutateResolvedActors()
    {
        var actors = Actors("1", "2", "3");

        var plan = FlwTaskPlanBuilder.Build(Node(FlwPerformType.Countersign), actors);

        //  原参与者集合必须保持不变：后续同一个 actors 还可能被通知与留痕复用
        Assert.Equal(3, actors.Count);
        Assert.NotSame(actors, plan.TaskGroups[0]);
    }
}
