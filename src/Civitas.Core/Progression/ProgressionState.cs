using System.Collections.ObjectModel;
using Civitas.Core.Economy;

namespace Civitas.Core.Progression;

/// <summary>
/// Tracks unlocked progression nodes for a civilization and enforces strict prerequisite,
/// mutually exclusive fork, cross-tree constraint, and credit-cost validation.
/// </summary>
public sealed class ProgressionState
{
    private readonly HashSet<string> _unlockedIds = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new <see cref="ProgressionState"/> backed by an empty <see cref="ResourceStockpile"/>.
    /// </summary>
    public ProgressionState(ProgressionGraph graph)
        : this(graph, new ResourceStockpile())
    {
    }

    /// <summary>
    /// Initializes a new <see cref="ProgressionState"/> backed by <paramref name="stockpile"/>.
    /// </summary>
    public ProgressionState(ProgressionGraph graph, ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(stockpile);

        Graph = graph;
        Stockpile = stockpile;
    }

    /// <summary>Gets the validated <see cref="ProgressionGraph"/> governing this progression state.</summary>
    public ProgressionGraph Graph { get; }

    /// <summary>Gets the treasury <see cref="ResourceStockpile"/> checked and debited when unlocking nodes.</summary>
    public ResourceStockpile Stockpile { get; }

    /// <summary>Gets the total number of unlocked progression nodes.</summary>
    public int UnlockedCount => _unlockedIds.Count;

    /// <summary>Gets all unlocked node IDs in canonical graph order.</summary>
    public IReadOnlyList<string> UnlockedNodeIds
    {
        get
        {
            if (_unlockedIds.Count == 0)
            {
                return Array.AsReadOnly(Array.Empty<string>());
            }

            var ordered = new List<string>(_unlockedIds.Count);
            foreach (ProgressionNode node in Graph.Nodes)
            {
                if (_unlockedIds.Contains(node.Id))
                {
                    ordered.Add(node.Id);
                }
            }

            return Array.AsReadOnly(ordered.ToArray());
        }
    }

    /// <summary>
    /// Returns whether <paramref name="nodeId"/> has been unlocked.
    /// </summary>
    public bool IsUnlocked(string nodeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
        return _unlockedIds.Contains(nodeId);
    }

    /// <summary>
    /// Deterministically evaluates the current <see cref="ProgressionNodeStatus"/> of <paramref name="nodeId"/>.
    /// </summary>
    public ProgressionNodeStatus EvaluateNode(string nodeId)
    {
        ProgressionNode node = Graph.GetNode(nodeId);
        var memo = new Dictionary<string, ProgressionNodeStatus?>(StringComparer.Ordinal);
        return EvaluateNodeStatus(node, _unlockedIds, Stockpile.Get(ResourceKind.Credits), memo);
    }

    /// <summary>
    /// Generates a pre-commitment <see cref="ProgressionDecisionPreview"/> detailing direct branch locks
    /// and cross-tree impacts before unlocking <paramref name="nodeId"/>.
    /// </summary>
    public ProgressionDecisionPreview PreviewUnlock(string nodeId)
    {
        ProgressionNode target = Graph.GetNode(nodeId);
        int availableCredits = Stockpile.Get(ResourceKind.Credits);
        var memoBefore = new Dictionary<string, ProgressionNodeStatus?>(Graph.Nodes.Count, StringComparer.Ordinal);
        ProgressionNodeStatus status = EvaluateNodeStatus(target, _unlockedIds, availableCredits, memoBefore);

        int creditsAfterUnlock = status == ProgressionNodeStatus.Unlocked
            ? availableCredits
            : Math.Max(0, availableCredits - target.CreditCost);

        var missingPrereqIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (string reqId in target.RequiresNodeIds)
        {
            if (!_unlockedIds.Contains(reqId))
            {
                missingPrereqIds.Add(reqId);
            }
        }

        var blockerIds = new HashSet<string>(StringComparer.Ordinal);
        CollectBlockingUnlockedNodeIds(target, _unlockedIds, blockerIds, new HashSet<string>(StringComparer.Ordinal));

        var missingPrerequisites = new List<ProgressionNode>(missingPrereqIds.Count);
        var blockingUnlockedNodes = new List<ProgressionNode>(blockerIds.Count);
        var directBranchLocks = new List<ProgressionNode>();
        var crossTreeForbidden = new List<ProgressionNode>();
        var crossTreeUnlocked = new List<ProgressionNode>();
        var crossTreeConditional = new List<ProgressionNode>();

        bool simulateImpact = status != ProgressionNodeStatus.Unlocked && !status.IsForbidden();
        HashSet<string>? simulatedUnlocked = simulateImpact
            ? new HashSet<string>(_unlockedIds, StringComparer.Ordinal) { target.Id }
            : null;
        Dictionary<string, ProgressionNodeStatus?>? memoAfter = simulateImpact
            ? new Dictionary<string, ProgressionNodeStatus?>(Graph.Nodes.Count, StringComparer.Ordinal)
            : null;

        foreach (ProgressionNode candidate in Graph.Nodes)
        {
            if (missingPrereqIds.Contains(candidate.Id))
            {
                missingPrerequisites.Add(candidate);
            }

            if (blockerIds.Contains(candidate.Id))
            {
                blockingUnlockedNodes.Add(candidate);
            }

            if (simulatedUnlocked is null ||
                memoAfter is null ||
                string.Equals(candidate.Id, target.Id, StringComparison.Ordinal) ||
                _unlockedIds.Contains(candidate.Id))
            {
                continue;
            }

            ProgressionNodeStatus? beforeForbidden = EvaluateForbiddenStatus(candidate, _unlockedIds, memoBefore);
            ProgressionNodeStatus? afterForbidden = EvaluateForbiddenStatus(candidate, simulatedUnlocked, memoAfter);

            if (!beforeForbidden.HasValue && afterForbidden is { } newlyForbidden)
            {
                if (newlyForbidden == ProgressionNodeStatus.ForbiddenByExclusiveBranch)
                {
                    directBranchLocks.Add(candidate);
                }
                else
                {
                    crossTreeForbidden.Add(candidate);
                }
            }
            else if (candidate.Tree != target.Tree &&
                     !afterForbidden.HasValue &&
                     ContainsOrdinal(candidate.RequiresNodeIds, target.Id))
            {
                if (AreAllOtherPrerequisitesMet(candidate, target.Id, _unlockedIds))
                {
                    crossTreeUnlocked.Add(candidate);
                }
                else
                {
                    crossTreeConditional.Add(candidate);
                }
            }
        }

        return new ProgressionDecisionPreview(
            target,
            status,
            creditsAfterUnlock,
            AsReadOnlyOrEmpty(directBranchLocks),
            AsReadOnlyOrEmpty(crossTreeForbidden),
            AsReadOnlyOrEmpty(crossTreeUnlocked),
            AsReadOnlyOrEmpty(crossTreeConditional),
            AsReadOnlyOrEmpty(missingPrerequisites),
            AsReadOnlyOrEmpty(blockingUnlockedNodes));
    }

    /// <summary>
    /// Restores previously unlocked progression node identifiers without re-debiting <see cref="Stockpile"/> credits.
    /// </summary>
    public void RestoreUnlockedNodes(IEnumerable<string> nodeIds)
    {
        ArgumentNullException.ThrowIfNull(nodeIds);

        var validated = new List<string>();
        foreach (string nodeId in nodeIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
            _ = Graph.GetNode(nodeId);
            validated.Add(nodeId);
        }

        _unlockedIds.Clear();
        foreach (string nodeId in validated)
        {
            _unlockedIds.Add(nodeId);
        }
    }

    /// <summary>
    /// Attempts to unlock <paramref name="nodeId"/>, returning <see langword="false"/> without mutating state
    /// if the node does not exist, is already unlocked, is missing prerequisites, is forbidden, or lacks credits.
    /// </summary>
    public bool TryUnlock(string nodeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);

        if (!Graph.TryGetNode(nodeId, out ProgressionNode? node))
        {
            return false;
        }

        var memo = new Dictionary<string, ProgressionNodeStatus?>(StringComparer.Ordinal);
        ProgressionNodeStatus status = EvaluateNodeStatus(node, _unlockedIds, Stockpile.Get(ResourceKind.Credits), memo);
        if (status != ProgressionNodeStatus.Available)
        {
            return false;
        }

        if (!Stockpile.TrySpend(ResourceKind.Credits, node.CreditCost))
        {
            return false;
        }

        _unlockedIds.Add(node.Id);
        return true;
    }

    /// <summary>
    /// Unlocks <paramref name="nodeId"/> via completed turn-based research without debiting
    /// <see cref="Stockpile"/> credits, provided prerequisites and constraints are satisfied.
    /// </summary>
    public bool TryUnlockByResearch(string nodeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);

        if (!Graph.TryGetNode(nodeId, out ProgressionNode? node))
        {
            return false;
        }

        var memo = new Dictionary<string, ProgressionNodeStatus?>(StringComparer.Ordinal);
        ProgressionNodeStatus status = EvaluateNodeStatus(node, _unlockedIds, Stockpile.Get(ResourceKind.Credits), memo);
        if (status is not (ProgressionNodeStatus.Available or ProgressionNodeStatus.InsufficientCredits))
        {
            return false;
        }

        _unlockedIds.Add(node.Id);
        return true;
    }

    private ProgressionNodeStatus EvaluateNodeStatus(
        ProgressionNode node,
        HashSet<string> unlockedIds,
        int availableCredits,
        Dictionary<string, ProgressionNodeStatus?> memo)
    {
        if (unlockedIds.Contains(node.Id))
        {
            return ProgressionNodeStatus.Unlocked;
        }

        if (EvaluateForbiddenStatus(node, unlockedIds, memo) is { } forbiddenStatus)
        {
            return forbiddenStatus;
        }

        foreach (string reqId in node.RequiresNodeIds)
        {
            if (!unlockedIds.Contains(reqId))
            {
                return ProgressionNodeStatus.LockedMissingPrerequisites;
            }
        }

        return availableCredits >= node.CreditCost
            ? ProgressionNodeStatus.Available
            : ProgressionNodeStatus.InsufficientCredits;
    }

    private ProgressionNodeStatus? EvaluateForbiddenStatus(
        ProgressionNode node,
        HashSet<string> unlockedIds,
        Dictionary<string, ProgressionNodeStatus?> memo)
    {
        if (memo.TryGetValue(node.Id, out ProgressionNodeStatus? cached))
        {
            return cached;
        }

        ProgressionNodeStatus? result = ComputeForbiddenStatus(node, unlockedIds, memo);
        memo[node.Id] = result;
        return result;
    }

    private ProgressionNodeStatus? ComputeForbiddenStatus(
        ProgressionNode node,
        HashSet<string> unlockedIds,
        Dictionary<string, ProgressionNodeStatus?> memo)
    {
        foreach (ProgressionNode peer in Graph.GetExclusivePeers(node.Id))
        {
            if (unlockedIds.Contains(peer.Id))
            {
                return ProgressionNodeStatus.ForbiddenByExclusiveBranch;
            }
        }

        foreach (string blockerId in node.ForbiddenByNodeIds)
        {
            if (unlockedIds.Contains(blockerId))
            {
                return ProgressionNodeStatus.ForbiddenByCrossTreeConstraint;
            }
        }

        foreach (ProgressionNode forbiddenTarget in Graph.GetDirectlyForbiddenNodes(node.Id))
        {
            if (unlockedIds.Contains(forbiddenTarget.Id))
            {
                return ProgressionNodeStatus.ForbiddenByCrossTreeConstraint;
            }
        }

        bool anyCrossTreeForbidden = false;
        bool anySameTreeForbidden = false;

        foreach (string reqId in node.RequiresNodeIds)
        {
            if (unlockedIds.Contains(reqId))
            {
                continue;
            }

            ProgressionNode reqNode = Graph.GetNode(reqId);
            if (EvaluateForbiddenStatus(reqNode, unlockedIds, memo) is { } reqForbidden)
            {
                if (reqForbidden == ProgressionNodeStatus.ForbiddenByCrossTreeConstraint || reqNode.Tree != node.Tree)
                {
                    anyCrossTreeForbidden = true;
                }
                else
                {
                    anySameTreeForbidden = true;
                }
            }
        }

        if (anyCrossTreeForbidden)
        {
            return ProgressionNodeStatus.ForbiddenByCrossTreeConstraint;
        }

        if (anySameTreeForbidden)
        {
            return ProgressionNodeStatus.ForbiddenByExclusiveBranch;
        }

        return null;
    }

    private void CollectBlockingUnlockedNodeIds(
        ProgressionNode node,
        HashSet<string> unlockedIds,
        HashSet<string> blockerIds,
        HashSet<string> visited)
    {
        if (!visited.Add(node.Id) || unlockedIds.Contains(node.Id))
        {
            return;
        }

        foreach (ProgressionNode peer in Graph.GetExclusivePeers(node.Id))
        {
            if (unlockedIds.Contains(peer.Id))
            {
                blockerIds.Add(peer.Id);
            }
        }

        foreach (string directBlockerId in node.ForbiddenByNodeIds)
        {
            if (unlockedIds.Contains(directBlockerId))
            {
                blockerIds.Add(directBlockerId);
            }
        }

        foreach (ProgressionNode forbiddenTarget in Graph.GetDirectlyForbiddenNodes(node.Id))
        {
            if (unlockedIds.Contains(forbiddenTarget.Id))
            {
                blockerIds.Add(forbiddenTarget.Id);
            }
        }

        foreach (string reqId in node.RequiresNodeIds)
        {
            CollectBlockingUnlockedNodeIds(Graph.GetNode(reqId), unlockedIds, blockerIds, visited);
        }
    }

    private static bool AreAllOtherPrerequisitesMet(
        ProgressionNode candidate,
        string targetId,
        HashSet<string> unlockedIds)
    {
        for (int i = 0; i < candidate.RequiresNodeIds.Count; i++)
        {
            string reqId = candidate.RequiresNodeIds[i];
            if (!string.Equals(reqId, targetId, StringComparison.Ordinal) &&
                !unlockedIds.Contains(reqId))
            {
                return false;
            }
        }

        return true;
    }

    private static ReadOnlyCollection<ProgressionNode> AsReadOnlyOrEmpty(List<ProgressionNode> list) =>
        list.Count == 0
            ? Array.AsReadOnly(Array.Empty<ProgressionNode>())
            : Array.AsReadOnly(list.ToArray());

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
