using System.Numerics;

namespace Civitas.Core.World;

/// <summary>
/// Six-bit flags corresponding to the six neighbor directions of a Pointy-Top hexagon.
/// </summary>
[Flags]
public enum HexEdges
{
    None = 0,
    NorthEast = 1 << HexDirection.NorthEast,
    East = 1 << HexDirection.East,
    SouthEast = 1 << HexDirection.SouthEast,
    SouthWest = 1 << HexDirection.SouthWest,
    West = 1 << HexDirection.West,
    NorthWest = 1 << HexDirection.NorthWest,
    All = NorthEast | East | SouthEast | SouthWest | West | NorthWest,
}

/// <summary>
/// Compact, immutable 6-bit value type representing directional tile-to-tile neighbor links (such as road links,
/// river crossings, or autotiling connections between adjacent tile-owned border tiles), including reciprocal
/// shared-direction helpers between neighboring hexes. Borders themselves are tile-owned rather than stored between edges.
/// </summary>
public readonly record struct HexEdgeMask
{
    /// <summary>
    /// Bitmask covering all six valid hex edges (<c>0b0011_1111</c>).
    /// </summary>
    public const byte AllEdgesBits = 0x3F;

    private readonly byte _bits;

    private HexEdgeMask(byte bits)
    {
        _bits = (byte)(bits & AllEdgesBits);
    }

    /// <summary>
    /// Empty edge mask with no active edges.
    /// </summary>
    public static HexEdgeMask None => default;

    /// <summary>
    /// Full edge mask with all six hex edges active.
    /// </summary>
    public static HexEdgeMask All => new(AllEdgesBits);

    /// <summary>
    /// Gets the raw 6-bit mask in the range <c>[0x00, 0x3F]</c>.
    /// </summary>
    public byte Bits => _bits;

    /// <summary>
    /// Gets the typed <see cref="HexEdges"/> representation of this mask.
    /// </summary>
    public HexEdges Edges => (HexEdges)_bits;

    /// <summary>
    /// Gets whether at least one hex edge is active.
    /// </summary>
    public bool Any => _bits != 0;

    /// <summary>
    /// Gets the number of active edges (<c>0..6</c>).
    /// </summary>
    public int EdgeCount => BitOperations.PopCount(_bits);

    /// <summary>
    /// Creates a <see cref="HexEdgeMask"/> from a validated 6-bit value.
    /// </summary>
    public static HexEdgeMask FromBits(byte bits)
    {
        if ((bits & ~AllEdgesBits) != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bits),
                bits,
                "HexEdgeMask bits must only set the lowest 6 bits (0x00..0x3F).");
        }

        return new HexEdgeMask(bits);
    }

    /// <summary>
    /// Creates a <see cref="HexEdgeMask"/> from <see cref="HexEdges"/>.
    /// </summary>
    public static HexEdgeMask FromEdges(HexEdges edges)
    {
        if (((int)edges & ~AllEdgesBits) != 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(edges),
                edges,
                "HexEdges value contains unsupported bits outside HexEdges.All.");
        }

        return new HexEdgeMask((byte)edges);
    }

    /// <summary>
    /// Creates a single-edge mask for <paramref name="direction"/>.
    /// </summary>
    public static HexEdgeMask ForDirection(HexDirection direction)
    {
        HexDirectionExtensions.Validate(direction);
        return new HexEdgeMask((byte)(1 << (int)direction));
    }

    /// <summary>
    /// Queries whether the edge facing <paramref name="direction"/> is active.
    /// </summary>
    public bool HasEdge(HexDirection direction)
    {
        HexDirectionExtensions.Validate(direction);
        return (_bits & (1 << (int)direction)) != 0;
    }

    /// <summary>
    /// Returns a new mask with the edge facing <paramref name="direction"/> enabled.
    /// </summary>
    public HexEdgeMask WithEdge(HexDirection direction)
    {
        HexDirectionExtensions.Validate(direction);
        return new HexEdgeMask((byte)(_bits | (1 << (int)direction)));
    }

    /// <summary>
    /// Returns a new mask with the edge facing <paramref name="direction"/> cleared.
    /// </summary>
    public HexEdgeMask WithoutEdge(HexDirection direction)
    {
        HexDirectionExtensions.Validate(direction);
        return new HexEdgeMask((byte)(_bits & ~(1 << (int)direction)));
    }

    /// <summary>
    /// Returns a new mask with the edge facing <paramref name="direction"/> set to <paramref name="enabled"/>.
    /// </summary>
    public HexEdgeMask SetEdge(HexDirection direction, bool enabled) =>
        enabled ? WithEdge(direction) : WithoutEdge(direction);

    /// <summary>
    /// Combines active edges from both masks.
    /// </summary>
    public HexEdgeMask BitwiseOr(HexEdgeMask other) => new((byte)(_bits | other._bits));

    /// <summary>
    /// Intersects active edges shared by both masks.
    /// </summary>
    public HexEdgeMask BitwiseAnd(HexEdgeMask other) => new((byte)(_bits & other._bits));

    /// <summary>
    /// Sets a shared directional link on <paramref name="tileMask"/> facing <paramref name="directionToNeighbor"/>
    /// and mirrors the reciprocal opposite direction on <paramref name="neighborMask"/>.
    /// </summary>
    public static (HexEdgeMask Tile, HexEdgeMask Neighbor) WithSharedEdge(
        HexEdgeMask tileMask,
        HexEdgeMask neighborMask,
        HexDirection directionToNeighbor)
    {
        HexDirection opposite = directionToNeighbor.Opposite();
        return (tileMask.WithEdge(directionToNeighbor), neighborMask.WithEdge(opposite));
    }

    /// <summary>
    /// Clears a shared directional link on <paramref name="tileMask"/> facing <paramref name="directionToNeighbor"/>
    /// and clears the reciprocal opposite direction on <paramref name="neighborMask"/>.
    /// </summary>
    public static (HexEdgeMask Tile, HexEdgeMask Neighbor) WithoutSharedEdge(
        HexEdgeMask tileMask,
        HexEdgeMask neighborMask,
        HexDirection directionToNeighbor)
    {
        HexDirection opposite = directionToNeighbor.Opposite();
        return (tileMask.WithoutEdge(directionToNeighbor), neighborMask.WithoutEdge(opposite));
    }

    /// <summary>
    /// Verifies that this tile's directional link facing <paramref name="directionToNeighbor"/> matches the reciprocal
    /// opposite direction on <paramref name="neighborMask"/>.
    /// </summary>
    public bool HasReciprocalEdgeWith(HexEdgeMask neighborMask, HexDirection directionToNeighbor)
    {
        HexDirection opposite = directionToNeighbor.Opposite();
        return HasEdge(directionToNeighbor) == neighborMask.HasEdge(opposite);
    }

    public static HexEdgeMask operator |(HexEdgeMask left, HexEdgeMask right) => left.BitwiseOr(right);

    public static HexEdgeMask operator &(HexEdgeMask left, HexEdgeMask right) => left.BitwiseAnd(right);
}
