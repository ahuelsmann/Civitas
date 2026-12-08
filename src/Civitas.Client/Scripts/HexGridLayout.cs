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

    public static HexCoord WorldToHex(Vector3 worldPosition, float hexRadius = HexRadius)
    {
        float qFrac = (((Sqrt3 / 3.0f) * worldPosition.X) - ((1.0f / 3.0f) * worldPosition.Z)) / hexRadius;
        float rFrac = ((2.0f / 3.0f) * worldPosition.Z) / hexRadius;
        float sFrac = -qFrac - rFrac;

        int qRound = Mathf.RoundToInt(qFrac);
        int rRound = Mathf.RoundToInt(rFrac);
        int sRound = Mathf.RoundToInt(sFrac);

        float qDiff = MathF.Abs(qRound - qFrac);
        float rDiff = MathF.Abs(rRound - rFrac);
        float sDiff = MathF.Abs(sRound - sFrac);

        if (qDiff > rDiff && qDiff > sDiff)
        {
            qRound = -rRound - sRound;
        }
        else if (rDiff > sDiff)
        {
            rRound = -qRound - sRound;
        }

        return new HexCoord(qRound, rRound);
    }

    public static bool IsPointInsideHexXZ(Vector3 worldPoint, Vector3 hexCenter, float hexRadius = HexRadius)
    {
        float dx = MathF.Abs(worldPoint.X - hexCenter.X);
        float dz = MathF.Abs(worldPoint.Z - hexCenter.Z);
        float halfWidth = Sqrt3 * 0.5f * hexRadius;
        if (dx > halfWidth || dz > hexRadius)
        {
            return false;
        }

        return (halfWidth * hexRadius) - (halfWidth * dz) - (0.5f * hexRadius * dx) >= 0.0f;
    }
}
