using Civitas.Rendering.Contracts.Catalog;
using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    // World Generator 2.0 — True Branching Aerial Hydrology (inspired by Andreas's 10 Aerial Photos!):
    //   1. Grand S-Meandering Main River: Alpine source -> Grand Alpine Lake -> sweeping Western Meadow Meander
    //      -> Horseshoe-Bend Red Canyon -> Southern Coastal Bay
    private static readonly HexCoord[] Showcase40x40MainRiver =
    [
        new(14, 6), new(14, 7), new(14, 8), new(14, 9), new(14, 10),
        new(13, 11), new(13, 12), new(12, 13), new(11, 14), new(9, 15),
        new(8, 16), new(7, 17), new(6, 18), new(6, 19), new(7, 20),
        new(8, 21), new(9, 22), new(10, 23), new(12, 24), new(14, 24),
        new(15, 25), new(16, 26), new(16, 27), new(16, 28), new(15, 29),
        new(14, 30), new(13, 31), new(13, 32), new(12, 33),
    ];

    //   2. NW Alpine Feeder Stream flowing diagonally into the Grand Central Alpine Lake!
    private static readonly HexCoord[] Showcase40x40WestRiver =
    [
        new(8, 7), new(9, 8), new(10, 9), new(11, 10), new(12, 11),
    ];

    //   3. Eastern Highland Tributary winding diagonally SW to CONFLUENCE with the Main River at (16, 26)!
    private static readonly HexCoord[] Showcase40x40EastRiver =
    [
        new(20, 7), new(21, 8), new(22, 10), new(22, 12), new(21, 14),
        new(20, 16), new(19, 18), new(18, 20), new(18, 22), new(17, 24),
        new(16, 26),
    ];

    //   4. Southern Mangrove Delta Branch splitting from the Main River at (15, 29) -> SE Lagoon!
    private static readonly HexCoord[] Showcase40x40DeltaBranch =
    [
        new(15, 29), new(16, 30), new(17, 31), new(18, 32), new(19, 33),
    ];

    //   5. Scenic Neighbor Island Brook winding from central hills into the sheltered western lagoon!
    private static readonly HexCoord[] Showcase40x40IslandBrook =
    [
        new(33, 19), new(32, 20), new(31, 21), new(30, 22), new(29, 22),
    ];

    /// <summary>
    /// Creates the expansive 40x40 (1,600-hex) Earth map featuring a grand, calm main continent
    /// with wide contiguous meadows &amp; horse pastures, cohesive forest belts, northern alpine peaks,
    /// 3 long river valleys, and a separate scenic neighbor island across an eastern sea strait.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase40x40GrandContinent(IGraphicStyleProfile? profile = null)
    {
        const int width = 40;
        const int height = 40;
        const int seed = 13040;
        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? TinyGladeStylizedProfile.Instance);

        HexCoord[][] tributaries =
        [
            Showcase40x40WestRiver,
            Showcase40x40EastRiver,
            Showcase40x40DeltaBranch,
            Showcase40x40IslandBrook,
        ];

        var riverSet = new HashSet<HexCoord>(Showcase40x40MainRiver);
        foreach (HexCoord[] trib in tributaries)
        {
            riverSet.UnionWith(trib);
        }

        Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> pinned =
            CreateEarth40x40Landmarks();

        var grid = new HexTileBlueprint[width * height];
        for (int r = 0; r < height; r++)
        {
            for (int q = 0; q < width; q++)
            {
                var coord = new HexCoord(q, r);
                bool hasRiver = riverSet.Contains(coord);
                float rotation = (HashToInt(q, r, seed ^ 0x5A31) % 6) * 60f;

                if (pinned.TryGetValue(coord, out var pin))
                {
                    grid[(r * width) + q] = new HexTileBlueprint(
                        Coord: coord,
                        Biome: pin.Biome,
                        Elevation: pin.Elev,
                        Resource: pin.Res,
                        HasRiver: hasRiver,
                        HumanStructureCount: 0,
                        HeightOffset: pin.HeightOffset,
                        RotationDegrees: rotation);
                    continue;
                }

                (BiomeKind biome, ElevationTier elev, ResourceKind res, float hOff) =
                    Evaluate40x40Cell(q, r, seed, hasRiver);

                grid[(r * width) + q] = new HexTileBlueprint(
                    Coord: coord,
                    Biome: biome,
                    Elevation: elev,
                    Resource: res,
                    HasRiver: hasRiver,
                    HumanStructureCount: 0,
                    HeightOffset: hOff,
                    RotationDegrees: rotation);
            }
        }

        // Intentionally NO patchwork anti-repetition pass! Contiguous wide meadows, pastures & forests stay calm and cohesive.
        ApplyLandscapeArchetypes32x32(grid, width, height, seed);

        return new WorldMapBlueprint(
            Name: "Grand Earth 40x40 Continent & Neighbor Island",
            Width: width,
            Height: height,
            Seed: seed,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: [.. grid],
            RiverPath: Showcase40x40MainRiver,
            TributaryRivers: tributaries);
    }

    private static (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset) Evaluate40x40Cell(
        int q,
        int r,
        int seed,
        bool hasRiver)
    {
        bool isOuterFrame = q <= 1 || r <= 1 || q >= 38 || r >= 38;

        // 1. Grand Main Continent (centered around q=13.8, r=19.6; expansive Arctic-to-Tropics landmass!)
        float cx = (q - 13.8f) / 12.6f;
        float cy = (r - 19.6f) / 15.8f;
        float mainRadial = MathF.Sqrt((cx * cx * 0.96f) + (cy * cy * 1.02f));
        float warp = (SampleFbm(q + 5, r + 9, seed ^ 0x1B27, 0.11f) - 0.5f) * 0.44f;
        float detail = (SampleFbm(q + 29, r + 19, seed ^ 0x6C43, 0.28f) - 0.5f) * 0.14f;
        float mainLand = (1.10f - mainRadial) + warp + detail;

        // Sheltered bays on the main continent
        float westBay = MathF.Exp(-(((q - 3.2f) * (q - 3.2f) / 11.0f) + ((r - 18.5f) * (r - 18.5f) / 16.0f)));
        float southBay = MathF.Exp(-(((q - 13.5f) * (q - 13.5f) / 12.0f) + ((r - 36.2f) * (r - 36.2f) / 6.5f)));
        mainLand -= (westBay * 0.48f) + (southBay * 0.34f);

        // 2. Separate Tropical & Volcanic Neighbor Island in the East/Southeast (centered at q=32.8, r=22.0)
        // Separated by a clear navigable sea strait around q=26..27!
        float ix = (q - 32.8f) / 5.6f;
        float iy = (r - 22.0f) / 10.2f;
        float islandRadial = MathF.Sqrt((ix * ix * 1.02f) + (iy * iy * 0.96f));
        float islandWarp = (SampleFbm(q + 41, r + 13, seed ^ 0x3D91, 0.14f) - 0.5f) * 0.36f;
        float islandLand = (1.04f - islandRadial) + islandWarp + detail * 0.7f;
        // Crescent bay on the west coast of the neighbor island facing the main continent
        float islandBay = MathF.Exp(-(((q - 28.4f) * (q - 28.4f) / 4.5f) + ((r - 21.5f) * (r - 21.5f) / 7.5f)));
        islandLand -= islandBay * 0.36f;

        // Carve a guaranteed open blue strait between main continent and neighbor island (q = 26..27)
        float straitCarve = MathF.Exp(-(((q - 26.6f) * (q - 26.6f)) / 2.2f));
        mainLand -= straitCarve * 0.65f;
        islandLand -= straitCarve * 0.65f;

        bool isIsland = islandLand > mainLand && islandLand >= 0.09f;
        float landScore = MathF.Max(mainLand, islandLand);

        int roll = HashToInt(q, r, seed ^ 0x2F91) % 100;
        int resRoll = HashToInt(q, r, seed ^ 0x7E4D) % 100;
        bool allowSparseRes = resRoll < 3;

        if (isOuterFrame || (!hasRiver && landScore < 0.09f))
        {
            if (!isOuterFrame && landScore > -0.20f && resRoll < 2)
            {
                return (BiomeKind.Ocean, ElevationTier.L0Ocean, roll < 55 ? ResourceKind.FishShoal : ResourceKind.Tuna, 0.00f);
            }

            return (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f);
        }

        // Low-frequency regional macro fields -> wide, calm, contiguous landscapes (15-40 hexes per region!)
        float lat = r / 39.0f;
        float macroForest = SampleFbm(q + 17, r + 53, seed ^ 0x4E85, 0.085f);
        float macroPasture = SampleFbm(q + 83, r + 21, seed ^ 0x73D1, 0.075f);
        float macroElev = SampleFbm(q + 47, r + 91, seed ^ 0x2A6F, 0.095f);

        // --- NEIGHBOR ISLAND (Mediterranean / Sunlit Pastures, Vineyards, Hills & Coastal Lagoon) ---
        if (isIsland)
        {
            if (landScore < 0.20f)
            {
                if (r > 24 && roll < 40)
                {
                    return (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Pearls : ResourceKind.None, 0.08f);
                }

                return (BiomeKind.CoastalCove, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Crabs : ResourceKind.None, 0.10f);
            }

            // Northern ridge of the neighbor island: terraced hills & olive/orchard hillsides
            if (r < 18)
            {
                if (macroElev > 0.56f)
                {
                    return (BiomeKind.OrchardHillside, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Wine : ResourceKind.None, 0.58f);
                }

                return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Honey : ResourceKind.None, 0.26f);
            }

            // Central island: sweeping sunlit meadows & lavender/vineyard hills
            if (r <= 25)
            {
                if (macroForest > 0.64f)
                {
                    return (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.36f);
                }

                if (macroPasture > 0.66f)
                {
                    return (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Wine : ResourceKind.None, 0.24f);
                }

                return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.22f);
            }

            // Southern tip of the neighbor island: warm palms & golden sand
            if (macroForest > 0.55f)
            {
                return (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Spices : ResourceKind.None, 0.28f);
            }

            return (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.22f);
        }

        // --- MAIN CONTINENT ---
        // Calm Coastal Rim
        if (!hasRiver && landScore < 0.20f)
        {
            if (lat < 0.20f)
            {
                return roll < 55
                    ? (BiomeKind.FjordCliff, ElevationTier.L2Highland, ResourceKind.None, 0.62f)
                    : (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.54f);
            }

            if (lat > 0.76f)
            {
                return roll < 45
                    ? (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Pearls : ResourceKind.None, 0.08f)
                    : (BiomeKind.CoastalCove, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Crabs : ResourceKind.None, 0.10f);
            }

            return (BiomeKind.CoastalCove, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Crabs : ResourceKind.None, 0.10f);
        }

        // 1. Northern Alpine Range & Taiga Belt (lat < 0.26)
        if (lat < 0.26f)
        {
            if (!hasRiver && r >= 5 && r <= 8 && q >= 8 && q <= 20 && landScore > 0.42f && macroElev > 0.44f)
            {
                return (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, allowSparseRes ? ResourceKind.Silver : ResourceKind.None, 1.62f + (macroElev * 0.28f));
            }

            if (lat < 0.15f)
            {
                return macroElev > 0.52f
                    ? (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.58f)
                    : (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.54f);
            }

            if (macroForest > 0.48f)
            {
                return (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.56f);
            }

            return (BiomeKind.EdelweissMeadow, ElevationTier.L2Highland, ResourceKind.None, 0.54f);
        }

        // 2. Grand Temperate Heartland (0.26 <= lat <= 0.68):
        // Wide, breathing, contiguous green meadows & horse pastures + large cohesive woodlands!
        if (lat <= 0.68f)
        {
            // Great Open Western & Central Horse Pastures / Green Plains (q <= 17, r = 11..25)
            if (q <= 17 && macroForest < 0.66f)
            {
                if (hasRiver && macroPasture > 0.52f)
                {
                    return (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.WildWheat : ResourceKind.None, 0.20f);
                }

                if (macroPasture > 0.72f)
                {
                    return (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.22f);
                }

                if (macroPasture < 0.26f)
                {
                    return (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.None, 0.20f);
                }

                // Wide sweeping green grazing meadows (perfect open horse & deer pastures!)
                return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.20f);
            }

            // Cohesive Eastern Woodlands (q >= 18) with calm clearings & gentle hills
            if (macroForest > 0.42f)
            {
                if (r < 16)
                {
                    return (BiomeKind.MixedForest, ElevationTier.L1Lowland, ResourceKind.None, 0.36f);
                }

                if (macroPasture > 0.62f)
                {
                    return (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f);
                }

                return (BiomeKind.OakForest, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Truffles : ResourceKind.None, 0.36f);
            }

            if (macroElev > 0.68f)
            {
                return (BiomeKind.TerracedHills, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Tea : ResourceKind.None, 0.62f);
            }

            return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.22f);
        }

        // 3. Southern Warm & Tropical Zone (lat > 0.68): Lush Tropical Rainforest, Mangrove Deltas & Savanna!
        if (q >= 19 && macroForest < 0.40f)
        {
            return macroPasture > 0.50f
                ? (BiomeKind.DesertDunes, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Oil : ResourceKind.None, 0.24f)
                : (BiomeKind.RedCanyon, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Copper : ResourceKind.None, 0.78f);
        }

        if (landScore < 0.28f && (hasRiver || macroPasture > 0.52f))
        {
            return (BiomeKind.MangroveDelta, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Spices : ResourceKind.None, 0.12f);
        }

        if (macroForest > 0.44f || lat > 0.78f)
        {
            return (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, allowSparseRes ? (roll < 50 ? ResourceKind.Cocoa : ResourceKind.Coffee) : ResourceKind.None, 0.30f);
        }

        if (macroPasture < 0.52f)
        {
            return (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Ivory : ResourceKind.None, 0.24f);
        }

        return (BiomeKind.CottonPlains, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Cotton : ResourceKind.None, 0.22f);
    }

    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateEarth40x40Landmarks()
    {
        return new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>
        {
            // Northern Alpine Spine & Glacial Lakes
            [new(11, 6)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Silver, 1.85f),
            [new(12, 6)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.92f),
            [new(15, 6)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.88f),
            [new(16, 6)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.78f),
            [new(17, 7)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.25f),
            [new(10, 7)] = (BiomeKind.CraterLake, ElevationTier.L2Highland, ResourceKind.None, 0.26f),
            [new(19, 8)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.Gold, 0.90f),
            [new(9, 8)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.Copper, 0.86f),

            // Grand Central Alpine Lake (Allgäu / Seenplatte Binnensee — 9-hex unified blue alpine lake!)
            [new(12, 10)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(13, 10)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(14, 10)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(12, 11)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(13, 11)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(14, 11)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(15, 11)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(13, 12)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(14, 12)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),

            // Horseshoe-Bend Red Sandstone Canyon Bluffs cradling the sweeping central-south river bend!
            [new(13, 25)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.Copper, 0.92f),
            [new(14, 25)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.None, 0.88f),
            [new(14, 26)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.None, 0.84f),

            // Heartland Scenic Accents (sparse & breathing amidst wide horse pastures!)
            [new(11, 14)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.Silk, 0.36f),
            [new(16, 15)] = (BiomeKind.OrchardHillside, ElevationTier.L2Highland, ResourceKind.Wine, 0.56f),
            [new(10, 18)] = (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.20f),
            [new(15, 19)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.Honey, 0.24f),
            [new(21, 14)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.36f),
            [new(22, 18)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Coal, 0.84f),
            [new(12, 24)] = (BiomeKind.ThermalSprings, ElevationTier.L1Lowland, ResourceKind.None, 0.24f),

            // Southern Coast & Jungle Highlights
            [new(9, 29)] = (BiomeKind.CypressSwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(15, 30)] = (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, ResourceKind.Cocoa, 0.30f),
            [new(19, 29)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.Spices, 0.24f),
            [new(21, 31)] = (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Salt, 0.18f),

            // Neighbor Island Landmarks (East across the strait!)
            [new(34, 17)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Obsidian, 1.55f),
            [new(32, 19)] = (BiomeKind.OrchardHillside, ElevationTier.L2Highland, ResourceKind.Wine, 0.56f),
            [new(31, 22)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.34f),
            [new(33, 24)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.Gold, 0.82f),
            [new(30, 26)] = (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
        };
    }
}
