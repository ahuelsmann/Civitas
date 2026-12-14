using System.Collections.ObjectModel;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Immutable procedural planet generation output containing terrain, tile-owned starter borders,
/// strategic resource deposits, deterministic river networks, and a guaranteed passable starting location for the Settler.
/// </summary>
[CLSCompliant(false)]
public sealed class PlanetMap
{
    private readonly TerrainKind[] _terrain;
    private readonly TerrainVariant[] _variants;
    private readonly TileResourceDeposit?[] _deposits;
    private readonly bool[] _riverTiles;
    private readonly ReadOnlyCollection<RiverPath> _riverPaths;

    internal PlanetMap(
        HexMapDimensions dimensions,
        PlanetKind kind,
        WorldSeed seed,
        TerrainKind[] terrain,
        TerrainVariant[] variants,
        BorderGrid borders,
        TileResourceDeposit?[] deposits,
        HexCoord startingSettlerCoord,
        HexCoord? sampleCrossingCoord,
        bool[]? riverTiles = null,
        IReadOnlyList<RiverPath>? riverPaths = null,
        string? planetArchetypeId = null)
    {
        Dimensions = dimensions;
        Kind = kind;
        PlanetArchetypeId = planetArchetypeId;
        Seed = seed;
        _terrain = terrain;
        _variants = variants;
        Borders = borders;
        _deposits = deposits;
        StartingSettlerCoord = startingSettlerCoord;
        SampleCrossingCoord = sampleCrossingCoord;
        if (riverTiles is not null && riverTiles.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} river slots for {dimensions.Width}x{dimensions.Height} map, got {riverTiles.Length}.",
                nameof(riverTiles));
        }

        _riverTiles = riverTiles is not null ? [.. riverTiles] : new bool[dimensions.TotalTiles];
        _riverPaths = new ReadOnlyCollection<RiverPath>(riverPaths is null ? [] : [.. riverPaths]);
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
    /// Gets the optional catalog planet archetype ID used to generate this planet.
    /// </summary>
    public string? PlanetArchetypeId { get; }

    /// <summary>
    /// Gets the deterministic <see cref="WorldSeed"/> that produced this planet.
    /// </summary>
    public WorldSeed Seed { get; }

    /// <summary>
    /// Gets a read-only span over the generated <see cref="TerrainKind"/> buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TerrainKind> TerrainTiles => _terrain;

    /// <summary>
    /// Gets a read-only span over the deterministic <see cref="TerrainVariant"/> buffer in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TerrainVariant> TerrainVariants => _variants;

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
    /// Gets a read-only span over the generated <see cref="TileResourceDeposit"/> slots in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TileResourceDeposit?> ResourceDeposits => _deposits;

    /// <summary>
    /// Gets a read-only span indicating which tiles carry fresh-water rivers in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<bool> RiverTiles => _riverTiles;

    /// <summary>
    /// Gets all deterministic river paths flowing from mountain/hill sources down to the sea.
    /// </summary>
    public IReadOnlyList<RiverPath> RiverPaths => _riverPaths;

    /// <summary>
    /// Gets whether a fresh-water river traverses canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public bool HasRiver(int col, int row) =>
        _riverTiles[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets whether a fresh-water river traverses axial coordinate <paramref name="coord"/>.
    /// </summary>
    public bool HasRiver(HexCoord coord) =>
        _riverTiles[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Returns a fresh defensive copy of the row-major river mask array.
    /// </summary>
    public bool[] ToRiverArray() => [.. _riverTiles];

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
    /// Gets the visual <see cref="TerrainVariant"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public TerrainVariant GetTerrainVariant(int col, int row) =>
        _variants[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the visual <see cref="TerrainVariant"/> at axial coordinate <paramref name="coord"/>,
    /// applying East-West wrapping when enabled.
    /// </summary>
    public TerrainVariant GetTerrainVariant(HexCoord coord) =>
        _variants[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Gets the <see cref="TileResourceDeposit"/> at canonical offset coordinates <c>(col, row)</c>, or <see langword="null"/> if absent.
    /// </summary>
    public TileResourceDeposit? GetResourceDeposit(int col, int row) =>
        _deposits[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the <see cref="TileResourceDeposit"/> at axial coordinate <paramref name="coord"/>, or <see langword="null"/> if absent.
    /// </summary>
    public TileResourceDeposit? GetResourceDeposit(HexCoord coord) =>
        _deposits[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Returns a fresh defensive copy of the row-major <see cref="TerrainKind"/> array.
    /// </summary>
    public TerrainKind[] ToTerrainArray() => [.. _terrain];

    /// <summary>
    /// Returns a fresh defensive copy of the row-major <see cref="TerrainVariant"/> array.
    /// </summary>
    public TerrainVariant[] ToTerrainVariantArray() => [.. _variants];

    /// <summary>
    /// Returns a fresh defensive copy of the row-major <see cref="TileResourceDeposit"/> buffer.
    /// </summary>
    public TileResourceDeposit?[] ToResourceDepositArray() => [.. _deposits];

    /// <summary>
    /// Counts all planetary tiles containing a <see cref="TileResourceDeposit"/>.
    /// </summary>
    public int CountResourceDeposits()
    {
        int count = 0;
        foreach (TileResourceDeposit? deposit in _deposits)
        {
            if (deposit.HasValue)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Counts planetary tiles containing a <see cref="TileResourceDeposit"/> of <paramref name="kind"/>.
    /// </summary>
    public int CountResourceDeposits(ResourceKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value.");
        }

        int count = 0;
        foreach (TileResourceDeposit? deposit in _deposits)
        {
            if (deposit.HasValue && deposit.Value.Kind == kind)
            {
                count++;
            }
        }

        return count;
    }
}
