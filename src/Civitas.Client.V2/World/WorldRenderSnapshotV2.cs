using System.Collections.Immutable;
using Godot;

namespace Civitas.Client.V2.World;

internal readonly record struct HexCoordV2(int Q, int R);

internal enum PropKindV2
{
    IronOre,
    Wheat,
    Stag,
    Wolf,
}

internal readonly record struct WorldFeatureV2(
    PropKindV2 Kind,
    HexCoordV2 Hex,
    Vector2 WorldXZ,
    float YawRadians,
    float TargetHeight);

internal sealed record WorldRenderSnapshotV2(
    int GridWidth,
    int GridHeight,
    float HexRadius,
    float WorldMinX,
    float WorldMaxX,
    float WorldMinZ,
    float WorldMaxZ,
    float WaterLevel,
    int HeightmapResolution,
    float[] Heights,
    Color[] BiomeWeights,
    HexCoordV2 SettlementHex,
    Vector2 SettlementCenterXZ,
    Vector2 CampfireXZ,
    Vector2 FordCenterXZ,
    Vector2 RiffleCenterXZ,
    ImmutableArray<Vector2> DirtPathPoints,
    ImmutableArray<Vector2> RiverCenterPoints,
    HexCoordV2 SettlerUnitHex,
    ImmutableArray<HexCoordV2> ReachableHexes,
    ImmutableArray<HexCoordV2> PlannedPathHexes,
    ImmutableArray<WorldFeatureV2> Features)
{
    private const float Sqrt3 = 1.7320508f;

    public Vector2 HexToWorldXZ(HexCoordV2 hex)
    {
        float centeredQ = hex.Q - ((GridWidth - 1) * 0.5f);
        float centeredR = hex.R - ((GridHeight - 1) * 0.5f);
        float x = HexRadius * Sqrt3 * (centeredQ + (centeredR * 0.5f));
        float z = HexRadius * 1.5f * centeredR;
        return new Vector2(x, z);
    }

    public float SampleHeight(float worldX, float worldZ)
    {
        int res = HeightmapResolution;
        float u = Mathf.Clamp((worldX - WorldMinX) / (WorldMaxX - WorldMinX), 0f, 1f);
        float v = Mathf.Clamp((worldZ - WorldMinZ) / (WorldMaxZ - WorldMinZ), 0f, 1f);

        float fx = u * (res - 1);
        float fz = v * (res - 1);
        int x0 = Mathf.Clamp((int)MathF.Floor(fx), 0, res - 1);
        int z0 = Mathf.Clamp((int)MathF.Floor(fz), 0, res - 1);
        int x1 = Math.Min(x0 + 1, res - 1);
        int z1 = Math.Min(z0 + 1, res - 1);
        float tx = fx - x0;
        float tz = fz - z0;

        float h00 = Heights[(z0 * res) + x0];
        float h10 = Heights[(z0 * res) + x1];
        float h01 = Heights[(z1 * res) + x0];
        float h11 = Heights[(z1 * res) + x1];

        float hx0 = Mathf.Lerp(h00, h10, tx);
        float hx1 = Mathf.Lerp(h01, h11, tx);
        return Mathf.Lerp(hx0, hx1, tz);
    }

    public Vector3 SampleNormal(float worldX, float worldZ)
    {
        const float eps = 0.25f;
        float hL = SampleHeight(worldX - eps, worldZ);
        float hR = SampleHeight(worldX + eps, worldZ);
        float hD = SampleHeight(worldX, worldZ - eps);
        float hU = SampleHeight(worldX, worldZ + eps);
        return new Vector3(hL - hR, 2f * eps, hD - hU).Normalized();
    }

    public float DistanceToDirtPath(Vector2 p) => DistanceToPolyline(p, DirtPathPoints);

    public float DistanceToRiver(Vector2 p) => DistanceToPolyline(p, RiverCenterPoints);

    internal static float DistanceToPolyline(Vector2 p, ImmutableArray<Vector2> pts)
    {
        float minDist = float.MaxValue;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            float d = DistanceToSegment(p, pts[i], pts[i + 1]);
            if (d < minDist)
            {
                minDist = d;
            }
        }

        return minDist;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.0001f)
        {
            return (p - a).Length();
        }

        float t = Mathf.Clamp((p - a).Dot(ab) / lenSq, 0f, 1f);
        return (p - (a + (ab * t))).Length();
    }
}

internal struct DeterministicRngV2(uint seed)
{
    private uint _state = seed == 0u ? 0x6D2B79F5u : seed;

    public uint NextUInt()
    {
        uint x = _state;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _state = x;
        return x;
    }

    public float NextFloat() => (NextUInt() & 0x00FFFFFFu) / 16777216f;

    public float Range(float min, float max) => min + ((max - min) * NextFloat());
}
