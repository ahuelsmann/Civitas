using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    private static readonly HexCoord[] Showcase24x24EarthMainRiver =
    [
        new(11, 2), new(11, 3), new(11, 4), new(10, 5), new(10, 6),
        new(10, 7), new(10, 8), new(9, 9), new(10, 10), new(10, 11),
        new(10, 12), new(9, 13), new(10, 14), new(10, 15), new(10, 16),
        new(10, 17), new(10, 18), new(10, 19), new(10, 20),
    ];

    private static readonly HexCoord[] Showcase24x24EarthWestTributary =
    [
        new(6, 3), new(6, 4), new(6, 5), new(6, 6), new(5, 7),
        new(6, 8), new(6, 9), new(6, 10), new(5, 11), new(6, 12),
        new(6, 13), new(6, 14), new(6, 15), new(6, 16), new(5, 17),
        new(6, 18), new(6, 19),
    ];

    private static readonly HexCoord[] Showcase24x24EarthEastTributary =
    [
        new(16, 3), new(16, 4), new(15, 5), new(15, 6), new(15, 7),
        new(15, 8), new(14, 9), new(15, 10), new(15, 11), new(15, 12),
        new(14, 13), new(15, 14), new(15, 15), new(15, 16), new(14, 17),
        new(15, 18), new(15, 19),
    ];

    private static readonly HexCoord[] Showcase24x24KeplerMainRiver =
    [
        new(12, 2), new(12, 3), new(13, 4), new(12, 5), new(12, 6),
        new(12, 7), new(13, 8), new(12, 9), new(12, 10), new(12, 11),
        new(13, 12), new(12, 13), new(12, 14), new(12, 15), new(13, 16),
        new(12, 17), new(12, 18), new(12, 19),
    ];

    private static readonly HexCoord[] Showcase24x24KeplerWestTributary =
    [
        new(7, 4), new(7, 5), new(7, 6), new(7, 7), new(8, 8),
        new(7, 9), new(7, 10), new(7, 11), new(8, 12), new(7, 13),
        new(7, 14), new(7, 15), new(8, 16), new(7, 17), new(7, 18),
    ];

    private static readonly HexCoord[] Showcase24x24KeplerEastTributary =
    [
        new(17, 4), new(17, 5), new(17, 6), new(16, 7), new(17, 8),
        new(16, 9), new(17, 10), new(16, 11), new(17, 12), new(16, 13),
        new(17, 14), new(16, 15), new(17, 16), new(16, 17), new(17, 18),
    ];

    /// <summary>
    /// Creates the grand 24x24 (576-hex) Earth "Living Miniature Worlds" continent &amp; archipelago
    /// featuring all 24 natural biomes, organic bays/peninsulas/outer islands, 3 continuous mountain-to-sea
    /// rivers, and zero human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase24x24MiniatureWorlds(IGraphicStyleProfile? profile = null)
    {
        return BuildShowcase24x24World(
            name: "Living Miniature Worlds 24x24 Earth Continent",
            seed: 11324,
            isExoplanet: false,
            profile: profile ?? TinyGladeStylizedProfile.Instance,
            mainRiver: Showcase24x24EarthMainRiver,
            tributaries: [Showcase24x24EarthWestTributary, Showcase24x24EarthEastTributary]);
    }

    /// <summary>
    /// Creates the grand 24x24 (576-hex) Kepler-442b exoplanet continent &amp; archipelago
    /// with distinct planetary geography, all 24 natural biomes, 3 continuous rivers, and zero human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase24x24Exoplanet(IGraphicStyleProfile? profile = null)
    {
        return BuildShowcase24x24World(
            name: "Kepler-442b — 24x24 Exoplanet (Weg C)",
            seed: 11342,
            isExoplanet: true,
            profile: profile ?? ExoplanetWegCProfile.Instance,
            mainRiver: Showcase24x24KeplerMainRiver,
            tributaries: [Showcase24x24KeplerWestTributary, Showcase24x24KeplerEastTributary]);
    }

    private static WorldMapBlueprint BuildShowcase24x24World(
        string name,
        int seed,
        bool isExoplanet,
        IGraphicStyleProfile profile,
        HexCoord[] mainRiver,
        HexCoord[][] tributaries)
    {
        const int width = 24;
        const int height = 24;
        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile);

        var riverSet = new HashSet<HexCoord>(mainRiver);
        foreach (HexCoord[] trib in tributaries)
        {
            riverSet.UnionWith(trib);
        }

        Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> pinned = isExoplanet
            ? CreateKepler24x24Landmarks()
            : CreateEarth24x24Landmarks();

        var tiles = new List<HexTileBlueprint>(width * height);
        for (int r = 0; r < height; r++)
        {
            for (int q = 0; q < width; q++)
            {
                var coord = new HexCoord(q, r);
                bool hasRiver = riverSet.Contains(coord);
                float rotation = (HashToInt(q, r, seed ^ 0x5A31) % 6) * 60f;

                if (pinned.TryGetValue(coord, out var pin))
                {
                    tiles.Add(new HexTileBlueprint(
                        Coord: coord,
                        Biome: pin.Biome,
                        Elevation: pin.Elev,
                        Resource: pin.Res,
                        HasRiver: hasRiver,
                        HumanStructureCount: 0,
                        HeightOffset: pin.HeightOffset,
                        RotationDegrees: rotation));
                    continue;
                }

                (BiomeKind biome, ElevationTier elev, ResourceKind res, float hOff) =
                    Evaluate24x24Cell(q, r, seed, isExoplanet, hasRiver);

                tiles.Add(new HexTileBlueprint(
                    Coord: coord,
                    Biome: biome,
                    Elevation: elev,
                    Resource: res,
                    HasRiver: hasRiver,
                    HumanStructureCount: 0,
                    HeightOffset: hOff,
                    RotationDegrees: rotation));
            }
        }

        return new WorldMapBlueprint(
            Name: name,
            Width: width,
            Height: height,
            Seed: seed,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: tiles,
            RiverPath: mainRiver,
            TributaryRivers: tributaries);
    }

    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateEarth24x24Landmarks()
    {
        return new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>
        {
            // Northern Fjord Coast & Snowy Foothill Buffer (r=2..3: sea -> snowy/rocky fjord shelf -> pine foothills)
            [new(8, 2)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(9, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.52f),
            [new(10, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.58f),
            [new(11, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.62f),
            [new(12, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.56f),
            [new(13, 2)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.54f),
            [new(14, 2)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),

            [new(6, 3)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(7, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),
            [new(8, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.72f),
            [new(9, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.78f),
            [new(10, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.68f),
            [new(11, 3)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.48f),
            [new(12, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.76f),
            [new(13, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.74f),
            [new(14, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(15, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.58f),
            [new(16, 3)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),

            // Contiguous Inland Alpine Mountain Ranges (2-3 interlocking ridge chains, 2 hexes inland!)
            // 1. West-Central Alpine Range: (8,4)-(9,4)-(9,5) + foothills
            [new(7, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.72f),
            [new(8, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.72f),
            [new(9, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.88f),
            [new(9, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.66f),
            [new(8, 5)] = (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.88f),
            [new(7, 5)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.GoldOre, 0.90f),

            // 2. East-Central High Alpine Spine: (12,4)-(13,4)-(14,4)-(13,5) + glacial lake & foothills
            [new(12, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.92f),
            [new(13, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.CopperIron, 1.82f),
            [new(14, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.68f),
            [new(13, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.62f),
            [new(14, 5)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.90f),
            [new(15, 4)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.50f),
            [new(16, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),

            // 3. Far-West Inland Alpine Spur: (5,5)-(6,5) buffered by northern pine/snowy coast
            [new(5, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),
            [new(6, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(5, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.58f),
            [new(6, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.64f),
            [new(17, 5)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.62f),

            // Heartland Close-Up Showcase Cluster (Lavender, Cherry, Maple, Vineyard, Wheat, Ponds & Bunnies)
            [new(10, 7)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.38f),
            [new(11, 7)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            [new(9, 8)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.28f),
            [new(10, 8)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(11, 8)] = (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f),
            [new(12, 8)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.WildWine, 0.74f),
            [new(8, 9)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.WildWine, 0.72f),
            [new(9, 9)] = (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.24f),
            [new(10, 9)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f),
            [new(11, 9)] = (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f),
            [new(12, 9)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.36f),
            [new(13, 9)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L2Highland, ResourceKind.None, 0.52f),
            [new(6, 10)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(10, 12)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(15, 11)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(14, 13)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(13, 14)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(15, 14)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),

            // Southern Jungle, Coral Lagoons, Terracotta Mesas & Desert Oases
            [new(18, 12)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.96f),
            [new(19, 13)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.98f),
            [new(18, 14)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.GoldOre, 0.94f),
            [new(17, 16)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(19, 17)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(16, 18)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(8, 17)] = (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.32f),
            [new(9, 18)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f),
            [new(11, 19)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f),
            [new(14, 19)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f),
            [new(10, 20)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),
            [new(6, 19)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),
            [new(15, 19)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),

            // Charming Outer Islands (NW Pine/Glacier, SW Coral/Jungle, SE Dune/Oasis)
            [new(2, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),
            [new(3, 5)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),
            [new(3, 19)] = (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.28f),
            [new(4, 20)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f),
            [new(20, 20)] = (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.28f),
            [new(19, 21)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),
        };
    }

    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateKepler24x24Landmarks()
    {
        return new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>
        {
            // Exoplanet Northern Fjord Coast & Crystalline Snow Foothill Buffer (r=2..3)
            [new(10, 2)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(11, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.56f),
            [new(12, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.62f),
            [new(13, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.54f),
            [new(14, 2)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.52f),
            [new(8, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.62f),
            [new(9, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.72f),
            [new(10, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.74f),
            [new(11, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(12, 3)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.48f),
            [new(13, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.76f),
            [new(14, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.74f),
            [new(15, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),
            [new(16, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.58f),

            // Contiguous Inland Exoplanet Alpine Ridges (r=4..5, 2 hexes inland!)
            // 1. West Crystalline Ridge: (8,4)-(9,4)-(9,5)
            [new(7, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(8, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.70f),
            [new(9, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.84f),
            [new(9, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.66f),
            [new(8, 5)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.GoldOre, 0.90f),
            [new(10, 4)] = (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.88f),

            // 2. East-Central Crystalline Spine: (13,4)-(14,4)-(15,4)-(14,5)
            [new(13, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.94f),
            [new(14, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.CopperIron, 1.82f),
            [new(15, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.72f),
            [new(14, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.64f),
            [new(15, 5)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.90f),
            [new(16, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(17, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.60f),
            [new(16, 5)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.50f),

            // Exoplanet Amethyst & Jade Heartland
            [new(11, 7)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.38f),
            [new(13, 7)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            [new(10, 8)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.28f),
            [new(12, 9)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(11, 9)] = (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f),
            [new(9, 9)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.WildWine, 0.74f),
            [new(13, 10)] = (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f),
            [new(7, 10)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(16, 11)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(15, 12)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),

            // Southern Rose-Ochre Mesas, Indigo Lagoons & Outer Archipelago
            [new(5, 12)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.96f),
            [new(6, 13)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.GoldOre, 0.94f),
            [new(18, 15)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(15, 17)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(10, 17)] = (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.32f),
            [new(11, 18)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f),
            [new(13, 18)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f),
            [new(12, 19)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),
            [new(7, 18)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),
            [new(17, 18)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),

            // Distinct Exoplanet Outer Archipelago
            [new(20, 5)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.96f),
            [new(21, 6)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),
            [new(2, 16)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f),
            [new(3, 17)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f),
            [new(19, 20)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f),
            [new(20, 21)] = (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.28f),
        };
    }

    private static (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset) Evaluate24x24Cell(
        int q,
        int r,
        int seed,
        bool isExoplanet,
        bool hasRiver)
    {
        const float half = 11.5f;
        float nx = (q - half) / 10.2f;
        float ny = (r - half) / 9.8f;

        float radial = MathF.Sqrt((nx * nx * 0.94f) + (ny * ny * 1.04f));
        float warp = (SampleFbm(q + 5, r + 9, seed ^ 0x1B27, 0.19f) - 0.5f) * 0.44f;
        float detail = (SampleFbm(q + 29, r + 13, seed ^ 0x6C43, 0.42f) - 0.5f) * 0.16f;
        float landScore = (1.02f - radial) + warp + detail;

        if (!isExoplanet)
        {
            float westBay = MathF.Exp(-(((q - 2.6f) * (q - 2.6f) / 7.5f) + ((r - 11.5f) * (r - 11.5f) / 9.5f)));
            float eastBay = MathF.Exp(-(((q - 20.5f) * (q - 20.5f) / 6.5f) + ((r - 7.8f) * (r - 7.8f) / 7.5f)));
            float southBay = MathF.Exp(-(((q - 10.5f) * (q - 10.5f) / 8.0f) + ((r - 21.5f) * (r - 21.5f) / 5.5f)));
            landScore -= (westBay * 0.42f) + (eastBay * 0.36f) + (southBay * 0.32f);
        }
        else
        {
            float nwBay = MathF.Exp(-(((q - 3.2f) * (q - 3.2f) / 8.0f) + ((r - 6.5f) * (r - 6.5f) / 8.0f)));
            float seBay = MathF.Exp(-(((q - 19.5f) * (q - 19.5f) / 8.5f) + ((r - 15.5f) * (r - 15.5f) / 8.0f)));
            float southInlet = MathF.Exp(-(((q - 12.0f) * (q - 12.0f) / 7.0f) + ((r - 21.2f) * (r - 21.2f) / 5.5f)));
            landScore -= (nwBay * 0.40f) + (seBay * 0.38f) + (southInlet * 0.34f);
        }

        bool isOuterFrame = q == 0 || r == 0 || q == 23 || r == 23;
        if (isOuterFrame || (!hasRiver && landScore < 0.08f))
        {
            return (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f);
        }

        float lat = r / 23.0f;
        float moisture = SampleFbm(q + 61, r + 37, seed ^ 0x4E85, 0.21f);
        float micro = SampleFbm(q + 19, r + 83, seed ^ 0x73D1, 0.38f);
        int roll = HashToInt(q, r, seed ^ 0x2F91) % 100;

        if (!hasRiver && landScore < 0.20f)
        {
            if (lat < 0.20f)
            {
                // Snowy fjord shelf / rocky boreal coast (never tall coastal mountain cones!)
                return roll < 55
                    ? (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.48f)
                    : (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.None, 0.14f);
            }

            if (lat > 0.72f && roll < 42)
            {
                return (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f);
            }

            return (BiomeKind.CoastalCove, ElevationTier.L1Lowland, roll < 50 ? ResourceKind.CoralFish : ResourceKind.None, 0.10f);
        }

        if (lat < 0.26f)
        {
            if (lat < 0.15f)
            {
                // Northern coastal shelf: snowy tundra & boreal pines buffering inland alpine ranges
                return micro > 0.48f
                    ? (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.58f + (micro * 0.16f))
                    : (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.56f + (micro * 0.12f));
            }

            if (!hasRiver && r >= 4 && r <= 5 && landScore > 0.64f && micro > 0.66f)
            {
                return (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, roll < 30 ? ResourceKind.Marble : ResourceKind.None, 1.54f + (micro * 0.26f));
            }

            if (lat > 0.17f && roll < 14)
            {
                return (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.84f);
            }

            if (lat > 0.17f && roll < 26)
            {
                return (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.GoldOre, 0.88f);
            }

            if (lat > 0.17f && roll < 36)
            {
                return (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.86f);
            }

            return (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f + (micro * 0.12f));
        }

        if (lat <= 0.67f)
        {
            bool onMesaFlank = isExoplanet ? (q <= 6 && lat > 0.46f) : (q >= 17 && lat > 0.46f);
            if (onMesaFlank && moisture < 0.52f)
            {
                if (roll < 55)
                {
                    return (BiomeKind.RockyMesa, ElevationTier.L2Highland, roll < 28 ? ResourceKind.CopperIron : ResourceKind.None, 0.92f);
                }

                return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.28f);
            }

            if (lat < 0.38f)
            {
                if (roll < 22)
                {
                    return (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.36f);
                }

                if (roll < 42)
                {
                    return (BiomeKind.CrimsonMapleGrove, ElevationTier.L2Highland, ResourceKind.None, 0.48f);
                }

                if (roll < 64)
                {
                    return (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f);
                }

                return (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f);
            }

            if (moisture > 0.66f)
            {
                if (lat > 0.52f && roll < 38)
                {
                    return (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f);
                }

                if (roll < 62)
                {
                    return (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f);
                }

                return (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f);
            }

            if (roll < 16)
            {
                return (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f);
            }

            if (roll < 30)
            {
                return (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.WildWine, 0.70f);
            }

            if (roll < 52)
            {
                return (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f);
            }

            if (roll < 64)
            {
                return (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.36f);
            }

            if (roll < 74)
            {
                return (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.42f);
            }

            return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.25f);
        }

        bool aridSide = isExoplanet ? (q >= 14) : (q >= 15);
        if (aridSide && moisture < 0.58f)
        {
            if (roll < 18)
            {
                return (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.90f);
            }

            if (roll < 28)
            {
                return (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f);
            }

            return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.28f);
        }

        if (moisture > 0.42f || roll < 68)
        {
            return (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.30f);
        }

        return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.24f);
    }
}
