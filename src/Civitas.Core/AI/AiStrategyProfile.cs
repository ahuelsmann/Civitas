using Civitas.Core.World;

namespace Civitas.Core.AI;

/// <summary>
/// High-level strategic posture for a simulated rival polity, shaping utility weights
/// and border/diplomatic preferences without cartoon personas.
/// </summary>
public enum AiStrategyProfile
{
    /// <summary>
    /// Prioritizes rapid territorial expansion, frontier exploration, and forward border claims.
    /// </summary>
    Expansionist = 0,

    /// <summary>
    /// Prioritizes trade corridors, open/customs border tariffs, and high-yield resource deposits.
    /// </summary>
    Mercantile = 1,

    /// <summary>
    /// Prioritizes fortified borders, restricted/closed crossings, and compact defensive consolidation.
    /// </summary>
    Fortress = 2,

    /// <summary>
    /// Prioritizes deep exploration, urbanization, spaceport readiness, and orbital/galactic ventures.
    /// </summary>
    Scientific = 3,
}

/// <summary>
/// Deterministic integer utility weights derived from an <see cref="AiStrategyProfile"/>.
/// </summary>
/// <param name="ExploreWeight">Multiplier for frontier exploration utility.</param>
/// <param name="ExpandWeight">Multiplier for settling and city expansion utility.</param>
/// <param name="EconomyWeight">Multiplier for resource yield and city upgrade utility.</param>
/// <param name="DefenseWeight">Multiplier for border fortification and crossing control utility.</param>
/// <param name="DiplomacyTradeWeight">Multiplier for trade and alliance diplomacy utility.</param>
/// <param name="AggressionWeight">Multiplier for embargo and war escalation utility.</param>
/// <param name="SpaceWeight">Multiplier for spaceport and orbital/galactic mission utility.</param>
public readonly record struct AiUtilityWeights(
    int ExploreWeight,
    int ExpandWeight,
    int EconomyWeight,
    int DefenseWeight,
    int DiplomacyTradeWeight,
    int AggressionWeight,
    int SpaceWeight);

/// <summary>
/// Deterministic metadata, utility weights, and border policy helpers for <see cref="AiStrategyProfile"/>.
/// </summary>
public static class AiStrategyProfileExtensions
{
    /// <summary>
    /// Returns the deterministic integer <see cref="AiUtilityWeights"/> for <paramref name="profile"/>.
    /// </summary>
    public static AiUtilityWeights GetUtilityWeights(this AiStrategyProfile profile) =>
        profile switch
        {
            AiStrategyProfile.Expansionist => new AiUtilityWeights(
                ExploreWeight: 12,
                ExpandWeight: 14,
                EconomyWeight: 8,
                DefenseWeight: 7,
                DiplomacyTradeWeight: 5,
                AggressionWeight: 10,
                SpaceWeight: 9),
            AiStrategyProfile.Mercantile => new AiUtilityWeights(
                ExploreWeight: 9,
                ExpandWeight: 9,
                EconomyWeight: 14,
                DefenseWeight: 7,
                DiplomacyTradeWeight: 14,
                AggressionWeight: 3,
                SpaceWeight: 10),
            AiStrategyProfile.Fortress => new AiUtilityWeights(
                ExploreWeight: 6,
                ExpandWeight: 7,
                EconomyWeight: 10,
                DefenseWeight: 15,
                DiplomacyTradeWeight: 4,
                AggressionWeight: 6,
                SpaceWeight: 7),
            AiStrategyProfile.Scientific => new AiUtilityWeights(
                ExploreWeight: 13,
                ExpandWeight: 8,
                EconomyWeight: 11,
                DefenseWeight: 8,
                DiplomacyTradeWeight: 9,
                AggressionWeight: 3,
                SpaceWeight: 15),
            _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, "AiStrategyProfile must be a defined enum value."),
        };

    /// <summary>
    /// Returns the preferred <see cref="BorderCrossingRegime"/> for <paramref name="profile"/>
    /// given a <paramref name="stance"/> toward neighboring polities.
    /// </summary>
    public static BorderCrossingRegime GetPreferredCrossingRegime(
        this AiStrategyProfile profile,
        DiplomaticStance stance)
    {
        if (!Enum.IsDefined(profile))
        {
            throw new ArgumentOutOfRangeException(nameof(profile), profile, "AiStrategyProfile must be a defined enum value.");
        }

        if (!Enum.IsDefined(stance))
        {
            throw new ArgumentOutOfRangeException(nameof(stance), stance, "DiplomaticStance must be a defined enum value.");
        }

        return stance switch
        {
            DiplomaticStance.War or DiplomaticStance.Embargo => BorderCrossingRegime.Closed,
            DiplomaticStance.Alliance => BorderCrossingRegime.Open,
            DiplomaticStance.OpenTrade => profile switch
            {
                AiStrategyProfile.Mercantile or AiStrategyProfile.Scientific => BorderCrossingRegime.Open,
                AiStrategyProfile.Fortress => BorderCrossingRegime.Restricted,
                _ => BorderCrossingRegime.Customs,
            },
            _ => profile switch
            {
                AiStrategyProfile.Fortress => BorderCrossingRegime.Closed,
                AiStrategyProfile.Expansionist => BorderCrossingRegime.Restricted,
                _ => BorderCrossingRegime.Customs,
            },
        };
    }

    /// <summary>
    /// Returns the preferred physical <see cref="BorderTileKind"/> barrier constructed by <paramref name="profile"/>.
    /// </summary>
    public static BorderTileKind GetPreferredBorderBarrier(this AiStrategyProfile profile) =>
        profile switch
        {
            AiStrategyProfile.Fortress => BorderTileKind.FortifiedLine,
            AiStrategyProfile.Expansionist => BorderTileKind.Wall,
            AiStrategyProfile.Mercantile or AiStrategyProfile.Scientific => BorderTileKind.Fence,
            _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, "AiStrategyProfile must be a defined enum value."),
        };

    /// <summary>
    /// Returns a human-readable display name for <paramref name="profile"/>.
    /// </summary>
    public static string GetDisplayName(this AiStrategyProfile profile) =>
        profile switch
        {
            AiStrategyProfile.Expansionist => "Expansionist",
            AiStrategyProfile.Mercantile => "Mercantile",
            AiStrategyProfile.Fortress => "Fortress",
            AiStrategyProfile.Scientific => "Scientific",
            _ => throw new ArgumentOutOfRangeException(nameof(profile), profile, "AiStrategyProfile must be a defined enum value."),
        };
}
