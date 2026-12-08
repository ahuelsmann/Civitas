namespace Civitas.Core.Progression;

/// <summary>
/// Strategic progression axes available to every civilization.
/// </summary>
public enum ProgressionTreeKind
{
    /// <summary>
    /// Open engineering, sensor, unit, and spaceflight capabilities subject to cross-tree constraints.
    /// </summary>
    Technology = 0,

    /// <summary>
    /// Civic ethos and societal legitimacy featuring mutually exclusive branching forks.
    /// </summary>
    Culture = 1,

    /// <summary>
    /// Constitutional and political regimes featuring mutually exclusive branching forks.
    /// </summary>
    Laws = 2,
}

/// <summary>
/// Display and enumeration helpers for <see cref="ProgressionTreeKind"/>.
/// </summary>
public static class ProgressionTreeKindExtensions
{
    /// <summary>
    /// Gets all defined <see cref="ProgressionTreeKind"/> values in canonical order.
    /// </summary>
    public static IReadOnlyList<ProgressionTreeKind> All { get; } =
    [
        ProgressionTreeKind.Technology,
        ProgressionTreeKind.Culture,
        ProgressionTreeKind.Laws,
    ];

    /// <summary>
    /// Returns the human-readable display name for <paramref name="tree"/>.
    /// </summary>
    public static string GetDisplayName(this ProgressionTreeKind tree) =>
        tree switch
        {
            ProgressionTreeKind.Technology => "Technology",
            ProgressionTreeKind.Culture => "Culture",
            ProgressionTreeKind.Laws => "Laws",
            _ => throw new ArgumentOutOfRangeException(nameof(tree), tree, "ProgressionTreeKind must be a defined enum value."),
        };
}
