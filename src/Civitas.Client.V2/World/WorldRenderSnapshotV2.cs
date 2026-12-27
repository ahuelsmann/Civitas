using System.Collections.Immutable;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client.V2.World;

internal enum WorldThemeV2
{
    Earth = 0,
    Mars = 1,
    Moon = 2,
    Exoplanet = 3,
}

internal enum SceneScaleV2
{
    City = 0,
    Planet = 1,
    SolarSystem = 2,
    Galaxy = 3,
}

internal readonly record struct HexCoordV2(int Q, int R)
{
    public HexCoord ToCore() => new(Q, R);

    public static HexCoordV2 FromCore(HexCoord coord) => new(coord.Q, coord.R);
}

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

internal readonly record struct UnitRenderStateV2(
    int UnitId,
    UnitKind Kind,
    HexCoordV2 Hex,
    Vector2 WorldXZ,
    int MovementPoints,
    int MaxMovementPoints,
    bool IsPlayerOwned,
    string OwnerCivId = "player-terran-pioneers");

internal readonly record struct SettlementRenderStateV2(
    HexCoordV2 Hex,
    Vector2 WorldXZ,
    SettlementStage Stage,
    bool IsPlayerOwned = true,
    string OwnerCivId = "player-terran-pioneers");

internal readonly record struct RivalBorderMarkerV2(
    HexCoordV2 Hex,
    Vector2 WorldXZ,
    string OwnerCivId);

internal sealed record WorldRenderSnapshotV2(
    int GridWidth,
    int GridHeight,
    float HexRadius,
    float WorldMinX,
    float WorldMaxX,
    float WorldMinZ,
    float WorldMaxZ,
    float WaterLevel,
    int HeightmapWidth,
    int HeightmapHeight,
    float[] Heights,
    Color[] BiomeWeights,
    Color[]? BiomeWeightsExtra,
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
    ImmutableArray<WorldFeatureV2> Features,
    bool IsRealEarth = false,
    WorldThemeV2 Theme = WorldThemeV2.Earth,
    int TurnNumber = 1,
    string WorldName = "Nordic Valley",
    TerrainKind[]? TileTerrains = null,
    bool[]? RiverTiles = null,
    VisibilityState[]? FogStates = null,
    TileResourceDeposit?[]? ResourceDeposits = null,
    ImmutableArray<UnitRenderStateV2> Units = default,
    ImmutableArray<SettlementRenderStateV2> Settlements = default,
    ImmutableArray<RivalBorderMarkerV2> RivalBorders = default)
{
    private const float Sqrt3 = 1.7320508f;

    public int HeightmapResolution => HeightmapWidth;

    public Vector2 HexToWorldXZ(HexCoordV2 hex)
    {
        if (IsRealEarth)
        {
            (int col, int row) = hex.ToCore().ToOffset();
            return OffsetToWorldXZ(col, row);
        }

        float centeredQ = hex.Q - ((GridWidth - 1) * 0.5f);
        float centeredR = hex.R - ((GridHeight - 1) * 0.5f);
        float x = HexRadius * Sqrt3 * (centeredQ + (centeredR * 0.5f));
        float z = HexRadius * 1.5f * centeredR;
        return new Vector2(x, z);
    }

    public Vector2 OffsetToWorldXZ(int col, int row)
    {
        float xOffset = (row & 1) * 0.5f;
        float x = HexRadius * Sqrt3 * ((col - ((GridWidth - 1) * 0.5f)) + xOffset);
        float z = HexRadius * 1.5f * (row - ((GridHeight - 1) * 0.5f));
        return new Vector2(x, z);
    }

    public bool TryWorldXZToHex(Vector2 worldXZ, out HexCoordV2 hex)
    {
        float approxRowF = (worldXZ.Y / (HexRadius * 1.5f)) + ((GridHeight - 1) * 0.5f);
        int approxRow = (int)MathF.Round(approxRowF);
        if (approxRow < 0 || approxRow >= GridHeight)
        {
            hex = default;
            return false;
        }

        float xShift = (approxRow & 1) * 0.5f;
        float approxColF = (worldXZ.X / (HexRadius * Sqrt3)) + ((GridWidth - 1) * 0.5f) - xShift;
        int approxCol = (int)MathF.Round(approxColF);

        float bestDistSq = float.MaxValue;
        int bestCol = -1;
        int bestRow = -1;

        for (int dr = -1; dr <= 1; dr++)
        {
            int r = approxRow + dr;
            if (r < 0 || r >= GridHeight)
            {
                continue;
            }

            for (int dc = -1; dc <= 1; dc++)
            {
                int c = approxCol + dc;
                if (c < 0 || c >= GridWidth)
                {
                    continue;
                }

                Vector2 center = OffsetToWorldXZ(c, r);
                float dSq = (worldXZ - center).LengthSquared();
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestCol = c;
                    bestRow = r;
                }
            }
        }

        if (bestCol < 0 || bestRow < 0)
        {
            hex = default;
            return false;
        }

        hex = HexCoordV2.FromCore(HexCoord.FromOffset(bestCol, bestRow));
        return true;
    }

    public TerrainKind GetTerrainAtOffset(int col, int row)
    {
        if (TileTerrains is null || col < 0 || col >= GridWidth || row < 0 || row >= GridHeight)
        {
            return TerrainKind.Grassland;
        }

        return TileTerrains[(row * GridWidth) + col];
    }

    public VisibilityState GetVisibilityAtOffset(int col, int row)
    {
        if (FogStates is null || col < 0 || col >= GridWidth || row < 0 || row >= GridHeight)
        {
            return VisibilityState.Visible;
        }

        return FogStates[(row * GridWidth) + col];
    }

    public TileResourceDeposit? GetResourceDepositAtOffset(int col, int row)
    {
        if (ResourceDeposits is null || col < 0 || col >= GridWidth || row < 0 || row >= GridHeight)
        {
            return null;
        }

        return ResourceDeposits[(row * GridWidth) + col];
    }

    public float SampleHeight(float worldX, float worldZ)
    {
        int w = HeightmapWidth;
        int h = HeightmapHeight;
        float u = Mathf.Clamp((worldX - WorldMinX) / (WorldMaxX - WorldMinX), 0f, 1f);
        float v = Mathf.Clamp((worldZ - WorldMinZ) / (WorldMaxZ - WorldMinZ), 0f, 1f);

        float fx = u * (w - 1);
        float fz = v * (h - 1);
        int x0 = Mathf.Clamp((int)MathF.Floor(fx), 0, w - 1);
        int z0 = Mathf.Clamp((int)MathF.Floor(fz), 0, h - 1);
        int x1 = Math.Min(x0 + 1, w - 1);
        int z1 = Math.Min(z0 + 1, h - 1);
        float tx = fx - x0;
        float tz = fz - z0;

        float h00 = Heights[(z0 * w) + x0];
        float h10 = Heights[(z0 * w) + x1];
        float h01 = Heights[(z1 * w) + x0];
        float h11 = Heights[(z1 * w) + x1];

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
        if (pts.IsDefaultOrEmpty || pts.Length < 2)
        {
            return float.MaxValue;
        }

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
