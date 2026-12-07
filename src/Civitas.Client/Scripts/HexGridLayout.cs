using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Converts <see cref="HexCoord"/> coordinates and <see cref="HexDirection"/> links into Pointy-Top 3D world positions.
/// </summary>
internal static class HexGridLayout
{
    public const float HexRadius = 1.0f;
    private static readonly float Sqrt3 = MathF.Sqrt(3.0f);

    public static Vector3 GetHexCenter(HexCoord coord, float hexRadius = HexRadius, float y = 0.0f)
    {
        float x = hexRadius * Sqrt3 * (coord.Q + (0.5f * coord.R));
        float z = hexRadius * 1.5f * coord.R;
        return new Vector3(x, y, z);
    }

    public static Vector3 GetHexCenter(int col, int row, float hexRadius = HexRadius, float y = 0.0f) =>
        GetHexCenter(HexCoord.FromOffset(col, row), hexRadius, y);

    public static Vector3 GetMapCenter(HexMapDimensions dimensions, float hexRadius = HexRadius)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        Vector3 first = GetHexCenter(0, 0, hexRadius);
        Vector3 last = GetHexCenter(dimensions.Width - 1, dimensions.Height - 1, hexRadius);
        return (first + last) * 0.5f;
    }

    public static Vector3 GetCornerOffset(int cornerIndex, float hexRadius = HexRadius)
    {
        // Pointy-Top corners ordered clockwise starting at North (-90 deg) so edge i faces HexDirection i.
        float angleRadians = Mathf.DegToRad(-90.0f + (60.0f * (cornerIndex % 6)));
        return new Vector3(hexRadius * MathF.Cos(angleRadians), 0.0f, hexRadius * MathF.Sin(angleRadians));
    }

    public static Vector3 GetEdgeMidpointOffset(HexDirection direction, float hexRadius = HexRadius)
    {
        int dirIndex = (int)direction;
        return (GetCornerOffset(dirIndex, hexRadius) + GetCornerOffset((dirIndex + 1) % 6, hexRadius)) * 0.5f;
    }
}
