using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    /// <summary>
    /// Ancient dry Martian riverbed tracing through Valles Marineris canyon floor (zero liquid water).
    /// </summary>
    private static readonly HexCoord[] Showcase24x24MarsDryChannel =
    [
        new(8, 12), new(9, 12), new(10, 12), new(11, 12),
        new(12, 13), new(13, 13), new(14, 13), new(15, 13),
        new(16, 12), new(17, 12), new(18, 12),
    ];

    private static readonly HexCoord[] Showcase24x24MarsNorthDryTributary =
    [
        new(12, 8), new(12, 9), new(13, 10), new(13, 11), new(13, 12),
    ];

    private static readonly HexCoord[] Showcase24x24MarsSouthDryTributary = [];

    /// <summary>
    /// Creates the canonical 24x24 (576-hex) Mars "Living Miniature Worlds" surface blueprint featuring
    /// Olympus Mons &amp; Tharsis shield volcanoes, Valles Marineris grand rift canyon, northern &amp; southern
    /// CO2/water polar ice caps, impact crater rings, rust-dune erg basins, ancient dry riverbeds,
    /// basalt lava plains, iron-oxide badlands, subsurface ice pockets, Martian mineral deposits,
    /// ZERO ocean water, and ZERO human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase24x24Mars(IGraphicStyleProfile? profile = null)
    {
        const int width = 24;
        const int height = 24;
        const int seed = 12104;

        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? MarsWegCProfile.Instance);

        var dryChannelSet = new HashSet<HexCoord>(Showcase24x24MarsDryChannel);
        dryChannelSet.UnionWith(Showcase24x24MarsNorthDryTributary);
        dryChannelSet.UnionWith(Showcase24x24MarsSouthDryTributary);

        Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> pinned =
            CreateMars24x24Landmarks();

        var grid = new HexTileBlueprint[width * height];
        for (int r = 0; r < height; r++)
        {
            for (int q = 0; q < width; q++)
            {
                var coord = new HexCoord(q, r);
                bool hasDryChannel = dryChannelSet.Contains(coord);
                float rotation = (HashToInt(q, r, seed ^ 0x4D41) % 6) * 60f;

                if (pinned.TryGetValue(coord, out var pin))
                {
                    grid[(r * width) + q] = new HexTileBlueprint(
                        Coord: coord,
                        Biome: pin.Biome,
                        Elevation: pin.Elev,
                        Resource: pin.Res,
                        HasRiver: hasDryChannel,
                        HumanStructureCount: 0,
                        HeightOffset: pin.HeightOffset,
                        RotationDegrees: rotation);
                    continue;
                }

                (BiomeKind biome, ElevationTier elev, ResourceKind res, float hOff) =
                    EvaluateMars24x24Cell(q, r, seed, hasDryChannel);

                grid[(r * width) + q] = new HexTileBlueprint(
                    Coord: coord,
                    Biome: biome,
                    Elevation: elev,
                    Resource: res,
                    HasRiver: hasDryChannel,
                    HumanStructureCount: 0,
                    HeightOffset: hOff,
                    RotationDegrees: rotation);
            }
        }

        return new WorldMapBlueprint(
            Name: "Mars — 24x24 Roter Planet (Weg C)",
            Width: width,
            Height: height,
            Seed: seed,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: [.. grid],
            RiverPath: Showcase24x24MarsDryChannel,
            TributaryRivers: [Showcase24x24MarsNorthDryTributary, Showcase24x24MarsSouthDryTributary]);
    }

    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateMars24x24Landmarks()
    {
        var map = new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>();

        // 1. ONLY ONE monumental Olympus Mons shield volcano on the north-west Tharsis highland!
        map[new(6, 6)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Diamonds, 1.05f);
        map[new(5, 6)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.CopperIron, 0.34f);
        map[new(7, 6)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.30f);
        map[new(6, 5)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.28f);

        // 2. ONE clean carved Valles Marineris grand rift valley with sparse angular rim outcrops
        for (int q = 9; q <= 17; q++)
        {
            int floorR = q >= 12 && q <= 15 ? 13 : 12;
            map[new(q, floorR)] = (BiomeKind.GeyserBasin, ElevationTier.L1Lowland,
                q == 13 ? ResourceKind.CopperIron : ResourceKind.None, -0.38f);
        }
        // Only 5 clean spaced-out canyon rim outcrops along Valles Marineris (zero sombrero clutter!)
        (int Q, int R, ResourceKind Res)[] canyonRimOutcrops =
        [
            (10, 11, ResourceKind.None),
            (13, 12, ResourceKind.Gold),
            (16, 11, ResourceKind.None),
            (11, 13, ResourceKind.None),
            (15, 14, ResourceKind.Copper),
        ];
        foreach ((int rq, int rr, ResourceKind rres) in canyonRimOutcrops)
        {
            map[new(rq, rr)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, rres, 0.36f);
        }

        // 3. ONLY 5 subtle weathered impact craters scattered far apart across the vast ochre plains
        (int Q, int R, ResourceKind Res)[] craters =
        [
            (16, 7, ResourceKind.CopperIron),
            (10, 17, ResourceKind.Diamonds),
            (5, 15, ResourceKind.Silver),
            (19, 15, ResourceKind.Gold),
            (15, 19, ResourceKind.Copper),
        ];
        foreach ((int cq, int cr, ResourceKind cres) in craters)
        {
            map[new(cq, cr)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, cres, 0.16f);
        }

        // 4. Sparse polar margin frost crystals (4 subtle pockets near polar ice cap)
        (int Q, int R)[] icePockets =
        [
            (9, 2), (16, 2),
            (8, 21), (15, 21),
        ];
        foreach ((int iq, int ir) in icePockets)
        {
            map[new(iq, ir)] = (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.18f);
        }

        // 5. Organic Curved Northern Polar CO2 Frost Cap (central northern arc — zero straight ruler border!)
        for (int q = 5; q <= 18; q++)
        {
            map[new(q, 1)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.16f);
            if (q >= 7 && q <= 16)
            {
                map[new(q, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L1Lowland, ResourceKind.None, 0.10f);
            }
        }

        return map;
    }

    private static (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset) EvaluateMars24x24Cell(
        int q, int r, int seed, bool hasDryChannel)
    {
        int h = HashToInt(q, r, seed);
        int h2 = HashToInt(q + 17, r - 9, seed ^ 0x3C71);

        // Outer perimeter ring: pure open rust desert so terrain melts invisibly into the endless horizon!
        if (r == 0 || r == 23 || q == 0 || q == 23)
        {
            return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.0f);
        }

        // Ancient dry riverbed channel
        if (hasDryChannel)
        {
            return (BiomeKind.GeyserBasin, ElevationTier.L1Lowland, ResourceKind.None, -0.20f);
        }

        // "Weniger ist mehr": 78% open sweeping rust-ochre plains & dust basins for majestic Martian scale!
        int band = h % 100;
        if (band < 58)
        {
            // Sweeping wind-rippled Rust-Dune Erg Plains
            return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, (h2 % 5) * 0.015f);
        }
        if (band < 78)
        {
            // Smooth Ochre Regolith Dust Basins (Hellas / Acidalia style vast flats)
            return (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.None, 0.02f);
        }
        if (band < 90)
        {
            // Subtle Iron-Oxide Regolith Ridges
            ResourceKind res = (h2 % 16) switch
            {
                0 => ResourceKind.Gold,
                1 => ResourceKind.Silver,
                2 => ResourceKind.Copper,
                _ => ResourceKind.None,
            };
            return (BiomeKind.GoldHill, ElevationTier.L1Lowland, res, 0.10f);
        }

        // Sparse Dark Basalt Lava Plains (zero random crater/butte spam!)
        return (BiomeKind.BasaltCliffs, ElevationTier.L2Highland,
            h2 % 12 == 0 ? ResourceKind.CopperIron : ResourceKind.None, 0.12f);
    }
}
