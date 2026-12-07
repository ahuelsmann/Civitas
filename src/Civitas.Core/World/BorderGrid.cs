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
        _tiles[ResolveOffsetIndex(Dimensions, col, row)];

    /// <summary>
    /// Gets the <see cref="TileBorderState"/> at axial coordinate <paramref name="coord"/>,
    /// applying East-West cylindrical wrapping when enabled.
    /// </summary>
    public TileBorderState GetTile(HexCoord coord) =>
        _tiles[ResolveAxialIndex(Dimensions, coord, out _)];

    /// <summary>
    /// Attempts to read the <see cref="TileBorderState"/> at <paramref name="coord"/>,
    /// returning <see langword="false"/> if the coordinate lies outside polar or non-wrapping bounds.
    /// </summary>
    public bool TryGetTile(HexCoord coord, out TileBorderState state)
    {
        if (!TryResolveAxialIndex(Dimensions, coord, out int index, out _))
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
        _tiles[ResolveOffsetIndex(Dimensions, col, row)] = state;

    /// <summary>
    /// Sets the <see cref="TileBorderState"/> at axial coordinate <paramref name="coord"/>,
    /// applying East-West cylindrical wrapping when enabled.
    /// </summary>
    public void SetTile(HexCoord coord, TileBorderState state) =>
        _tiles[ResolveAxialIndex(Dimensions, coord, out _)] = state;

    /// <summary>
    /// Clears all border structures and crossings from the grid.
    /// </summary>
    public void Clear() => Array.Clear(_tiles);

    /// <summary>
    /// Computes the 6-bit <see cref="HexEdgeMask"/> indicating which neighboring hex directions connect
    /// from canonical offset coordinates <c>(col, row)</c> to adjacent border or crossing tiles.
    /// Returns <see cref="HexEdgeMask.None"/> if the tile at <c>(col, row)</c> has <see cref="BorderTileKind.None"/>.
    /// </summary>
    public HexEdgeMask GetConnectionMask(int col, int row)
    {
        _ = ResolveOffsetIndex(Dimensions, col, row);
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

        int centerIndex = ResolveAxialIndex(dimensions, coord, out HexCoord canonicalCenter);
        if (!tiles[centerIndex].IsBorderTile)
        {
            return HexEdgeMask.None;
        }

        HexEdgeMask mask = HexEdgeMask.None;
        foreach (HexDirection direction in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(canonicalCenter, direction, out HexCoord neighbor) &&
                TryResolveAxialIndex(dimensions, neighbor, out int neighborIndex, out _) &&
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

    private static int ResolveOffsetIndex(HexMapDimensions dimensions, int col, int row)
    {
        if ((uint)col >= (uint)dimensions.Width)
        {
            throw new ArgumentOutOfRangeException(
                nameof(col),
                col,
                $"Offset column {col} is outside map width [0, {dimensions.Width - 1}].");
        }

        if ((uint)row >= (uint)dimensions.Height)
        {
            throw new ArgumentOutOfRangeException(
                nameof(row),
                row,
                $"Offset row {row} is outside map height [0, {dimensions.Height - 1}].");
        }

        return (row * dimensions.Width) + col;
    }

    private static int ResolveAxialIndex(
        HexMapDimensions dimensions,
        HexCoord coord,
        out HexCoord canonicalCoord)
    {
        if (!TryResolveAxialIndex(dimensions, coord, out int index, out canonicalCoord))
        {
            (int rawCol, int rawRow) = coord.ToOffset();
            throw new ArgumentOutOfRangeException(
                nameof(coord),
                $"Axial coordinate ({coord.Q}, {coord.R}) [offset ({rawCol}, {rawRow})] is outside map bounds {dimensions.Width}x{dimensions.Height}.");
        }

        return index;
    }

    private static bool TryResolveAxialIndex(
        HexMapDimensions dimensions,
        HexCoord coord,
        out int index,
        out HexCoord canonicalCoord)
    {
        (int rawCol, int row) = coord.ToOffset();
        if (!dimensions.IsRowInBounds(row))
        {
            index = -1;
            canonicalCoord = default;
            return false;
        }

        int col;
        if (dimensions.WrapsEastWest)
        {
            col = dimensions.WrapOffsetColumn(rawCol);
        }
        else
        {
            if ((uint)rawCol >= (uint)dimensions.Width)
            {
                index = -1;
                canonicalCoord = default;
                return false;
            }

            col = rawCol;
        }

        canonicalCoord = HexCoord.FromOffset(col, row);
        index = (row * dimensions.Width) + col;
        return true;
    }
}
