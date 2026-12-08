namespace Civitas.Core.Progression;

/// <summary>
/// Pre-commitment decision impact preview detailing direct same-tree branch locks and cross-tree consequences
/// for a candidate <see cref="ProgressionNode"/>.
/// </summary>
public sealed class ProgressionDecisionPreview
{
    internal ProgressionDecisionPreview(
        ProgressionNode targetNode,
        ProgressionNodeStatus status,
        int creditsAfterUnlock,
        IReadOnlyList<ProgressionNode> directBranchLocks,
        IReadOnlyList<ProgressionNode> crossTreeForbiddenNodes,
        IReadOnlyList<ProgressionNode> crossTreeUnlockedNodes,
        IReadOnlyList<ProgressionNode> crossTreeConditionalNodes,
        IReadOnlyList<ProgressionNode> missingPrerequisites,
        IReadOnlyList<ProgressionNode> blockingUnlockedNodes)
    {
        TargetNode = targetNode;
        Status = status;
        CreditsAfterUnlock = creditsAfterUnlock;
        DirectBranchLocks = directBranchLocks;
        CrossTreeForbiddenNodes = crossTreeForbiddenNodes;
        CrossTreeUnlockedNodes = crossTreeUnlockedNodes;
        CrossTreeConditionalNodes = crossTreeConditionalNodes;
        MissingPrerequisites = missingPrerequisites;
        BlockingUnlockedNodes = blockingUnlockedNodes;
    }

    /// <summary>Gets the candidate <see cref="ProgressionNode"/> being evaluated.</summary>
    public ProgressionNode TargetNode { get; }

    /// <summary>Gets the current <see cref="ProgressionNodeStatus"/> of <see cref="TargetNode"/>.</summary>
    public ProgressionNodeStatus Status { get; }

    /// <summary>Gets whether <see cref="TargetNode"/> can be unlocked right now.</summary>
    public bool CanUnlock => Status == ProgressionNodeStatus.Available;

    /// <summary>
    /// Gets the remaining treasury Credits immediately after unlocking <see cref="TargetNode"/>
    /// (or <c>0</c> if current Credits are below <see cref="ProgressionNode.CreditCost"/>).
    /// </summary>
    public int CreditsAfterUnlock { get; }

    /// <summary>
    /// Gets same-tree exclusive branch peers (and their same-tree dependents) that would become
    /// <see cref="ProgressionNodeStatus.ForbiddenByExclusiveBranch"/> upon choosing <see cref="TargetNode"/>.
    /// </summary>
    public IReadOnlyList<ProgressionNode> DirectBranchLocks { get; }

    /// <summary>
    /// Gets nodes that would become <see cref="ProgressionNodeStatus.ForbiddenByCrossTreeConstraint"/>
    /// upon choosing <see cref="TargetNode"/>.
    /// </summary>
    public IReadOnlyList<ProgressionNode> CrossTreeForbiddenNodes { get; }

    /// <summary>
    /// Gets nodes in other progression trees whose prerequisite gate becomes fully satisfied
    /// upon choosing <see cref="TargetNode"/>.
    /// </summary>
    public IReadOnlyList<ProgressionNode> CrossTreeUnlockedNodes { get; }

    /// <summary>
    /// Gets nodes in other progression trees that depend on <see cref="TargetNode"/> and remain unblocked,
    /// but still require at least one other prerequisite node before becoming available.
    /// </summary>
    public IReadOnlyList<ProgressionNode> CrossTreeConditionalNodes { get; }

    /// <summary>Gets direct prerequisite nodes of <see cref="TargetNode"/> not yet unlocked.</summary>
    public IReadOnlyList<ProgressionNode> MissingPrerequisites { get; }

    /// <summary>Gets already-unlocked nodes that currently forbid <see cref="TargetNode"/>.</summary>
    public IReadOnlyList<ProgressionNode> BlockingUnlockedNodes { get; }
}
