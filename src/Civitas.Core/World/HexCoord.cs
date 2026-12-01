namespace Civitas.Core.World;

/// <summary>
/// Axial coordinates <c>(Q, R)</c> for a Pointy-Top hexagon with derived cube coordinate <c>S = -Q - R</c>.
/// </summary>
/// <param name="Q">Column-like axial axis increasing East.</param>
/// <param name="R">Row-like axial axis increasing South-East.</param>
public readonly record struct HexCoord(int Q, int R)
{
    /// <summary>
    /// Axial origin <c>(0, 0)</c>.
    /// </summary>
    public static HexCoord Origin => new(0, 0);

    /// <summary>
    /// Derived cube coordinate satisfying <c>Q + R + S == 0</c>.
    /// Throws <see cref="OverflowException"/> if <c>-Q - R</c> exceeds 32-bit signed integer bounds.
    /// </summary>
    public int S => checked((int)(-(long)Q - R));

    /// <summary>
    /// Computes the exact hex-step Manhattan distance between this hex and <paramref name="other"/> as a 64-bit integer,
    /// guaranteed never to overflow across the entire <see cref="int"/> coordinate range.
    /// </summary>
    public long LongDistanceTo(HexCoord other)
    {
        long dq = (long)Q - other.Q;
        long dr = (long)R - other.R;
        long ds = -dq - dr;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(ds)) / 2L;
    }

    /// <summary>
    /// Computes the exact hex-step Manhattan distance between this hex and <paramref name="other"/>.
    /// Throws <see cref="OverflowException"/> if the distance exceeds <see cref="int.MaxValue"/>.
    /// </summary>
    public int DistanceTo(HexCoord other) => checked((int)LongDistanceTo(other));

    /// <summary>
    /// Returns the unconstrained adjacent hex in <paramref name="direction"/> using checked integer arithmetic.
    /// Use <see cref="HexMapDimensions.TryResolveNeighbor"/> for cylindrical wrapping and polar bounds.
    /// </summary>
    public HexCoord Neighbor(HexDirection direction) =>
        direction switch
        {
            HexDirection.NorthEast => new HexCoord(checked(Q + 1), checked(R - 1)),
            HexDirection.East => new HexCoord(checked(Q + 1), R),
            HexDirection.SouthEast => new HexCoord(Q, checked(R + 1)),
            HexDirection.SouthWest => new HexCoord(checked(Q - 1), checked(R + 1)),
            HexDirection.West => new HexCoord(checked(Q - 1), R),
            HexDirection.NorthWest => new HexCoord(Q, checked(R - 1)),
            _ => throw new ArgumentOutOfRangeException(
                nameof(direction),
                direction,
                "HexDirection must be in the range [0, 5]."),
        };

    /// <summary>
    /// Converts this Pointy-Top axial coordinate to odd-r offset coordinates <c>(Column, Row)</c>,
    /// where odd rows are shifted East by <c>+0.5</c> hex width.
    /// Throws <see cref="OverflowException"/> if the resulting offset column exceeds <see cref="int"/> bounds.
    /// </summary>
    public (int Column, int Row) ToOffset()
    {
        int halfRow = (int)(((long)R - (R & 1)) / 2L);
        int col = checked(Q + halfRow);
        return (col, R);
    }

    /// <summary>
    /// Converts odd-r offset coordinates <c>(col, row)</c> to Pointy-Top axial coordinates <see cref="HexCoord"/>.
    /// Throws <see cref="OverflowException"/> if the resulting axial <c>Q</c> coordinate exceeds <see cref="int"/> bounds.
    /// </summary>
    public static HexCoord FromOffset(int col, int row)
    {
        int halfRow = (int)(((long)row - (row & 1)) / 2L);
        int q = checked(col - halfRow);
        return new HexCoord(q, row);
    }
}
