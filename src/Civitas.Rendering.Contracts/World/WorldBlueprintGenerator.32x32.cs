using Civitas.Rendering.Contracts.Catalog;
using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    private static readonly HexCoord[] Showcase32x32EarthMainRiver =
    [
        new(15, 3), new(15, 4), new(14, 5), new(14, 6), new(14, 7),
        new(15, 8), new(15, 9), new(15, 10), new(14, 11), new(14, 12),
        new(14, 13), new(15, 14), new(15, 15), new(15, 16), new(14, 17),
        new(14, 18), new(14, 19), new(15, 20), new(15, 21), new(15, 22),
        new(14, 23), new(14, 24), new(14, 25), new(14, 26),
    ];

    private static readonly HexCoord[] Showcase32x32EarthWestTributary =
    [
        new(8, 4), new(7, 5), new(7, 6), new(7, 7), new(8, 8),
        new(8, 9), new(8, 10), new(7, 11), new(7, 12), new(7, 13),
        new(8, 14), new(8, 15), new(8, 16), new(7, 17), new(7, 18),
        new(7, 19), new(8, 20), new(8, 21), new(8, 22), new(7, 23),
        new(7, 24),
    ];

    private static readonly HexCoord[] Showcase32x32EarthEastTributary =
    [
        new(21, 4), new(21, 5), new(22, 6), new(22, 7), new(22, 8),
        new(21, 9), new(21, 10), new(21, 11), new(22, 12), new(22, 13),
        new(22, 14), new(21, 15), new(21, 16), new(21, 17), new(22, 18),
        new(22, 19), new(22, 20), new(21, 21), new(21, 22), new(21, 23),
        new(21, 24),
    ];

    private static readonly HexCoord[] Showcase32x32EarthCanyonTributary =
    [
        new(26, 6), new(25, 7), new(25, 8), new(25, 9), new(26, 10),
        new(26, 11), new(26, 12), new(25, 13), new(25, 14), new(25, 15),
        new(26, 16), new(26, 17), new(26, 18), new(25, 19), new(25, 20),
        new(25, 21),
    ];

    /// <summary>
    /// Creates the grand 32x32 (1,024-hex) Earth "Living Miniature Worlds" continent, sheltered inland sea,
    /// southern tropical archipelago, and two outer islands featuring all 51 natural landscape archetypes,
    /// 24 handcrafted natural resources, tectonic rain-shadow climate coherence, 4 continuous mountain-to-sea
    /// rivers, and zero human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase32x32MiniatureWorlds(IGraphicStyleProfile? profile = null)
    {
        const int width = 32;
        const int height = 32;
        const int seed = 12632;
        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? TinyGladeStylizedProfile.Instance);

        HexCoord[][] tributaries =
        [
            Showcase32x32EarthWestTributary,
            Showcase32x32EarthEastTributary,
            Showcase32x32EarthCanyonTributary,
        ];

        var riverSet = new HashSet<HexCoord>(Showcase32x32EarthMainRiver);
        foreach (HexCoord[] trib in tributaries)
        {
            riverSet.UnionWith(trib);
        }

        Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> pinned =
            CreateEarth32x32Landmarks();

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
                    Evaluate32x32Cell(q, r, seed, hasRiver);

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

        ApplyNeighborAntiRepetition32x32(grid, pinned, width, height, seed);
        ApplyLandscapeArchetypes32x32(grid, width, height, seed);

        return new WorldMapBlueprint(
            Name: "Living Miniature Worlds 32x32 Earth Continent",
            Width: width,
            Height: height,
            Seed: seed,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: [.. grid],
            RiverPath: Showcase32x32EarthMainRiver,
            TributaryRivers: tributaries);
    }

    private static void ApplyNeighborAntiRepetition32x32(
        HexTileBlueprint[] grid,
        Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> pinned,
        int width,
        int height,
        int seed)
    {
        BiomeKind[] northPool =
        [
            BiomeKind.PineTaiga, BiomeKind.CedarHighland, BiomeKind.MixedForest,
            BiomeKind.BirchForest, BiomeKind.HeatherMoor, BiomeKind.BasaltCliffs,
            BiomeKind.ThermalSprings, BiomeKind.EdelweissMeadow,
        ];
        BiomeKind[] heartlandPool =
        [
            BiomeKind.OakForest, BiomeKind.BirchForest, BiomeKind.MixedForest, BiomeKind.CedarHighland,
            BiomeKind.WildflowerMeadow, BiomeKind.GoldenWheat, BiomeKind.LavenderMeadow,
            BiomeKind.SunflowerMeadow, BiomeKind.HeatherMoor, BiomeKind.OrchardHillside,
            BiomeKind.TerracedHills, BiomeKind.CottonPlains, BiomeKind.CherryBlossomGrove,
            BiomeKind.CrimsonMapleGrove, BiomeKind.MistyMoor,
        ];
        BiomeKind[] southPool =
        [
            BiomeKind.AcaciaSavanna, BiomeKind.BambooGrove, BiomeKind.TropicalJungle,
            BiomeKind.OrchidRainforest, BiomeKind.FernJungle, BiomeKind.CypressSwamp,
            BiomeKind.CottonPlains, BiomeKind.SunflowerMeadow, BiomeKind.RedCanyon,
            BiomeKind.DesertDunes,
        ];

        for (int r = 2; r < height - 2; r++)
        {
            for (int q = 2; q < width - 2; q++)
            {
                var coord = new HexCoord(q, r);
                if (pinned.ContainsKey(coord))
                {
                    continue;
                }

                int idx = (r * width) + q;
                HexTileBlueprint tile = grid[idx];
                if (tile.Biome is BiomeKind.Ocean or BiomeKind.AlpineMountain or BiomeKind.SnowGlacier
                    or BiomeKind.CoastalCove or BiomeKind.CoralLagoon or BiomeKind.CoralReefAtoll
                    or BiomeKind.ShellLagoon or BiomeKind.ChalkCliffs or BiomeKind.FjordCliff
                    or BiomeKind.MangroveDelta or BiomeKind.CraterLake or BiomeKind.GlacialLake
                    or BiomeKind.IceCavern or BiomeKind.VolcanicCaldera)
                {
                    continue;
                }

                int sameCount = 0;
                IReadOnlyList<HexCoord> neighbors = coord.GetNeighbors();
                for (int i = 0; i < neighbors.Count; i++)
                {
                    HexCoord n = neighbors[i];
                    if (n.IsInBounds(width, height) && grid[(n.R * width) + n.Q].Biome == tile.Biome)
                    {
                        sameCount++;
                    }
                }

                if (sameCount < 2)
                {
                    continue;
                }

                BiomeKind[] pool = r < 9 ? northPool : (r <= 19 ? heartlandPool : southPool);
                int start = HashToInt(q, r, seed ^ 0x41B9) % pool.Length;
                for (int step = 0; step < pool.Length; step++)
                {
                    BiomeKind candidate = pool[(start + step) % pool.Length];
                    if (candidate == tile.Biome)
                    {
                        continue;
                    }

                    bool usedByNeighbor = false;
                    for (int i = 0; i < neighbors.Count; i++)
                    {
                        HexCoord n = neighbors[i];
                        if (n.IsInBounds(width, height) && grid[(n.R * width) + n.Q].Biome == candidate)
                        {
                            usedByNeighbor = true;
                            break;
                        }
                    }

                    if (!usedByNeighbor)
                    {
                        (ElevationTier elev, ResourceKind res, float hOff) = DefaultPropsForBiome32x32(candidate, q, r, seed);
                        grid[idx] = tile with { Biome = candidate, Elevation = elev, Resource = res, HeightOffset = hOff };
                        break;
                    }
                }
            }
        }
    }

    private static (ElevationTier Elev, ResourceKind Res, float HeightOffset) DefaultPropsForBiome32x32(
        BiomeKind biome,
        int q,
        int r,
        int seed)
    {
        int roll = HashToInt(q, r, seed ^ 0x62C3) % 100;
        // Sprint C: Keep non-pinned 32x32 resource deposits sparse (~3%) so strategic hotspots breathe
        return biome switch
        {
            BiomeKind.CedarHighland => (ElevationTier.L2Highland, roll < 3 ? ResourceKind.Coffee : ResourceKind.None, 0.70f),
            BiomeKind.HeatherMoor => (ElevationTier.L1Lowland, roll < 3 ? ResourceKind.Honey : ResourceKind.None, 0.30f),
            BiomeKind.TerracedHills => (ElevationTier.L2Highland, roll < 4 ? ResourceKind.Tea : ResourceKind.None, 0.66f),
            BiomeKind.MistyMoor => (ElevationTier.L1Lowland, roll < 3 ? ResourceKind.Truffles : ResourceKind.None, 0.16f),
            BiomeKind.CypressSwamp => (ElevationTier.L1Lowland, ResourceKind.None, 0.15f),
            BiomeKind.ThermalSprings => (ElevationTier.L1Lowland, ResourceKind.None, 0.30f),
            BiomeKind.EdelweissMeadow => (ElevationTier.L2Highland, roll < 3 ? ResourceKind.Honey : ResourceKind.None, 0.74f),
            BiomeKind.RedCanyon => (ElevationTier.L2Highland, roll < 4 ? ResourceKind.Copper : ResourceKind.None, 0.88f),
            BiomeKind.OakForest => (ElevationTier.L1Lowland, roll < 2 ? ResourceKind.Truffles : ResourceKind.None, 0.36f),
            BiomeKind.CherryBlossomGrove => (ElevationTier.L1Lowland, roll < 3 ? ResourceKind.Silk : ResourceKind.None, 0.38f),
            BiomeKind.OrchidRainforest => (ElevationTier.L1Lowland, roll < 3 ? ResourceKind.Cocoa : ResourceKind.None, 0.34f),
            BiomeKind.AcaciaSavanna => (ElevationTier.L1Lowland, roll < 3 ? ResourceKind.Ivory : ResourceKind.None, 0.30f),
            BiomeKind.SaltFlats => (ElevationTier.L1Lowland, roll < 4 ? ResourceKind.Salt : ResourceKind.None, 0.18f),
            _ => ThinFallbackResource(DefaultPropsForBiome(biome, q, r, seed), roll),
        };
    }

    private static (ElevationTier Elev, ResourceKind Res, float HeightOffset) ThinFallbackResource(
        (ElevationTier Elev, ResourceKind Res, float HeightOffset) fallback,
        int roll)
    {
        return roll < 3 ? fallback : (fallback.Elev, ResourceKind.None, fallback.HeightOffset);
    }

    private static (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset) Evaluate32x32Cell(
        int q,
        int r,
        int seed,
        bool hasRiver)
    {
        const float half = 15.5f;
        float nx = (q - half) / 13.4f;
        float ny = (r - half) / 12.8f;

        // Grand main continent tectonic hull with organic warp
        float radial = MathF.Sqrt((nx * nx * 0.92f) + (ny * ny * 1.05f));
        float warp = (SampleFbm(q + 7, r + 11, seed ^ 0x1B27, 0.15f) - 0.5f) * 0.46f;
        float detail = (SampleFbm(q + 31, r + 17, seed ^ 0x6C43, 0.36f) - 0.5f) * 0.18f;
        float landScore = (1.04f - radial) + warp + detail;

        // Sheltered Western Inland Sea / Fjord Bay + Northern Fjord Inlet + Eastern Cove
        float inlandSea = MathF.Exp(-(((q - 5.2f) * (q - 5.2f) / 12.0f) + ((r - 13.5f) * (r - 13.5f) / 14.0f)));
        float northFjord = MathF.Exp(-(((q - 18.0f) * (q - 18.0f) / 6.5f) + ((r - 3.2f) * (r - 3.2f) / 6.5f)));
        float eastBay = MathF.Exp(-(((q - 28.5f) * (q - 28.5f) / 8.0f) + ((r - 11.0f) * (r - 11.0f) / 10.5f)));
        float southStrait = MathF.Exp(-(((q - 15.5f) * (q - 15.5f) / 18.0f) + ((r - 27.2f) * (r - 27.2f) / 6.5f)));
        landScore -= (inlandSea * 0.62f) + (northFjord * 0.42f) + (eastBay * 0.38f) + (southStrait * 0.38f);

        int roll = HashToInt(q, r, seed ^ 0x2F91) % 100;
        int resRoll = HashToInt(q, r, seed ^ 0x7E4D) % 100;
        bool allowSparseRes = resRoll < 3;
        bool isOuterFrame = q == 0 || r == 0 || q == 31 || r == 31;
        if (isOuterFrame || (!hasRiver && landScore < 0.08f))
        {
            if (!isOuterFrame && landScore > -0.18f && allowSparseRes)
            {
                return (BiomeKind.Ocean, ElevationTier.L0Ocean, roll < 50 ? ResourceKind.FishShoal : ResourceKind.Tuna, 0.00f);
            }

            return (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f);
        }

        float lat = r / 31.0f;
        // Tectonic Rain-Shadow: western/central winds bring high moisture; east of q=22 enters dry rain-shadow!
        float baseMoisture = SampleFbm(q + 61, r + 37, seed ^ 0x4E85, 0.17f);
        float rainShadow = q >= 22 ? Math.Clamp((q - 21) / 8.0f, 0f, 1f) * 0.38f : 0f;
        float moisture = Math.Clamp(baseMoisture - rainShadow + (hasRiver ? 0.18f : 0f), 0f, 1f);
        float micro = SampleFbm(q + 19, r + 83, seed ^ 0x73D1, 0.34f);

        // Organic Coastal Rim
        if (!hasRiver && landScore < 0.21f)
        {
            if (lat < 0.24f)
            {
                if (roll < 34)
                {
                    return (BiomeKind.FjordCliff, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Amber : ResourceKind.None, 0.68f);
                }

                if (roll < 62)
                {
                    return (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.58f);
                }

                return (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.50f);
            }

            if (lat > 0.70f)
            {
                if (roll < 24)
                {
                    return (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Pearls : ResourceKind.None, 0.08f);
                }

                if (roll < 46)
                {
                    return (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Pearls : ResourceKind.None, 0.08f);
                }

                if (roll < 66)
                {
                    return (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.CoralFish : ResourceKind.None, 0.08f);
                }

                if (roll < 82)
                {
                    return (BiomeKind.MangroveDelta, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Crabs : ResourceKind.None, 0.12f);
                }
            }

            ResourceKind coastRes = allowSparseRes ? (roll < 50 ? ResourceKind.Crabs : ResourceKind.FishShoal) : ResourceKind.None;
            return (BiomeKind.CoastalCove, ElevationTier.L1Lowland, coastRes, 0.10f);
        }

        // Northern Glacial, Fjord & Interlocking Alpine Highlands (lat < 0.28)
        if (lat < 0.28f)
        {
            if (lat < 0.15f)
            {
                if (roll < 20)
                {
                    return (BiomeKind.IceCavern, ElevationTier.L2Highland, ResourceKind.None, 0.66f);
                }

                return micro > 0.46f
                    ? (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.58f + (micro * 0.16f))
                    : (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.58f + (micro * 0.12f));
            }

            if (!hasRiver && r >= 5 && r <= 7 && landScore > 0.58f && micro > 0.64f)
            {
                return (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, allowSparseRes ? (roll < 50 ? ResourceKind.Silver : ResourceKind.Marble) : ResourceKind.None, 1.56f + (micro * 0.28f));
            }

            if (roll < 12)
            {
                return (BiomeKind.EdelweissMeadow, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Honey : ResourceKind.None, 0.74f);
            }

            if (roll < 24)
            {
                return (BiomeKind.CedarHighland, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Coffee : ResourceKind.None, 0.72f);
            }

            if (roll < 34)
            {
                return (BiomeKind.HeatherMoor, ElevationTier.L1Lowland, ResourceKind.None, 0.34f);
            }

            if (roll < 44)
            {
                return (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Marble : ResourceKind.None, 0.84f);
            }

            if (roll < 54)
            {
                return (BiomeKind.GoldHill, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Gold : ResourceKind.None, 0.88f);
            }

            if (roll < 64)
            {
                return (BiomeKind.CopperCrag, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Copper : ResourceKind.None, 0.86f);
            }

            if (roll < 74)
            {
                return (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, allowSparseRes ? (roll < 69 ? ResourceKind.Coal : ResourceKind.Obsidian) : ResourceKind.None, 0.86f);
            }

            if (roll < 82)
            {
                return (BiomeKind.ThermalSprings, ElevationTier.L2Highland, ResourceKind.None, 0.40f);
            }

            return (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f + (micro * 0.12f));
        }

        // Temperate Heartland & Eastern Rain-Shadow Zone (0.28 <= lat <= 0.66)
        if (lat <= 0.66f)
        {
            if (q >= 22 && moisture < 0.46f)
            {
                if (roll < 26)
                {
                    return (BiomeKind.RedCanyon, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Copper : ResourceKind.None, 0.90f);
                }

                if (roll < 44)
                {
                    return (BiomeKind.RockyMesa, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Copper : ResourceKind.None, 0.92f);
                }

                if (roll < 58)
                {
                    return (BiomeKind.TerracedHills, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Tea : ResourceKind.None, 0.66f);
                }

                if (roll < 72)
                {
                    return (BiomeKind.SaltFlats, ElevationTier.L1Lowland, allowSparseRes ? (roll < 65 ? ResourceKind.Salt : ResourceKind.Oil) : ResourceKind.None, 0.18f);
                }

                if (roll < 84)
                {
                    return (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, allowSparseRes ? (roll < 78 ? ResourceKind.Obsidian : ResourceKind.Coal) : ResourceKind.None, 0.86f);
                }

                return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Oil : ResourceKind.None, 0.28f);
            }

            if (lat < 0.40f)
            {
                if (roll < 15)
                {
                    return (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Silk : ResourceKind.None, 0.36f);
                }

                if (roll < 30)
                {
                    return (BiomeKind.CrimsonMapleGrove, ElevationTier.L2Highland, ResourceKind.None, 0.48f);
                }

                if (roll < 44)
                {
                    return (BiomeKind.CedarHighland, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Coffee : ResourceKind.None, 0.66f);
                }

                if (roll < 56)
                {
                    return (BiomeKind.TerracedHills, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Tea : ResourceKind.None, 0.64f);
                }

                if (roll < 68)
                {
                    return (BiomeKind.OrchardHillside, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Honey : ResourceKind.None, 0.54f);
                }

                if (roll < 82)
                {
                    return (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f);
                }

                return (BiomeKind.MixedForest, ElevationTier.L1Lowland, ResourceKind.None, 0.42f);
            }

            if (moisture > 0.64f)
            {
                if (lat > 0.52f && roll < 22)
                {
                    return (BiomeKind.CypressSwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f);
                }

                if (lat > 0.50f && roll < 40)
                {
                    return (BiomeKind.MistyMoor, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Truffles : ResourceKind.None, 0.15f);
                }

                if (roll < 56)
                {
                    return (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f);
                }

                if (roll < 72)
                {
                    return (BiomeKind.BambooGrove, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Jade : ResourceKind.None, 0.34f);
                }

                return (BiomeKind.OakForest, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Truffles : ResourceKind.None, 0.34f);
            }

            if (roll < 11)
            {
                return (BiomeKind.HeatherMoor, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Honey : ResourceKind.None, 0.28f);
            }

            if (roll < 22)
            {
                return (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Honey : ResourceKind.None, 0.26f);
            }

            if (roll < 33)
            {
                return (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Honey : ResourceKind.None, 0.26f);
            }

            if (roll < 44)
            {
                return (BiomeKind.WineHills, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Wine : ResourceKind.None, 0.70f);
            }

            if (roll < 56)
            {
                return (BiomeKind.TerracedHills, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Tea : ResourceKind.None, 0.64f);
            }

            if (roll < 68)
            {
                return (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.WildWheat : ResourceKind.None, 0.24f);
            }

            if (roll < 80)
            {
                return (BiomeKind.CottonPlains, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Cotton : ResourceKind.None, 0.24f);
            }

            return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.25f);
        }

        // Southern Arid Rain-Shadow & Tropical Rainforest / Savanna Belt (lat > 0.66)
        if (q >= 20 && moisture < 0.54f)
        {
            if (roll < 22)
            {
                return (BiomeKind.RedCanyon, ElevationTier.L2Highland, allowSparseRes ? ResourceKind.Copper : ResourceKind.None, 0.90f);
            }

            if (roll < 38)
            {
                return (BiomeKind.SaltFlats, ElevationTier.L1Lowland, allowSparseRes ? (roll < 30 ? ResourceKind.Salt : ResourceKind.Oil) : ResourceKind.None, 0.18f);
            }

            if (roll < 52)
            {
                return (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f);
            }

            return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Oil : ResourceKind.None, 0.28f);
        }

        if (roll < 20)
        {
            return (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, allowSparseRes ? (roll < 10 ? ResourceKind.Ivory : ResourceKind.Spices) : ResourceKind.None, 0.30f);
        }

        if (roll < 36)
        {
            return (BiomeKind.BambooGrove, ElevationTier.L1Lowland, allowSparseRes ? ResourceKind.Jade : ResourceKind.None, 0.34f);
        }

        if (roll < 52)
        {
            return (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, allowSparseRes ? (roll < 44 ? ResourceKind.Cocoa : ResourceKind.Spices) : ResourceKind.None, 0.34f);
        }

        if (roll < 68)
        {
            return (BiomeKind.FernJungle, ElevationTier.L1Lowland, allowSparseRes ? (roll < 60 ? ResourceKind.Coffee : ResourceKind.Jade) : ResourceKind.None, 0.32f);
        }

        if (roll < 82)
        {
            return (BiomeKind.CypressSwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.15f);
        }

        return (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, allowSparseRes ? (roll > 90 ? ResourceKind.Cocoa : ResourceKind.Spices) : ResourceKind.None, 0.30f);
    }
}
