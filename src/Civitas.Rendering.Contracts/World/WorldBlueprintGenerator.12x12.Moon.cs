using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    /// <summary>
    /// Creates the canonical 12x12 (144-hex, room for 5+ cities) Earth Moon surface blueprint
    /// in AAA "Weniger ist mehr" quality: smooth grey-silver lunar maria plains (Mare Tranquillitatis),
    /// wide sunken impact craters (Tycho, Copernicus, Clavius), subtle crater-ray ejecta streaks,
    /// sparse lunar regolith boulders, ZERO water, ZERO foliage, ZERO weather, and ZERO human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase12x12Moon(IGraphicStyleProfile? profile = null)
    {
        const int width = 12;
        const int height = 12;
        const int seed = 12501;

        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? MoonWegCProfile.Instance);
        Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> pinned =
            CreateMoon12x12Landmarks();

        var grid = new HexTileBlueprint[width * height];
        for (int r = 0; r < height; r++)
        {
            for (int q = 0; q < width; q++)
            {
                var coord = new HexCoord(q, r);
                float rotation = (HashToInt(q, r, seed ^ 0x4D4F) % 6) * 60f;

                if (pinned.TryGetValue(coord, out var pin))
                {
                    grid[(r * width) + q] = new HexTileBlueprint(
                        Coord: coord,
                        Biome: pin.Biome,
                        Elevation: pin.Elev,
                        Resource: pin.Res,
                        HasRiver: false,
                        HumanStructureCount: 0,
                        HeightOffset: pin.HeightOffset,
                        RotationDegrees: rotation);
                    continue;
                }

                (BiomeKind biome, ElevationTier elev, ResourceKind res, float hOff) =
                    EvaluateMoon12x12Cell(q, r, seed);

                grid[(r * width) + q] = new HexTileBlueprint(
                    Coord: coord,
                    Biome: biome,
                    Elevation: elev,
                    Resource: res,
                    HasRiver: false,
                    HumanStructureCount: 0,
                    HeightOffset: hOff,
                    RotationDegrees: rotation);
            }
        }

        return new WorldMapBlueprint(
            Name: "Mond — 12x12 Erdtrabant (Weg C)",
            Width: width,
            Height: height,
            Seed: seed,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: [.. grid],
            RiverPath: [],
            TributaryRivers: []);
    }

    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateMoon12x12Landmarks()
    {
        var map = new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>();

        // 1. Iconic Tycho Major Sunken Impact Crater (south-center, with bright ejecta rays & central peak)
        map[new(6, 7)] = (BiomeKind.VolcanicCaldera, ElevationTier.L1Lowland, ResourceKind.Diamonds, -0.35f);
        map[new(5, 7)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.24f);
        map[new(7, 7)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.None, 0.22f);

        // 2. Copernicus Wide Sunken Crater (north-west)
        map[new(3, 4)] = (BiomeKind.CopperCrag, ElevationTier.L1Lowland, ResourceKind.Silver, -0.28f);
        map[new(4, 4)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.None, 0.22f);

        // 3. Clavius / Kepler Secondary Craters (east & south-west)
        map[new(9, 4)] = (BiomeKind.CopperCrag, ElevationTier.L1Lowland, ResourceKind.CopperIron, -0.22f);
        map[new(3, 9)] = (BiomeKind.CopperCrag, ElevationTier.L1Lowland, ResourceKind.Gold, -0.20f);

        // 4. Montes Apenninus — gentle lunar highland ridge framing the northern mare
        map[new(7, 2)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.34f);
        map[new(8, 2)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Silver, 0.38f);
        map[new(9, 2)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.None, 0.28f);

        // 5. Subtle bright crater-ray ejecta streaks radiating from Tycho
        (int Q, int R)[] ejectaRays =
        [
            (6, 5), (7, 5), (8, 6), (5, 9), (8, 8),
        ];
        foreach ((int rq, int rr) in ejectaRays)
        {
            map[new(rq, rr)] = (BiomeKind.MarbleOutcrop, ElevationTier.L1Lowland, ResourceKind.None, 0.04f);
        }

        return map;
    }

    private static (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset) EvaluateMoon12x12Cell(
        int q, int r, int seed)
    {
        int h = HashToInt(q, r, seed);
        int h2 = HashToInt(q + 13, r - 7, seed ^ 0x2B91);

        // Outer perimeter ring: smooth open lunar maria melting seamlessly into the lunar horizon
        if (r == 0 || r == 11 || q == 0 || q == 11)
        {
            return (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.None, 0.0f);
        }

        // "Weniger ist mehr": 76% wide smooth grey-silver lunar maria & regolith flats (room for 5+ cities!)
        int band = h % 100;
        if (band < 48)
        {
            // Dark smooth basalt Mare Tranquillitatis plains
            return (BiomeKind.SaltFlats, ElevationTier.L1Lowland,
                h2 % 18 == 0 ? ResourceKind.CopperIron : ResourceKind.None, 0.01f);
        }
        if (band < 78)
        {
            // Silver-grey lunar regolith dust flats
            return (BiomeKind.DesertDunes, ElevationTier.L1Lowland,
                h2 % 20 == 0 ? ResourceKind.Silver : ResourceKind.None, 0.03f);
        }
        if (band < 90)
        {
            // Subtle crater-ray bright regolith shelves
            return (BiomeKind.GoldHill, ElevationTier.L1Lowland,
                h2 % 14 == 0 ? ResourceKind.Gold : ResourceKind.None, 0.08f);
        }

        // Sparse weathered lunar highland outcrops
        return (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.14f);
    }
}
