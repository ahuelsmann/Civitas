using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Immutable procedural planet generation output containing terrain, tile-owned starter borders,
/// and a guaranteed passable starting location for the Settler.
/// </summary>
[CLSCompliant(false)]
public sealed class PlanetMap
{
    private readonly TerrainKind[] _terrain;

    internal PlanetMap(
        HexMapDimensions dimensions,
        PlanetKind kind,
        WorldSeed seed,
        TerrainKind[] terrain,
        BorderGrid borders,
        HexCoord startingSettlerCoord,
        HexCoord? sampleCrossingCoord)
    {
        Dimensions = dimensions;
        Kind = kind;
        Seed = seed;
        _terrain = terrain;
        Borders = borders;
        StartingSettlerCoord = startingSettlerCoord;
        SampleCrossingCoord = sampleCrossingCoord;
    }

    /// <summary>
    /// Gets the cylindrical or bounded map dimensions for this generated planet.
    /// </summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>
    /// Gets the geological/biome archetype used to generate this planet.
    /// </summary>
    public PlanetKind Kind { get; }

    /// <summary>
    /// Gets the deterministic <see cref="WorldSeed"/> that produced this planet.
    /// </summary>
    public WorldSeed Seed { get; }

    /// <summary>
    /// Gets a read-only span over the generated <see cref="TerrainKind"/> buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TerrainKind> TerrainTiles => _terrain;

    /// <summary>
    /// Gets the tile-owned border grid populated with any initial sample border/crossing line.
    /// </summary>
    public BorderGrid Borders { get; }

    /// <summary>
    /// Gets the guaranteed passable <see cref="TerrainKind.Grassland"/> starting tile for the Settler,
    /// verified to have at least two passable adjacent neighbors.
    /// </summary>
    public HexCoord StartingSettlerCoord { get; }

    /// <summary>
    /// Gets the coordinate of the sample <see cref="BorderTileKind.BorderCrossing"/> tile if one was placed.
    /// </summary>
    public HexCoord? SampleCrossingCoord { get; }

    /// <summary>
    /// Gets the terrain at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public TerrainKind GetTerrain(int col, int row) =>
        _terrain[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the terrain at axial coordinate <paramref name="coord"/>, applying East-West wrapping when enabled.
    /// </summary>
    public TerrainKind GetTerrain(HexCoord coord) =>
        _terrain[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Returns a fresh defensive copy of the row-major <see cref="TerrainKind"/> array.
    /// </summary>
    public TerrainKind[] ToTerrainArray() => [.. _terrain];
}
