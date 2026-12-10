using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Procedural Galaxy sector hex map with the home star system visible at center on Turn 1
/// and surrounding star systems, jump-gate corridors, and nebulae concealed in Unexplored Fog.
/// </summary>
[CLSCompliant(false)]
public sealed class GalaxyMap
{
    private readonly SpaceObjectKind[] _objects;

    internal GalaxyMap(
        HexMapDimensions dimensions,
        WorldSeed seed,
        SpaceObjectKind[] objects,
        FogGrid fog,
        HexCoord homeSystemCoord)
    {
        Dimensions = dimensions;
        Seed = seed;
        _objects = objects;
        Fog = fog;
        HomeSystemCoord = homeSystemCoord;
    }

    /// <summary>
    /// Gets the map dimensions for this galactic sector.
    /// </summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>
    /// Gets the deterministic <see cref="WorldSeed"/> that generated this galactic sector.
    /// </summary>
    public WorldSeed Seed { get; }

    /// <summary>
    /// Gets a read-only span over all <see cref="SpaceObjectKind"/> tiles in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<SpaceObjectKind> Objects => _objects;

    /// <summary>
    /// Gets the Turn-1 fog-of-war visibility grid (only <see cref="HomeSystemCoord"/> is visible initially).
    /// </summary>
    public FogGrid Fog { get; }

    /// <summary>
    /// Gets the hex coordinate of the player's home star system at the galactic center.
    /// </summary>
    public HexCoord HomeSystemCoord { get; }

    /// <summary>
    /// Gets the <see cref="SpaceObjectKind"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public SpaceObjectKind GetObject(int col, int row) =>
        _objects[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the <see cref="SpaceObjectKind"/> at axial coordinate <paramref name="coord"/>.
    /// </summary>
    public SpaceObjectKind GetObject(HexCoord coord) =>
        _objects[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Returns the <see cref="GalacticQuadrant"/> containing <paramref name="coord"/>.
    /// </summary>
    public GalacticQuadrant GetQuadrant(HexCoord coord)
    {
        _ = Dimensions.ResolveAxialIndex(coord, out HexCoord canonical);
        return GalacticQuadrantExtensions.FromGalaxyCoord(Dimensions, canonical);
    }

    /// <summary>
    /// Derives a deterministic <see cref="WorldSeed"/> for a star system located at <paramref name="coord"/>.
    /// </summary>
    public WorldSeed DeriveSystemSeed(HexCoord coord)
    {
        int index = Dimensions.ResolveAxialIndex(coord, out _);
        return Seed.Derive(unchecked(0x4741_4C41_5859_0000UL + (ulong)index));
    }

    /// <summary>
    /// Returns a fresh defensive copy of the row-major <see cref="SpaceObjectKind"/> buffer.
    /// </summary>
    public SpaceObjectKind[] ToObjectArray() => [.. _objects];
}
