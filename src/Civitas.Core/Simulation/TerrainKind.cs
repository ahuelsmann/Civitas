namespace Civitas.Core.Simulation;

/// <summary>
/// Fundamental planetary hex terrain classifications governing passability and movement cost.
/// </summary>
public enum TerrainKind
{
    Ocean = 0,
    Coast = 1,
    Grassland = 2,
    Forest = 3,
    Hills = 4,
    Mountain = 5,
}

/// <summary>
/// Domain rules for <see cref="TerrainKind"/> passability and land movement costs.
/// </summary>
public static class TerrainKindExtensions
{
    /// <summary>
    /// Returns whether a standard land unit (such as a Settler) can enter <paramref name="terrain"/>.
    /// Mountains, Coast, and Ocean are impassable to normal land units.
    /// </summary>
    public static bool IsPassableByLandUnit(this TerrainKind terrain)
    {
        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        return terrain is TerrainKind.Grassland or TerrainKind.Forest or TerrainKind.Hills;
    }

    /// <summary>
    /// Returns the land movement point cost required to enter <paramref name="terrain"/>.
    /// Every passable land tile currently costs <c>1</c> MP per step; throws <see cref="InvalidOperationException"/>
    /// for impassable terrain.
    /// </summary>
    public static int GetMovementCost(this TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Grassland or TerrainKind.Forest or TerrainKind.Hills => 1,
            TerrainKind.Ocean or TerrainKind.Coast or TerrainKind.Mountain => throw new InvalidOperationException(
                $"Terrain '{terrain}' is impassable to standard land units."),
            _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value."),
        };
}
