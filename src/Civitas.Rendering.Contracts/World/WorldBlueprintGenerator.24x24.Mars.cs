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
        new(7, 11), new(8, 11), new(9, 12), new(10, 12), new(11, 12),
        new(12, 13), new(13, 13), new(14, 13), new(15, 13), new(16, 12),
        new(17, 12), new(18, 12), new(19, 11),
    ];

    private static readonly HexCoord[] Showcase24x24MarsNorthDryTributary =
    [
        new(12, 5), new(12, 6), new(12, 7), new(13, 8), new(13, 9),
        new(13, 10), new(13, 11), new(13, 12),
    ];

    private static readonly HexCoord[] Showcase24x24MarsSouthDryTributary =
    [
        new(15, 18), new(15, 17), new(14, 16), new(14, 15), new(14, 14),
    ];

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

        // 1. Olympus Mons — colossal terraced shield volcano massif (north-west hero landmark!)
        map[new(6, 6)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Diamonds, 0.95f);
        map[new(5, 6)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.CopperIron, 0.65f);
        map[new(7, 6)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Silver, 0.62f);
        map[new(6, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 0.58f);
        map[new(6, 7)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Copper, 0.42f);
        map[new(5, 7)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.36f);

        // 2. Tharsis Shield Volcanoes Chain (Ascraeus, Pavonis, Arsia Mons)
        map[new(10, 7)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Gold, 0.80f);
        map[new(9, 8)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.CopperIron, 0.52f);
        map[new(8, 9)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Diamonds, 0.72f);
        map[new(7, 10)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Copper, 0.34f);

        // 3. Elysium Mons (eastern volcanic shield dome)
        map[new(18, 7)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Silver, 0.74f);
        map[new(17, 7)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.38f);
        map[new(18, 8)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.CopperIron, 0.48f);

        // 4. Valles Marineris Grand Rift Canyon (sunken central floor + dramatic terracotta canyon walls!)
        for (int q = 8; q <= 18; q++)
        {
            int floorR = q >= 12 && q <= 15 ? 13 : 12;
            map[new(q, floorR)] = (BiomeKind.GeyserBasin, ElevationTier.L1Lowland,
                q % 4 == 0 ? ResourceKind.CopperIron : ResourceKind.None, -0.35f);
            // Northern canyon rim wall
            map[new(q, floorR - 1)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland,
                q % 5 == 0 ? ResourceKind.Gold : ResourceKind.None, 0.46f);
            // Southern canyon rim wall
            map[new(q, floorR + 1)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland,
                q % 3 == 0 ? ResourceKind.Copper : ResourceKind.None, 0.42f);
        }

        // 5. Iconic Impact Crater Rings (Jezero, Gale, Hellas, Argyre)
        (int Q, int R, ResourceKind Res)[] craters =
        [
            (15, 7, ResourceKind.CopperIron),
            (11, 16, ResourceKind.Diamonds),
            (6, 15, ResourceKind.Silver),
            (19, 15, ResourceKind.Gold),
            (16, 18, ResourceKind.Copper),
            (4, 10, ResourceKind.CopperIron),
            (20, 10, ResourceKind.Silver),
            (13, 18, ResourceKind.Gold),
            (8, 18, ResourceKind.Copper),
        ];
        foreach ((int cq, int cr, ResourceKind cres) in craters)
        {
            map[new(cq, cr)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, cres, 0.24f);
        }

        // 6. Subsurface Ice Pockets & Frost Canyons near polar margins
        (int Q, int R)[] icePockets =
        [
            (8, 3), (14, 3), (19, 3), (4, 3),
            (7, 20), (13, 20), (18, 20),
        ];
        foreach ((int iq, int ir) in icePockets)
        {
            map[new(iq, ir)] = (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.28f);
        }

        // 7. Northern & Southern Polar CO2/Water Ice Caps
        for (int q = 0; q < 24; q++)
        {
            map[new(q, 0)] = (BiomeKind.SnowGlacier, ElevationTier.L3Alpine, ResourceKind.None, 0.35f);
            map[new(q, 1)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland,
                q % 6 == 2 ? ResourceKind.Marble : ResourceKind.None, 0.24f);
            map[new(q, 23)] = (BiomeKind.SnowGlacier, ElevationTier.L3Alpine, ResourceKind.None, 0.34f);
            map[new(q, 22)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland,
                q % 7 == 3 ? ResourceKind.Marble : ResourceKind.None, 0.22f);
        }

        return map;
    }

    private static (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset) EvaluateMars24x24Cell(
        int q, int r, int seed, bool hasDryChannel)
    {
        int h = HashToInt(q, r, seed);
        int h2 = HashToInt(q + 17, r - 9, seed ^ 0x3C71);

        // Polar margin transition (row 2 & row 21): frosty polar dunes & glacier tongues
        if (r == 2 || r == 21)
        {
            if (h % 10 < 5)
            {
                return (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.16f);
            }
            if (h % 10 < 7)
            {
                return (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland,
                    h2 % 4 == 0 ? ResourceKind.Marble : ResourceKind.None, 0.14f);
            }
            return (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.12f);
        }

        // Ancient dry riverbed channel
        if (hasDryChannel)
        {
            return (BiomeKind.GeyserBasin, ElevationTier.L1Lowland,
                h2 % 5 == 0 ? ResourceKind.CopperIron : ResourceKind.None, -0.18f);
        }

        // Mid-latitude Martian terrain variety: rust-dune ergs, terraced mesas, impact craters, basalt plains, iron-oxide badlands
        int band = h % 100;
        if (band < 34)
        {
            // Sweeping Rust-Dune Erg Basins
            return (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, (h2 % 7) * 0.02f);
        }
        if (band < 54)
        {
            // Stratified Terracotta Canyon Mesas & Buttes
            return (BiomeKind.RockyMesa, ElevationTier.L2Highland,
                h2 % 7 == 0 ? ResourceKind.Copper : ResourceKind.None, 0.24f + (h2 % 5) * 0.03f);
        }
        if (band < 70)
        {
            // Dark Basalt Lava Plains
            return (BiomeKind.BasaltCliffs, ElevationTier.L2Highland,
                h2 % 6 == 0 ? ResourceKind.CopperIron : ResourceKind.None, 0.18f + (h2 % 4) * 0.03f);
        }
        if (band < 82)
        {
            // Impact Crater Rings
            return (BiomeKind.CopperCrag, ElevationTier.L2Highland,
                h2 % 4 == 0 ? ResourceKind.CopperIron : (h2 % 9 == 0 ? ResourceKind.Silver : ResourceKind.None),
                0.15f);
        }
        if (band < 92)
        {
            // Iron-Oxide Badlands & Mineral Ridges
            ResourceKind res = (h2 % 10) switch
            {
                0 => ResourceKind.Gold,
                1 => ResourceKind.Silver,
                2 => ResourceKind.Diamonds,
                3 => ResourceKind.Copper,
                _ => ResourceKind.None,
            };
            return (BiomeKind.GoldHill, ElevationTier.L2Highland, res, 0.20f);
        }

        // Smooth Ochre Dust Basins (Hellas / Acidalia style regolith flats)
        return (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.None, 0.04f);
    }
}
