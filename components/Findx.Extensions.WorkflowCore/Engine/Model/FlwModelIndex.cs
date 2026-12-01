using Findx.Extensions.WorkflowCore.Models;

namespace Findx.Extensions.WorkflowCore.Engine.Model;

/// <summary>
///     流程模型索引：一次性建立 nodeKey → 节点 / 父节点 的映射，
///     供"驳回目标""拓扑前驱"这类需要沿树反向查找的场景使用，避免反复遍历整棵树。
/// </summary>
public sealed class FlwModelIndex
{
    private readonly Dictionary<string, FlwNodeModel> _nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FlwNodeModel> _parents = new(StringComparer.Ordinal);

    private FlwModelIndex() { }

    /// <summary>
    ///     建立索引
    /// </summary>
    /// <param name="model">已解析的流程模型</param>
    public static FlwModelIndex Build(FlwModel model)
    {
        var index = new FlwModelIndex();
        if (model?.Root != null) index.Walk(model.Root, null);
        return index;
    }

    /// <summary>
    ///     全部节点（按遍历顺序）
    /// </summary>
    public IEnumerable<FlwNodeModel> Nodes => _nodes.Values;

    /// <summary>
    ///     按 nodeKey 取节点，不存在返回 null
    /// </summary>
    public FlwNodeModel Find(string nodeKey)
    {
        if (string.IsNullOrWhiteSpace(nodeKey)) return null;
        return _nodes.TryGetValue(nodeKey, out var node) ? node : null;
    }

    /// <summary>
    ///     取父节点：后继链上的上一个节点，或所属分支的容器节点
    /// </summary>
    public FlwNodeModel ParentOf(string nodeKey)
    {
        if (string.IsNullOrWhiteSpace(nodeKey)) return null;
        return _parents.TryGetValue(nodeKey, out var parent) ? parent : null;
    }

    /// <summary>
    ///     拓扑前驱：分支首项的前驱是"分支容器的前驱"，其余节点就是自己的父节点
    /// </summary>
    public FlwNodeModel Predecessor(FlwNodeModel node)
    {
        if (node == null) return null;

        var isBranchRoot = !string.IsNullOrWhiteSpace(node.BranchParentKey)
                           && string.Equals(node.BranchRootKey, node.NodeKey, StringComparison.Ordinal);
        if (isBranchRoot)
        {
            var container = Find(node.BranchParentKey);
            return container == null ? null : Predecessor(container);
        }

        return ParentOf(node.NodeKey);
    }

    private void Walk(FlwNodeModel node, FlwNodeModel parent)
    {
        if (string.IsNullOrWhiteSpace(node.NodeKey)) return;
        _nodes[node.NodeKey] = node;
        if (parent != null) _parents[node.NodeKey] = parent;

        foreach (var branch in node.GetBranchNodes()) Walk(branch, node);
        if (node.ChildNode != null) Walk(node.ChildNode, node);
    }
}
