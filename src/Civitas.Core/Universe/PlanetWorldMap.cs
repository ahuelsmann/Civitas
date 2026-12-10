using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// Strongly-typed planetary map object wrapping <see cref="PlanetMap"/> and exposing immutable
/// <see cref="HexField"/> domain objects without duplicating terrain buffers.
/// </summary>
[CLSCompliant(false)]
public sealed class PlanetWorldMap
{
    private readonly HexField[] _fields;
    private readonly ReadOnlyCollection<HexField> _readOnlyFields;

    /// <summary>
    /// Initializes a <see cref="PlanetWorldMap"/> wrapping <paramref name="planetMap"/>.
    /// </summary>
    public PlanetWorldMap(PlanetMap planetMap)
    {
        ArgumentNullException.ThrowIfNull(planetMap);

        UnderlyingMap = planetMap;
        HexMapDimensions dimensions = planetMap.Dimensions;
        _fields = new HexField[dimensions.TotalTiles];

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                _fields[index] = new HexField(
                    HexCoord.FromOffset(col, row),
                    planetMap.GetTerrain(col, row),
                    planetMap.GetTerrainVariant(col, row),
                    planetMap.GetResourceDeposit(col, row),
                    hasRiver: planetMap.HasRiver(col, row));
            }
        }

        _readOnlyFields = Array.AsReadOnly(_fields);
    }

    /// <summary>Gets the wrapped procedural <see cref="PlanetMap"/>.</summary>
    public PlanetMap UnderlyingMap { get; }

    /// <summary>Gets the cylindrical or bounded dimensions of this planetary map.</summary>
    public HexMapDimensions Dimensions => UnderlyingMap.Dimensions;

    /// <summary>Gets the deterministic <see cref="WorldSeed"/> that generated this planet.</summary>
    public WorldSeed Seed => UnderlyingMap.Seed;

    /// <summary>Gets all planetary <see cref="HexField"/> tiles in row-major odd-r offset order.</summary>
    public IReadOnlyList<HexField> Fields => _readOnlyFields;

    /// <summary>Gets all deterministic river paths on this planet.</summary>
    public IReadOnlyList<RiverPath> RiverPaths => UnderlyingMap.RiverPaths;

    /// <summary>Gets whether a fresh-water river traverses <paramref name="coord"/>.</summary>
    public bool HasRiver(HexCoord coord) => UnderlyingMap.HasRiver(coord);

    /// <summary>
    /// Gets the <see cref="HexField"/> at axial coordinate <paramref name="coord"/>,
    /// applying East-West cylindrical wrapping when enabled.
    /// </summary>
    public HexField GetField(HexCoord coord)
    {
        int index = Dimensions.ResolveAxialIndex(coord, out _);
        return _fields[index];
    }

    /// <summary>
    /// Gets the <see cref="HexField"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public HexField GetField(int col, int row)
    {
        int index = Dimensions.ResolveOffsetIndex(col, row);
        return _fields[index];
    }

    /// <summary>
    /// Attempts to retrieve the <see cref="HexField"/> at axial coordinate <paramref name="coord"/>,
    /// returning <see langword="false"/> when outside polar or non-wrapping bounds.
    /// </summary>
    public bool TryGetField(HexCoord coord, [NotNullWhen(true)] out HexField? field)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            field = null;
            return false;
        }

        field = _fields[index];
        return true;
    }
}
