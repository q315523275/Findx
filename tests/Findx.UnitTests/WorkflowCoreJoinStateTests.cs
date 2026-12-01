using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Models;
using Findx.Extensions.WorkflowCore.Storage;

namespace Findx.UnitTests;

/// <summary>
///     并行/包容分支汇聚测试：P0-2「第一个到达的分支直接放行」的验收标准
///     <para>核心断言：两次"分支到达"必须发生在两次独立的序列化往返之间——
///     这模拟了真实场景下两个审批人在两个请求里办理。汇聚状态只有随实例变量落库才可能存活。</para>
/// </summary>
public class WorkflowCoreJoinStateTests
{
    /// <summary>
    ///     root → parallel(p1: b1 / b2) → joinNode
    /// </summary>
    private const string ParallelModel = """
    {
      "processKey": "parallel",
      "root": {
        "nodeName": "发起", "nodeKey": "root", "type": 0,
        "childNode": {
          "nodeName": "并行", "nodeKey": "p1", "type": 4,
          "parallelNodes": [
            { "nodeName": "分支A", "nodeKey": "b1", "type": 4 },
            { "nodeName": "分支B", "nodeKey": "b2", "type": 4 }
          ],
          "childNode": {
            "nodeName": "汇聚后审批", "nodeKey": "after", "type": 1,
            "props": { "assignee": [ { "type": "user", "id": "9" } ] }
          }
        }
      }
    }
    """;

    private static FlwModel ParseParallel()
    {
        return FlwModelParser.Parse(ParallelModel);
    }

    [Fact]
    public void Initialize_RecordsSelectedBranchesAndEmptyJoined()
    {
        var variables = new Dictionary<string, object>();

        FlwJoinState.Initialize(variables, "p1", new[] { "b1", "b2" });

        var expected = Assert.IsAssignableFrom<IEnumerable<string>>(variables["__branches__p1"]);
        Assert.Equal(new[] { "b1", "b2" }, expected);
        var joined = Assert.IsAssignableFrom<IEnumerable<string>>(variables["__join__p1"]);
        Assert.Empty(joined);
    }

    [Fact]
    public void ArriveAndCheckJoined_FirstBranch_ReturnsFalse()
    {
        var variables = new Dictionary<string, object>();
        FlwJoinState.Initialize(variables, "p1", new[] { "b1", "b2" });

        Assert.False(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b1"));
    }

    [Fact]
    public void ArriveAndCheckJoined_AllBranches_ReturnsTrue()
    {
        var variables = new Dictionary<string, object>();
        FlwJoinState.Initialize(variables, "p1", new[] { "b1", "b2" });

        Assert.False(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b1"));
        Assert.True(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b2"));
    }

    [Fact]
    public void ArriveAndCheckJoined_DuplicateArrival_StillWaitsForOthers()
    {
        var variables = new Dictionary<string, object>();
        FlwJoinState.Initialize(variables, "p1", new[] { "b1", "b2" });

        Assert.False(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b1"));
        Assert.False(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b1"));
    }

    [Fact]
    public void ArriveAndCheckJoined_AfterJoined_ResetsForNextRound()
    {
        var variables = new Dictionary<string, object>();
        FlwJoinState.Initialize(variables, "p1", new[] { "b1", "b2" });
        FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b1");
        Assert.True(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b2"));

        //  汇聚完成后再来一条分支（例如流程被驳回到分支区域重新走），必须重新累积而不是直接放行
        Assert.False(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b1"));
    }

    [Fact]
    public void ArriveAndCheckJoined_Uninitialized_ReturnsTrue()
    {
        //  兼容正在进行中的老实例：没有 __branches__ 标记时宁可放行，也不能让它卡死在汇聚点
        var variables = new Dictionary<string, object>();

        Assert.True(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b1"));
    }

    [Fact]
    public void JoinState_SurvivesJsonRoundTrip()
    {
        var variables = new Dictionary<string, object>();
        FlwJoinState.Initialize(variables, "p1", new[] { "b1", "b2" });

        //  第一个分支到达后落库 → 第二个请求重新加载
        Assert.False(FlwJoinState.ArriveAndCheckJoined(variables, "p1", "b1"));
        var reloaded = FlwJsonHelper.DeserializeVariables(FlwJsonHelper.Serialize(variables));

        Assert.Contains("__branches__p1", reloaded.Keys);
        Assert.True(FlwJoinState.ArriveAndCheckJoined(reloaded, "p1", "b2"));
    }

    [Fact]
    public void Decide_LinearNodeWithChild_GoesToChild()
    {
        var model = ParseParallel();
        var node = model.Root.ChildNode;
        var variables = new Dictionary<string, object>();

        var decision = FlwNodeAdvancer.Decide(model, node, variables);

        Assert.Equal(FlwNodeOutcome.Advance, decision.Outcome);
        Assert.Equal("after", decision.Node.NodeKey);
    }

    [Fact]
    public void Decide_FirstBranchArrival_WaitsForOtherBranches()
    {
        var model = ParseParallel();
        var index = FlwModelIndex.Build(model);
        var branchA = index.Find("b1");
        var variables = new Dictionary<string, object>();
        FlwJoinState.Initialize(variables, "p1", new[] { "b1", "b2" });

        var decision = FlwNodeAdvancer.Decide(model, branchA, variables);

        Assert.Equal(FlwNodeOutcome.WaitJoin, decision.Outcome);
    }

    [Fact]
    public void Decide_SecondBranchArrivalAcrossRequests_GoesToJoinNode()
    {
        var model = ParseParallel();
        var index = FlwModelIndex.Build(model);
        var variables = new Dictionary<string, object>();
        FlwJoinState.Initialize(variables, "p1", new[] { "b1", "b2" });

        //  第一个请求：分支 A 到达并落库
        Assert.Equal(FlwNodeOutcome.WaitJoin, FlwNodeAdvancer.Decide(model, index.Find("b1"), variables).Outcome);
        var reloaded = FlwJsonHelper.DeserializeVariables(FlwJsonHelper.Serialize(variables));

        //  第二个请求：分支 B 到达，此时才允许进入汇聚后节点
        var decision = FlwNodeAdvancer.Decide(model, index.Find("b2"), reloaded);

        Assert.Equal(FlwNodeOutcome.Advance, decision.Outcome);
        Assert.Equal("after", decision.Node.NodeKey);
    }

    [Fact]
    public void Decide_TerminalNodeWithoutBranch_Completes()
    {
        var model = FlwModelParser.Parse("""
        {
          "root": {
            "nodeName": "发起", "nodeKey": "root", "type": 0,
            "childNode": { "nodeName": "审批", "nodeKey": "a1", "type": 1,
              "props": { "assignee": [ { "type": "user", "id": "1" } ] } }
          }
        }
        """);
        var variables = new Dictionary<string, object>();

        var decision = FlwNodeAdvancer.Decide(model, model.Root.ChildNode, variables);

        Assert.Equal(FlwNodeOutcome.Complete, decision.Outcome);
    }

    [Fact]
    public void Decide_NullNode_Completes()
    {
        var decision = FlwNodeAdvancer.Decide(ParseParallel(), null, new Dictionary<string, object>());

        Assert.Equal(FlwNodeOutcome.Complete, decision.Outcome);
    }
}
