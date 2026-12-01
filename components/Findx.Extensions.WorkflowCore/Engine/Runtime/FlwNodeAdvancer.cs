using Findx.Extensions.WorkflowCore.Enums;
using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Engine.Runtime;

/// <summary>
///     节点流转判定：把一个节点办结后"下一步去哪"的决定从引擎的 IO 流程里剥出来
///     <para>纯函数：只读模型与流程变量，不碰数据库，因此可以脱离存储层验证汇聚语义</para>
/// </summary>
public static class FlwNodeAdvancer
{
    /// <summary>
    ///     判定节点办结后的去向
    /// </summary>
    /// <param name="model">流程模型</param>
    /// <param name="node">刚办结的节点</param>
    /// <param name="variables">流程变量（并行汇聚会就地记录已到达的分支，调用方负责落库）</param>
    public static FlwAdvance Decide(FlwModel model, FlwNodeModel node, IDictionary<string, object> variables)
    {
        if (node == null) return FlwAdvance.Complete();

        //  顺序后继
        if (node.ChildNode != null) return FlwAdvance.ToNode(node.ChildNode);

        //  分支末端：条件分支直接进入分支节点的后继；并行/包容需等全部选中分支到达
        if (string.IsNullOrWhiteSpace(node.BranchParentKey) || string.IsNullOrWhiteSpace(node.BranchRootKey))
            return FlwAdvance.Complete();

        var parent = FindNode(model, node.BranchParentKey);
        if (parent == null) return FlwAdvance.Complete();

        if (parent.Type == FlwNodeType.Condition) return FlwAdvance.ToNode(parent.ChildNode);

        if (parent.Type == FlwNodeType.Parallel || parent.Type == FlwNodeType.Inclusive)
        {
            return FlwJoinState.ArriveAndCheckJoined(variables, parent.NodeKey, node.BranchRootKey)
                ? FlwAdvance.ToNode(parent.ChildNode)
                : FlwAdvance.WaitJoin();
        }

        return FlwAdvance.Complete();
    }

    private static FlwNodeModel FindNode(FlwModel model, string nodeKey)
    {
        if (model?.Root == null || string.IsNullOrWhiteSpace(nodeKey)) return null;
        return model.Root.Traverse().FirstOrDefault(x => x.NodeKey == nodeKey);
    }
}
