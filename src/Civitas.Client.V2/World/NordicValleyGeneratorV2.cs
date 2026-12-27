using System.Collections.Immutable;
using Godot;

namespace Civitas.Client.V2.World;

internal static class NordicValleyGeneratorV2
{
    public const int GridSize = 16;
    public const int HeightmapResolution = 160;
    public const float HexRadius = 1.65f;
    public const float WaterLevel = 0.25f;

    private const float WorldMinX = -26.0f;
    private const float WorldMaxX = 26.0f;
    private const float WorldMinZ = -24.0f;
    private const float WorldMaxZ = 24.0f;

    public static WorldRenderSnapshotV2 CreateNordicValleySlice()
    {
        var heights = new float[HeightmapResolution * HeightmapResolution];
        var weights = new Color[HeightmapResolution * HeightmapResolution];

        var settlementHex = new HexCoordV2(8, 8);
        var settlementCenterXZ = new Vector2(-1.4f, -0.4f);
        var campfireXZ = new Vector2(0.0f, 0.7f);
        var megalithXZ = new Vector2(4.5f, -2.3f);

        for (int gz = 0; gz < HeightmapResolution; gz++)
        {
            float v = gz / (float)(HeightmapResolution - 1);
            float z = Mathf.Lerp(WorldMinZ, WorldMaxZ, v);

            for (int gx = 0; gx < HeightmapResolution; gx++)
            {
                float u = gx / (float)(HeightmapResolution - 1);
                float x = Mathf.Lerp(WorldMinX, WorldMaxX, u);

                float h = EvaluateElevation(x, z, settlementCenterXZ, campfireXZ, megalithXZ, out float riverFactor, out float clearingFactor);
                int idx = (gz * HeightmapResolution) + gx;
                heights[idx] = h;
                weights[idx] = EvaluateBiomeWeights(x, z, h, riverFactor, clearingFactor, megalithXZ);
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
            new(8, 9),
            new(9, 9),
            new(10, 9),
            new(10, 8),
        ];

        ImmutableArray<WorldFeatureV2> features =
        [
            new(PropKindV2.Wheat, new(10, 9), new Vector2(6.8f, 4.6f), 0.35f, 1.15f),
            new(PropKindV2.Wheat, new(10, 8), new Vector2(8.3f, 3.3f), 1.45f, 1.05f),
            new(PropKindV2.IronOre, new(5, 6), new Vector2(-10.2f, -7.8f), 0.75f, 1.95f),
            new(PropKindV2.IronOre, new(6, 5), new Vector2(-7.8f, -10.5f), 2.10f, 1.65f),
            new(PropKindV2.Stag, new(11, 7), new Vector2(10.8f, -1.8f), -1.10f, 1.45f),
            new(PropKindV2.Wolf, new(7, 5), new Vector2(-3.2f, -11.4f), 0.85f, 0.92f),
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
            MegalithXZ: megalithXZ,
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
        Vector2 megalithXZ,
        out float riverFactor,
        out float clearingFactor)
    {
        // Broad Nordic valley bowl: low in the center-south, rising into dramatic granite ridges along N/W/E
        float northRidge = Smoothstep(-6.0f, -21.0f, z) * 7.8f;
        float westRidge = Smoothstep(-8.5f, -24.5f, x) * 6.4f;
        float eastRidge = Smoothstep(11.0f, 24.5f, x) * 5.8f;
        float southRim = Smoothstep(14.5f, 23.5f, z) * 3.1f;

        float fbmLarge = Fbm(x * 0.085f + 3.1f, z * 0.085f - 1.7f);
        float fbmMed = Fbm(x * 0.22f - 4.3f, z * 0.22f + 2.9f);
        float fbmFine = Fbm(x * 0.55f + 8.0f, z * 0.55f - 5.2f);

        float ridgeEnvelope = MathF.Max(MathF.Max(northRidge, westRidge), MathF.Max(eastRidge, southRim));
        float mountainDetail = ridgeEnvelope * (0.68f + (0.65f * fbmLarge) + (0.22f * fbmMed));
        float valleyUndulation = 1.15f + (fbmLarge * 1.15f) + (fbmMed * 0.42f) + (fbmFine * 0.14f);

        // Dramatic granite bluff directly behind the hut & megalith (echoing Style 4 rugged cliffs)
        float behindBluff = Smoothstep(-4.0f, -11.5f, z) * Smoothstep(13.0f, 2.0f, MathF.Abs(x + 1.0f)) * 2.8f;

        float h = valleyUndulation + mountainDetail + behindBluff;

        // Carve winding Nordic river + tributary fork with gentle natural valley banks
        float riverDist = EvaluateRiverDistance(x, z);
        riverFactor = 1.0f - Smoothstep(1.35f, 4.65f, riverDist);
        float riverBed = -0.38f + (fbmFine * 0.10f);
        h = Mathf.Lerp(h, riverBed, Smoothstep(0.0f, 0.92f, riverFactor));

        // Broad gently terraced mossy valley clearing for the Ur-Siedlung & Settler-Family campfire
        float distCamp = new Vector2(x - campfireXZ.X, z - campfireXZ.Y).Length();
        float distHut = new Vector2(x - settlementXZ.X, z - settlementXZ.Y).Length();
        float campBlend = 1.0f - Smoothstep(3.6f, 8.6f, MathF.Min(distCamp, distHut));
        clearingFactor = 1.0f - Smoothstep(2.0f, 4.8f, MathF.Min(distCamp, distHut));
        h = Mathf.Lerp(h, 1.42f + (fbmFine * 0.07f), campBlend * 0.92f);

        // Slightly elevated mossy knoll for the Nordic Megalith Stone Circle
        float distMega = new Vector2(x - megalithXZ.X, z - megalithXZ.Y).Length();
        float megaBlend = 1.0f - Smoothstep(2.4f, 5.4f, distMega);
        h = Mathf.Lerp(h, 2.02f + (fbmFine * 0.08f), megaBlend * 0.85f);

        return h;
    }

    public static float EvaluateRiverDistance(float x, float z)
    {
        // Main river winds gracefully along the SW & S valley floor, keeping the camp + wheat meadow dry
        float mainCenterX = (-9.2f + (z * 0.68f)) + (MathF.Sin((z * 0.17f) + 0.5f) * 2.8f);
        float mainDist = MathF.Abs(x - mainCenterX);

        // Eastern tributary fork sweeping from NE (18, -10) down into the south valley (6, 13)
        float forkZ = 14.5f - ((x - 4.5f) * 1.15f) + (MathF.Sin(x * 0.24f) * 1.5f);
        float forkDist = x > 6.5f ? MathF.Abs(z - forkZ) * 1.10f : 999f;

        return MathF.Min(mainDist, forkDist);
    }

    private static Color EvaluateBiomeWeights(
        float x,
        float z,
        float height,
        float riverFactor,
        float clearingFactor,
        Vector2 megalithXZ)
    {
        float n = Fbm((x * 0.19f) + 12.4f, (z * 0.19f) - 7.8f);

        // R = mossy grassland, G = dark forest floor, B = trodden campfire dirt/trail, A = highland snow
        float snow = Smoothstep(4.9f, 7.6f, height + ((n - 0.5f) * 1.4f));
        float forest = Smoothstep(1.65f, 3.8f, height) * (1.0f - snow) * (0.45f + (0.55f * n));

        // Trodden earth around campfire, hut, and stone path to megalith
        float pathDist = DistanceToSegment(new Vector2(x, z), new Vector2(0.0f, 0.7f), megalithXZ);
        float pathDirt = 1.0f - Smoothstep(0.65f, 1.85f, pathDist);
        float dirt = MathF.Max(clearingFactor * 0.88f, pathDirt * 0.75f);
        dirt = MathF.Max(dirt, riverFactor * 0.55f);

        float moss = MathF.Max(0.18f, 1.0f - snow - (forest * 0.7f) - (dirt * 0.75f));

        float sum = moss + forest + dirt + snow;
        if (sum <= 0.0001f)
        {
            return new Color(1f, 0f, 0f, 0f);
        }

        return new Color(moss / sum, forest / sum, dirt / sum, snow / sum);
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
