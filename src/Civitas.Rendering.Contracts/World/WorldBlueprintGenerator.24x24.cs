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
    /// featuring all 36 natural landscape archetypes, 16+ handcrafted natural resources,
    /// organic bays/peninsulas/outer islands, 3 continuous mountain-to-sea rivers, and zero human structures.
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
    /// with distinct planetary geography, all 36 natural landscape archetypes, 16+ natural resources,
    /// 3 continuous rivers, and zero human structures.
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
                    Evaluate24x24Cell(q, r, seed, isExoplanet, hasRiver);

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

        ApplyNeighborAntiRepetition(grid, pinned, width, height, seed);

        return new WorldMapBlueprint(
            Name: name,
            Width: width,
            Height: height,
            Seed: seed,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: [.. grid],
            RiverPath: mainRiver,
            TributaryRivers: tributaries);
    }

    private static void ApplyNeighborAntiRepetition(
        HexTileBlueprint[] grid,
        Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> pinned,
        int width,
        int height,
        int seed)
    {
        BiomeKind[] northPool = [BiomeKind.PineTaiga, BiomeKind.MixedForest, BiomeKind.BirchForest, BiomeKind.BasaltCliffs, BiomeKind.GeyserBasin];
        BiomeKind[] heartlandPool =
        [
            BiomeKind.OakForest, BiomeKind.BirchForest, BiomeKind.MixedForest, BiomeKind.WildflowerMeadow, BiomeKind.GoldenWheat,
            BiomeKind.LavenderMeadow, BiomeKind.SunflowerMeadow, BiomeKind.OrchardHillside, BiomeKind.CottonPlains,
            BiomeKind.CherryBlossomGrove, BiomeKind.CrimsonMapleGrove,
        ];
        BiomeKind[] southPool =
        [
            BiomeKind.AcaciaSavanna, BiomeKind.BambooGrove, BiomeKind.TropicalJungle,
            BiomeKind.OrchidRainforest, BiomeKind.FernJungle,
            BiomeKind.CottonPlains, BiomeKind.SunflowerMeadow, BiomeKind.DesertDunes,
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
                    or BiomeKind.ChalkCliffs or BiomeKind.MangroveDelta)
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

                BiomeKind[] pool = r < 6 ? northPool : (r <= 14 ? heartlandPool : southPool);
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
                        (ElevationTier elev, ResourceKind res, float hOff) = DefaultPropsForBiome(candidate, q, r, seed);
                        grid[idx] = tile with { Biome = candidate, Elevation = elev, Resource = res, HeightOffset = hOff };
                        break;
                    }
                }
            }
        }
    }

    private static (ElevationTier Elev, ResourceKind Res, float HeightOffset) DefaultPropsForBiome(
        BiomeKind biome,
        int q,
        int r,
        int seed)
    {
        int roll = HashToInt(q, r, seed ^ 0x62C3) % 100;
        return biome switch
        {
            BiomeKind.PineTaiga => (ElevationTier.L2Highland, ResourceKind.None, 0.64f),
            BiomeKind.MixedForest => (ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            BiomeKind.OrchidRainforest => (ElevationTier.L1Lowland, roll < 36 ? ResourceKind.Spices : ResourceKind.None, 0.34f),
            BiomeKind.FernJungle => (ElevationTier.L1Lowland, roll < 30 ? ResourceKind.Jade : ResourceKind.None, 0.32f),
            BiomeKind.BasaltCliffs => (ElevationTier.L2Highland, roll < 45 ? ResourceKind.Coal : ResourceKind.Silver, 0.88f),
            BiomeKind.GeyserBasin => (ElevationTier.L1Lowland, ResourceKind.None, 0.30f),
            BiomeKind.GoldenWheat => (ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f),
            BiomeKind.CottonPlains => (ElevationTier.L1Lowland, ResourceKind.Cotton, 0.24f),
            BiomeKind.SunflowerMeadow => (ElevationTier.L1Lowland, roll < 40 ? ResourceKind.Honey : ResourceKind.None, 0.26f),
            BiomeKind.OrchardHillside => (ElevationTier.L2Highland, roll < 45 ? ResourceKind.Honey : ResourceKind.Wine, 0.56f),
            BiomeKind.AcaciaSavanna => (ElevationTier.L1Lowland, roll < 28 ? ResourceKind.Spices : ResourceKind.None, 0.30f),
            BiomeKind.BambooGrove => (ElevationTier.L1Lowland, roll < 38 ? ResourceKind.Jade : ResourceKind.None, 0.34f),
            BiomeKind.DesertDunes => (ElevationTier.L1Lowland, roll < 22 ? ResourceKind.Oil : ResourceKind.None, 0.28f),
            _ => (ElevationTier.L1Lowland, ResourceKind.None, 0.32f),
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

        int roll = HashToInt(q, r, seed ^ 0x2F91) % 100;
        bool isOuterFrame = q == 0 || r == 0 || q == 23 || r == 23;
        if (isOuterFrame || (!hasRiver && landScore < 0.08f))
        {
            if (!isOuterFrame && landScore > -0.14f)
            {
                if (roll < 7)
                {
                    return (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f);
                }

                if (roll < 13)
                {
                    return (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f);
                }
            }

            return (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f);
        }

        float lat = r / 23.0f;
        float moisture = SampleFbm(q + 61, r + 37, seed ^ 0x4E85, 0.21f);
        float micro = SampleFbm(q + 19, r + 83, seed ^ 0x73D1, 0.38f);

        if (!hasRiver && landScore < 0.20f)
        {
            if (lat < 0.22f)
            {
                if (roll < 35)
                {
                    return (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, roll < 18 ? ResourceKind.Amber : ResourceKind.None, 0.56f);
                }

                return roll < 70
                    ? (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.48f)
                    : (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.FishShoal, 0.14f);
            }

            if (lat > 0.72f)
            {
                if (roll < 28)
                {
                    return (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f);
                }

                if (roll < 52)
                {
                    return (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f);
                }

                if (roll < 72)
                {
                    return (BiomeKind.MangroveDelta, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.12f);
                }
            }

            ResourceKind coastRes = roll < 24 ? ResourceKind.Crabs : (roll < 48 ? ResourceKind.FishShoal : (roll < 62 ? ResourceKind.Pearls : ResourceKind.None));
            return (BiomeKind.CoastalCove, ElevationTier.L1Lowland, coastRes, 0.10f);
        }

        if (lat < 0.26f)
        {
            if (lat < 0.15f)
            {
                return micro > 0.48f
                    ? (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.58f + (micro * 0.16f))
                    : (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.56f + (micro * 0.12f));
            }

            if (!hasRiver && r >= 4 && r <= 5 && landScore > 0.64f && micro > 0.66f)
            {
                return (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, roll < 30 ? ResourceKind.Silver : ResourceKind.Marble, 1.54f + (micro * 0.26f));
            }

            if (lat > 0.17f && roll < 14)
            {
                return (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.84f);
            }

            if (lat > 0.17f && roll < 26)
            {
                return (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.Gold, 0.88f);
            }

            if (lat > 0.17f && roll < 38)
            {
                return (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.Copper, 0.86f);
            }

            if (lat > 0.17f && roll < 50)
            {
                return (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, roll < 44 ? ResourceKind.Coal : ResourceKind.Silver, 0.86f);
            }

            if (lat > 0.17f && roll < 58)
            {
                return (BiomeKind.GeyserBasin, ElevationTier.L2Highland, ResourceKind.None, 0.42f);
            }

            return (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f + (micro * 0.12f));
        }

        if (lat <= 0.67f)
        {
            bool onMesaFlank = isExoplanet ? (q <= 6 && lat > 0.46f) : (q >= 17 && lat > 0.46f);
            if (onMesaFlank && moisture < 0.52f)
            {
                if (roll < 36)
                {
                    return (BiomeKind.RockyMesa, ElevationTier.L2Highland, roll < 20 ? ResourceKind.Copper : ResourceKind.None, 0.92f);
                }

                if (roll < 56)
                {
                    return (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Coal, 0.88f);
                }

                if (roll < 68)
                {
                    return (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Oil, 0.18f);
                }

                return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, roll > 84 ? ResourceKind.Oil : ResourceKind.None, 0.28f);
            }

            if (lat < 0.38f)
            {
                if (roll < 20)
                {
                    return (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.36f);
                }

                if (roll < 38)
                {
                    return (BiomeKind.CrimsonMapleGrove, ElevationTier.L2Highland, ResourceKind.None, 0.48f);
                }

                if (roll < 54)
                {
                    return (BiomeKind.OrchardHillside, ElevationTier.L2Highland, roll < 46 ? ResourceKind.Honey : ResourceKind.None, 0.54f);
                }

                if (roll < 74)
                {
                    return (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f);
                }

                if (roll < 88)
                {
                    return (BiomeKind.MixedForest, ElevationTier.L1Lowland, ResourceKind.None, 0.42f);
                }

                return (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f);
            }

            if (moisture > 0.66f)
            {
                if (lat > 0.52f && roll < 32)
                {
                    return (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f);
                }

                if (lat > 0.52f && roll < 52)
                {
                    return (BiomeKind.BambooGrove, ElevationTier.L1Lowland, roll < 42 ? ResourceKind.Jade : ResourceKind.None, 0.34f);
                }

                if (roll < 76)
                {
                    return (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f);
                }

                return (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.34f);
            }

            if (roll < 13)
            {
                return (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, roll < 6 ? ResourceKind.Honey : ResourceKind.None, 0.26f);
            }

            if (roll < 26)
            {
                return (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, roll < 19 ? ResourceKind.Honey : ResourceKind.None, 0.26f);
            }

            if (roll < 38)
            {
                return (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.Wine, 0.70f);
            }

            if (roll < 52)
            {
                return (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f);
            }

            if (roll < 66)
            {
                return (BiomeKind.CottonPlains, ElevationTier.L1Lowland, ResourceKind.Cotton, 0.24f);
            }

            if (roll < 78)
            {
                return (BiomeKind.OrchardHillside, ElevationTier.L2Highland, ResourceKind.None, 0.54f);
            }

            return (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.25f);
        }

        bool aridSide = isExoplanet ? (q >= 14) : (q >= 15);
        if (aridSide && moisture < 0.58f)
        {
            if (roll < 18)
            {
                return (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.Copper, 0.90f);
            }

            if (roll < 34)
            {
                return (BiomeKind.SaltFlats, ElevationTier.L1Lowland, roll < 26 ? ResourceKind.Oil : ResourceKind.None, 0.18f);
            }

            if (roll < 46)
            {
                return (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f);
            }

            return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, roll > 78 ? ResourceKind.Oil : ResourceKind.None, 0.28f);
        }

        if (roll < 28)
        {
            return (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, roll < 14 ? ResourceKind.Spices : ResourceKind.None, 0.30f);
        }

        if (roll < 46)
        {
            return (BiomeKind.BambooGrove, ElevationTier.L1Lowland, roll < 38 ? ResourceKind.Jade : ResourceKind.None, 0.34f);
        }

        if (roll < 64)
        {
            return (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, roll > 56 ? ResourceKind.Spices : ResourceKind.None, 0.34f);
        }

        if (roll < 80)
        {
            return (BiomeKind.FernJungle, ElevationTier.L1Lowland, roll > 72 ? ResourceKind.Jade : ResourceKind.None, 0.32f);
        }

        if (moisture > 0.42f || roll < 90)
        {
            return (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, roll > 84 ? ResourceKind.Spices : ResourceKind.None, 0.30f);
        }

        return (BiomeKind.CottonPlains, ElevationTier.L1Lowland, ResourceKind.Cotton, 0.24f);
    }
}
