namespace Civitas.Core.Progression;

/// <summary>
/// Historical progression eras covered by the Civitas progression graph.
/// </summary>
public enum ProgressionEra
{
    /// <summary>
    /// Planetary foundation era: early settlements, borders, scouting, and initial ethos/law forks.
    /// </summary>
    Ancient = 0,

    /// <summary>
    /// Multi-scale orbital and interstellar era: spaceports, probes, colony ships, and jump gates.
    /// </summary>
    Space = 1,
}

/// <summary>
/// Display and enumeration helpers for <see cref="ProgressionEra"/>.
/// </summary>
public static class ProgressionEraExtensions
{
    /// <summary>
    /// Gets all defined <see cref="ProgressionEra"/> values in chronological order.
    /// </summary>
    public static IReadOnlyList<ProgressionEra> All { get; } =
    [
        ProgressionEra.Ancient,
        ProgressionEra.Space,
    ];

    /// <summary>
    /// Returns the human-readable display name for <paramref name="era"/>.
    /// </summary>
    public static string GetDisplayName(this ProgressionEra era) =>
        era switch
        {
            ProgressionEra.Ancient => "Ancient",
            ProgressionEra.Space => "Space",
            _ => throw new ArgumentOutOfRangeException(nameof(era), era, "ProgressionEra must be a defined enum value."),
        };
}
