using Civitas.Rendering.Contracts.Hex;

namespace Civitas.Rendering.Contracts.World;

public static partial class WorldBlueprintGenerator
{
    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateEarth24x24Landmarks()
    {
        return new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>
        {
            // Northern Fjord Coast, Chalk Cliffs & Snowy Foothill Buffer (r=2..3)
            [new(7, 2)] = (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.Amber, 0.58f),
            [new(8, 2)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.14f),
            [new(9, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.52f),
            [new(10, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.58f),
            [new(11, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.62f),
            [new(12, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.56f),
            [new(13, 2)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.54f),
            [new(14, 2)] = (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.Amber, 0.56f),

            [new(6, 3)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.FishShoal, 0.14f),
            [new(7, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),
            [new(8, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.72f),
            [new(9, 3)] = (BiomeKind.GeyserBasin, ElevationTier.L2Highland, ResourceKind.None, 0.44f),
            [new(10, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.68f),
            [new(11, 3)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.48f),
            [new(12, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.76f),
            [new(13, 3)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Silver, 0.82f),
            [new(14, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(15, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.58f),
            [new(16, 3)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Amber, 0.14f),

            // Contiguous Inland Alpine Mountain Ranges (2-3 interlocking ridge chains, 2 hexes inland!)
            [new(7, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.72f),
            [new(8, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.72f),
            [new(9, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Silver, 1.88f),
            [new(9, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.66f),
            [new(8, 5)] = (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.88f),
            [new(7, 5)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.Gold, 0.90f),
            [new(10, 5)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Coal, 0.84f),

            [new(12, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.92f),
            [new(13, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Copper, 1.82f),
            [new(14, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.68f),
            [new(13, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Diamonds, 1.62f),
            [new(14, 5)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.Copper, 0.90f),
            [new(15, 4)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.50f),
            [new(16, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),

            [new(5, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),
            [new(6, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(5, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Silver, 1.58f),
            [new(6, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Coal, 1.64f),
            [new(17, 5)] = (BiomeKind.GeyserBasin, ElevationTier.L2Highland, ResourceKind.None, 0.48f),

            // Heartland Showcase Cluster (Mixed Forest, Conifer/Deciduous contrast, Lavender, Sunflower, Orchard, Cotton, Vineyard, Wheat, Cherry, Maple)
            [new(8, 7)] = (BiomeKind.MixedForest, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            [new(9, 7)] = (BiomeKind.OakForest, ElevationTier.L1Lowland, ResourceKind.None, 0.40f),
            [new(10, 7)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.38f),
            [new(11, 7)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            [new(12, 7)] = (BiomeKind.MixedForest, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            [new(7, 8)] = (BiomeKind.BirchForest, ElevationTier.L1Lowland, ResourceKind.None, 0.38f),
            [new(9, 8)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.Honey, 0.28f),
            [new(10, 8)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(11, 8)] = (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, ResourceKind.Honey, 0.26f),
            [new(12, 8)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.Wine, 0.74f),
            [new(8, 9)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.Wine, 0.72f),
            [new(9, 9)] = (BiomeKind.OrchardHillside, ElevationTier.L2Highland, ResourceKind.Honey, 0.56f),
            [new(10, 9)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f),
            [new(11, 9)] = (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f),
            [new(12, 9)] = (BiomeKind.CottonPlains, ElevationTier.L1Lowland, ResourceKind.Cotton, 0.24f),
            [new(13, 9)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L2Highland, ResourceKind.None, 0.52f),
            [new(8, 10)] = (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f),
            [new(12, 10)] = (BiomeKind.OrchardHillside, ElevationTier.L2Highland, ResourceKind.None, 0.54f),
            [new(6, 10)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(10, 12)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(15, 11)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(14, 13)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(13, 14)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(15, 14)] = (BiomeKind.BambooGrove, ElevationTier.L1Lowland, ResourceKind.Jade, 0.34f),

            // Southern Savanna, Cotton, Bamboo, Volcano, Geyser, Salt Flats, Mangrove & Coral Reef Atoll Showcase
            [new(18, 12)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.Copper, 0.96f),
            [new(19, 13)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Diamonds, 1.48f),
            [new(18, 14)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Coal, 0.94f),
            [new(17, 15)] = (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Oil, 0.18f),
            [new(16, 15)] = (BiomeKind.GeyserBasin, ElevationTier.L1Lowland, ResourceKind.None, 0.30f),
            [new(14, 15)] = (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, ResourceKind.Spices, 0.32f),
            [new(13, 16)] = (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, ResourceKind.Gold, 0.32f),
            [new(14, 16)] = (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.None, 0.28f),
            [new(12, 16)] = (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, ResourceKind.Spices, 0.34f),
            [new(11, 16)] = (BiomeKind.BambooGrove, ElevationTier.L1Lowland, ResourceKind.Jade, 0.34f),
            [new(10, 16)] = (BiomeKind.FernJungle, ElevationTier.L1Lowland, ResourceKind.None, 0.32f),
            [new(9, 16)] = (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, ResourceKind.Spices, 0.30f),
            [new(13, 17)] = (BiomeKind.FernJungle, ElevationTier.L1Lowland, ResourceKind.Jade, 0.32f),
            [new(11, 17)] = (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, ResourceKind.Spices, 0.34f),
            [new(17, 16)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(18, 16)] = (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.Oil, 0.28f),
            [new(19, 17)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(16, 17)] = (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Oil, 0.18f),
            [new(16, 18)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(8, 17)] = (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.Spices, 0.32f),
            [new(10, 18)] = (BiomeKind.MangroveDelta, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.12f),
            [new(9, 18)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(11, 19)] = (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(14, 19)] = (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.08f),
            [new(12, 18)] = (BiomeKind.MangroveDelta, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.12f),
            [new(10, 20)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.FishShoal, 0.10f),
            [new(6, 19)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),
            [new(15, 19)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.10f),

            // Open-Water Marine Resources (FishShoal & Tuna right off the coasts!)
            [new(8, 20)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f),
            [new(13, 20)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),
            [new(16, 20)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),
            [new(3, 12)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f),
            [new(2, 14)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),
            [new(21, 9)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),

            // Charming Outer Islands
            [new(2, 4)] = (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.Amber, 0.60f),
            [new(3, 5)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.FishShoal, 0.10f),
            [new(3, 19)] = (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.Spices, 0.28f),
            [new(4, 20)] = (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(20, 20)] = (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.Oil, 0.28f),
            [new(19, 21)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),

            // Civitas #126 — 12 Expanded Landscape Archetypes represented on 24x24 Earth as well
            [new(6, 2)] = (BiomeKind.FjordCliff, ElevationTier.L2Highland, ResourceKind.Amber, 0.66f),
            [new(15, 2)] = (BiomeKind.IceCavern, ElevationTier.L2Highland, ResourceKind.Silver, 0.66f),
            [new(11, 4)] = (BiomeKind.CraterLake, ElevationTier.L2Highland, ResourceKind.None, 0.50f),
            [new(15, 5)] = (BiomeKind.EdelweissMeadow, ElevationTier.L2Highland, ResourceKind.Honey, 0.74f),
            [new(7, 6)] = (BiomeKind.CedarHighland, ElevationTier.L2Highland, ResourceKind.Coffee, 0.70f),
            [new(8, 6)] = (BiomeKind.HeatherMoor, ElevationTier.L1Lowland, ResourceKind.Honey, 0.30f),
            [new(14, 7)] = (BiomeKind.TerracedHills, ElevationTier.L2Highland, ResourceKind.Tea, 0.66f),
            [new(16, 8)] = (BiomeKind.ThermalSprings, ElevationTier.L1Lowland, ResourceKind.None, 0.32f),
            [new(13, 12)] = (BiomeKind.MistyMoor, ElevationTier.L1Lowland, ResourceKind.Truffles, 0.16f),
            [new(12, 14)] = (BiomeKind.CypressSwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.15f),
            [new(17, 13)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.Copper, 0.90f),
            [new(13, 19)] = (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
        };
    }

    private static Dictionary<HexCoord, (BiomeKind Biome, ElevationTier Elev, ResourceKind Res, float HeightOffset)> CreateKepler24x24Landmarks()
    {
        return new Dictionary<HexCoord, (BiomeKind, ElevationTier, ResourceKind, float)>
        {
            // Exoplanet Northern Fjord Coast, Chalk Cliffs & Crystalline Snow Foothill Buffer (r=2..3)
            [new(9, 2)] = (BiomeKind.ChalkCliffs, ElevationTier.L2Highland, ResourceKind.Amber, 0.56f),
            [new(10, 2)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.14f),
            [new(11, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.56f),
            [new(12, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.62f),
            [new(13, 2)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.54f),
            [new(14, 2)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.52f),
            [new(8, 3)] = (BiomeKind.BasaltCliffs, ElevationTier.L2Highland, ResourceKind.Coal, 0.80f),
            [new(9, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.72f),
            [new(10, 3)] = (BiomeKind.GeyserBasin, ElevationTier.L2Highland, ResourceKind.None, 0.44f),
            [new(11, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(12, 3)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.48f),
            [new(13, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.76f),
            [new(14, 3)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.74f),
            [new(15, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.64f),
            [new(16, 3)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.58f),

            // Contiguous Inland Exoplanet Alpine Ridges (r=4..5, 2 hexes inland!)
            [new(7, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(8, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Silver, 1.70f),
            [new(9, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.84f),
            [new(9, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.66f),
            [new(8, 5)] = (BiomeKind.GoldHill, ElevationTier.L2Highland, ResourceKind.Gold, 0.90f),
            [new(10, 4)] = (BiomeKind.MarbleOutcrop, ElevationTier.L2Highland, ResourceKind.Marble, 0.88f),

            [new(13, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Marble, 1.94f),
            [new(14, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Copper, 1.82f),
            [new(15, 4)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.None, 1.72f),
            [new(14, 5)] = (BiomeKind.AlpineMountain, ElevationTier.L3Alpine, ResourceKind.Diamonds, 1.64f),
            [new(15, 5)] = (BiomeKind.CopperCrag, ElevationTier.L2Highland, ResourceKind.Copper, 0.90f),
            [new(16, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.66f),
            [new(17, 4)] = (BiomeKind.PineTaiga, ElevationTier.L2Highland, ResourceKind.None, 0.60f),
            [new(16, 5)] = (BiomeKind.GlacialLake, ElevationTier.L2Highland, ResourceKind.None, 0.50f),

            // Exoplanet Amethyst & Jade Heartland
            [new(10, 7)] = (BiomeKind.MixedForest, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            [new(11, 7)] = (BiomeKind.CherryBlossomGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.38f),
            [new(13, 7)] = (BiomeKind.CrimsonMapleGrove, ElevationTier.L1Lowland, ResourceKind.None, 0.44f),
            [new(10, 8)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.Honey, 0.28f),
            [new(12, 8)] = (BiomeKind.SunflowerMeadow, ElevationTier.L1Lowland, ResourceKind.Honey, 0.26f),
            [new(12, 9)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(11, 9)] = (BiomeKind.OrchardHillside, ElevationTier.L2Highland, ResourceKind.None, 0.54f),
            [new(9, 9)] = (BiomeKind.WineHills, ElevationTier.L2Highland, ResourceKind.Wine, 0.74f),
            [new(13, 10)] = (BiomeKind.GoldenWheat, ElevationTier.L1Lowland, ResourceKind.WildWheat, 0.24f),
            [new(14, 10)] = (BiomeKind.CottonPlains, ElevationTier.L1Lowland, ResourceKind.Cotton, 0.24f),
            [new(7, 10)] = (BiomeKind.CrystalPond, ElevationTier.L1Lowland, ResourceKind.None, 0.16f),
            [new(16, 11)] = (BiomeKind.MistySwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.14f),
            [new(15, 12)] = (BiomeKind.BambooGrove, ElevationTier.L1Lowland, ResourceKind.Jade, 0.34f),

            // Southern Exoplanet Mesas, Volcano, Savanna, Salt Flats, Mangroves & Coral Reef Atolls
            [new(5, 12)] = (BiomeKind.RockyMesa, ElevationTier.L2Highland, ResourceKind.Copper, 0.96f),
            [new(6, 13)] = (BiomeKind.VolcanicCaldera, ElevationTier.L3Alpine, ResourceKind.Diamonds, 1.46f),
            [new(16, 15)] = (BiomeKind.SaltFlats, ElevationTier.L1Lowland, ResourceKind.Oil, 0.18f),
            [new(14, 15)] = (BiomeKind.AcaciaSavanna, ElevationTier.L1Lowland, ResourceKind.Spices, 0.30f),
            [new(13, 16)] = (BiomeKind.OrchidRainforest, ElevationTier.L1Lowland, ResourceKind.Spices, 0.34f),
            [new(11, 16)] = (BiomeKind.FernJungle, ElevationTier.L1Lowland, ResourceKind.Jade, 0.32f),
            [new(18, 15)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(15, 17)] = (BiomeKind.DesertOasis, ElevationTier.L1Lowland, ResourceKind.None, 0.20f),
            [new(10, 17)] = (BiomeKind.TropicalJungle, ElevationTier.L1Lowland, ResourceKind.Spices, 0.32f),
            [new(12, 17)] = (BiomeKind.MangroveDelta, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.12f),
            [new(11, 18)] = (BiomeKind.CoralLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(13, 18)] = (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(12, 19)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.FishShoal, 0.10f),
            [new(7, 18)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),
            [new(17, 18)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.FishShoal, 0.10f),
            [new(10, 20)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.Tuna, 0.00f),
            [new(14, 20)] = (BiomeKind.Ocean, ElevationTier.L0Ocean, ResourceKind.FishShoal, 0.00f),

            // Distinct Exoplanet Outer Archipelago
            [new(20, 5)] = (BiomeKind.SnowGlacier, ElevationTier.L2Highland, ResourceKind.None, 0.96f),
            [new(21, 6)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.FishShoal, 0.10f),
            [new(2, 16)] = (BiomeKind.LavenderMeadow, ElevationTier.L1Lowland, ResourceKind.None, 0.26f),
            [new(3, 17)] = (BiomeKind.CoastalCove, ElevationTier.L1Lowland, ResourceKind.Crabs, 0.10f),
            [new(19, 20)] = (BiomeKind.CoralReefAtoll, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
            [new(20, 21)] = (BiomeKind.DesertDunes, ElevationTier.L1Lowland, ResourceKind.Oil, 0.28f),

            // Civitas #126 — 12 Expanded Landscape Archetypes represented on 24x24 Kepler-442b
            [new(8, 2)] = (BiomeKind.FjordCliff, ElevationTier.L2Highland, ResourceKind.Amber, 0.66f),
            [new(15, 2)] = (BiomeKind.IceCavern, ElevationTier.L2Highland, ResourceKind.Silver, 0.66f),
            [new(12, 4)] = (BiomeKind.CraterLake, ElevationTier.L2Highland, ResourceKind.None, 0.50f),
            [new(11, 5)] = (BiomeKind.EdelweissMeadow, ElevationTier.L2Highland, ResourceKind.Honey, 0.74f),
            [new(9, 6)] = (BiomeKind.CedarHighland, ElevationTier.L2Highland, ResourceKind.Coffee, 0.70f),
            [new(14, 6)] = (BiomeKind.HeatherMoor, ElevationTier.L1Lowland, ResourceKind.Honey, 0.30f),
            [new(15, 8)] = (BiomeKind.TerracedHills, ElevationTier.L2Highland, ResourceKind.Tea, 0.66f),
            [new(16, 9)] = (BiomeKind.ThermalSprings, ElevationTier.L1Lowland, ResourceKind.None, 0.32f),
            [new(14, 12)] = (BiomeKind.MistyMoor, ElevationTier.L1Lowland, ResourceKind.Truffles, 0.16f),
            [new(13, 13)] = (BiomeKind.CypressSwamp, ElevationTier.L1Lowland, ResourceKind.None, 0.15f),
            [new(6, 11)] = (BiomeKind.RedCanyon, ElevationTier.L2Highland, ResourceKind.Copper, 0.90f),
            [new(14, 18)] = (BiomeKind.ShellLagoon, ElevationTier.L1Lowland, ResourceKind.Pearls, 0.08f),
        };
    }
}
