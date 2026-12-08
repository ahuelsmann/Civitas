namespace Civitas.Core.Progression;

/// <summary>
/// Deterministic evaluation status for a <see cref="ProgressionNode"/> within a <see cref="ProgressionState"/>.
/// </summary>
public enum ProgressionNodeStatus
{
    /// <summary>
    /// The node has already been unlocked by the civilization.
    /// </summary>
    Unlocked = 0,

    /// <summary>
    /// All prerequisites are satisfied, no constraints forbid the node, and sufficient credits are available.
    /// </summary>
    Available = 1,

    /// <summary>
    /// At least one prerequisite node is not yet unlocked (and none of the prerequisites are permanently forbidden).
    /// </summary>
    LockedMissingPrerequisites = 2,

    /// <summary>
    /// Permanently locked out because an alternative branch in the same mutually exclusive fork was chosen.
    /// </summary>
    ForbiddenByExclusiveBranch = 3,

    /// <summary>
    /// Permanently locked out due to a cross-tree incompatibility or a forbidden cross-tree prerequisite.
    /// </summary>
    ForbiddenByCrossTreeConstraint = 4,

    /// <summary>
    /// Prerequisites and constraints are satisfied, but the civilization lacks the required treasury credits.
    /// </summary>
    InsufficientCredits = 5,
}

/// <summary>
/// Status classification and badge helpers for <see cref="ProgressionNodeStatus"/>.
/// </summary>
public static class ProgressionNodeStatusExtensions
{
    /// <summary>
    /// Returns whether <paramref name="status"/> represents a permanently forbidden state.
    /// </summary>
    public static bool IsForbidden(this ProgressionNodeStatus status) =>
        status is ProgressionNodeStatus.ForbiddenByExclusiveBranch
            or ProgressionNodeStatus.ForbiddenByCrossTreeConstraint;

    /// <summary>
    /// Returns a concise UI badge label for <paramref name="status"/>.
    /// </summary>
    public static string GetBadgeLabel(this ProgressionNodeStatus status) =>
        status switch
        {
            ProgressionNodeStatus.Unlocked => "UNLOCKED",
            ProgressionNodeStatus.Available => "AVAILABLE",
            ProgressionNodeStatus.LockedMissingPrerequisites => "LOCKED · PREREQ",
            ProgressionNodeStatus.ForbiddenByExclusiveBranch => "FORBIDDEN · BRANCH",
            ProgressionNodeStatus.ForbiddenByCrossTreeConstraint => "FORBIDDEN · CROSS-TREE",
            ProgressionNodeStatus.InsufficientCredits => "LOCKED · CREDITS",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "ProgressionNodeStatus must be a defined enum value."),
        };
}
