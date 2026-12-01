using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Xunit;

namespace Findx.UnitTests;

/// <summary>
///     减签计划测试：减签只撤销「并加签」进来的人，流程预设审批人不可减；
///     同时会签每人一个任务，「减人」和「减整个任务」必须区分，
///     否则会留下无人可办的空任务，会签永远凑不齐、节点卡死
/// </summary>
public class WorkflowCoreReduceSignPlanTests
{
    private static FlwTaskActorInfo Actor(long taskId, string id, FlwActorSource source = FlwActorSource.ConcurrencySign)
    {
        return new FlwTaskActorInfo { TaskId = taskId, InstanceId = 1, ActorId = id, ActorName = id, Source = source };
    }

    [Fact]
    public void Build_CounterSignRemoveOne_ArchivesThatOwnersTask()
    {
        //  会签三人各自一个任务，减掉 u2：u2 那条任务已无人可办，必须整条归档
        var nodeActors = new List<FlwTaskActorInfo> { Actor(11, "u1"), Actor(12, "u2"), Actor(13, "u3") };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u2" });

        Assert.Equal(new long[] { 12 }, plan.TasksToArchive);
        Assert.Empty(plan.ActorsToRemove);
        Assert.Equal(1, plan.RemovedCount);
    }

    [Fact]
    public void Build_OrSignRemoveOne_OnlyRemovesActor()
    {
        //  或签场景：一个任务挂三个人，减掉其中一人只需删参与者（任务还有两人）
        var nodeActors = new List<FlwTaskActorInfo> { Actor(21, "u1"), Actor(21, "u2"), Actor(21, "u3") };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u2" });

        Assert.Empty(plan.TasksToArchive);
        Assert.Equal(new[] { "u2" }, plan.ActorsToRemove[21]);
    }

    [Fact]
    public void Build_PresetActorPlusAddedActor_KeepsTask()
    {
        //  转办后任务上有预设审批人（转办落为 Preset），又加签了一人；
        //  减掉加签的人后仍有预设审批人可办，任务必须保留 —— 这条曾因调用方只传
        //  「可减签的人」而误判为全部减光，把整个任务归档，导致节点卡死
        var nodeActors = new List<FlwTaskActorInfo>
        {
            Actor(31, "wangfang", FlwActorSource.Preset),
            Actor(31, "fengli")
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "fengli" });

        Assert.Empty(plan.TasksToArchive);
        Assert.Equal(new[] { "fengli" }, plan.ActorsToRemove[31]);
        Assert.Equal(1, plan.RemovedCount);
    }

    [Fact]
    public void Build_TaskWhoseActorsAllRemoved_IsArchived()
    {
        //  会签：u2 独占任务 12，减掉 u2 之后该任务空转 → 必须归档
        var nodeActors = new List<FlwTaskActorInfo> { Actor(11, "u1"), Actor(12, "u2") };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u2" });

        Assert.Equal(new long[] { 12 }, plan.TasksToArchive);
        Assert.Empty(plan.ActorsToRemove);
        Assert.Equal(1, plan.RemovedCount);
    }

    [Fact]
    public void Build_MixedTasks_SplitsArchiveAndRemove()
    {
        //  任务 31 挂 u1+u2，任务 32 只挂 u3：同时减 u2、u3 → 一个删人一个归档
        var nodeActors = new List<FlwTaskActorInfo>
        {
            Actor(31, "u1"), Actor(31, "u2"), Actor(32, "u3")
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u2", "u3" });

        Assert.Equal(new long[] { 32 }, plan.TasksToArchive);
        Assert.Equal(new[] { "u2" }, plan.ActorsToRemove[31]);
        Assert.Equal(2, plan.RemovedCount);
    }

    [Fact]
    public void Build_TargetNotOnNode_ReturnsEmptyPlan()
    {
        var nodeActors = new List<FlwTaskActorInfo> { Actor(41, "u1") };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "someone-else" });

        Assert.Empty(plan.TasksToArchive);
        Assert.Empty(plan.ActorsToRemove);
        Assert.Equal(0, plan.RemovedCount);
    }

    [Fact]
    public void Build_EmptyInputs_ReturnsEmptyPlan()
    {
        Assert.Equal(0, FlwReduceSignPlan.Build(null, new[] { "u1" }).RemovedCount);
        Assert.Equal(0, FlwReduceSignPlan.Build(new List<FlwTaskActorInfo>(), null).RemovedCount);
    }

    [Fact]
    public void Build_SequenceRemoveQueuedOnly_KeepsCurrentActor()
    {
        //  顺签：u1 正在办理，u2/u3 排队。减掉排队的 u2 → 当前人不变，队列只剩 u3
        var nodeActors = new List<FlwTaskActorInfo> { Actor(51, "u1") };
        var queues = new Dictionary<long, List<FlwTaskActorInfo>>
        {
            [51] = new() { Actor(51, "u2"), Actor(51, "u3") }
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u2" }, queues);

        Assert.Empty(plan.TasksToArchive);
        Assert.Empty(plan.ActorsToRemove);
        var reorder = plan.SequenceReorders[51];
        Assert.Null(reorder.PromotedActor);
        Assert.Equal(new[] { "u3" }, reorder.Queue.Select(x => x.ActorId));
        Assert.Equal(1, plan.RemovedCount);
    }

    [Fact]
    public void Build_SequenceRemoveCurrentActor_PromotesQueueHead()
    {
        //  顺签：减掉正在办理的 u1 → 队首 u2 顺延接手，u3 继续排队
        var nodeActors = new List<FlwTaskActorInfo> { Actor(52, "u1") };
        var queues = new Dictionary<long, List<FlwTaskActorInfo>>
        {
            [52] = new() { Actor(52, "u2"), Actor(52, "u3") }
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u1" }, queues);

        var reorder = plan.SequenceReorders[52];
        Assert.Equal("u2", reorder.PromotedActor.ActorId);
        Assert.Equal(new[] { "u3" }, reorder.Queue.Select(x => x.ActorId));
        Assert.Empty(plan.TasksToArchive);
    }

    [Fact]
    public void Build_SequenceRemoveCurrentAndQueue_ArchivesWhenNobodyLeft()
    {
        //  顺签只剩当前人和一个排队者，两人都被减 → 名单空了，任务必须归档
        var nodeActors = new List<FlwTaskActorInfo> { Actor(53, "u1") };
        var queues = new Dictionary<long, List<FlwTaskActorInfo>>
        {
            [53] = new() { Actor(53, "u2") }
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u1", "u2" }, queues);

        Assert.Equal(new long[] { 53 }, plan.TasksToArchive);
        Assert.Empty(plan.SequenceReorders);
        Assert.Equal(2, plan.RemovedCount);
    }

    [Fact]
    public void Build_SequenceRemoveAllQueued_KeepsTaskForCurrentActor()
    {
        //  顺签只剩当前人 u1 和排队者 u2，只减 u2 → 队列清空，u1 办完即流转
        var nodeActors = new List<FlwTaskActorInfo> { Actor(54, "u1") };
        var queues = new Dictionary<long, List<FlwTaskActorInfo>>
        {
            [54] = new() { Actor(54, "u2") }
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u2" }, queues);

        var reorder = plan.SequenceReorders[54];
        Assert.Null(reorder.PromotedActor);
        Assert.Empty(reorder.Queue);
        Assert.Empty(plan.TasksToArchive);
    }

    [Fact]
    public void Build_SequenceTargetNotInQueue_ReturnsEmptyPlan()
    {
        //  顺签节点减一个不在这条链上的人 → 什么都没发生
        var nodeActors = new List<FlwTaskActorInfo> { Actor(55, "u1") };
        var queues = new Dictionary<long, List<FlwTaskActorInfo>>
        {
            [55] = new() { Actor(55, "u2") }
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u9" }, queues);

        Assert.Empty(plan.SequenceReorders);
        Assert.Empty(plan.TasksToArchive);
        Assert.Equal(0, plan.RemovedCount);
    }

    [Fact]
    public void Build_SequenceKeepsOriginalOrder()
    {
        //  顺签是有序审批，重排不能打乱顺序：减掉中间的 u3 之后仍是 u1 → u2 → u4
        var nodeActors = new List<FlwTaskActorInfo> { Actor(56, "u1") };
        var queues = new Dictionary<long, List<FlwTaskActorInfo>>
        {
            [56] = new() { Actor(56, "u2"), Actor(56, "u3"), Actor(56, "u4") }
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u3" }, queues);

        var reorder = plan.SequenceReorders[56];
        Assert.Null(reorder.PromotedActor);
        Assert.Equal(new[] { "u2", "u4" }, reorder.Queue.Select(x => x.ActorId));
    }

    [Fact]
    public void Build_PresetActor_CannotBeReduced()
    {
        //  流程预设审批人不属于「撤销加签」的范围，点名也减不掉
        var nodeActors = new List<FlwTaskActorInfo>
        {
            Actor(61, "preset1", FlwActorSource.Preset),
            Actor(61, "preset2", FlwActorSource.Preset)
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "preset1" });

        Assert.Equal(0, plan.RemovedCount);
        Assert.Empty(plan.TasksToArchive);
        Assert.Empty(plan.ActorsToRemove);
    }

    [Fact]
    public void Build_MixedSource_OnlyReducesAddedSign()
    {
        //  同一任务上预设 + 并加签：减加签人生效，点名预设人无效
        var nodeActors = new List<FlwTaskActorInfo>
        {
            Actor(62, "preset1", FlwActorSource.Preset),
            Actor(62, "added1", FlwActorSource.ConcurrencySign)
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "preset1", "added1" });

        Assert.Equal(new[] { "added1" }, plan.ActorsToRemove[62]);
        Assert.Equal(1, plan.RemovedCount);
    }

    [Fact]
    public void Build_SequencePresetQueued_CannotBeReduced()
    {
        //  顺签排队的人是流程设计时固定的 → 不开放减签，计划必须为空
        var nodeActors = new List<FlwTaskActorInfo> { Actor(63, "u1", FlwActorSource.Preset) };
        var queues = new Dictionary<long, List<FlwTaskActorInfo>>
        {
            [63] = new() { Actor(63, "u2", FlwActorSource.Preset), Actor(63, "u3", FlwActorSource.Preset) }
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "u2" }, queues);

        Assert.Equal(0, plan.RemovedCount);
        Assert.Empty(plan.SequenceReorders);
    }

    [Fact]
    public void Build_SequenceAddedSignInQueue_IsReducible()
    {
        //  顺签队列里的并加签人员仍可撤销（加签只会排在队尾，移除后顺序不变）
        var nodeActors = new List<FlwTaskActorInfo> { Actor(64, "u1", FlwActorSource.Preset) };
        var queues = new Dictionary<long, List<FlwTaskActorInfo>>
        {
            [64] = new() { Actor(64, "u2", FlwActorSource.Preset), Actor(64, "added1") }
        };

        var plan = FlwReduceSignPlan.Build(nodeActors, new[] { "added1" }, queues);

        var reorder = plan.SequenceReorders[64];
        Assert.Null(reorder.PromotedActor);
        Assert.Equal(new[] { "u2" }, reorder.Queue.Select(x => x.ActorId));
        Assert.Equal(1, plan.RemovedCount);
    }
}
