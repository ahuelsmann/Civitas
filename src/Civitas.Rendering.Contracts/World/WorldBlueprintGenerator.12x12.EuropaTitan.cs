using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    /// <summary>
    /// Creates the canonical 12x12 (144-hex) landable Ice World Europa surface blueprint:
    /// gleaming pale-cyan fractured ice crust, reddish-brown tectonic lineae fault ridges,
    /// active turquoise cryogeysers, glacial trenches, ZERO Ocean water, ZERO Earth flora, ZERO human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase12x12Europa(IGraphicStyleProfile? profile = null)
    {
        const int width = 12;
        const int height = 12;
        const int seed = 12901;

        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? EuropaWegCProfile.Instance);
        var grid = new HexTileBlueprint[width * height];

        // Curated landmark clusters on Europa (12x12): cryogeyser ridge + reddish lineae fault + glacial trench
        var pinned = new Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset, string ArchId)>
        {
            [new(6, 6)] = (BiomeKind.GeyserBasin, ElevationTier.L1Lowland, ResourceKind.Diamonds, 0.08f, "europa_kristall_kryogeysir"),
            [new(5, 6)] = (BiomeKind.GeyserBasin, ElevationTier.L1Lowland, ResourceKind.Silver, 0.06f, "europa_kristall_kryogeysir"),
            [new(7, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L2Highland, ResourceKind.Diamonds, 0.34f, "europa_subglazial_eisdom"),
            [new(4, 5)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.Copper, 0.24f, "europa_roetliche_eis_verwerfung"),
            [new(5, 4)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.Salt, 0.22f, "europa_roetliche_eis_verwerfung"),
            [new(6, 4)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.None, 0.20f, "europa_roetliche_eis_verwerfung"),
            [new(8, 7)] = (BiomeKind.IceCavern, ElevationTier.L2Highland, ResourceKind.Diamonds, 0.28f, "europa_gletscher_graben"),
            [new(3, 8)] = (BiomeKind.GeyserBasin, ElevationTier.L1Lowland, ResourceKind.Silver, 0.06f, "europa_kristall_kryogeysir"),
            [new(9, 4)] = (BiomeKind.GeyserBasin, ElevationTier.L1Lowland, ResourceKind.None, 0.08f, "europa_kristall_kryogeysir"),
        };

        for (int r = 0; r < height; r++)
        {
            for (int q = 0; q < width; q++)
            {
                var coord = new HexCoord(q, r);
                float rotation = (HashToInt(q, r, seed ^ 0x4555) % 6) * 60f;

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
                        RotationDegrees: rotation,
                        ArchetypeId: pin.ArchId);
                    continue;
                }

                int h = HashToInt(q, r, seed);
                int h2 = HashToInt(q + 11, r - 5, seed ^ 0x3A19);
                if (r == 0 || r == 11 || q == 0 || q == 11)
                {
                    grid[(r * width) + q] = new HexTileBlueprint(
                        Coord: coord,
                        Biome: BiomeKind.SnowGlacier,
                        Elevation: ElevationTier.L1Lowland,
                        Resource: ResourceKind.None,
                        HasRiver: false,
                        HumanStructureCount: 0,
                        HeightOffset: 0.0f,
                        RotationDegrees: rotation,
                        ArchetypeId: "europa_eiskrusten_spaltenfeld");
                    continue;
                }

                int band = h % 100;
                (BiomeKind biome, ElevationTier elev, ResourceKind res, float hOff, string archId) = band switch
                {
                    < 46 => (BiomeKind.SnowGlacier, ElevationTier.L1Lowland, h2 % 16 == 0 ? ResourceKind.Silver : ResourceKind.None, 0.02f, "europa_eiskrusten_spaltenfeld"),
                    < 66 => (BiomeKind.CopperCrag, ElevationTier.L2Highland, h2 % 14 == 0 ? ResourceKind.Copper : ResourceKind.None, 0.14f, "europa_roetliche_eis_verwerfung"),
                    < 82 => (BiomeKind.GeyserBasin, ElevationTier.L1Lowland, h2 % 12 == 0 ? ResourceKind.Diamonds : ResourceKind.None, 0.05f, "europa_kristall_kryogeysir"),
                    < 92 => (BiomeKind.IceCavern, ElevationTier.L2Highland, ResourceKind.None, 0.18f, "europa_gletscher_graben"),
                    _ => (BiomeKind.AlpineMountain, ElevationTier.L2Highland, ResourceKind.Silver, 0.24f, "europa_subglazial_eisdom"),
                };

                grid[(r * width) + q] = new HexTileBlueprint(
                    Coord: coord,
                    Biome: biome,
                    Elevation: elev,
                    Resource: res,
                    HasRiver: false,
                    HumanStructureCount: 0,
                    HeightOffset: hOff,
                    RotationDegrees: rotation,
                    ArchetypeId: archId);
            }
        }

        return new WorldMapBlueprint(
            Name: "Europa — 12x12 Eismond (Weg C)",
            Width: width,
            Height: height,
            Seed: seed,
            ScaleMode: ScaleMode.MiniatureWorldPerHex,
            StyleProfile: style,
            Tiles: [.. grid],
            RiverPath: [],
            TributaryRivers: []);
    }

    /// <summary>
    /// Creates the canonical 12x12 (144-hex) landable Golden Titan surface blueprint:
    /// reuses the crisp 12x12 island/bay terrain geometry so oceans &amp; bays become glossy dark-amber
    /// liquid methane lakes (Kraken Mare / Ligeia Mare), framed by amber-lit water-ice crags,
    /// ochre hydrocarbon dunes, cryovolcano ridges, ZERO Earth flora, ZERO Earth weather, and ZERO human structures.
    /// </summary>
    public static WorldMapBlueprint CreateShowcase12x12Titan(IGraphicStyleProfile? profile = null)
    {
        const int seed = 12902;
        GraphicStyleProfileSnapshot style = GraphicStyleProfileSnapshot.FromProfile(profile ?? TitanWegCProfile.Instance);

        // Reuse the 12x12 terrain layout so land/water cells match terrain_wegC_12x12.glb & coast_sdf_12x12.png exactly!
        WorldMapBlueprint base12 = CreateShowcase12x12MiniatureWorlds(profile ?? TitanWegCProfile.Instance);
        var remapped = new List<HexTileBlueprint>(base12.Tiles.Count);

        foreach (HexTileBlueprint tile in base12.Tiles)
        {
            if (tile.Biome == BiomeKind.Ocean)
            {
                remapped.Add(tile with
                {
                    Resource = HashToInt(tile.Coord.Q, tile.Coord.R, seed ^ 0x5449) % 14 == 0 ? ResourceKind.Oil : ResourceKind.None,
                    HasRiver = false,
                    HumanStructureCount = 0,
                    ArchetypeId = "titan_goldener_methan_see",
                });
                continue;
            }

            int h = HashToInt(tile.Coord.Q, tile.Coord.R, seed);
            int h2 = HashToInt(tile.Coord.Q + 7, tile.Coord.R - 9, seed ^ 0x1F2D);
            bool isHigh = tile.Elevation is ElevationTier.L2Highland or ElevationTier.L3Alpine;
            bool isCoast = tile.Biome is BiomeKind.CoastalCove or BiomeKind.CoralLagoon or BiomeKind.CoralReefAtoll or BiomeKind.CrystalPond;

            (BiomeKind biome, ResourceKind res, string archId) = isHigh
                ? (h % 3 == 0
                    ? (BiomeKind.VolcanicCaldera, h2 % 8 == 0 ? ResourceKind.Diamonds : ResourceKind.Oil, "titan_kryovulkan_grat")
                    : (BiomeKind.RockyMesa, h2 % 10 == 0 ? ResourceKind.Amber : ResourceKind.None, "titan_wassereis_felsengebirge"))
                : (isCoast
                    ? (BiomeKind.CoastalCove, h2 % 9 == 0 ? ResourceKind.Amber : ResourceKind.None, "titan_bernstein_kueste")
                    : (h % 100 < 58
                        ? (BiomeKind.DesertDunes, h2 % 12 == 0 ? ResourceKind.Oil : ResourceKind.None, "titan_orange_nebel_duene")
                        : (BiomeKind.CrystalPond, h2 % 11 == 0 ? ResourceKind.Amber : ResourceKind.None, "titan_goldener_methan_see")));

            remapped.Add(tile with
            {
                Biome = biome,
                Resource = res,
                HasRiver = false,
                HumanStructureCount = 0,
                ArchetypeId = archId,
            });
        }

        return base12 with
        {
            Name = "Titan — 12x12 Goldener Saturnmond (Weg C)",
            Seed = seed,
            StyleProfile = style,
            Tiles = remapped,
            RiverPath = [],
            TributaryRivers = [],
        };
    }
}
