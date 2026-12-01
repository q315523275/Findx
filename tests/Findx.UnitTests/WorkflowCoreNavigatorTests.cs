using Findx.Extensions.WorkflowCore.Engine;
using Findx.Extensions.WorkflowCore.Entity;
using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.UnitTests;

/// <summary>
///     驳回目标与子流程发起参数测试：P0-6「驳回靠猜历史节点」+ P0-5「子流程丢业务锚点」
/// </summary>
public class WorkflowCoreNavigatorTests
{
    /// <summary>
    ///     root → a1 → judge(条件) → [b1 → x1] / [b2 → y1]，judge 后继 after
    /// </summary>
    private const string ConditionModel = """
    {
      "processKey": "cond",
      "root": {
        "nodeName": "发起", "nodeKey": "root", "type": 0,
        "childNode": {
          "nodeName": "一级审批", "nodeKey": "a1", "type": 1,
          "props": { "assignee": [ { "type": "user", "id": "1" } ] },
          "childNode": {
            "nodeName": "条件", "nodeKey": "judge", "type": 3,
            "conditionNodes": [
              { "nodeName": "分支一", "nodeKey": "b1", "type": 3, "props": { "expression": "days <= 3" },
                "childNode": { "nodeName": "分支一审批", "nodeKey": "x1", "type": 1,
                  "props": { "assignee": [ { "type": "user", "id": "2" } ] } } },
              { "nodeName": "其它", "nodeKey": "b2", "type": 3, "props": {},
                "childNode": { "nodeName": "分支二审批", "nodeKey": "y1", "type": 1,
                  "props": { "assignee": [ { "type": "user", "id": "3" } ] } } }
            ],
            "childNode": { "nodeName": "汇聚后审批", "nodeKey": "after", "type": 1,
              "props": { "assignee": [ { "type": "user", "id": "4" } ] } }
          }
        }
      }
    }
    """;

    [Fact]
    public void FindPreviousApprovalNode_LinearChain_ReturnsPredecessor()
    {
        var model = FlwModelParser.Parse("""
        {
          "root": {
            "nodeName": "发起", "nodeKey": "root", "type": 0,
            "childNode": {
              "nodeName": "A", "nodeKey": "a1", "type": 1,
              "props": { "assignee": [ { "type": "user", "id": "1" } ] },
              "childNode": {
                "nodeName": "B", "nodeKey": "a2", "type": 1,
                "props": { "assignee": [ { "type": "user", "id": "2" } ] },
                "childNode": { "nodeName": "C", "nodeKey": "a3", "type": 1,
                  "props": { "assignee": [ { "type": "user", "id": "3" } ] } }
              }
            }
          }
        }
        """);

        Assert.Equal("a2", FlwNodeNavigator.FindPreviousApprovalNode(model, "a3").NodeKey);
        Assert.Equal("a1", FlwNodeNavigator.FindPreviousApprovalNode(model, "a2").NodeKey);
    }

    [Fact]
    public void FindPreviousApprovalNode_FirstApprovalNode_ReturnsNull()
    {
        var model = FlwModelParser.Parse(ConditionModel);

        //  首个审批节点没有前驱：调用方据此把流程判定为"驳回终止"
        Assert.Null(FlwNodeNavigator.FindPreviousApprovalNode(model, "a1"));
    }

    [Fact]
    public void FindPreviousApprovalNode_BranchNode_ReturnsNodeBeforeBranchContainer()
    {
        var model = FlwModelParser.Parse(ConditionModel);

        //  分支内的 x1 不能回退到兄弟分支的 y1，应回到分支容器之前的 a1
        var previous = FlwNodeNavigator.FindPreviousApprovalNode(model, "x1");

        Assert.NotNull(previous);
        Assert.Equal("a1", previous.NodeKey);
    }

    [Fact]
    public void FindPreviousApprovalNode_OtherBranchNode_AlsoReturnsNodeBeforeContainer()
    {
        var model = FlwModelParser.Parse(ConditionModel);

        Assert.Equal("a1", FlwNodeNavigator.FindPreviousApprovalNode(model, "y1").NodeKey);
    }

    [Fact]
    public void FindPreviousApprovalNode_NodeAfterBranch_ReturnsNodeBeforeContainer()
    {
        var model = FlwModelParser.Parse(ConditionModel);

        Assert.Equal("a1", FlwNodeNavigator.FindPreviousApprovalNode(model, "after").NodeKey);
    }

    [Fact]
    public void FindPreviousApprovalNode_UnknownNode_ReturnsNull()
    {
        var model = FlwModelParser.Parse(ConditionModel);

        Assert.Null(FlwNodeNavigator.FindPreviousApprovalNode(model, "not-exist"));
    }

    [Fact]
    public void Create_ChildStartArgs_InheritsBusinessAnchor()
    {
        var parent = new FlwInstanceInfo
        {
            Id = 1001,
            BusinessType = "pms.order",
            BusinessId = 88,
            BusinessCode = "PO-20261124-001",
            Priority = 3,
            Creator = "张三",
            CreatorId = 7
        };
        var process = new FlwProcessInfo { Id = 2002, Code = "purchase.child", Name = "采购子流程", Status = 1 };

        var args = FlwChildStartArgs.Create(parent, new Dictionary<string, object>(), new FlwCreator("7", "张三"), process);

        Assert.Equal("pms.order", args.BusinessType);
        Assert.Equal(88, args.BusinessId);
        Assert.Equal("PO-20261124-001", args.BusinessKey);
        Assert.Equal(3, args.Priority);
        Assert.Equal("purchase.child", args.ProcessKey);
        Assert.Equal(2002, args.ProcessId);
    }

    [Fact]
    public void Create_ChildStartArgs_CopiesVariablesSoParentIsIsolated()
    {
        var parent = new FlwInstanceInfo { Id = 1001, Creator = "张三", CreatorId = 7 };
        var parentVariables = new Dictionary<string, object> { ["amount"] = 100m };
        var process = new FlwProcessInfo { Id = 2002, Code = "child", Name = "子流程", Status = 1 };

        var args = FlwChildStartArgs.Create(parent, parentVariables, new FlwCreator("7", "张三"), process);
        args.Variables["amount"] = 999m;

        //  子流程写变量不能污染父流程内存态
        Assert.NotSame(parentVariables, args.Variables);
        Assert.Equal(100m, parentVariables["amount"]);
        Assert.Equal(999m, args.Variables["amount"]);
    }

    [Fact]
    public void Create_ChildStartArgs_NullOperator_FallsBackToInstanceCreator()
    {
        var parent = new FlwInstanceInfo { Id = 1001, Creator = "李四", CreatorId = 9 };
        var process = new FlwProcessInfo { Id = 2002, Code = "child", Name = "子流程", Status = 1 };

        var args = FlwChildStartArgs.Create(parent, null, null, process);

        Assert.NotNull(args.Creator);
        Assert.Equal("9", args.Creator.Id);
        Assert.Equal("李四", args.Creator.Name);
        Assert.Empty(args.Variables);
    }
}
