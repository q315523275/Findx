using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.UnitTests;

/// <summary>
///     默认办理人解析测试
///     <para>锁住三类边界：creator 取发起人、superior 跳过、类型缺失仍按用户处理（兼容老配置），
///     而类型写错则跳过而不是派给一个不存在的人</para>
/// </summary>
public class WorkflowCoreActorProviderTests
{
    private static FlwActorResolveContext Context(params FlwActorModel[] assignees)
    {
        return new FlwActorResolveContext
        {
            Instance = new FlwInstanceInfo { Id = 1, Creator = "张三", CreatorId = 7 },
            Node = new FlwNodeModel
            {
                NodeKey = "n1",
                NodeName = "审批",
                Type = FlwNodeType.Approval,
                Props = new FlwNodeProps { Assignee = assignees.ToList() }
            },
            Creator = new FlwCreator("7", "张三")
        };
    }

    private static FlwActorModel Actor(string type, string id, string name = null)
    {
        return new FlwActorModel { Type = type, Id = id, Name = name ?? $"名{id}" };
    }

    private static async Task<List<FlwTaskActorInfo>> Resolve(params FlwActorModel[] assignees)
    {
        return await new DefaultFlwActorProvider().ResolveAsync(Context(assignees));
    }

    [Fact]
    public async Task Resolve_Creator_UsesInstanceCreator()
    {
        var actors = await Resolve(Actor("creator", null));

        var actor = Assert.Single(actors);
        Assert.Equal("7", actor.ActorId);
        Assert.Equal("张三", actor.ActorName);
        Assert.Equal(FlwActorType.User, actor.ActorType);
    }

    [Fact]
    public async Task Resolve_Superior_IsSkipped()
    {
        var actors = await Resolve(Actor("superior", "9"));

        Assert.Empty(actors);
    }

    [Fact]
    public async Task Resolve_MixedTypes_MapsEachActorType()
    {
        var actors = await Resolve(
            Actor("user", "1"),
            Actor("role", "admin"),
            Actor("dept", "d1"),
            Actor("department", "d2"));

        Assert.Equal(4, actors.Count);
        Assert.Equal(FlwActorType.User, actors[0].ActorType);
        Assert.Equal(FlwActorType.Role, actors[1].ActorType);
        Assert.Equal(FlwActorType.Department, actors[2].ActorType);
        Assert.Equal(FlwActorType.Department, actors[3].ActorType);
    }

    [Fact]
    public async Task Resolve_MissingType_FallsBackToUser()
    {
        //  历史配置可能不写 type，必须继续按用户处理，否则升级后这些节点会"无人可办"
        var actors = await Resolve(Actor(null, "1"));

        var actor = Assert.Single(actors);
        Assert.Equal(FlwActorType.User, actor.ActorType);
    }

    [Fact]
    public async Task Resolve_UnknownType_IsSkipped()
    {
        var actors = await Resolve(Actor("manager", "1"), Actor("user", "2"));

        var actor = Assert.Single(actors);
        Assert.Equal("2", actor.ActorId);
    }

    [Fact]
    public async Task Resolve_ActorWithoutId_IsSkipped()
    {
        var actors = await Resolve(Actor("user", "  "), Actor("user", "2"));

        var actor = Assert.Single(actors);
        Assert.Equal("2", actor.ActorId);
    }

    [Fact]
    public async Task Resolve_DuplicateActors_AreDeduped()
    {
        var actors = await Resolve(Actor("user", "1"), Actor("user", "1", "另一个名字"));

        Assert.Single(actors);
    }

    [Fact]
    public async Task Resolve_ZeroWeight_NormalizesToOne()
    {
        var actorModel = Actor("user", "1");
        actorModel.Weight = 0;

        var actors = await Resolve(actorModel);

        Assert.Equal(1, Assert.Single(actors).Weight);
    }

    [Fact]
    public async Task Resolve_NoAssignee_ReturnsEmpty()
    {
        var context = new FlwActorResolveContext
        {
            Instance = new FlwInstanceInfo { Id = 1 },
            Node = new FlwNodeModel { NodeKey = "n1", Type = FlwNodeType.Approval, Props = new FlwNodeProps() }
        };

        var actors = await new DefaultFlwActorProvider().ResolveAsync(context);

        Assert.Empty(actors);
    }
}
