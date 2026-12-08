namespace Civitas.Core.Improvements;

/// <summary>
/// Deterministic tile improvement classifications constructible on planetary terrain or resource deposits.
/// </summary>
public enum TileImprovementKind
{
    /// <summary>No improvement built on this tile.</summary>
    None = 0,

    /// <summary>Extracts coal, iron, gold, gems, uranium, stone, or hill minerals.</summary>
    Mine = 1,

    /// <summary>Cultivates grassland, plains, wheat, or cattle for bonus Food.</summary>
    Farm = 2,

    /// <summary>Harvests bananas, dates, grapes, or spices for Food or Credits.</summary>
    Plantation = 3,

    /// <summary>Extracts energy-rich petroleum from oil deposits.</summary>
    OilWell = 4,

    /// <summary>Deploys coastal and deep-sea fishing vessels on marine food and pearl deposits.</summary>
    FishingBoats = 5,
}

/// <summary>
/// Extension helpers for <see cref="TileImprovementKind"/>.
/// </summary>
public static class TileImprovementKindExtensions
{
    private static readonly IReadOnlyList<TileImprovementKind> BuildableKinds =
    [
        TileImprovementKind.Mine,
        TileImprovementKind.Farm,
        TileImprovementKind.Plantation,
        TileImprovementKind.OilWell,
        TileImprovementKind.FishingBoats,
    ];

    /// <summary>
    /// Gets all buildable <see cref="TileImprovementKind"/> values (excluding <see cref="TileImprovementKind.None"/>).
    /// </summary>
    public static IReadOnlyList<TileImprovementKind> AllBuildable => BuildableKinds;

    /// <summary>
    /// Returns a human-readable display name for <paramref name="kind"/>.
    /// </summary>
    public static string GetDisplayName(this TileImprovementKind kind) =>
        kind switch
        {
            TileImprovementKind.None => "None",
            TileImprovementKind.Mine => "Mine",
            TileImprovementKind.Farm => "Farm",
            TileImprovementKind.Plantation => "Plantation",
            TileImprovementKind.OilWell => "Oil Well",
            TileImprovementKind.FishingBoats => "Fishing Boats",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "TileImprovementKind must be a defined enum value."),
        };

    /// <summary>
    /// Returns whether <paramref name="kind"/> is deployed on marine/water tiles.
    /// </summary>
    public static bool IsWaterImprovement(this TileImprovementKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "TileImprovementKind must be a defined enum value.");
        }

        return kind == TileImprovementKind.FishingBoats;
    }
}
