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
    private readonly Dictionary<HexCoord, HexCoord[]> _starSystemFootprints = [];
    private readonly Dictionary<HexCoord, HexCoord> _starSystemAnchors = [];

    internal GalaxyMap(
        HexMapDimensions dimensions,
        WorldSeed seed,
        SpaceObjectKind[] objects,
        FogGrid fog,
        HexCoord homeSystemCoord,
        IReadOnlyDictionary<HexCoord, HexCoord[]>? starSystemFootprints = null)
    {
        Dimensions = dimensions;
        Seed = seed;
        _objects = objects;
        Fog = fog;
        HomeSystemCoord = homeSystemCoord;

        if (starSystemFootprints is not null)
        {
            foreach ((HexCoord anchor, HexCoord[] tiles) in starSystemFootprints)
            {
                if (tiles.Length <= 1)
                {
                    continue;
                }

                HexCoord[] copy = [.. tiles];
                _starSystemFootprints[anchor] = copy;
                foreach (HexCoord tile in copy)
                {
                    _starSystemAnchors[tile] = anchor;
                }
            }
        }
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
    /// Derives a deterministic <see cref="WorldSeed"/> for a star system located at <paramref name="coord"/>
    /// (resolving any tile of a multi-tile Red Supergiant to its canonical anchor first).
    /// </summary>
    public WorldSeed DeriveSystemSeed(HexCoord coord)
    {
        HexCoord resolved = TryResolveStarSystemAnchor(coord, out HexCoord anchor) ? anchor : coord;
        int index = Dimensions.ResolveAxialIndex(resolved, out _);
        return Seed.Derive(unchecked(0x4741_4C41_5859_0000UL + (ulong)index));
    }

    /// <summary>
    /// Resolves the canonical anchor coordinate of any <see cref="SpaceObjectKind.StarSystem"/> tile
    /// (including all 4 tiles of a 2x2 Red Supergiant).
    /// </summary>
    public bool TryResolveStarSystemAnchor(HexCoord coord, out HexCoord anchorCoord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out HexCoord canonical) ||
            _objects[index] != SpaceObjectKind.StarSystem)
        {
            anchorCoord = default;
            return false;
        }

        anchorCoord = _starSystemAnchors.TryGetValue(canonical, out HexCoord anchor)
            ? anchor
            : canonical;
        return true;
    }

    /// <summary>
    /// Returns all galaxy hex coordinates occupied by the star system at <paramref name="coord"/>
    /// (<c>4</c> tiles for a Red Supergiant, <c>1</c> tile for a standard star system, or empty if none).
    /// </summary>
    public IReadOnlyList<HexCoord> GetStarSystemFootprint(HexCoord coord)
    {
        if (!TryResolveStarSystemAnchor(coord, out HexCoord anchor))
        {
            return [];
        }

        return _starSystemFootprints.TryGetValue(anchor, out HexCoord[]? tiles)
            ? Array.AsReadOnly(tiles)
            : [anchor];
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="coord"/> belongs to a multi-tile star system (4-tile Red Supergiant).
    /// </summary>
    public bool IsMultiTileStarSystem(HexCoord coord) =>
        TryResolveStarSystemAnchor(coord, out HexCoord anchor) &&
        _starSystemFootprints.ContainsKey(anchor);

    /// <summary>
    /// Returns a fresh defensive copy of the row-major <see cref="SpaceObjectKind"/> buffer.
    /// </summary>
    public SpaceObjectKind[] ToObjectArray() => [.. _objects];
}
