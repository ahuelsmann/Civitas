namespace Civitas.Core.World;

/// <summary>
/// Six cardinal edge and neighbor directions for a Pointy-Top hexagon, ordered clockwise starting at North-East.
/// </summary>
public enum HexDirection
{
    NorthEast = 0,
    East = 1,
    SouthEast = 2,
    SouthWest = 3,
    West = 4,
    NorthWest = 5,
}

/// <summary>
/// Domain operations on <see cref="HexDirection"/>.
/// </summary>
public static class HexDirectionExtensions
{
    private static readonly HexDirection[] ClockwiseDirections =
    [
        HexDirection.NorthEast,
        HexDirection.East,
        HexDirection.SouthEast,
        HexDirection.SouthWest,
        HexDirection.West,
        HexDirection.NorthWest,
    ];

    /// <summary>
    /// Gets all six directions in clockwise order starting at <see cref="HexDirection.NorthEast"/>.
    /// </summary>
    public static ReadOnlySpan<HexDirection> All => ClockwiseDirections;

    /// <summary>
    /// Returns the opposite edge/neighbor direction (<c>+3 mod 6</c>).
    /// </summary>
    public static HexDirection Opposite(this HexDirection direction)
    {
        Validate(direction);
        return (HexDirection)(((int)direction + 3) % 6);
    }

    /// <summary>
    /// Rotates one step clockwise (<c>+1 mod 6</c>).
    /// </summary>
    public static HexDirection RotateClockwise(this HexDirection direction)
    {
        Validate(direction);
        return (HexDirection)(((int)direction + 1) % 6);
    }

    /// <summary>
    /// Rotates one step counter-clockwise (<c>+5 mod 6</c>).
    /// </summary>
    public static HexDirection RotateCounterClockwise(this HexDirection direction)
    {
        Validate(direction);
        return (HexDirection)(((int)direction + 5) % 6);
    }

    internal static void Validate(HexDirection direction)
    {
        if ((uint)direction >= 6u)
        {
            throw new ArgumentOutOfRangeException(
                nameof(direction),
                direction,
                "HexDirection must be in the range [0, 5].");
        }
    }
}
