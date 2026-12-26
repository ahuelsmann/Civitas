using System.Collections.ObjectModel;

namespace Civitas.Core.Progression;

/// <summary>
/// Immutable definition of a single Technology, Culture, or Laws node in a <see cref="ProgressionGraph"/>.
/// </summary>
public sealed class ProgressionNode
{
    /// <summary>
    /// Initializes a validated immutable <see cref="ProgressionNode"/>.
    /// </summary>
    public ProgressionNode(
        string id,
        string name,
        ProgressionTreeKind tree,
        ProgressionEra era,
        int creditCost,
        string summary,
        string? exclusiveBranchGroupId = null,
        IEnumerable<string>? requiresNodeIds = null,
        IEnumerable<string>? excludesNodeIds = null,
        IEnumerable<string>? forbiddenByNodeIds = null,
        int researchTurns = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(tree))
        {
            throw new ArgumentOutOfRangeException(nameof(tree), tree, "ProgressionTreeKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(era))
        {
            throw new ArgumentOutOfRangeException(nameof(era), era, "ProgressionEra must be a defined enum value.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(creditCost);
        ArgumentOutOfRangeException.ThrowIfNegative(researchTurns);
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);

        if (exclusiveBranchGroupId is not null && string.IsNullOrWhiteSpace(exclusiveBranchGroupId))
        {
            throw new ArgumentException(
                "ExclusiveBranchGroupId must be null or a non-whitespace identifier.",
                nameof(exclusiveBranchGroupId));
        }

        Id = id;
        Name = name;
        Tree = tree;
        Era = era;
        CreditCost = creditCost;
        ResearchTurns = researchTurns;
        Summary = summary;
        ExclusiveBranchGroupId = exclusiveBranchGroupId;
        RequiresNodeIds = NormalizeNodeIds(requiresNodeIds, nameof(requiresNodeIds));
        ExcludesNodeIds = NormalizeNodeIds(excludesNodeIds, nameof(excludesNodeIds));
        ForbiddenByNodeIds = NormalizeNodeIds(forbiddenByNodeIds, nameof(forbiddenByNodeIds));
    }

    /// <summary>Gets the unique stable node identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the human-readable node title.</summary>
    public string Name { get; }

    /// <summary>Gets the progression tree (<see cref="ProgressionTreeKind"/>) containing this node.</summary>
    public ProgressionTreeKind Tree { get; }

    /// <summary>Gets the historical era (<see cref="ProgressionEra"/>) of this node.</summary>
    public ProgressionEra Era { get; }

    /// <summary>Gets the optional mutually exclusive fork group identifier shared with competing branches.</summary>
    public string? ExclusiveBranchGroupId { get; }

    /// <summary>Gets the ordered prerequisite node IDs required before this node can be unlocked.</summary>
    public IReadOnlyList<string> RequiresNodeIds { get; }

    /// <summary>Gets the ordered same-tree node IDs mutually excluded when this node is chosen.</summary>
    public IReadOnlyList<string> ExcludesNodeIds { get; }

    /// <summary>Gets the ordered cross-tree node IDs that forbid unlocking this node.</summary>
    public IReadOnlyList<string> ForbiddenByNodeIds { get; }

    /// <summary>Gets the treasury credit cost required to unlock this node.</summary>
    public int CreditCost { get; }

    /// <summary>Gets the optional turn-based research duration (0 if credit-only).</summary>
    public int ResearchTurns { get; }

    /// <summary>Gets a concise strategic summary of this node's effects and trade-offs.</summary>
    public string Summary { get; }

    private static ReadOnlyCollection<string> NormalizeNodeIds(IEnumerable<string>? source, string paramName)
    {
        if (source is null)
        {
            return Array.AsReadOnly(Array.Empty<string>());
        }

        var unique = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<string>();
        foreach (string? entry in source)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                throw new ArgumentException("Node reference lists must not contain null or whitespace IDs.", paramName);
            }

            if (unique.Add(entry))
            {
                list.Add(entry);
            }
        }

        return list.Count == 0
            ? Array.AsReadOnly(Array.Empty<string>())
            : Array.AsReadOnly(list.ToArray());
    }
}
