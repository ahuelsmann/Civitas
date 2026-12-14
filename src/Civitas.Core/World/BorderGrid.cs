namespace Civitas.Core.World;

/// <summary>
/// Dense tile-owned border layer over a <see cref="HexMapDimensions"/> world, storing per-tile
/// <see cref="TileBorderState"/> values and deriving contiguous 6-direction neighbor connection masks
/// (including East-West cylindrical wrapping) without storing borders between hex edges.
/// </summary>
public sealed class BorderGrid
{
    private readonly TileBorderState[] _tiles;

    /// <summary>
    /// Initializes an empty <see cref="BorderGrid"/> for the given <paramref name="dimensions"/>.
    /// </summary>
    public BorderGrid(HexMapDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        Dimensions = dimensions;
        _tiles = new TileBorderState[dimensions.TotalTiles];
    }

    /// <summary>
    /// Gets the map dimensions governing bounds and cylindrical wrapping for this grid.
    /// </summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>
    /// Gets a read-only span over all tile border states in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TileBorderState> Tiles => _tiles;

    /// <summary>
    /// Gets the <see cref="TileBorderState"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public TileBorderState GetTile(int col, int row) =>
        _tiles[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the <see cref="TileBorderState"/> at axial coordinate <paramref name="coord"/>,
    /// applying East-West cylindrical wrapping when enabled.
    /// </summary>
    public TileBorderState GetTile(HexCoord coord) =>
        _tiles[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Attempts to read the <see cref="TileBorderState"/> at <paramref name="coord"/>,
    /// returning <see langword="false"/> if the coordinate lies outside polar or non-wrapping bounds.
    /// </summary>
    public bool TryGetTile(HexCoord coord, out TileBorderState state)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            state = default;
            return false;
        }

        state = _tiles[index];
        return true;
    }

    /// <summary>
    /// Sets the <see cref="TileBorderState"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public void SetTile(int col, int row, TileBorderState state) =>
        _tiles[Dimensions.ResolveOffsetIndex(col, row)] = state;

    /// <summary>
    /// Sets the <see cref="TileBorderState"/> at axial coordinate <paramref name="coord"/>,
    /// applying East-West cylindrical wrapping when enabled.
    /// </summary>
    public void SetTile(HexCoord coord, TileBorderState state) =>
        _tiles[Dimensions.ResolveAxialIndex(coord, out _)] = state;

    /// <summary>
    /// Clears all border structures and crossings from the grid.
    /// </summary>
    public void Clear() => Array.Clear(_tiles);

    internal void RestoreTiles(ReadOnlySpan<TileBorderState> tiles)
    {
        if (tiles.Length != _tiles.Length)
        {
            throw new ArgumentException($"Expected {_tiles.Length} border tiles, got {tiles.Length}.", nameof(tiles));
        }

        tiles.CopyTo(_tiles);
    }

    /// <summary>
    /// Computes the 6-bit <see cref="HexEdgeMask"/> indicating which neighboring hex directions connect
    /// from canonical offset coordinates <c>(col, row)</c> to adjacent border or crossing tiles.
    /// Returns <see cref="HexEdgeMask.None"/> if the tile at <c>(col, row)</c> has <see cref="BorderTileKind.None"/>.
    /// </summary>
    public HexEdgeMask GetConnectionMask(int col, int row)
    {
        _ = Dimensions.ResolveOffsetIndex(col, row);
        return ComputeConnectionMask(Dimensions, _tiles, HexCoord.FromOffset(col, row));
    }

    /// <summary>
    /// Computes the 6-bit <see cref="HexEdgeMask"/> indicating which neighboring hex directions connect
    /// from <paramref name="coord"/> to adjacent border or crossing tiles. Returns <see cref="HexEdgeMask.None"/>
    /// if the tile at <paramref name="coord"/> has <see cref="BorderTileKind.None"/>.
    /// </summary>
    public HexEdgeMask GetConnectionMask(HexCoord coord) =>
        ComputeConnectionMask(Dimensions, _tiles, coord);

    /// <summary>
    /// Computes the 6-bit neighbor connection mask for a tile-owned border/crossing at <paramref name="coord"/>
    /// over a caller-supplied row-major <paramref name="tiles"/> buffer.
    /// </summary>
    public static HexEdgeMask ComputeConnectionMask(
        HexMapDimensions dimensions,
        ReadOnlySpan<TileBorderState> tiles,
        HexCoord coord)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        if (tiles.Length != dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {dimensions.TotalTiles} tiles for {dimensions.Width}x{dimensions.Height} grid, got {tiles.Length}.",
                nameof(tiles));
        }

        int centerIndex = dimensions.ResolveAxialIndex(coord, out HexCoord canonicalCenter);
        if (!tiles[centerIndex].IsBorderTile)
        {
            return HexEdgeMask.None;
        }

        HexEdgeMask mask = HexEdgeMask.None;
        foreach (HexDirection direction in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(canonicalCenter, direction, out HexCoord neighbor) &&
                dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out _) &&
                tiles[neighborIndex].IsBorderTile)
            {
                mask = mask.WithEdge(direction);
            }
        }

        return mask;
    }

    /// <summary>
    /// Counts how many tiles currently match <paramref name="kind"/>.
    /// </summary>
    public int CountTiles(BorderTileKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "BorderTileKind must be a defined enum value.");
        }

        int count = 0;
        foreach (TileBorderState tile in _tiles)
        {
            if (tile.Kind == kind)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Counts all tiles occupied by any border structure or <see cref="BorderTileKind.BorderCrossing"/>.
    /// </summary>
    public int CountBorderTiles()
    {
        int count = 0;
        foreach (TileBorderState tile in _tiles)
        {
            if (tile.IsBorderTile)
            {
                count++;
            }
        }

        return count;
    }
}
