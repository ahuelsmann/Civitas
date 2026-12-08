namespace Civitas.Core.Simulation;

/// <summary>
/// Fundamental planetary hex terrain classifications governing passability, movement cost, and biome visuals.
/// </summary>
public enum TerrainKind
{
    Ocean = 0,
    Coast = 1,
    Grassland = 2,
    Forest = 3,
    Hills = 4,
    Mountain = 5,
    Plains = 6,
    Desert = 7,
    DesertDunes = 8,
    Oasis = 9,
    Jungle = 10,
    Marsh = 11,
    Tundra = 12,
    Snow = 13,
    Glacier = 14,
    Volcano = 15,
    CoralReef = 16,
}

/// <summary>
/// Domain rules for <see cref="TerrainKind"/> passability, water classification, display labels, and land movement costs.
/// </summary>
public static class TerrainKindExtensions
{
    /// <summary>
    /// Returns whether <paramref name="terrain"/> is a marine/coastal water biome.
    /// </summary>
    public static bool IsWaterTerrain(this TerrainKind terrain)
    {
        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        return terrain is TerrainKind.Ocean or TerrainKind.Coast or TerrainKind.CoralReef;
    }

    /// <summary>
    /// Returns whether a standard land unit (such as a Settler) can enter <paramref name="terrain"/>.
    /// Water biomes (<see cref="TerrainKind.Ocean"/>, <see cref="TerrainKind.Coast"/>, <see cref="TerrainKind.CoralReef"/>)
    /// and towering hazards (<see cref="TerrainKind.Mountain"/>, <see cref="TerrainKind.Glacier"/>, <see cref="TerrainKind.Volcano"/>)
    /// are impassable to standard land units.
    /// </summary>
    public static bool IsPassableByLandUnit(this TerrainKind terrain)
    {
        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        return terrain is
            TerrainKind.Grassland or
            TerrainKind.Plains or
            TerrainKind.Forest or
            TerrainKind.Hills or
            TerrainKind.Desert or
            TerrainKind.DesertDunes or
            TerrainKind.Oasis or
            TerrainKind.Jungle or
            TerrainKind.Marsh or
            TerrainKind.Tundra or
            TerrainKind.Snow;
    }

    /// <summary>
    /// Returns the land movement point cost required to enter <paramref name="terrain"/>.
    /// Light terrain costs <c>1</c> MP; rugged terrain (<see cref="TerrainKind.DesertDunes"/>,
    /// <see cref="TerrainKind.Jungle"/>, <see cref="TerrainKind.Marsh"/>, <see cref="TerrainKind.Snow"/>) costs <c>2</c> MP.
    /// Throws <see cref="InvalidOperationException"/> for impassable terrain.
    /// </summary>
    public static int GetMovementCost(this TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Grassland or
            TerrainKind.Plains or
            TerrainKind.Forest or
            TerrainKind.Hills or
            TerrainKind.Desert or
            TerrainKind.Oasis or
            TerrainKind.Tundra => 1,
            TerrainKind.DesertDunes or
            TerrainKind.Jungle or
            TerrainKind.Marsh or
            TerrainKind.Snow => 2,
            TerrainKind.Ocean or
            TerrainKind.Coast or
            TerrainKind.CoralReef or
            TerrainKind.Mountain or
            TerrainKind.Glacier or
            TerrainKind.Volcano => throw new InvalidOperationException(
                $"Terrain '{terrain}' is impassable to standard land units."),
            _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value."),
        };

    /// <summary>
    /// Returns a human-readable display label for <paramref name="terrain"/>.
    /// </summary>
    public static string GetDisplayName(this TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Ocean => "Deep Ocean",
            TerrainKind.Coast => "Coastal Waters",
            TerrainKind.Grassland => "Grassland",
            TerrainKind.Forest => "Forest",
            TerrainKind.Hills => "Hills",
            TerrainKind.Mountain => "Mountains",
            TerrainKind.Plains => "Wildflower Plains",
            TerrainKind.Desert => "Desert",
            TerrainKind.DesertDunes => "Desert Dunes",
            TerrainKind.Oasis => "Palm Oasis",
            TerrainKind.Jungle => "Jungle",
            TerrainKind.Marsh => "Marsh",
            TerrainKind.Tundra => "Tundra",
            TerrainKind.Snow => "Snowfields",
            TerrainKind.Glacier => "Glacier",
            TerrainKind.Volcano => "Volcano",
            TerrainKind.CoralReef => "Coral Reef",
            _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value."),
        };
}
