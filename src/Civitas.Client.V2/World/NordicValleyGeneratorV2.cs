using System.Collections.Immutable;
using Godot;

namespace Civitas.Client.V2.World;

internal static class NordicValleyGeneratorV2
{
    public const int GridSize = 16;
    public const int HeightmapResolution = 168;
    public const float HexRadius = 1.65f;
    public const float WaterLevel = 0.48f;

    private const float WorldMinX = -42.0f;
    private const float WorldMaxX = 42.0f;
    private const float WorldMinZ = -42.0f;
    private const float WorldMaxZ = 34.0f;

    // Iconic B2 meandering alpine river from upper-center valley down to lower-right
    private static readonly ImmutableArray<Vector2> RiverPoints =
    [
        new(-0.8f, -38.0f),
        new(0.6f, -28.0f),
        new(2.2f, -19.5f),
        new(4.2f, -12.8f),
        new(2.6f, -7.4f),
        new(4.0f, -3.8f),
        new(6.2f, -1.8f),  // Wooden plank ford crossing
        new(8.6f, 0.8f),
        new(9.6f, 2.5f),   // Whitewater riffle / cascade
        new(11.6f, 6.2f),
        new(13.8f, 12.0f),
        new(15.2f, 20.5f),
        new(16.8f, 32.0f),
    ];

    // Warm golden-ochre winding dirt path: left meadow -> family & donkey -> camp -> wooden plank ford -> far-right slope
    private static readonly ImmutableArray<Vector2> DirtPathPoints =
    [
        new(-22.0f, 9.2f),
        new(-14.5f, 5.8f),
        new(-9.6f, 3.6f),
        new(-5.8f, 1.8f),
        new(-3.0f, 0.3f),
        new(-0.4f, -1.2f),
        new(2.4f, -2.4f),
        new(4.6f, -2.2f),
        new(6.2f, -1.8f),  // Crosses wooden plank ford
        new(8.2f, -2.1f),
        new(11.4f, -4.0f),
        new(14.8f, -6.8f),
        new(19.0f, -10.8f),
    ];

    public static WorldRenderSnapshotV2 CreateNordicValleySlice()
    {
        var heights = new float[HeightmapResolution * HeightmapResolution];
        var weights = new Color[HeightmapResolution * HeightmapResolution];

        var settlementHex = new HexCoordV2(8, 8);
        var settlementCenterXZ = new Vector2(-1.15f, -0.15f);
        var campfireXZ = new Vector2(0.85f, 1.35f);
        var fordCenterXZ = new Vector2(6.2f, -1.8f);
        var riffleCenterXZ = new Vector2(9.6f, 2.5f);

        for (int gz = 0; gz < HeightmapResolution; gz++)
        {
            float v = gz / (float)(HeightmapResolution - 1);
            float z = Mathf.Lerp(WorldMinZ, WorldMaxZ, v);

            for (int gx = 0; gx < HeightmapResolution; gx++)
            {
                float u = gx / (float)(HeightmapResolution - 1);
                float x = Mathf.Lerp(WorldMinX, WorldMaxX, u);

                float h = EvaluateElevation(
                    x,
                    z,
                    settlementCenterXZ,
                    campfireXZ,
                    out float riverFactor,
                    out float clearingFactor,
                    out float pathFactor);

                int idx = (gz * HeightmapResolution) + gx;
                heights[idx] = h;
                weights[idx] = EvaluateBiomeWeights(x, z, h, riverFactor, clearingFactor, pathFactor);
            }
        }

        ImmutableArray<HexCoordV2> reachable =
        [
            new(6, 8), new(7, 8), new(8, 8), new(9, 8),
            new(7, 9), new(8, 9), new(9, 9),
            new(7, 7), new(8, 7), new(9, 7), new(10, 7),
            new(6, 9), new(7, 10), new(8, 10),
        ];

        ImmutableArray<HexCoordV2> plannedPath =
        [
            new(8, 8),
            new(9, 8),
            new(10, 7),
            new(11, 7),
        ];

        // Distant wildlife on the sunlit slopes (matching B2)
        ImmutableArray<WorldFeatureV2> features =
        [
            new(PropKindV2.Stag, new(11, 6), new Vector2(13.2f, -5.2f), -1.15f, 1.38f),
            new(PropKindV2.Wolf, new(6, 4), new Vector2(-5.4f, -13.2f), 0.72f, 0.88f),
        ];

        return new WorldRenderSnapshotV2(
            GridWidth: GridSize,
            GridHeight: GridSize,
            HexRadius: HexRadius,
            WorldMinX: WorldMinX,
            WorldMaxX: WorldMaxX,
            WorldMinZ: WorldMinZ,
            WorldMaxZ: WorldMaxZ,
            WaterLevel: WaterLevel,
            HeightmapResolution: HeightmapResolution,
            Heights: heights,
            BiomeWeights: weights,
            SettlementHex: settlementHex,
            SettlementCenterXZ: settlementCenterXZ,
            CampfireXZ: campfireXZ,
            FordCenterXZ: fordCenterXZ,
            RiffleCenterXZ: riffleCenterXZ,
            DirtPathPoints: DirtPathPoints,
            RiverCenterPoints: RiverPoints,
            SettlerUnitHex: settlementHex,
            ReachableHexes: reachable,
            PlannedPathHexes: plannedPath,
            Features: features);
    }

    private static float EvaluateElevation(
        float x,
        float z,
        Vector2 settlementXZ,
        Vector2 campfireXZ,
        out float riverFactor,
        out float clearingFactor,
        out float pathFactor)
    {
        var p = new Vector2(x, z);

        float fbmLarge = Fbm((x * 0.065f) + 2.4f, (z * 0.065f) - 1.9f);
        float fbmMed = Fbm((x * 0.16f) - 4.1f, (z * 0.16f) + 3.2f);
        float fbmFine = Fbm((x * 0.42f) + 7.8f, (z * 0.42f) - 5.1f);

        // Open, gently rolling sunlit alpine valley floor
        float valleyFloor = 1.25f + (fbmLarge * 0.62f) + (fbmMed * 0.24f) + (fbmFine * 0.07f);

        // Terraced alpine mountain amphitheater framing left, back-center, and right (B2 composition)
        float nwPeak = MountainPeak(p, new Vector2(-19.5f, -24.0f), radius: 16.5f, height: 11.8f, fbmLarge, fbmMed);
        float northCenterPeak = MountainPeak(p, new Vector2(0.5f, -31.5f), radius: 17.5f, height: 12.6f, fbmLarge, fbmMed);
        float nePeak = MountainPeak(p, new Vector2(21.5f, -24.5f), radius: 17.0f, height: 12.2f, fbmLarge, fbmMed);
        float farWestPeak = MountainPeak(p, new Vector2(-28.0f, -11.0f), radius: 15.0f, height: 8.6f, fbmLarge, fbmMed);
        float farEastPeak = MountainPeak(p, new Vector2(28.5f, -9.0f), radius: 15.5f, height: 8.8f, fbmLarge, fbmMed);

        // Midground terraced hills that host the sculpted granite cliff walls
        float leftTerrace = Smoothstep(-9.0f, -17.5f, x) * Smoothstep(4.0f, -12.0f, z) * (2.9f + (fbmMed * 1.1f));
        float backTerrace = Smoothstep(-13.5f, -22.5f, z) * Smoothstep(16.0f, 1.0f, MathF.Abs(x + 1.5f)) * (3.4f + (fbmMed * 1.0f));
        float rightTerrace = Smoothstep(11.5f, 20.5f, x) * Smoothstep(7.0f, -12.0f, z) * (3.2f + (fbmMed * 1.1f));

        float mountains = MathF.Max(
            MathF.Max(MathF.Max(nwPeak, northCenterPeak), nePeak),
            MathF.Max(farWestPeak, farEastPeak));
        float terraces = MathF.Max(MathF.Max(leftTerrace, backTerrace), rightTerrace);

        float h = valleyFloor + MathF.Max(mountains, terraces);

        // Carve gentle shallow alpine river bed (NO dark canyon trench!)
        float riverDist = WorldRenderSnapshotV2.DistanceToPolyline(p, RiverPoints);
        float riverWidth = 1.65f + (MathF.Sin((z * 0.22f) + 0.8f) * 0.28f);
        float gentleBank = 1.0f - Smoothstep(riverWidth * 0.85f, riverWidth + 4.4f, riverDist);
        riverFactor = 1.0f - Smoothstep(riverWidth * 0.55f, riverWidth + 1.25f, riverDist);

        // River slopes down gently toward the valley floor and stays shallow & bright
        float bankTarget = 0.82f + (fbmFine * 0.10f);
        float bedTarget = -0.08f + (fbmFine * 0.06f);
        h = Mathf.Lerp(h, bankTarget, gentleBank * 0.68f);
        h = Mathf.Lerp(h, bedTarget, Smoothstep(0.0f, 0.94f, riverFactor));

        // Gently level the sunlit camp clearing (hut + campfire + benches + rune-stones)
        float distCamp = (p - campfireXZ).Length();
        float distHut = (p - settlementXZ).Length();
        float minCampDist = MathF.Min(distCamp, distHut);
        float campLevel = 1.0f - Smoothstep(3.2f, 7.6f, minCampDist);
        clearingFactor = 1.0f - Smoothstep(1.9f, 4.1f, distCamp);
        float hutClear = 1.0f - Smoothstep(1.6f, 3.4f, distHut);
        clearingFactor = MathF.Max(clearingFactor, hutClear * 0.85f);
        h = Mathf.Lerp(h, 1.32f + (fbmFine * 0.04f), campLevel * 0.92f);

        // Softly grade the winding dirt path so figures & donkey walk cleanly
        float pathDist = WorldRenderSnapshotV2.DistanceToPolyline(p, DirtPathPoints);
        pathFactor = (1.0f - Smoothstep(0.68f, 1.55f, pathDist)) * (1.0f - Smoothstep(0.35f, 0.72f, riverFactor));

        return h;
    }

    private static float MountainPeak(
        Vector2 p,
        Vector2 center,
        float radius,
        float height,
        float fbmLarge,
        float fbmMed)
    {
        float d = (p - center).Length() / radius;
        if (d >= 1.25f)
        {
            return 0f;
        }

        float ridge = MathF.Max(0f, 1.0f - d);
        // Faceted angular alpine peak profile
        float shaped = MathF.Pow(ridge, 1.35f) * (0.76f + (0.36f * fbmLarge) + (0.18f * fbmMed));
        return shaped * height;
    }

    private static Color EvaluateBiomeWeights(
        float x,
        float z,
        float height,
        float riverFactor,
        float clearingFactor,
        float pathFactor)
    {
        float n = Fbm((x * 0.16f) + 11.3f, (z * 0.16f) - 6.7f);

        // R = sunlit meadow grass, G = deeper pine meadow, B = golden-ochre dirt path/clearing, A = crisp alpine snow
        float snow = Smoothstep(5.6f, 8.6f, height + ((n - 0.5f) * 1.5f));
        float forest = Smoothstep(2.15f, 4.4f, height) * (1.0f - snow) * (0.42f + (0.58f * n));

        float dirt = MathF.Max(pathFactor * 0.95f, clearingFactor * 0.92f);
        dirt *= 1.0f - (riverFactor * 0.85f);

        float meadow = MathF.Max(0.08f, 1.0f - snow - (forest * 0.65f) - (dirt * 0.92f));

        float sum = meadow + forest + dirt + snow;
        if (sum <= 0.0001f)
        {
            return new Color(1f, 0f, 0f, 0f);
        }

        return new Color(meadow / sum, forest / sum, dirt / sum, snow / sum);
    }

    private static float Smoothstep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    private static float Fbm(float x, float z)
    {
        float sum = 0f;
        float amp = 0.5f;
        float freq = 1f;
        for (int i = 0; i < 4; i++)
        {
            sum += amp * ValueNoise(x * freq, z * freq);
            freq *= 2.03f;
            amp *= 0.5f;
        }

        return sum;
    }

    private static float ValueNoise(float x, float z)
    {
        int ix = (int)MathF.Floor(x);
        int iz = (int)MathF.Floor(z);
        float fx = x - ix;
        float fz = z - iz;
        float ux = fx * fx * (3f - (2f * fx));
        float uz = fz * fz * (3f - (2f * fz));

        float a = Hash(ix, iz);
        float b = Hash(ix + 1, iz);
        float c = Hash(ix, iz + 1);
        float d = Hash(ix + 1, iz + 1);

        return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uz);
    }

    private static float Hash(int x, int z)
    {
        unchecked
        {
            uint h = ((uint)x * 374761393u) + ((uint)z * 668265263u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777216f;
        }
    }
}
