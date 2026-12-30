using Civitas.Rendering.Contracts.Catalog;
using Civitas.Rendering.Contracts.Hex;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateEarth32x32Landmarks()
    {
        return new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>
        {
            // Northern Fjord Coast, Chalk Cliffs, Ice Caverns & Glacial Buffer (r=2..3)
            [new(8, 2)] = (BiomeKind.FjordCliff, ElevationTier.L2Highland, ResourceKind.Amber, 0.68f),
            [new(9, 2)] = (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.Amber, 0.58f),
            [new(10, 2)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.12f),
            [new(11, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.56f),
            [new(12, 2)] = (BiomeKind.IceCavern, ElevationTier.L2Highland, ResourceKind.Silver, 0.68f),
            [new(13, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.60f),
            [new(14, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.62f),
            [new(15, 2)] = (BiomeKind.FjordCliff, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(20, 2)] = (BiomeKind.FjordCliff, ElevationTier.L2Highland, ResourceKind.Amber, 0.64f),
            [new(21, 2)] = (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.None, 0.58f),
            [new(22, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.54f),

            [new(9, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(10, 3)] = (BiomeKind.IceCavern, ElevationTier.L2Highland, ResourceKind.None, 0.70f),
            [new(11, 3)] = (BiomeKind.ThermalSprings, ElevationTier.L2Highland, ResourceKind.None, 0.44f),
            [new(12, 3)] = (BiomeKind.EdelweissMeadow, ElevationTier.L2Highland, ResourceKind.Honey, 0.76f),
            [new(13, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.74f),
            [new(14, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.68f),
            [new(15, 3)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.48f),
            [new(16, 3)] = (BiomeKind.EdelweissMeadow, ElevationTier.L2Highland, ResourceKind.None, 0.78f),
            [new(20, 3)] = (BiomeKind.ThermalSprings, ElevationTier.L2Highland, ResourceKind.None, 0.46f),
            [new(21, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),

            // Contiguous Inland Alpine Mountain Ranges, Crater Lakes & Cedar Highlands (r=4..6)
            [new(8, 4)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.50f),
            [new(9, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.76f),
            [new(10, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Silver, 1.92f),
            [new(11, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.74f),
            [new(10, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Diamonds, 1.66f),
            [new(11, 5)] = (BiomeKind.EdelweissMeadow, ElevationTier.L2Highland, ResourceKind.Honey, 0.78f),
            [new(9, 5)] = (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.88f),
            [new(8, 5)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.Gold, 0.90f),
            [new(12, 5)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Coal, 0.86f),

            [new(15, 4)] = (BiomeKind.CraterLake, ElevationTier.L2Highland, ResourceKind.None, 0.52f),
            [new(16, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.95f),
            [new(17, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Copper, 1.84f),
            [new(18, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.70f),
            [new(17, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Silver, 1.68f),
            [new(18, 5)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.Copper, 0.90f),
            [new(19, 5)] = (BiomeKind.CedarHighland, ElevationTier.L2Highland, ResourceKind.Coffee, 0.72f),
            [new(20, 4)] = (BiomeKind.CraterLake, ElevationTier.L2Highland, ResourceKind.None, 0.50f),
            [new(21, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(22, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Obsidian, 1.78f),
            [new(23, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Coal, 1.64f),
            [new(24, 5)] = (BiomeKind.GeyserBasin, ElevationTier.L2Highland, ResourceKind.None, 0.46f),

            // Grand Heartland Showcase Cluster (all new #126 resources + landscapes framed cleanly!)
            [new(11, 9)] = (BiomeKind.CedarHighland, ElevationTier.L2Highland, ResourceKind.Coffee, 0.70f),
            [new(12, 9)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.Silk, 0.38f),
            [new(13, 9)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            [new(14, 9)] = (BiomeKind.TerracedHills, ElevationTier.L2Highland, ResourceKind.Tea, 0.68f),
            [new(15, 9)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(16, 9)] = (BiomeKind.HeatherMoor, ElevationTier.L1Lowland, ResourceKind.Honey, 0.30f),
            [new(17, 9)] = (BiomeKind.EdelweissMeadow, ElevationTier.L2Highland, ResourceKind.None, 0.72f),
            [new(18, 9)] = (BiomeKind.MixedForest, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),

            [new(11, 10)] = (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.Truffles, 0.38f),
            [new(12, 10)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.Honey, 0.28f),
            [new(13, 10)] = (BiomeKind.TerracedHills, ElevationTier.L2Highland, ResourceKind.Tea, 0.66f),
            [new(14, 10)] = (BiomeKind.WildflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f),
            [new(15, 10)] = (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, ResourceKind.Honey, 0.26f),
            [new(16, 10)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.Wine, 0.74f),
            [new(17, 10)] = (BiomeKind.ThermalSprings, ElevationTier.L1Lowland, ResourceKind.None, 0.32f),
            [new(18, 10)] = (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f),

            [new(11, 11)] = (BiomeKind.HeatherMoor, ElevationTier.L1Lowland, ResourceKind.None, 0.28f),
            [new(12, 11)] = (BiomeKind.OrchardHillside, ElevationTier.L2Highland, ResourceKind.Honey, 0.56f),
            [new(13, 11)] = (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f),
            [new(14, 11)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(15, 11)] = (BiomeKind.CottonPlains, ElevationTier.L1Lowland, ResourceKind.Cotton, 0.24f),
            [new(16, 11)] = (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.Truffles, 0.36f),
            [new(17, 11)] = (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Salt, 0.18f),
            [new(18, 11)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Obsidian, 0.88f),

            [new(12, 12)] = (BiomeKind.MistyMoor, ElevationTier.L1Lowland, ResourceKind.Truffles, 0.16f),
            [new(13, 12)] = (BiomeKind.CypressSwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(15, 12)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.Silk, 0.38f),
            [new(16, 12)] = (BiomeKind.CedarHighland, ElevationTier.L2Highland, ResourceKind.Coffee, 0.68f),
            [new(17, 12)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(18, 12)] = (BiomeKind.BambooGrove, ElevationTier.L1Lowland, ResourceKind.Jade, 0.34f),

            // Sheltered Western Inland Sea Rim (open turquoise bay at q=4..6, r=12..15)
            [new(5, 13)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f),
            [new(5, 14)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),
            [new(6, 13)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.None, 0.00f),
            [new(6, 14)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f),
            [new(7, 14)] = (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(7, 13)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),

            // Eastern Rain-Shadow Red Canyons, Salt Flats, Volcanic Caldera & Obsidian
            [new(24, 13)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.Copper, 0.94f),
            [new(25, 13)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.Gold, 0.92f),
            [new(24, 14)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.Copper, 0.96f),
            [new(25, 15)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Obsidian, 1.52f),
            [new(24, 15)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Obsidian, 0.92f),
            [new(23, 16)] = (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Salt, 0.18f),
            [new(22, 16)] = (BiomeKind.GeyserBasin, ElevationTier.L1Lowland, ResourceKind.None, 0.30f),
            [new(23, 17)] = (BiomeKind.ThermalSprings, ElevationTier.L1Lowland, ResourceKind.None, 0.30f),
            [new(24, 17)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(25, 17)] = (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.Oil, 0.28f),
            [new(24, 18)] = (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Salt, 0.18f),

            // Southern Savanna, Rainforest, Cocoa, Ivory, Cypress Swamp & Tropical Lagoons
            [new(12, 19)] = (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, ResourceKind.Ivory, 0.32f),
            [new(13, 19)] = (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, ResourceKind.Spices, 0.30f),
            [new(14, 19)] = (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, ResourceKind.Cocoa, 0.34f),
            [new(15, 19)] = (BiomeKind.BambooGrove, ElevationTier.L1Lowland, ResourceKind.Jade, 0.34f),
            [new(16, 19)] = (BiomeKind.FernJungle, ElevationTier.L1Lowland, ResourceKind.Coffee, 0.32f),
            [new(17, 19)] = (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.Cocoa, 0.32f),
            [new(13, 21)] = (BiomeKind.CypressSwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(14, 22)] = (BiomeKind.MangroveDelta, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.12f),
            [new(15, 23)] = (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(16, 23)] = (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(13, 24)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.CoralFish, 0.08f),
            [new(14, 25)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),

            // Southern Tropical Archipelago (r=27..29)
            [new(9, 27)] = (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(10, 27)] = (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.Cocoa, 0.28f),
            [new(10, 28)] = (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.08f),
            [new(16, 28)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(17, 28)] = (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, ResourceKind.Spices, 0.30f),
            [new(18, 28)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),

            // Outer Island #1 — NW Fjord & Chalk Island
            [new(3, 4)] = (BiomeKind.FjordCliff, ElevationTier.L2Highland, ResourceKind.Amber, 0.66f),
            [new(4, 4)] = (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.Amber, 0.58f),
            [new(3, 5)] = (BiomeKind.HeatherMoor, ElevationTier.L1Lowland, ResourceKind.Honey, 0.30f),
            [new(4, 5)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),

            // Outer Island #2 — SE Volcanic & Coral Island
            [new(27, 25)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Diamonds, 1.44f),
            [new(28, 25)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Obsidian, 0.84f),
            [new(27, 26)] = (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(28, 26)] = (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(26, 26)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),

            // Open-Water Marine Resources (FishShoal & Tuna right off the coasts!)
            [new(11, 26)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f),
            [new(15, 27)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),
            [new(20, 27)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f),
            [new(2, 14)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),
            [new(29, 12)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),
            [new(18, 2)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f),
        };
    }

    private static void ApplyLandscapeArchetypes32x32(
        HexTileBlueprint[] grid,
        int width,
        int height,
        int seed)
    {
        var signatureArchetypes = new Dictionary<HexCoord, string>
        {
            [new(10, 4)] = "dolomiten_kalkturm",
            [new(17, 9)] = "enzian_hochwiese",
            [new(14, 3)] = "goldener_laerchen_hang",
            [new(19, 5)] = "mammutbaum_riesenhain",
            [new(18, 10)] = "silberbirken_wiese",
            [new(12, 11)] = "apfelblueten_talhain",
            [new(14, 10)] = "roter_klatschmohn_hang",
            [new(12, 10)] = "krokus_schneeschmelz_wiese",
            [new(12, 19)] = "baobab_savanne",
            [new(14, 19)] = "nebel_wolkenwald",
            [new(17, 10)] = "tuerkiser_kalksinter_fluss",
            [new(14, 11)] = "smaragdgruene_cenote",
            [new(26, 26)] = "schwarzer_vulkan_strand",
            [new(20, 2)] = "bernstein_spuelsaum_strand",
            [new(9, 5)] = "quarzader_felswand",
            [new(10, 3)] = "amethyst_fels_hoehle",
            [new(8, 5)] = "flussgold_sandbank",
            [new(15, 10)] = "honig_wildbienen_wiese",
            [new(17, 19)] = "zimt_rinden_hain",
            [new(18, 12)] = "jade_bambus_schlucht",
            [new(16, 12)] = "kaffee_nebel_terrasse",
            [new(18, 11)] = "obsidian_glas_grat",
            [new(12, 9)] = "magnolien_fruehlingshain",
            [new(13, 9)] = "scharlach_ahorn_tal",
            [new(14, 9)] = "oliven_terrasse",
            [new(16, 10)] = "zypressen_huegelkamm",
            [new(13, 11)] = "raps_gold_ebene",
            [new(15, 11)] = "flachs_blau_ebene",
            [new(16, 11)] = "moos_farn_urwald",
            [new(12, 12)] = "torfmoos_hochmoor",
            [new(15, 9)] = "lotus_seerosenteich",
            [new(24, 13)] = "roter_sandstein_bogen",
            [new(23, 16)] = "salz_spiegel_pfanne",
            [new(24, 17)] = "dattel_quellen_oase",
            [new(16, 23)] = "perlen_atoll_saum",
            [new(15, 23)] = "palmen_lagunen_bucht",
        };

        for (int r = 0; r < height; r++)
        {
            for (int q = 0; q < width; q++)
            {
                int idx = (r * width) + q;
                HexTileBlueprint tile = grid[idx];
                if (tile.Biome == BiomeKind.Ocean)
                {
                    continue;
                }

                if (signatureArchetypes.TryGetValue(tile.Coord, out string? sigId) &&
                    LandscapeArchetypeCatalog.ById.ContainsKey(sigId))
                {
                    grid[idx] = tile with { ArchetypeId = sigId };
                    continue;
                }

                IReadOnlyList<LandscapeArchetypeDefinition> variants =
                    LandscapeArchetypeCatalog.GetCustomArchetypesForBiome(tile.Biome);
                if (variants.Count == 0)
                {
                    continue;
                }

                // Deterministically enrich ~36% of non-signature land tiles with evocative custom catalog archetypes
                int roll = HashToInt(q, r, seed ^ 0x128C) % 100;
                if (roll < 36)
                {
                    int pick = HashToInt(q, r, seed ^ 0x51A7) % variants.Count;
                    grid[idx] = tile with { ArchetypeId = variants[pick].Id };
                }
            }
        }
    }
}
