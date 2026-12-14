using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Civitas.Core.Progression;

/// <summary>
/// Validated directed acyclic progression graph governing Technology, Culture, and Laws nodes,
/// mutually exclusive branching forks, and cross-tree constraints.
/// </summary>
public sealed class ProgressionGraph
{
    private readonly IReadOnlyList<ProgressionNode> _nodes;
    private readonly Dictionary<string, ProgressionNode> _nodesById;
    private readonly Dictionary<string, IReadOnlyList<ProgressionNode>> _exclusivePeersById;
    private readonly Dictionary<string, IReadOnlyList<ProgressionNode>> _dependentsById;
    private readonly Dictionary<string, IReadOnlyList<ProgressionNode>> _directlyForbidsById;

    /// <summary>
    /// Initializes and strictly validates a <see cref="ProgressionGraph"/> from <paramref name="nodes"/>.
    /// </summary>
    public ProgressionGraph(IEnumerable<ProgressionNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        var nodeList = new List<ProgressionNode>();
        _nodesById = new Dictionary<string, ProgressionNode>(StringComparer.Ordinal);

        foreach (ProgressionNode? node in nodes)
        {
            if (node is null)
            {
                throw new ArgumentException("Progression nodes collection must not contain null entries.", nameof(nodes));
            }

            if (!_nodesById.TryAdd(node.Id, node))
            {
                throw new ArgumentException($"Duplicate progression node id '{node.Id}'.", nameof(nodes));
            }

            nodeList.Add(node);
        }

        ValidateReferences(nodeList, nameof(nodes));
        ValidateExclusiveGroupsAndSymmetry(nodeList, nameof(nodes));
        List<ProgressionNode> postOrder = ValidateAcyclicPrerequisites(nodeList, nameof(nodes));

        _exclusivePeersById = BuildExclusivePeersIndex(nodeList);
        ValidateNoContradictoryPrerequisites(nodeList, postOrder, nameof(nodes));

        _dependentsById = BuildDependentsIndex(nodeList);
        _directlyForbidsById = BuildDirectlyForbidsIndex(nodeList);
        _nodes = Array.AsReadOnly(nodeList.ToArray());
    }

    /// <summary>
    /// Gets all progression nodes in canonical catalog order.
    /// </summary>
    public IReadOnlyList<ProgressionNode> Nodes => _nodes;

    /// <summary>
    /// Returns whether a node with <paramref name="nodeId"/> exists in this graph.
    /// </summary>
    public bool Contains(string nodeId) =>
        !string.IsNullOrWhiteSpace(nodeId) && _nodesById.ContainsKey(nodeId);

    /// <summary>
    /// Attempts to retrieve the <see cref="ProgressionNode"/> with identifier <paramref name="nodeId"/>.
    /// </summary>
    public bool TryGetNode(string nodeId, [NotNullWhen(true)] out ProgressionNode? node)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            node = null;
            return false;
        }

        return _nodesById.TryGetValue(nodeId, out node);
    }

    /// <summary>
    /// Retrieves the <see cref="ProgressionNode"/> with identifier <paramref name="nodeId"/>,
    /// throwing if null/whitespace or missing.
    /// </summary>
    public ProgressionNode GetNode(string nodeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);

        if (!_nodesById.TryGetValue(nodeId, out ProgressionNode? node))
        {
            throw new KeyNotFoundException($"Unknown progression node id '{nodeId}'.");
        }

        return node;
    }

    /// <summary>
    /// Returns all nodes in the specified <paramref name="tree"/>, optionally filtered by <paramref name="era"/>.
    /// </summary>
    public IReadOnlyList<ProgressionNode> GetNodesInTree(ProgressionTreeKind tree, ProgressionEra? era = null)
    {
        if (!Enum.IsDefined(tree))
        {
            throw new ArgumentOutOfRangeException(nameof(tree), tree, "ProgressionTreeKind must be a defined enum value.");
        }

        if (era.HasValue && !Enum.IsDefined(era.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(era), era, "ProgressionEra must be a defined enum value.");
        }

        var result = new List<ProgressionNode>();
        foreach (ProgressionNode node in _nodes)
        {
            if (node.Tree == tree && (!era.HasValue || node.Era == era.Value))
            {
                result.Add(node);
            }
        }

        return Array.AsReadOnly(result.ToArray());
    }

    /// <summary>
    /// Returns all same-tree nodes mutually exclusive with <paramref name="nodeId"/>
    /// (via <see cref="ProgressionNode.ExclusiveBranchGroupId"/> or <see cref="ProgressionNode.ExcludesNodeIds"/>).
    /// </summary>
    public IReadOnlyList<ProgressionNode> GetExclusivePeers(string nodeId)
    {
        _ = GetNode(nodeId);
        return _exclusivePeersById[nodeId];
    }

    /// <summary>
    /// Returns all nodes that list <paramref name="prerequisiteNodeId"/> in <see cref="ProgressionNode.RequiresNodeIds"/>.
    /// </summary>
    public IReadOnlyList<ProgressionNode> GetDependentNodes(string prerequisiteNodeId)
    {
        _ = GetNode(prerequisiteNodeId);
        return _dependentsById[prerequisiteNodeId];
    }

    /// <summary>
    /// Returns all cross-tree nodes that list <paramref name="blockerNodeId"/> in <see cref="ProgressionNode.ForbiddenByNodeIds"/>.
    /// </summary>
    public IReadOnlyList<ProgressionNode> GetDirectlyForbiddenNodes(string blockerNodeId)
    {
        _ = GetNode(blockerNodeId);
        return _directlyForbidsById[blockerNodeId];
    }

    private void ValidateReferences(List<ProgressionNode> nodeList, string paramName)
    {
        foreach (ProgressionNode node in nodeList)
        {
            ValidateReferenceList(node, node.RequiresNodeIds, "RequiresNodeIds", paramName);
            ValidateReferenceList(node, node.ExcludesNodeIds, "ExcludesNodeIds", paramName);
            ValidateReferenceList(node, node.ForbiddenByNodeIds, "ForbiddenByNodeIds", paramName);
        }
    }

    private void ValidateReferenceList(
        ProgressionNode owner,
        IReadOnlyList<string> references,
        string relationName,
        string paramName)
    {
        foreach (string refId in references)
        {
            if (string.Equals(refId, owner.Id, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"Progression node '{owner.Id}' cannot reference itself in {relationName}.",
                    paramName);
            }

            if (!_nodesById.TryGetValue(refId, out ProgressionNode? target))
            {
                throw new ArgumentException(
                    $"Progression node '{owner.Id}' references unknown node '{refId}' in {relationName}.",
                    paramName);
            }

            if (string.Equals(relationName, "ExcludesNodeIds", StringComparison.Ordinal) &&
                target.Tree != owner.Tree)
            {
                throw new ArgumentException(
                    $"Progression node '{owner.Id}' ({owner.Tree}) cannot exclude '{refId}' ({target.Tree}) via ExcludesNodeIds; cross-tree exclusions must use ForbiddenByNodeIds.",
                    paramName);
            }

            if (string.Equals(relationName, "ForbiddenByNodeIds", StringComparison.Ordinal) &&
                target.Tree == owner.Tree)
            {
                throw new ArgumentException(
                    $"Progression node '{owner.Id}' ({owner.Tree}) cannot reference same-tree node '{refId}' in ForbiddenByNodeIds; use ExclusiveBranchGroupId or ExcludesNodeIds.",
                    paramName);
            }
        }
    }

    private void ValidateExclusiveGroupsAndSymmetry(List<ProgressionNode> nodeList, string paramName)
    {
        var groups = new Dictionary<string, List<ProgressionNode>>(StringComparer.Ordinal);

        foreach (ProgressionNode node in nodeList)
        {
            if (node.ExclusiveBranchGroupId is { } groupId)
            {
                if (!groups.TryGetValue(groupId, out List<ProgressionNode>? members))
                {
                    members = [];
                    groups[groupId] = members;
                }

                members.Add(node);
            }

            foreach (string excludedId in node.ExcludesNodeIds)
            {
                ProgressionNode peer = _nodesById[excludedId];
                if (!ContainsOrdinal(peer.ExcludesNodeIds, node.Id))
                {
                    throw new ArgumentException(
                        $"Exclusive branch relation between '{node.Id}' and '{excludedId}' must be symmetric.",
                        paramName);
                }
            }
        }

        foreach ((string groupId, List<ProgressionNode> members) in groups)
        {
            if (members.Count < 2)
            {
                throw new ArgumentException(
                    $"Exclusive branch group '{groupId}' must contain at least 2 nodes, but found {members.Count}.",
                    paramName);
            }

            ProgressionTreeKind expectedTree = members[0].Tree;
            for (int i = 0; i < members.Count; i++)
            {
                ProgressionNode member = members[i];
                if (member.Tree != expectedTree)
                {
                    throw new ArgumentException(
                        $"Exclusive branch group '{groupId}' mixes trees ({expectedTree} and {member.Tree}); every fork must stay within one tree.",
                        paramName);
                }

                if (member.ExcludesNodeIds.Count > 0)
                {
                    for (int j = 0; j < members.Count; j++)
                    {
                        if (i != j && !ContainsOrdinal(member.ExcludesNodeIds, members[j].Id))
                        {
                            throw new ArgumentException(
                                $"Node '{member.Id}' in exclusive group '{groupId}' declares ExcludesNodeIds but omits group peer '{members[j].Id}'.",
                                paramName);
                        }
                    }
                }
            }
        }
    }

    private List<ProgressionNode> ValidateAcyclicPrerequisites(List<ProgressionNode> nodeList, string paramName)
    {
        // 0 = unvisited, 1 = visiting, 2 = visited (iterative DFS prevents stack overflow on deep graphs)
        var visitState = new Dictionary<string, int>(nodeList.Count, StringComparer.Ordinal);
        var postOrder = new List<ProgressionNode>(nodeList.Count);
        var stack = new Stack<(ProgressionNode Node, int NextPrereqIndex)>();

        foreach (ProgressionNode start in nodeList)
        {
            if (visitState.GetValueOrDefault(start.Id) != 0)
            {
                continue;
            }

            visitState[start.Id] = 1;
            stack.Push((start, 0));

            while (stack.Count > 0)
            {
                (ProgressionNode current, int idx) = stack.Pop();
                if (idx < current.RequiresNodeIds.Count)
                {
                    stack.Push((current, idx + 1));
                    string reqId = current.RequiresNodeIds[idx];
                    int reqState = visitState.GetValueOrDefault(reqId);
                    if (reqState == 1)
                    {
                        throw new ArgumentException(
                            $"Cycle detected in progression prerequisites involving '{current.Id}' and '{reqId}'.",
                            paramName);
                    }

                    if (reqState == 0)
                    {
                        visitState[reqId] = 1;
                        stack.Push((_nodesById[reqId], 0));
                    }
                }
                else
                {
                    visitState[current.Id] = 2;
                    postOrder.Add(current);
                }
            }
        }

        return postOrder;
    }

    private static Dictionary<string, IReadOnlyList<ProgressionNode>> BuildExclusivePeersIndex(List<ProgressionNode> nodeList)
    {
        var peersById = new Dictionary<string, IReadOnlyList<ProgressionNode>>(nodeList.Count, StringComparer.Ordinal);
        var byGroup = new Dictionary<string, List<ProgressionNode>>(StringComparer.Ordinal);

        foreach (ProgressionNode node in nodeList)
        {
            if (node.ExclusiveBranchGroupId is { } groupId)
            {
                if (!byGroup.TryGetValue(groupId, out List<ProgressionNode>? list))
                {
                    list = [];
                    byGroup[groupId] = list;
                }

                list.Add(node);
            }
        }

        foreach (ProgressionNode node in nodeList)
        {
            var peerIds = new HashSet<string>(StringComparer.Ordinal);
            if (node.ExclusiveBranchGroupId is { } groupId)
            {
                foreach (ProgressionNode member in byGroup[groupId])
                {
                    if (!string.Equals(member.Id, node.Id, StringComparison.Ordinal))
                    {
                        peerIds.Add(member.Id);
                    }
                }
            }

            foreach (string excludedId in node.ExcludesNodeIds)
            {
                peerIds.Add(excludedId);
            }

            var orderedPeers = new List<ProgressionNode>(peerIds.Count);
            foreach (ProgressionNode candidate in nodeList)
            {
                if (peerIds.Contains(candidate.Id))
                {
                    orderedPeers.Add(candidate);
                }
            }

            peersById[node.Id] = orderedPeers.Count == 0
                ? Array.AsReadOnly(Array.Empty<ProgressionNode>())
                : Array.AsReadOnly(orderedPeers.ToArray());
        }

        return peersById;
    }

    private void ValidateNoContradictoryPrerequisites(
        List<ProgressionNode> nodeList,
        List<ProgressionNode> postOrder,
        string paramName)
    {
        var conflictTargetsById = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (ProgressionNode left in nodeList)
        {
            foreach (ProgressionNode peer in _exclusivePeersById[left.Id])
            {
                AddConflictTarget(conflictTargetsById, left.Id, peer.Id);
            }

            foreach (string blockerId in left.ForbiddenByNodeIds)
            {
                AddConflictTarget(conflictTargetsById, left.Id, blockerId);
                AddConflictTarget(conflictTargetsById, blockerId, left.Id);
            }
        }

        if (conflictTargetsById.Count == 0)
        {
            return;
        }

        var conflictIds = new List<string>(conflictTargetsById.Count);
        var conflictBitById = new Dictionary<string, int>(conflictTargetsById.Count, StringComparer.Ordinal);
        foreach (string id in conflictTargetsById.Keys)
        {
            conflictBitById[id] = conflictIds.Count;
            conflictIds.Add(id);
        }

        int wordCount = (conflictIds.Count + 63) / 64;
        var conflictMasks = new ulong[conflictIds.Count * wordCount];
        for (int ci = 0; ci < conflictIds.Count; ci++)
        {
            foreach (string targetId in conflictTargetsById[conflictIds[ci]])
            {
                int cj = conflictBitById[targetId];
                conflictMasks[(ci * wordCount) + (cj >> 6)] |= 1UL << (cj & 63);
            }
        }

        var nodeIndexById = new Dictionary<string, int>(nodeList.Count, StringComparer.Ordinal);
        var ancestorMasks = new ulong[nodeList.Count * wordCount];
        var forbiddenMasks = new ulong[nodeList.Count * wordCount];
        for (int i = 0; i < nodeList.Count; i++)
        {
            string id = nodeList[i].Id;
            nodeIndexById[id] = i;
            if (conflictBitById.TryGetValue(id, out int ci))
            {
                int uBase = i * wordCount;
                ancestorMasks[uBase + (ci >> 6)] |= 1UL << (ci & 63);
                int cBase = ci * wordCount;
                for (int w = 0; w < wordCount; w++)
                {
                    forbiddenMasks[uBase + w] |= conflictMasks[cBase + w];
                }
            }
        }

        foreach (ProgressionNode node in postOrder)
        {
            int uBase = nodeIndexById[node.Id] * wordCount;
            foreach (string reqId in node.RequiresNodeIds)
            {
                int rBase = nodeIndexById[reqId] * wordCount;
                for (int w = 0; w < wordCount; w++)
                {
                    ancestorMasks[uBase + w] |= ancestorMasks[rBase + w];
                    forbiddenMasks[uBase + w] |= forbiddenMasks[rBase + w];
                }
            }

            for (int w = 0; w < wordCount; w++)
            {
                ulong hit = ancestorMasks[uBase + w] & forbiddenMasks[uBase + w];
                if (hit != 0)
                {
                    int cj = (w << 6) + BitOperations.TrailingZeroCount(hit);
                    string rightId = conflictIds[cj];
                    foreach (string leftId in conflictTargetsById[rightId])
                    {
                        int ci = conflictBitById[leftId];
                        if ((ancestorMasks[uBase + (ci >> 6)] & (1UL << (ci & 63))) != 0)
                        {
                            throw new ArgumentException(
                                $"Progression node '{node.Id}' has contradictory prerequisites involving '{leftId}' and '{rightId}'.",
                                paramName);
                        }
                    }
                }
            }
        }
    }

    private static void AddConflictTarget(Dictionary<string, List<string>> map, string sourceId, string targetId)
    {
        if (!map.TryGetValue(sourceId, out List<string>? list))
        {
            list = [];
            map[sourceId] = list;
        }

        list.Add(targetId);
    }

    private static Dictionary<string, IReadOnlyList<ProgressionNode>> BuildDependentsIndex(List<ProgressionNode> nodeList)
    {
        var builders = new Dictionary<string, List<ProgressionNode>>(nodeList.Count, StringComparer.Ordinal);
        foreach (ProgressionNode node in nodeList)
        {
            builders[node.Id] = [];
        }

        foreach (ProgressionNode node in nodeList)
        {
            foreach (string reqId in node.RequiresNodeIds)
            {
                builders[reqId].Add(node);
            }
        }

        var result = new Dictionary<string, IReadOnlyList<ProgressionNode>>(nodeList.Count, StringComparer.Ordinal);
        foreach ((string id, List<ProgressionNode> list) in builders)
        {
            result[id] = list.Count == 0
                ? Array.AsReadOnly(Array.Empty<ProgressionNode>())
                : Array.AsReadOnly(list.ToArray());
        }

        return result;
    }

    private static Dictionary<string, IReadOnlyList<ProgressionNode>> BuildDirectlyForbidsIndex(List<ProgressionNode> nodeList)
    {
        var builders = new Dictionary<string, List<ProgressionNode>>(nodeList.Count, StringComparer.Ordinal);
        foreach (ProgressionNode node in nodeList)
        {
            builders[node.Id] = [];
        }

        foreach (ProgressionNode node in nodeList)
        {
            foreach (string blockerId in node.ForbiddenByNodeIds)
            {
                builders[blockerId].Add(node);
            }
        }

        var result = new Dictionary<string, IReadOnlyList<ProgressionNode>>(nodeList.Count, StringComparer.Ordinal);
        foreach ((string id, List<ProgressionNode> list) in builders)
        {
            result[id] = list.Count == 0
                ? Array.AsReadOnly(Array.Empty<ProgressionNode>())
                : Array.AsReadOnly(list.ToArray());
        }

        return result;
    }

    private static bool ContainsOrdinal(IReadOnlyList<string> ids, string targetId)
    {
        for (int i = 0; i < ids.Count; i++)
        {
            if (string.Equals(ids[i], targetId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
