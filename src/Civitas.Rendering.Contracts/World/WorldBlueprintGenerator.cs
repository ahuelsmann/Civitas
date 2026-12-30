using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

/// <summary>
/// Deterministic generator for curated showcase worlds and scalable procedural 4X continents.
/// </summary>
public static partial class WorldBlueprintGenerator
{
    private static readonly HexCoord[] ShowcaseRiverCoords =
    [
        new(2, 0), // Northern alpine peaks (source)
        new(2, 1), // Oak forest
        new(2, 2), // Crystal pond
        new(1, 3), // Golden wheat field
        new(1, 4), // Meadow estuary
        new(0, 4), // Southern coastal cove (mouth)
    ];

    private static readonly HexCoord[] Showcase12x12MainRiverCoords =
    [
        new(5, 1), // Central Hero Alpine Peak (source)
        new(6, 2), // Glacial Highland Lake
        new(5, 3), // Alpine Pine waterfall gorge
        new(5, 4), // Cherry-Blossom valley
        new(5, 5), // Crystal Duck Pond #1
        new(5, 6), // Blooming Wildflower Heartland
        new(4, 7), // Crystal Duck Pond #2
        new(4, 8), // Golden Wheat floodplain
        new(3, 9), // Tropical Jungle delta
        new(3, 10), // Southern Golden Beach Cove (mouth)
    ];

    private static readonly HexCoord[] Showcase12x12EasternTributaryCoords =
    [
        new(8, 2), // Eastern Alpine Peak (source)
        new(8, 3), // Autumn Birch slope
        new(8, 4), // Cherry-Blossom grove
        new(7, 5), // Emerald Oak valley
        new(7, 6), // Wildflower meadow
        new(6, 7), // Misty Sage-Teal Swamp
        new(7, 8), // Tropical Jungle stream
        new(7, 9), // Turquoise Coral Lagoon
        new(7, 10), // Southeastern Beach Cove (mouth)
    ];

    /// <summary>
    /// Creates the curated 5x5 (25-hex) "Living Miniature Worlds" continent featuring all 16 miniature-world
    /// biomes plus Ocean, a continuous connected river from (2,0) to (0,4), and zero human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase5x5MiniatureWorlds(IGraphicStyleProfile? profile = null)
    {
        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? GraphicStyleProfiles.Default);
        var riverSet = new HashSet<HexCoord>(ShowcaseRiverCoords);

        (BiomeKind Biome, ElevationTier Elevation, ResourceKind Resource, float HeightOffset, float RotationDegrees)[][] layout =
        [
            // Row 0 (North - Alpine & Glacial Peaks)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.SnowGlacier, ElevationTier.L3Alpine, ResourceKind.None, 1.35f, 60f),
                (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.55f, 120f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.72f, 180f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 1 (Northern Highlands & Forests)
            [
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.68f, 240f),
                (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.GoldOre, 0.85f, 300f),
                (BiomeKind.OakForest, ElevationTier.L2Highland, ResourceKind.None, 0.56f, 60f),
                (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.36f, 120f),
                (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.90f, 180f),
            ],
            // Row 2 (Central Heartlands & Crystal Pond)
            [
                (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.WildWine, 0.74f, 0f),
                (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.28f, 60f),
                (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f, 120f),
                (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f, 240f),
                (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.30f, 300f),
            ],
            // Row 3 (Southern Farmlands, Jungle & Oasis)
            [
                (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f, 180f),
                (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f, 240f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.32f, 0f),
                (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f, 60f),
                (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.28f, 120f),
            ],
            // Row 4 (Southern Coast & Ocean)
            [
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 300f),
                (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.18f, 0f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 60f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
        ];

        var tiles = new List<HexTileBlueprint>(25);
        for (int r = 0; r < 5; r++)
        {
            for (int q = 0; q < 5; q++)
            {
                var coord = new HexCoord(q, r);
                var cell = layout[r][q];
                tiles.Add(new HexTileBlueprint(
                    Coord: coord,
                    Biome: cell.Biome,
                    Elevation: cell.Elevation,
                    Resource: cell.Resource,
                    HasRiver: riverSet.Contains(coord),
                    HumanStructureCount: 0,
                    HeightOffset: cell.HeightOffset,
                    RotationDegrees: cell.RotationDegrees));
            }
        }

        return new WorldMapBlueprint(
            Name: "Living Miniature Worlds 5x5 Showcase",
            Width: 5,
            Height: 5,
            Seed: 11505,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: tiles,
            RiverPath: ShowcaseRiverCoords);
    }

    /// <summary>
    /// Creates the curated 12x12 (144-hex) "Living Miniature Worlds" continent featuring 24 distinct
    /// natural biome/landmark variations (including Cherry-Blossom Spring Groves, Lavender Meadows,
    /// and Crimson Maple Groves), 5 chiseled Alpine Mountain Peaks, a Glacial Highland Lake,
    /// 2 Crystal Duck Ponds, 2 Desert Oases, 2 continuous mountain-to-sea rivers, and zero human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase12x12MiniatureWorlds(IGraphicStyleProfile? profile = null)
    {
        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? GraphicStyleProfiles.Default);
        var riverSet = new HashSet<HexCoord>(Showcase12x12MainRiverCoords);
        riverSet.UnionWith(Showcase12x12EasternTributaryCoords);

        (BiomeKind Biome, ElevationTier Elevation, ResourceKind Resource, float HeightOffset, float RotationDegrees)[][] layout =
        [
            // Row 0 (North - Arctic Sea, Icy Coves & Glacial Snowfields)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.95f, 60f),
                (BiomeKind.SnowGlacier, ElevationTier.L3Alpine, ResourceKind.None, 1.20f, 120f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.12f, 180f),
                (BiomeKind.SnowGlacier, ElevationTier.L3Alpine, ResourceKind.None, 1.18f, 240f),
                (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.92f, 300f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 1 (North - 3 Dramatic Snow-Capped Alpine Peaks & Glacial Ridges)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.SnowGlacier, ElevationTier.L3Alpine, ResourceKind.None, 1.15f, 0f),
                (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.58f, 60f),
                (BiomeKind.SnowGlacier, ElevationTier.L3Alpine, ResourceKind.None, 1.28f, 120f),
                (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.85f, 180f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.78f, 240f),
                (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.64f, 300f),
                (BiomeKind.SnowGlacier, ElevationTier.L3Alpine, ResourceKind.None, 1.16f, 0f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f, 60f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 2 (North - 2 Flanking Alpine Peaks, Glacial Highland Lake & Pine Taigas)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 120f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.68f, 180f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.74f, 240f),
                (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.44f, 300f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.76f, 0f),
                (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.52f, 60f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.72f, 120f),
                (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.CopperIron, 1.50f, 180f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f, 240f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 300f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 3 (Upper Midlands - Marble Outcrop, Gold Hill, Blossoms, Crimson Maple, Copper Crag & Terracotta Mesa)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.58f, 0f),
                (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.86f, 60f),
                (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.GoldOre, 0.92f, 120f),
                (BiomeKind.CrimsonMapleGrove, ElevationTier.L2Highland, ResourceKind.None, 0.56f, 180f),
                (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.60f, 240f),
                (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.42f, 300f),
                (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.44f, 0f),
                (BiomeKind.CrimsonMapleGrove, ElevationTier.L2Highland, ResourceKind.None, 0.50f, 60f),
                (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.88f, 120f),
                (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.96f, 180f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 4 (Upper Midlands - Overlapping Oak/Birch/Crimson-Maple/Cherry-Blossom Groves, Gold Hill & Canyon Mesa)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.36f, 240f),
                (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.38f, 300f),
                (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.38f, 0f),
                (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.40f, 60f),
                (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.34f, 120f),
                (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f, 180f),
                (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f, 240f),
                (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.36f, 300f),
                (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.GoldOre, 0.84f, 0f),
                (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.92f, 60f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 5 (Heartland North - Sunlit Vineyards, Lavender Meadow, Crystal Duck Pond #1, Meadows & Marble)
            [
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 120f),
                (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.WildWine, 0.72f, 180f),
                (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.WildWine, 0.76f, 240f),
                (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.28f, 300f),
                (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f, 0f),
                (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f, 60f),
                (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f, 120f),
                (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.32f, 180f),
                (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f, 240f),
                (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.78f, 300f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 6 (Lush Heartland - Golden Wheat, Vineyards, Lavender & Wildflower Meadows & Misty Swamp)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 60f),
                (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f, 120f),
                (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.WildWine, 0.68f, 180f),
                (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f, 240f),
                (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.24f, 300f),
                (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f, 0f),
                (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.24f, 60f),
                (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f, 120f),
                (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.32f, 180f),
                (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.30f, 240f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 7 (Lush Heartland South - Crystal Duck Pond #2, Wheat, Misty Swamps & Dunes)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f, 300f),
                (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.24f, 0f),
                (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f, 60f),
                (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f, 120f),
                (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.24f, 180f),
                (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f, 240f),
                (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f, 300f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.30f, 0f),
                (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.30f, 60f),
                (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.28f, 120f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 8 (South - Tropical Jungle Groves, Golden Wheat, Desert Dunes & Palm Oasis #1)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 180f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.32f, 240f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.32f, 300f),
                (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.22f, 0f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.30f, 60f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.30f, 120f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.28f, 180f),
                (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.30f, 240f),
                (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f, 300f),
                (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.28f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 9 (South - Coral Lagoons, Jungle, Palm Oasis #2 & Warm Cream-Gold Dunes)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f, 60f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.28f, 120f),
                (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.28f, 180f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 240f),
                (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f, 300f),
                (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f, 0f),
                (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f, 60f),
                (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.26f, 120f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 180f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 10 (South - Golden Sand Beach Coves & Twin River Estuaries)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 240f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 300f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 0f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 60f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 120f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
            // Row 11 (Southern Turquoise Sea & Offshore Islet)
            [
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.10f, 180f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
                (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f, 0f),
            ],
        ];

        var tiles = new List<HexTileBlueprint>(144);
        for (int r = 0; r < 12; r++)
        {
            for (int q = 0; q < 12; q++)
            {
                var coord = new HexCoord(q, r);
                var cell = layout[r][q];
                tiles.Add(new HexTileBlueprint(
                    Coord: coord,
                    Biome: cell.Biome,
                    Elevation: cell.Elevation,
                    Resource: cell.Resource,
                    HasRiver: riverSet.Contains(coord),
                    HumanStructureCount: 0,
                    HeightOffset: cell.HeightOffset,
                    RotationDegrees: cell.RotationDegrees));
            }
        }

        return new WorldMapBlueprint(
            Name: "Living Miniature Worlds 12x12 Continent",
            Width: 12,
            Height: 12,
            Seed: 11512,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: tiles,
            RiverPath: Showcase12x12MainRiverCoords,
            TributaryRivers: [Showcase12x12EasternTributaryCoords]);
    }

    /// <summary>
    /// Deterministically generates a scalable procedural 4X continent (5x5, 12x12, 25x25, 32x40, etc.).
    /// </summary>
    public static WorldMapBlueprint CreateProceduralContinent(
        int width,
        int height,
        int seed,
        ScaleMode scaleMode,
        IGraphicStyleProfile? profile = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 3);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 3);

        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? GraphicStyleProfiles.Default);

        int totalTiles = width * height;
        var elevationField = new float[totalTiles];
        var tilesByIndex = new HexTileBlueprint[totalTiles];

        float halfW = (width - 1) * 0.5f;
        float halfH = (height - 1) * 0.5f;

        for (int r = 0; r < height; r++)
        {
            for (int q = 0; q < width; q++)
            {
                int index = (r * width) + q;
                float nx = halfW > 0f ? (q - halfW) / halfW : 0f;
                float ny = halfH > 0f ? (r - halfH) / halfH : 0f;
                float radialDist = MathF.Sqrt((nx * nx) + (ny * ny));

                float continentNoise = SampleFbm(q, r, seed, scale: 0.22f);
                float detailNoise = SampleFbm(q + 31, r + 17, seed ^ 0x51F3, scale: 0.48f);
                float rawElevation = Math.Clamp(
                    (1.05f - (radialDist * 0.92f)) + ((continentNoise - 0.5f) * 0.65f) + ((detailNoise - 0.5f) * 0.22f),
                    0f,
                    1.5f);
                float moisture = Math.Clamp(SampleFbm(q + 97, r + 53, seed ^ 0x2C91, scale: 0.25f), 0f, 1f);

                float latitude = height > 1 ? (float)r / (height - 1) : 0.5f;
                bool isPerimeter = q == 0 || r == 0 || q == width - 1 || r == height - 1;
                if (isPerimeter && rawElevation < 0.58f)
                {
                    rawElevation = 0.12f;
                }

                elevationField[index] = rawElevation;

                (BiomeKind biome, ElevationTier tier, float heightOffset) = ClassifyTile(rawElevation, moisture, latitude, q, r, seed);
                ResourceKind resource = PickResource(biome, q, r, seed);
                float rotation = (HashToInt(q, r, seed ^ 0x7711) % 6) * 60f;

                tilesByIndex[index] = new HexTileBlueprint(
                    Coord: new HexCoord(q, r),
                    Biome: biome,
                    Elevation: tier,
                    Resource: resource,
                    HasRiver: false,
                    HumanStructureCount: 0,
                    HeightOffset: heightOffset,
                    RotationDegrees: rotation);
            }
        }

        List<HexCoord> riverPath = CarveDeterministicRiver(tilesByIndex, elevationField, width, height);
        var riverSet = new HashSet<HexCoord>(riverPath);

        var tiles = new List<HexTileBlueprint>(totalTiles);
        for (int i = 0; i < totalTiles; i++)
        {
            HexTileBlueprint tile = tilesByIndex[i];
            if (riverSet.Contains(tile.Coord))
            {
                tile = tile with { HasRiver = true };
            }

            tiles.Add(tile);
        }

        return new WorldMapBlueprint(
            Name: $"Procedural Continent {width}x{height} (Seed {seed})",
            Width: width,
            Height: height,
            Seed: seed,
            ScaleMode: scaleMode,
            StyleProfile: style,
            Tiles: tiles,
            RiverPath: riverPath);
    }

    private static (BiomeKind Biome, ElevationTier Tier, float HeightOffset) ClassifyTile(
        float elevation,
        float moisture,
        float latitude,
        int q,
        int r,
        int seed)
    {
        if (elevation < 0.30f)
        {
            return (BiomeKind.Ocean, ElevationTier.L0Ocean, 0.00f);
        }

        if (elevation < 0.39f)
        {
            return (BiomeKind.CoastalCove, ElevationTier.L1Lowland, 0.10f);
        }

        if (elevation >= 0.92f)
        {
            BiomeKind alpineBiome = latitude < 0.36f ? BiomeKind.SnowGlacier : BiomeKind.AlpineMountain;
            return (alpineBiome, ElevationTier.L3Alpine, 1.25f + ((elevation - 0.92f) * 0.8f));
        }

        int roll = HashToInt(q, r, seed ^ 0x13A7) % 100;

        if (elevation >= 0.68f)
        {
            if (latitude < 0.32f)
            {
                return (BiomeKind.PineTaiga, ElevationTier.L2Highland, 0.72f);
            }

            if (moisture < 0.36f)
            {
                BiomeKind dryHighland = roll < 45 ? BiomeKind.RockyMesa : BiomeKind.GoldHill;
                return (dryHighland, ElevationTier.L2Highland, 0.82f);
            }

            BiomeKind lushHighland = roll < 35 ? BiomeKind.WineHills : BiomeKind.OakForest;
            return (lushHighland, ElevationTier.L2Highland, 0.68f);
        }

        // Lowland biomes driven by latitude & moisture
        if (latitude < 0.25f)
        {
            return (moisture > 0.45f ? BiomeKind.PineTaiga : BiomeKind.BirchForest, ElevationTier.L1Lowland, 0.34f);
        }

        if (latitude > 0.72f)
        {
            if (moisture < 0.34f)
            {
                return (roll < 22 ? BiomeKind.DesertOasis : BiomeKind.DesertDunes, ElevationTier.L1Lowland, 0.26f);
            }

            return (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, 0.30f);
        }

        if (moisture > 0.78f)
        {
            return (roll < 45 ? BiomeKind.CrystalPond : BiomeKind.MistySwamp, ElevationTier.L1Lowland, 0.16f);
        }

        if (moisture > 0.56f)
        {
            return (roll < 55 ? BiomeKind.OakForest : BiomeKind.BirchForest, ElevationTier.L1Lowland, 0.34f);
        }

        return (roll < 45 ? BiomeKind.GoldenWheat : BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, 0.24f);
    }

    private static ResourceKind PickResource(BiomeKind biome, int q, int r, int seed)
    {
        int roll = HashToInt(q, r, seed ^ 0x6B29) % 100;
        return biome switch
        {
            BiomeKind.GoldHill when roll < 65 => ResourceKind.GoldOre,
            BiomeKind.WineHills when roll < 65 => ResourceKind.WildWine,
            BiomeKind.GoldenWheat when roll < 55 => ResourceKind.WildWheat,
            BiomeKind.AlpineMountain when roll < 45 => ResourceKind.Marble,
            BiomeKind.RockyMesa when roll < 50 => ResourceKind.CopperIron,
            BiomeKind.CoastalCove when roll < 45 => ResourceKind.CoralFish,
            _ => ResourceKind.None,
        };
    }

    private static List<HexCoord> CarveDeterministicRiver(
        HexTileBlueprint[] tiles,
        float[] elevationField,
        int width,
        int height)
    {
        HexCoord? bestStart = null;
        float bestElevation = -1f;

        for (int r = 0; r < height; r++)
        {
            for (int q = 0; q < width; q++)
            {
                int index = (r * width) + q;
                if (tiles[index].Biome == BiomeKind.Ocean)
                {
                    continue;
                }

                float elev = elevationField[index];
                if (elev > bestElevation)
                {
                    bestElevation = elev;
                    bestStart = new HexCoord(q, r);
                }
            }
        }

        if (bestStart is null)
        {
            return [];
        }

        var path = new List<HexCoord> { bestStart.Value };
        var visited = new HashSet<HexCoord> { bestStart.Value };
        HexCoord current = bestStart.Value;
        int maxSteps = Math.Max(width, height) * 2;

        for (int step = 0; step < maxSteps; step++)
        {
            BiomeKind currentBiome = tiles[(current.R * width) + current.Q].Biome;
            if (step > 0 && (currentBiome == BiomeKind.Ocean || currentBiome == BiomeKind.CoastalCove))
            {
                break;
            }

            HexCoord? next = null;
            float lowestNeighborElev = float.MaxValue;

            IReadOnlyList<HexCoord> neighbors = current.GetNeighbors();
            for (int i = 0; i < neighbors.Count; i++)
            {
                HexCoord candidate = neighbors[i];
                if (!candidate.IsInBounds(width, height) || visited.Contains(candidate))
                {
                    continue;
                }

                float candidateElev = elevationField[(candidate.R * width) + candidate.Q];
                if (candidateElev < lowestNeighborElev)
                {
                    lowestNeighborElev = candidateElev;
                    next = candidate;
                }
            }

            if (next is null)
            {
                break;
            }

            path.Add(next.Value);
            visited.Add(next.Value);
            current = next.Value;
        }

        return path;
    }

    private static float SampleFbm(int q, int r, int seed, float scale)
    {
        float x = q * scale;
        float y = r * scale;
        float v1 = SampleValueNoise(x, y, seed);
        float v2 = SampleValueNoise(x * 2.0f, y * 2.0f, seed ^ 0x3C6EF372);
        return (v1 * 0.68f) + (v2 * 0.32f);
    }

    private static float SampleValueNoise(float x, float y, int seed)
    {
        int x0 = (int)MathF.Floor(x);
        int y0 = (int)MathF.Floor(y);
        float tx = x - x0;
        float ty = y - y0;

        float sx = tx * tx * (3f - (2f * tx));
        float sy = ty * ty * (3f - (2f * ty));

        float n00 = HashToUnitFloat(x0, y0, seed);
        float n10 = HashToUnitFloat(x0 + 1, y0, seed);
        float n01 = HashToUnitFloat(x0, y0 + 1, seed);
        float n11 = HashToUnitFloat(x0 + 1, y0 + 1, seed);

        float ix0 = n00 + ((n10 - n00) * sx);
        float ix1 = n01 + ((n11 - n01) * sx);
        return ix0 + ((ix1 - ix0) * sy);
    }

    private static int HashToInt(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)seed;
            h ^= (uint)x * 374761393u;
            h = (h << 13) | (h >> 19);
            h *= 1274126177u;
            h ^= (uint)y * 668265263u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return (int)(h & 0x7FFFFFFFu);
        }
    }

    private static float HashToUnitFloat(int x, int y, int seed)
    {
        return HashToInt(x, y, seed) / (float)int.MaxValue;
    }
}
