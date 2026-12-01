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
    /// </summary>
    public int S => -Q - R;

    /// <summary>
    /// Computes the exact hex-step Manhattan distance between this hex and <paramref name="other"/>.
    /// </summary>
    public int DistanceTo(HexCoord other)
    {
        long dq = (long)Q - other.Q;
        long dr = (long)R - other.R;
        long ds = dq + dr;
        return (int)((Math.Abs(dq) + Math.Abs(dr) + Math.Abs(ds)) / 2L);
    }

    /// <summary>
    /// Returns the unconstrained adjacent hex in <paramref name="direction"/>.
    /// Use <see cref="HexMapDimensions.TryResolveNeighbor"/> for cylindrical wrapping and polar bounds.
    /// </summary>
    public HexCoord Neighbor(HexDirection direction) =>
        direction switch
        {
            HexDirection.NorthEast => new HexCoord(Q + 1, R - 1),
            HexDirection.East => new HexCoord(Q + 1, R),
            HexDirection.SouthEast => new HexCoord(Q, R + 1),
            HexDirection.SouthWest => new HexCoord(Q - 1, R + 1),
            HexDirection.West => new HexCoord(Q - 1, R),
            HexDirection.NorthWest => new HexCoord(Q, R - 1),
            _ => throw new ArgumentOutOfRangeException(
                nameof(direction),
                direction,
                "HexDirection must be in the range [0, 5]."),
        };

    /// <summary>
    /// Converts this Pointy-Top axial coordinate to odd-r offset coordinates <c>(Column, Row)</c>,
    /// where odd rows are shifted East by <c>+0.5</c> hex width.
    /// </summary>
    public (int Column, int Row) ToOffset()
    {
        int parity = R & 1;
        int col = Q + ((R - parity) / 2);
        return (col, R);
    }

    /// <summary>
    /// Converts odd-r offset coordinates <c>(col, row)</c> to Pointy-Top axial coordinates <see cref="HexCoord"/>.
    /// </summary>
    public static HexCoord FromOffset(int col, int row)
    {
        int parity = row & 1;
        int q = col - ((row - parity) / 2);
        return new HexCoord(q, row);
    }
}
