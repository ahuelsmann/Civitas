using Civitas.Rendering.Contracts.Hex;
using Civitas.Rendering.Contracts.Styles;
using Civitas.Rendering.Contracts.World;
using NUnit.Framework;

namespace Civitas.Rendering.Contracts.Tests;

[TestFixture]
internal sealed class WorldBlueprintGeneratorTests
{
    [Test]
    public void Showcase5x5ContainsAllBiomesContinuousRiverAndZeroHumanStructures()
    {
        WorldMapBlueprint blueprint = WorldBlueprintGenerator.CreateShowcase5x5MiniatureWorlds();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(blueprint.Width, Is.EqualTo(5));
            Assert.That(blueprint.Height, Is.EqualTo(5));
            Assert.That(blueprint.ScaleMode, Is.EqualTo(ScaleMode.MiniatureWorldPerHex));
            Assert.That(blueprint.Tiles, Has.Count.EqualTo(25));
            Assert.That(blueprint.Tiles.Select(static t => t.Coord).Distinct().Count(), Is.EqualTo(25));
            Assert.That(blueprint.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(blueprint.StyleProfile.Id, Is.EqualTo(TinyGladeStylizedProfile.Instance.Id));
            Assert.That(blueprint.StyleProfile.Lighting.SunElevationDegrees, Is.EqualTo(-32.0f).Within(1e-5f));
        }

        // Verify all 17 canonical 5x5 biomes (16 miniature-world land/coastal biomes + Ocean) are represented
        HashSet<BiomeKind> presentBiomes = [.. blueprint.Tiles.Select(static t => t.Biome)];
        BiomeKind[] expected5x5Biomes =
        [
            BiomeKind.Ocean,
            BiomeKind.SnowGlacier,
            BiomeKind.AlpineMountain,
            BiomeKind.PineTaiga,
            BiomeKind.OakForest,
            BiomeKind.BirchForest,
            BiomeKind.WildflowerMeadow,
            BiomeKind.GoldenWheat,
            BiomeKind.CrystalPond,
            BiomeKind.MistySwamp,
            BiomeKind.TropicalJungle,
            BiomeKind.RockyMesa,
            BiomeKind.DesertDunes,
            BiomeKind.DesertOasis,
            BiomeKind.CoastalCove,
            BiomeKind.GoldHill,
            BiomeKind.WineHills,
        ];
        Assert.That(presentBiomes, Is.SupersetOf(expected5x5Biomes));

        // Verify continuous connected river path from (2,0) -> (2,1) -> (2,2) -> (1,3) -> ... -> (0,4)
        Assert.That(blueprint.RiverPath, Has.Count.GreaterThanOrEqualTo(5));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(blueprint.RiverPath[0], Is.EqualTo(new HexCoord(2, 0)));
            Assert.That(blueprint.RiverPath, Does.Contain(new HexCoord(2, 1)));
            Assert.That(blueprint.RiverPath, Does.Contain(new HexCoord(2, 2)));
            Assert.That(blueprint.RiverPath, Does.Contain(new HexCoord(1, 3)));
            Assert.That(blueprint.RiverPath[^1], Is.EqualTo(new HexCoord(0, 4)));
        }

        for (int i = 0; i < blueprint.RiverPath.Count; i++)
        {
            Assert.That(blueprint.RiverPath[i].IsInBounds(5, 5), Is.True);
            if (i > 0)
            {
                int stepDistance = blueprint.RiverPath[i - 1].DistanceTo(blueprint.RiverPath[i]);
                Assert.That(stepDistance, Is.EqualTo(1), $"River discontinuity between {blueprint.RiverPath[i - 1]} and {blueprint.RiverPath[i]}.");
            }
        }

        var riverLookup = new HashSet<HexCoord>(blueprint.RiverPath);
        foreach (HexTileBlueprint tile in blueprint.Tiles)
        {
            Assert.That(tile.HasRiver, Is.EqualTo(riverLookup.Contains(tile.Coord)));
        }
    }

    [Test]
    public void Showcase12x12Contains144UniqueHexesAll22BiomesTwoContinuousRiversAndZeroHumanStructures()
    {
        WorldMapBlueprint blueprint = WorldBlueprintGenerator.CreateShowcase12x12MiniatureWorlds();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(blueprint.Width, Is.EqualTo(12));
            Assert.That(blueprint.Height, Is.EqualTo(12));
            Assert.That(blueprint.ScaleMode, Is.EqualTo(ScaleMode.MiniatureWorldPerHex));
            Assert.That(blueprint.Tiles, Has.Count.EqualTo(144));
            Assert.That(blueprint.Tiles.Select(static t => t.Coord).Distinct().Count(), Is.EqualTo(144));
            Assert.That(blueprint.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(blueprint.StyleProfile.Id, Is.EqualTo(TinyGladeStylizedProfile.Instance.Id));
            Assert.That(blueprint.Tiles.Count(static t => t.Biome == BiomeKind.AlpineMountain), Is.EqualTo(5));
            Assert.That(blueprint.Tiles.Count(static t => t.Biome == BiomeKind.GlacialLake), Is.EqualTo(1));
            Assert.That(blueprint.Tiles.Count(static t => t.Biome == BiomeKind.CrystalPond), Is.EqualTo(2));
            Assert.That(blueprint.Tiles.Count(static t => t.Biome == BiomeKind.DesertOasis), Is.EqualTo(2));
            Assert.That(blueprint.Tiles.Count(static t => t.Biome == BiomeKind.CherryBlossomGrove), Is.GreaterThanOrEqualTo(3));
        }

        // Verify all 24 canonical 12x12 natural biomes are represented
        HashSet<BiomeKind> presentBiomes = [.. blueprint.Tiles.Select(static t => t.Biome)];
        BiomeKind[] expected12x12Biomes =
        [
            BiomeKind.Ocean,
            BiomeKind.SnowGlacier,
            BiomeKind.AlpineMountain,
            BiomeKind.PineTaiga,
            BiomeKind.OakForest,
            BiomeKind.BirchForest,
            BiomeKind.WildflowerMeadow,
            BiomeKind.GoldenWheat,
            BiomeKind.CrystalPond,
            BiomeKind.MistySwamp,
            BiomeKind.TropicalJungle,
            BiomeKind.RockyMesa,
            BiomeKind.DesertDunes,
            BiomeKind.DesertOasis,
            BiomeKind.CoastalCove,
            BiomeKind.GoldHill,
            BiomeKind.WineHills,
            BiomeKind.CherryBlossomGrove,
            BiomeKind.GlacialLake,
            BiomeKind.CoralLagoon,
            BiomeKind.MarbleOutcrop,
            BiomeKind.CopperCrag,
            BiomeKind.LavenderMeadow,
            BiomeKind.CrimsonMapleGrove,
        ];
        Assert.That(presentBiomes, Is.SupersetOf(expected12x12Biomes));
        Assert.That(presentBiomes.Count, Is.GreaterThanOrEqualTo(24));

        // Verify both main river and eastern tributary are continuous odd-r adjacent paths in bounds
        Assert.That(blueprint.RiverPath, Has.Count.GreaterThanOrEqualTo(8));
        Assert.That(blueprint.TributaryRivers, Is.Not.Null);
        Assert.That(blueprint.TributaryRivers!, Has.Count.EqualTo(1));

        IReadOnlyList<HexCoord>[] allRivers = [blueprint.RiverPath, .. blueprint.TributaryRivers!];
        var riverLookup = new HashSet<HexCoord>();
        foreach (IReadOnlyList<HexCoord> river in allRivers)
        {
            Assert.That(river.Distinct().Count(), Is.EqualTo(river.Count));
            for (int i = 0; i < river.Count; i++)
            {
                Assert.That(river[i].IsInBounds(12, 12), Is.True);
                riverLookup.Add(river[i]);
                if (i > 0)
                {
                    int stepDistance = river[i - 1].DistanceTo(river[i]);
                    Assert.That(stepDistance, Is.EqualTo(1), $"River discontinuity between {river[i - 1]} and {river[i]}.");
                }
            }
        }

        foreach (HexTileBlueprint tile in blueprint.Tiles)
        {
            Assert.That(tile.HasRiver, Is.EqualTo(riverLookup.Contains(tile.Coord)));
        }
    }

    [Test]
    public void Showcase24x24EarthContains576UniqueHexesAll24BiomesThreeContinuousRiversAndZeroHumanStructures()
    {
        WorldMapBlueprint blueprint = WorldBlueprintGenerator.CreateShowcase24x24MiniatureWorlds();
        WorldMapBlueprint second = WorldBlueprintGenerator.CreateShowcase24x24MiniatureWorlds();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(blueprint.Width, Is.EqualTo(24));
            Assert.That(blueprint.Height, Is.EqualTo(24));
            Assert.That(blueprint.ScaleMode, Is.EqualTo(ScaleMode.MiniatureWorldPerHex));
            Assert.That(blueprint.Tiles, Has.Count.EqualTo(576));
            Assert.That(blueprint.Tiles, Is.EqualTo(second.Tiles));
            Assert.That(blueprint.Tiles.Select(static t => t.Coord).Distinct().Count(), Is.EqualTo(576));
            Assert.That(blueprint.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(blueprint.StyleProfile.Id, Is.EqualTo(TinyGladeStylizedProfile.Instance.Id));
            Assert.That(blueprint.TributaryRivers, Is.Not.Null);
            Assert.That(blueprint.TributaryRivers!, Has.Count.EqualTo(2));
        }

        HashSet<BiomeKind> presentBiomes = [.. blueprint.Tiles.Select(static t => t.Biome)];
        BiomeKind[] expectedBiomes = Enum.GetValues<BiomeKind>();
        Assert.That(expectedBiomes.Length, Is.GreaterThanOrEqualTo(39));
        Assert.That(presentBiomes, Is.SupersetOf(expectedBiomes));
        Assert.That(presentBiomes, Does.Contain(BiomeKind.PineTaiga));
        Assert.That(presentBiomes, Does.Contain(BiomeKind.OakForest));
        Assert.That(presentBiomes, Does.Contain(BiomeKind.BirchForest));
        Assert.That(presentBiomes, Does.Contain(BiomeKind.MixedForest));
        Assert.That(presentBiomes, Does.Contain(BiomeKind.TropicalJungle));
        Assert.That(presentBiomes, Does.Contain(BiomeKind.OrchidRainforest));
        Assert.That(presentBiomes, Does.Contain(BiomeKind.FernJungle));

        // Verify all 12 core maintainer resources + 4 bonus resources are present on Earth 24x24
        HashSet<ResourceKind> presentResources = [.. blueprint.Tiles.Select(static t => t.Resource)];
        ResourceKind[] expectedResources =
        [
            ResourceKind.Wine,
            ResourceKind.Gold,
            ResourceKind.Silver,
            ResourceKind.Copper,
            ResourceKind.Coal,
            ResourceKind.Oil,
            ResourceKind.Cotton,
            ResourceKind.Diamonds,
            ResourceKind.FishShoal,
            ResourceKind.Tuna,
            ResourceKind.Crabs,
            ResourceKind.Pearls,
            ResourceKind.Amber,
            ResourceKind.Spices,
            ResourceKind.Honey,
            ResourceKind.Jade,
        ];
        Assert.That(presentResources, Is.SupersetOf(expectedResources));

        // Verify northern ocean rim (r=0..2) has zero AlpineMountain cones
        Assert.That(blueprint.Tiles.Any(static t => t.Coord.R <= 2 && t.Biome == BiomeKind.AlpineMountain), Is.False);

        IReadOnlyList<HexCoord>[] allRivers = [blueprint.RiverPath, .. blueprint.TributaryRivers!];
        var riverLookup = new HashSet<HexCoord>();
        foreach (IReadOnlyList<HexCoord> river in allRivers)
        {
            Assert.That(river, Has.Count.GreaterThanOrEqualTo(12));
            Assert.That(river.Distinct().Count(), Is.EqualTo(river.Count));
            for (int i = 0; i < river.Count; i++)
            {
                Assert.That(river[i].IsInBounds(24, 24), Is.True);
                riverLookup.Add(river[i]);
                if (i > 0)
                {
                    int stepDistance = river[i - 1].DistanceTo(river[i]);
                    Assert.That(stepDistance, Is.EqualTo(1), $"River discontinuity between {river[i - 1]} and {river[i]}.");
                }
            }
        }

        foreach (HexTileBlueprint tile in blueprint.Tiles)
        {
            Assert.That(tile.HasRiver, Is.EqualTo(riverLookup.Contains(tile.Coord)));
        }
    }

    [Test]
    public void Showcase24x24KeplerContains576UniqueHexesDistinctGeographyAndZeroHumanStructures()
    {
        WorldMapBlueprint earth = WorldBlueprintGenerator.CreateShowcase24x24MiniatureWorlds();
        WorldMapBlueprint kepler = WorldBlueprintGenerator.CreateShowcase24x24Exoplanet();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(kepler.Width, Is.EqualTo(24));
            Assert.That(kepler.Height, Is.EqualTo(24));
            Assert.That(kepler.Tiles, Has.Count.EqualTo(576));
            Assert.That(kepler.Tiles.Select(static t => t.Coord).Distinct().Count(), Is.EqualTo(576));
            Assert.That(kepler.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(kepler.StyleProfile.Id, Is.EqualTo(ExoplanetWegCProfile.Instance.Id));
            Assert.That(kepler.Tiles, Is.Not.EqualTo(earth.Tiles));
            Assert.That(kepler.TributaryRivers, Is.Not.Null);
            Assert.That(kepler.TributaryRivers!, Has.Count.EqualTo(2));
        }

        HashSet<BiomeKind> presentBiomes = [.. kepler.Tiles.Select(static t => t.Biome)];
        Assert.That(presentBiomes, Is.SupersetOf(Enum.GetValues<BiomeKind>()));

        IReadOnlyList<HexCoord>[] allRivers = [kepler.RiverPath, .. kepler.TributaryRivers!];
        foreach (IReadOnlyList<HexCoord> river in allRivers)
        {
            Assert.That(river.Distinct().Count(), Is.EqualTo(river.Count));
            for (int i = 1; i < river.Count; i++)
            {
                Assert.That(river[i - 1].DistanceTo(river[i]), Is.EqualTo(1));
            }
        }
    }

    [Test]
    public void Showcase32x32EarthContains1024UniqueHexesAll51BiomesAll24ResourcesFourContinuousRiversAndZeroHumanStructures()
    {
        WorldMapBlueprint blueprint = WorldBlueprintGenerator.CreateShowcase32x32MiniatureWorlds();
        WorldMapBlueprint second = WorldBlueprintGenerator.CreateShowcase32x32MiniatureWorlds();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(blueprint.Width, Is.EqualTo(32));
            Assert.That(blueprint.Height, Is.EqualTo(32));
            Assert.That(blueprint.ScaleMode, Is.EqualTo(ScaleMode.MiniatureWorldPerHex));
            Assert.That(blueprint.Tiles, Has.Count.EqualTo(1024));
            Assert.That(blueprint.Tiles, Is.EqualTo(second.Tiles));
            Assert.That(blueprint.Tiles.Select(static t => t.Coord).Distinct().Count(), Is.EqualTo(1024));
            Assert.That(blueprint.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(blueprint.StyleProfile.Id, Is.EqualTo(TinyGladeStylizedProfile.Instance.Id));
            Assert.That(blueprint.TributaryRivers, Is.Not.Null);
            Assert.That(blueprint.TributaryRivers!, Has.Count.EqualTo(3));
        }

        BiomeKind[] allBiomes = Enum.GetValues<BiomeKind>();
        HashSet<BiomeKind> presentBiomes = [.. blueprint.Tiles.Select(static t => t.Biome)];
        Assert.That(allBiomes.Length, Is.GreaterThanOrEqualTo(51));
        Assert.That(presentBiomes, Is.SupersetOf(allBiomes));

        HashSet<ResourceKind> presentResources = [.. blueprint.Tiles.Select(static t => t.Resource)];
        ResourceKind[] expected24Resources =
        [
            ResourceKind.Wine,
            ResourceKind.Gold,
            ResourceKind.Silver,
            ResourceKind.Copper,
            ResourceKind.Coal,
            ResourceKind.Oil,
            ResourceKind.Cotton,
            ResourceKind.Diamonds,
            ResourceKind.FishShoal,
            ResourceKind.Tuna,
            ResourceKind.Crabs,
            ResourceKind.Pearls,
            ResourceKind.Amber,
            ResourceKind.Spices,
            ResourceKind.Honey,
            ResourceKind.Jade,
            ResourceKind.Tea,
            ResourceKind.Coffee,
            ResourceKind.Cocoa,
            ResourceKind.Silk,
            ResourceKind.Ivory,
            ResourceKind.Salt,
            ResourceKind.Obsidian,
            ResourceKind.Truffles,
        ];
        Assert.That(presentResources, Is.SupersetOf(expected24Resources));

        IReadOnlyList<HexCoord>[] allRivers = [blueprint.RiverPath, .. blueprint.TributaryRivers!];
        var riverLookup = new HashSet<HexCoord>();
        foreach (IReadOnlyList<HexCoord> river in allRivers)
        {
            Assert.That(river, Has.Count.GreaterThanOrEqualTo(14));
            Assert.That(river.Distinct().Count(), Is.EqualTo(river.Count));
            for (int i = 0; i < river.Count; i++)
            {
                Assert.That(river[i].IsInBounds(32, 32), Is.True);
                riverLookup.Add(river[i]);
                if (i > 0)
                {
                    int stepDistance = river[i - 1].DistanceTo(river[i]);
                    Assert.That(stepDistance, Is.EqualTo(1), $"River discontinuity between {river[i - 1]} and {river[i]}.");
                }
            }
        }

        foreach (HexTileBlueprint tile in blueprint.Tiles)
        {
            Assert.That(tile.HasRiver, Is.EqualTo(riverLookup.Contains(tile.Coord)));
        }
    }

    [TestCase(12, 12, 42, ScaleMode.MacroContinent)]
    [TestCase(25, 25, 1337, ScaleMode.MacroContinent)]
    [TestCase(32, 40, 2026, ScaleMode.CloseUpDiorama)]
    public void ProceduralContinentIsStrictlyDeterministicAndValid(
        int width,
        int height,
        int seed,
        ScaleMode scaleMode)
    {
        WorldMapBlueprint first = WorldBlueprintGenerator.CreateProceduralContinent(width, height, seed, scaleMode);
        WorldMapBlueprint second = WorldBlueprintGenerator.CreateProceduralContinent(width, height, seed, scaleMode);
        WorldMapBlueprint differentSeed = WorldBlueprintGenerator.CreateProceduralContinent(width, height, seed + 1, scaleMode);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.Tiles, Has.Count.EqualTo(width * height));
            Assert.That(first.Tiles, Is.EqualTo(second.Tiles));
            Assert.That(first.RiverPath, Is.EqualTo(second.RiverPath));
            Assert.That(first.Tiles, Is.Not.EqualTo(differentSeed.Tiles));
            Assert.That(first.Tiles.All(static t => t.HumanStructureCount == 0), Is.True);
            Assert.That(first.RiverPath, Is.Not.Empty);
        }

        // Verify river continuity and no self-intersection
        Assert.That(first.RiverPath.Distinct().Count(), Is.EqualTo(first.RiverPath.Count));
        for (int i = 1; i < first.RiverPath.Count; i++)
        {
            Assert.That(first.RiverPath[i - 1].DistanceTo(first.RiverPath[i]), Is.EqualTo(1));
        }
    }
}
