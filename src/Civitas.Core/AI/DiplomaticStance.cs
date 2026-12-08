namespace Civitas.Core.AI;

/// <summary>
/// Impersonal bilateral diplomatic stance between sovereign states.
/// </summary>
public enum DiplomaticStance
{
    /// <summary>
    /// Default non-aligned diplomatic state with standard border posture.
    /// </summary>
    Neutral = 0,

    /// <summary>
    /// Active commercial transit and customs agreement favoring open border crossings.
    /// </summary>
    OpenTrade = 1,

    /// <summary>
    /// Formal mutual defense and open-corridor pact between aligned states.
    /// </summary>
    Alliance = 2,

    /// <summary>
    /// Economic sanction suspending trade corridors and closing border crossings.
    /// </summary>
    Embargo = 3,

    /// <summary>
    /// Hostile state of armed conflict with sealed borders.
    /// </summary>
    War = 4,
}

/// <summary>
/// Display helpers for <see cref="DiplomaticStance"/>.
/// </summary>
public static class DiplomaticStanceExtensions
{
    /// <summary>
    /// Returns a human-readable label for <paramref name="stance"/>.
    /// </summary>
    public static string GetDisplayName(this DiplomaticStance stance) =>
        stance switch
        {
            DiplomaticStance.Neutral => "Neutral",
            DiplomaticStance.OpenTrade => "Open Trade",
            DiplomaticStance.Alliance => "Alliance",
            DiplomaticStance.Embargo => "Embargo",
            DiplomaticStance.War => "War",
            _ => throw new ArgumentOutOfRangeException(nameof(stance), stance, "DiplomaticStance must be a defined enum value."),
        };
}
