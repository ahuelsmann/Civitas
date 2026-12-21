namespace Civitas.Core.World;

/// <summary>
/// Defines the offset bounds, East-West cylindrical wrapping rule, and <c>32x32</c> chunk indexing geometry
/// for a Pointy-Top hex world.
/// </summary>
public sealed record HexMapDimensions
{
    /// <summary>
    /// Minimum supported map width or height in hexes.
    /// </summary>
    public const int MinDimension = 2;

    /// <summary>
    /// Maximum supported map width or height in hexes (<c>16,384 x 16,384 = 268,435,456</c> tiles).
    /// </summary>
    public const int MaxDimension = 16_384;

    /// <summary>
    /// Edge length of a spatial map chunk in hexes (<c>32x32</c>).
    /// </summary>
    public const int ChunkSize = 32;

    /// <summary>
    /// Bit shift equivalent to dividing by <see cref="ChunkSize"/> (<c>2^5 = 32</c>).
    /// </summary>
    public const int ChunkShift = 5;

    /// <summary>
    /// Bit mask for extracting intra-chunk local coordinates (<c>0..31</c>).
    /// </summary>
    public const int ChunkLocalMask = ChunkSize - 1;

    /// <summary>
    /// Number of tiles stored per full <c>32x32</c> chunk (<c>1,024</c>).
    /// </summary>
    public const int TilesPerChunk = ChunkSize * ChunkSize;

    /// <summary>
    /// Initializes validated map dimensions within <c>[MinDimension, MaxDimension]</c>.
    /// </summary>
    public HexMapDimensions(int width, int height, bool wrapsEastWest = true)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, MinDimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, MaxDimension);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, MinDimension);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, MaxDimension);

        Width = width;
        Height = height;
        WrapsEastWest = wrapsEastWest;
    }

    /// <summary>
    /// Compact theater preset (<c>64x32</c>, <c>2,048</c> hexes, <c>2x1</c> chunks).
    /// </summary>
    public static HexMapDimensions Compact { get; } = new(64, 32, wrapsEastWest: true);

    /// <summary>
    /// Standard campaign preset (<c>128x96</c>, <c>12,288</c> hexes, <c>4x3</c> chunks).
    /// </summary>
    public static HexMapDimensions Standard { get; } = new(128, 96, wrapsEastWest: true);

    /// <summary>
    /// Large theater preset (<c>192x128</c>, <c>24,576</c> hexes, <c>6x4</c> chunks).
    /// </summary>
    public static HexMapDimensions Large { get; } = new(192, 128, wrapsEastWest: true);

    /// <summary>
    /// Multi-day Epic campaign preset (<c>256x160</c>, <c>40,960</c> hexes, <c>8x5</c> chunks).
    /// </summary>
    public static HexMapDimensions Epic { get; } = new(256, 160, wrapsEastWest: true);

    /// <summary>
    /// Standard true-2:1 Earth campaign preset (<c>256x128</c>, <c>32,768</c> hexes, <c>8x4</c> chunks).
    /// </summary>
    public static HexMapDimensions Earth { get; } = new(256, 128, wrapsEastWest: true);

    /// <summary>
    /// Expanded true-2:1 Earth grand-campaign preset (<c>320x160</c>, <c>51,200</c> hexes, <c>10x5</c> chunks).
    /// </summary>
    public static HexMapDimensions EarthLarge { get; } = new(320, 160, wrapsEastWest: true);

    /// <summary>
    /// Maximum Gigantic grand-campaign preset (<c>384x256</c>, <c>98,304</c> hexes, <c>12x8</c> chunks).
    /// </summary>
    public static HexMapDimensions Gigantic { get; } = new(384, 256, wrapsEastWest: true);

    /// <summary>
    /// Map width in odd-r offset columns.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Map height in odd-r offset rows (bounded at North and South poles).
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets whether columns wrap seamlessly East-to-West modulo <see cref="Width"/>.
    /// </summary>
    public bool WrapsEastWest { get; }

    /// <summary>
    /// Total number of addressable hex tiles on the map.
    /// </summary>
    public int TotalTiles => checked(Width * Height);

    /// <summary>
    /// Number of <c>32x32</c> chunk columns spanning <see cref="Width"/>.
    /// </summary>
    public int ChunkColumns => checked((Width + ChunkSize - 1) / ChunkSize);

    /// <summary>
    /// Number of <c>32x32</c> chunk rows spanning <see cref="Height"/>.
    /// </summary>
    public int ChunkRows => checked((Height + ChunkSize - 1) / ChunkSize);

    /// <summary>
    /// Total number of chunks required to cover the world.
    /// </summary>
    public int TotalChunks => checked(ChunkColumns * ChunkRows);

    /// <summary>
    /// Checks whether <paramref name="row"/> lies within polar bounds <c>[0, Height - 1]</c>.
    /// </summary>
    public bool IsRowInBounds(int row) => (uint)row < (uint)Height;

    /// <summary>
    /// Checks whether canonical offset coordinates <c>(col, row)</c> lie within <c>[0, Width - 1] x [0, Height - 1]</c>.
    /// </summary>
    public bool IsOffsetInBounds(int col, int row) =>
        (uint)col < (uint)Width && (uint)row < (uint)Height;

    /// <summary>
    /// Wraps any signed offset column into the canonical cylindrical range <c>[0, Width - 1]</c>.
    /// </summary>
    public int WrapOffsetColumn(int col)
    {
        int remainder = col % Width;
        return remainder < 0 ? remainder + Width : remainder;
    }

    /// <summary>
    /// Resolves the neighboring hex from <paramref name="origin"/> in <paramref name="direction"/>,
    /// applying East-West cylindrical wrapping when <see cref="WrapsEastWest"/> is enabled and rejecting
    /// steps beyond the North (<c>row &lt; 0</c>) or South (<c>row &gt;= Height</c>) polar bounds.
    /// </summary>
    public bool TryResolveNeighbor(HexCoord origin, HexDirection direction, out HexCoord neighbor)
    {
        HexCoord rawNeighbor = origin.Neighbor(direction);
        (int rawCol, int rawRow) = rawNeighbor.ToOffset();

        if (!IsRowInBounds(rawRow))
        {
            neighbor = default;
            return false;
        }

        if (WrapsEastWest)
        {
            int wrappedCol = WrapOffsetColumn(rawCol);
            neighbor = HexCoord.FromOffset(wrappedCol, rawRow);
            return true;
        }

        if ((uint)rawCol >= (uint)Width)
        {
            neighbor = default;
            return false;
        }

        neighbor = HexCoord.FromOffset(rawCol, rawRow);
        return true;
    }

    /// <summary>
    /// Decomposes a canonical offset coordinate into its <c>32x32</c> chunk index and intra-chunk local coordinates.
    /// </summary>
    public (int ChunkColumn, int ChunkRow, int LocalColumn, int LocalRow) GetChunkLocation(int col, int row)
    {
        if (!IsOffsetInBounds(col, row))
        {
            throw new ArgumentOutOfRangeException(
                nameof(col),
                $"Offset coordinate ({col}, {row}) is outside map bounds {Width}x{Height}.");
        }

        return (
            ChunkColumn: col >> ChunkShift,
            ChunkRow: row >> ChunkShift,
            LocalColumn: col & ChunkLocalMask,
            LocalRow: row & ChunkLocalMask);
    }

    internal int ResolveOffsetIndex(int col, int row)
    {
        if ((uint)col >= (uint)Width)
        {
            throw new ArgumentOutOfRangeException(
                nameof(col),
                col,
                $"Offset column {col} is outside map width [0, {Width - 1}].");
        }

        if ((uint)row >= (uint)Height)
        {
            throw new ArgumentOutOfRangeException(
                nameof(row),
                row,
                $"Offset row {row} is outside map height [0, {Height - 1}].");
        }

        return (row * Width) + col;
    }

    internal int ResolveAxialIndex(HexCoord coord, out HexCoord canonicalCoord)
    {
        if (!TryResolveAxialIndex(coord, out int index, out canonicalCoord))
        {
            (int rawCol, int rawRow) = coord.ToOffset();
            throw new ArgumentOutOfRangeException(
                nameof(coord),
                $"Axial coordinate ({coord.Q}, {coord.R}) [offset ({rawCol}, {rawRow})] is outside map bounds {Width}x{Height}.");
        }

        return index;
    }

    internal bool TryResolveAxialIndex(HexCoord coord, out int index, out HexCoord canonicalCoord)
    {
        (int rawCol, int row) = coord.ToOffset();
        if (!IsRowInBounds(row))
        {
            index = -1;
            canonicalCoord = default;
            return false;
        }

        int col;
        if (WrapsEastWest)
        {
            col = WrapOffsetColumn(rawCol);
        }
        else
        {
            if ((uint)rawCol >= (uint)Width)
            {
                index = -1;
                canonicalCoord = default;
                return false;
            }

            col = rawCol;
        }

        canonicalCoord = HexCoord.FromOffset(col, row);
        index = (row * Width) + col;
        return true;
    }
}
