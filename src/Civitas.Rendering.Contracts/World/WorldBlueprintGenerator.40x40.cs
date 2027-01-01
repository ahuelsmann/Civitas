using Civitas.Rendering.Contracts.Catalog;
using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    // World Generator 2.0 (64x48 Panoramic Earth — 3,072 Hexes!):
    //   1. Grand S-Meandering Main River: Alpine source -> Grand 16-Hex Alpine Lake -> sweeping Western Meadow Meander
    //      -> Horseshoe-Bend Red Canyon -> Southern Coastal Bay
    private static readonly HexCoord[] Showcase40x40MainRiver =
    [
        new(22, 7), new(22, 8), new(22, 9), new(22, 10), new(22, 11),
        new(21, 12), new(20, 14), new(19, 15), new(17, 17), new(14, 18),
        new(12, 20), new(10, 22), new(9, 24), new(10, 26), new(12, 28),
        new(14, 29), new(17, 30), new(20, 30), new(23, 31), new(25, 32),
        new(26, 34), new(25, 36), new(23, 37), new(21, 39), new(20, 41),
    ];

    //   2. NW Alpine Feeder Stream flowing diagonally into the Grand Central Alpine Lake!
    private static readonly HexCoord[] Showcase40x40WestRiver =
    [
        new(13, 8), new(14, 9), new(16, 10), new(17, 11), new(19, 12),
    ];

    //   3. Eastern Highland Tributary winding diagonally SW to CONFLUENCE with the Main River at (25, 32)!
    private static readonly HexCoord[] Showcase40x40EastRiver =
    [
        new(32, 8), new(34, 10), new(35, 13), new(35, 16), new(33, 19),
        new(31, 22), new(30, 25), new(28, 28), new(27, 30), new(25, 32),
    ];

    //   4. Southern Mangrove Delta Branch splitting from the Main River at (25, 36) -> SE Lagoon!
    private static readonly HexCoord[] Showcase40x40DeltaBranch =
    [
        new(25, 36), new(27, 37), new(29, 39), new(31, 40), new(32, 41),
    ];

    //   5. Scenic Neighbor Island Brook winding from central hills into the sheltered western lagoon!
    private static readonly HexCoord[] Showcase40x40IslandBrook =
    [
        new(54, 22), new(52, 24), new(50, 25), new(48, 26), new(46, 27),
    ];

    /// <summary>
    /// Creates the expansive 64x48 (3,072-hex) panoramic Earth map featuring a grand, calm main continent
    /// with a unified Alpine Lake, branching S-meander river confluence, Horseshoe Bend canyon, coastal delta,
    /// wide contiguous meadows &amp; horse pastures, and a separate scenic neighbor island across an eastern sea strait.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase40x40GrandContinent(IGraphicStyleProfile? profile = null)
    {
        const int width = 64;
        const int height = 48;
        const int seed = 13064;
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
        bool isOuterFrame = q <= 2 || r <= 2 || q >= 61 || r >= 45;

        // 1. Grand Main Continent (centered around q=22.0, r=23.5 on 64x48 panoramic Earth!)
        float cx = (q - 22.0f) / 19.6f;
        float cy = (r - 23.5f) / 18.8f;
        float mainRadial = MathF.Sqrt((cx * cx * 0.96f) + (cy * cy * 1.02f));
        float warp = (SampleFbm(q + 5, r + 9, seed ^ 0x1B27, 0.085f) - 0.5f) * 0.44f;
        float detail = (SampleFbm(q + 29, r + 19, seed ^ 0x6C43, 0.22f) - 0.5f) * 0.14f;
        float mainLand = (1.10f - mainRadial) + warp + detail;

        // Sheltered bays on the main continent
        float westBay = MathF.Exp(-(((q - 5.2f) * (q - 5.2f) / 22.0f) + ((r - 22.0f) * (r - 22.0f) / 22.0f)));
        float southBay = MathF.Exp(-(((q - 22.0f) * (q - 22.0f) / 26.0f) + ((r - 43.2f) * (r - 43.2f) / 9.5f)));
        mainLand -= (westBay * 0.46f) + (southBay * 0.34f);

        // 2. Separate Tropical & Volcanic Neighbor Island in the East (centered at q=52.5, r=26.0)
        // Separated by a clear navigable sea strait around q=42..44!
        float ix = (q - 52.5f) / 8.8f;
        float iy = (r - 26.0f) / 12.2f;
        float islandRadial = MathF.Sqrt((ix * ix * 1.02f) + (iy * iy * 0.96f));
        float islandWarp = (SampleFbm(q + 41, r + 13, seed ^ 0x3D91, 0.11f) - 0.5f) * 0.36f;
        float islandLand = (1.04f - islandRadial) + islandWarp + detail * 0.7f;
        float islandBay = MathF.Exp(-(((q - 45.5f) * (q - 45.5f) / 8.0f) + ((r - 25.5f) * (r - 25.5f) / 10.0f)));
        islandLand -= islandBay * 0.36f;

        // Carve a guaranteed open blue strait between main continent and neighbor island (q = 42..44)
        float straitCarve = MathF.Exp(-(((q - 43.0f) * (q - 43.0f)) / 4.2f));
        mainLand -= straitCarve * 0.68f;
        islandLand -= straitCarve * 0.68f;

        bool isIsland = islandLand > mainLand && islandLand >= 0.09f;
        float landScore = MathF.Max(mainLand, islandLand);

        int roll = HashToInt(q, r, seed ^ 0x2F91) % 100;
        int resRoll = HashToInt(q, r, seed ^ 0x7E4D) % 100;
        bool allowSparseRes = resRoll < 2;

        if (isOuterFrame || (!hasRiver && landScore < 0.09f))
        {
            if (!isOuterFrame && landScore > -0.20f && resRoll < 1)
            {
                return (BiomeKind.Ocean, ElevationTier.L0Ocean, roll < 55 ? ResourceKind.FishShoal : ResourceKind.Tuna, 0.00f);
            }

            return (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f);
        }

        // Low-frequency regional macro fields -> wide, calm, contiguous landscapes (20-60 hexes per region!)
        float lat = r / 47.0f;
        float macroForest = SampleFbm(q + 17, r + 53, seed ^ 0x4E85, 0.068f);
        float macroPasture = SampleFbm(q + 83, r + 21, seed ^ 0x73D1, 0.062f);
        float macroElev = SampleFbm(q + 47, r + 91, seed ^ 0x2A6F, 0.075f);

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
            if (!hasRiver && r >= 6 && r <= 10 && q >= 12 && q <= 32 && landScore > 0.42f && macroElev > 0.44f)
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

        // 2. Grand Temperate Heartland (0.26 <= lat <= 0.64):
        // Organized, colorful & breathing climate regions: Pastures, Golden Wheat, Sunflowers, Lavender, Vineyards & Cohesive Woodlands!
        float nx = q / 63.0f;
        if (lat <= 0.64f)
        {
            // Western & Central Fertile Plains, Pastures & Colorful Flower/Wheat Valleys
            if (nx <= 0.42f && macroForest < 0.56f)
            {
                if (hasRiver || macroPasture > 0.66f)
                {
                    return (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.WildWheat : ResourceKind.None, 0.20f);
                }

                if (macroPasture > 0.56f)
                {
                    return (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.22f);
                }

                if (macroPasture < 0.24f)
                {
                    return (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Honey : ResourceKind.None, 0.22f);
                }

                if (macroElev > 0.68f)
                {
                    return (BiomeKind.WineHills, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Wine : ResourceKind.None, 0.50f);
                }

                return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.20f);
            }

            // Cohesive Colorful Woodlands (Mixed Conifer, Golden Birch, Cherry Blossom, Autumn Maple & Emerald Oak!)
            if (macroForest >= 0.40f)
            {
                if (lat < 0.36f)
                {
                    return macroPasture > 0.52f
                        ? (BiomeKind.PineTaiga, ElevationTier.L1Lowland, ResourceKind.None, 0.42f)
                        : (BiomeKind.MixedForest, ElevationTier.L1Lowland, ResourceKind.None, 0.36f);
                }

                if (macroPasture > 0.68f)
                {
                    return (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f);
                }

                if (macroPasture < 0.26f)
                {
                    return (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.36f);
                }

                if (macroElev > 0.66f)
                {
                    return (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Silk : ResourceKind.None, 0.38f);
                }

                return (BiomeKind.OakForest, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Truffles : ResourceKind.None, 0.36f);
            }

            if (macroElev > 0.64f)
            {
                return (BiomeKind.TerracedHills, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Tea : ResourceKind.None, 0.58f);
            }

            return macroPasture > 0.52f
                ? (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.None, 0.20f)
                : (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.22f);
        }

        // 3. Southern Warm, Desert & Tropical Zone (lat > 0.64):
        //    - South-East (nx >= 0.46): Sunlit Golden Desert, Palm Oases & Red Sandstone Canyons!
        //    - South-West & South-Center (nx < 0.46): Lush Tropical Rainforest, Bamboo, Mangrove Delta & Acacia Savanna!
        if (nx >= 0.46f && macroForest < 0.52f)
        {
            if (macroElev > 0.62f)
            {
                return (BiomeKind.RedCanyon, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Copper : ResourceKind.None, 0.78f);
            }

            if (macroPasture > 0.74f)
            {
                return (BiomeKind.DesertOasis, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Spices : ResourceKind.None, 0.22f);
            }

            return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Oil : ResourceKind.None, 0.24f);
        }

        if (landScore < 0.26f && (hasRiver || macroPasture > 0.55f))
        {
            return (BiomeKind.MangroveDelta, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Spices : ResourceKind.None, 0.14f);
        }

        if (macroForest > 0.42f || lat > 0.76f)
        {
            if (macroPasture > 0.68f)
            {
                return (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Cocoa : ResourceKind.None, 0.30f);
            }

            if (macroElev > 0.64f)
            {
                return (BiomeKind.BambooGrove, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Jade : ResourceKind.None, 0.32f);
            }

            return (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, allowSparseRes ? (roll < 50 ? ResourceKind.Cocoa : ResourceKind.Coffee) : ResourceKind.None, 0.30f);
        }

        if (macroPasture < 0.54f)
        {
            return (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Ivory : ResourceKind.None, 0.24f);
        }

        return (BiomeKind.CottonPlains, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Cotton : ResourceKind.None, 0.22f);
    }

    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateEarth40x40Landmarks()
    {
        return new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>
        {
            // Northern Alpine Spine & Glacial Lakes (64x48 Panoramic Earth)
            [new(17, 7)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Silver, 1.85f),
            [new(19, 7)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.92f),
            [new(24, 7)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.88f),
            [new(26, 7)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.78f),
            [new(28, 8)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.25f),
            [new(15, 8)] = (BiomeKind.CraterLake, ElevationTier.L2Highland, ResourceKind.None, 0.26f),
            [new(31, 9)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.Gold, 0.90f),
            [new(14, 10)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.Copper, 0.86f),

            // Grand Central Alpine Lake (Allgäu / Seenplatte Binnensee — 12-hex unified blue alpine lake!)
            [new(19, 12)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(20, 12)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(21, 12)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(22, 12)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(19, 13)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(20, 13)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(21, 13)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(22, 13)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(23, 13)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(20, 14)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(21, 14)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),
            [new(22, 14)] = (BiomeKind.GlacialLake, ElevationTier.L1Lowland, ResourceKind.None, 0.10f),

            // Horseshoe-Bend Red Sandstone Canyon Bluffs cradling the sweeping central-south river bend!
            [new(21, 31)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.Copper, 0.92f),
            [new(22, 31)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.None, 0.88f),
            [new(22, 32)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.None, 0.84f),

            // Heartland Scenic Accents (sparse & breathing amidst wide horse pastures!)
            [new(17, 18)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.Silk, 0.36f),
            [new(26, 19)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.Wine, 0.56f),
            [new(15, 22)] = (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.20f),
            [new(24, 24)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.Honey, 0.24f),
            [new(34, 18)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.36f),
            [new(35, 23)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Coal, 0.84f),
            [new(18, 29)] = (BiomeKind.ThermalSprings, ElevationTier.L1Lowland, ResourceKind.None, 0.24f),

            // Southern Coast & Jungle Highlights
            [new(14, 35)] = (BiomeKind.CypressSwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(24, 36)] = (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, ResourceKind.Cocoa, 0.30f),
            [new(30, 35)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.Spices, 0.24f),
            [new(33, 37)] = (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Salt, 0.18f),

            // Neighbor Island Landmarks (East across the strait!)
            [new(55, 20)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Obsidian, 1.55f),
            [new(51, 22)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.Wine, 0.56f),
            [new(49, 26)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.34f),
            [new(53, 29)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.Gold, 0.82f),
            [new(48, 31)] = (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
        };
    }
}
