using System.Diagnostics.CodeAnalysis;

namespace Civitas.Rendering.Contracts.Hex;

/// <summary>
/// Immutable odd-r pointy-top hex grid coordinate with deterministic XZ projection and axial math.
/// </summary>
public readonly record struct HexCoord(int Q, int R)
{
    private const float Sqrt3 = 1.7320508075688772f;

    private static readonly (int DeltaQ, int DeltaR)[] EvenRowNeighborOffsets =
    [
        (1, 0),
        (0, -1),
        (-1, -1),
        (-1, 0),
        (-1, 1),
        (0, 1),
    ];

    private static readonly (int DeltaQ, int DeltaR)[] OddRowNeighborOffsets =
    [
        (1, 0),
        (1, -1),
        (0, -1),
        (-1, 0),
        (0, 1),
        (1, 1),
    ];

    /// <summary>
    /// Projects this odd-r pointy-top hex coordinate onto world XZ space.
    /// </summary>
    public (float X, float Z) ToWorldXZ(float hexRadius)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(hexRadius);

        float rowOffset = (R & 1) != 0 ? 0.5f : 0.0f;
        float x = hexRadius * Sqrt3 * (Q + rowOffset);
        float z = hexRadius * 1.5f * R;
        return (x, z);
    }

    /// <summary>
    /// Converts this odd-r offset coordinate into pointy-top axial coordinates.
    /// </summary>
    public (int AxialQ, int AxialR) ToAxial()
    {
        int axialQ = Q - ((R - (R & 1)) / 2);
        return (axialQ, R);
    }

    /// <summary>
    /// Creates an odd-r offset coordinate from pointy-top axial coordinates.
    /// </summary>
    public static HexCoord FromAxial(int axialQ, int axialR)
    {
        int q = axialQ + ((axialR - (axialR & 1)) / 2);
        return new HexCoord(q, axialR);
    }

    /// <summary>
    /// Computes exact hex-grid step distance to another coordinate.
    /// </summary>
    public int DistanceTo(HexCoord other)
    {
        (int q1, int r1) = ToAxial();
        (int q2, int r2) = other.ToAxial();
        int s1 = -q1 - r1;
        int s2 = -q2 - r2;

        return (Math.Abs(q1 - q2) + Math.Abs(r1 - r2) + Math.Abs(s1 - s2)) / 2;
    }

    /// <summary>
    /// Returns all 6 adjacent hex coordinates in counter-clockwise order starting at East.
    /// </summary>
    [SuppressMessage("Design", "CA1024:Use properties where appropriate", Justification = "Allocates a fresh 6-element neighbor collection on each call.")]
    public IReadOnlyList<HexCoord> GetNeighbors()
    {
        (int DeltaQ, int DeltaR)[] offsets = (R & 1) == 0 ? EvenRowNeighborOffsets : OddRowNeighborOffsets;
        var neighbors = new HexCoord[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            neighbors[i] = new HexCoord(Q + offsets[i].DeltaQ, R + offsets[i].DeltaR);
        }

        return neighbors;
    }

    /// <summary>
    /// Checks whether this coordinate falls inside a rectangular [0..width) x [0..height) grid.
    /// </summary>
    public bool IsInBounds(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        return Q >= 0 && Q < width && R >= 0 && R < height;
    }
}
