using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;
using UniverseModel = Civitas.Core.Universe.Universe;

namespace Civitas.Core.Tests.Generation;

[TestFixture]
internal sealed class EarthContinentsAndSolSystemTests
{
    private const double Sqrt3 = 1.7320508075688772;

    [Test]
    public void CurrentV3EarthMap96x48ProducesRecognizableCohesiveMegaContinentsAcrossSeeds()
    {
        var dims = new HexMapDimensions(96, 48, wrapsEastWest: true);
        var sysDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);

        var defaultCampaign = new MultiScaleCampaignSession(WorldSeed.Default, dims, sysDims, galDims, rivalCount: 0, generationVersion: WorldGenerationVersion.CurrentV3);
        var seed42Campaign = new MultiScaleCampaignSession(new WorldSeed(42UL), dims, sysDims, galDims, rivalCount: 0, generationVersion: WorldGenerationVersion.CurrentV3);
        PlanetMap directMap = PlanetMapGenerator.Generate(dims, PlanetKind.EarthLike, new WorldSeed(2026120938UL), generationVersion: WorldGenerationVersion.CurrentV3, useEarthTemplate: true);

        PlanetMap[] maps = [defaultCampaign.HomePlanetMap, seed42Campaign.HomePlanetMap, directMap];
        using (Assert.EnterMultipleScope())
        {
            for (int i = 0; i < maps.Length; i++)
            {
                PlanetMap map = maps[i];
                int americasLand = CountLandInWindow(map, dims, colStart: 5, colEnd: 37, rowStart: 6, rowEnd: 40);
                int eurasiaAfricaLand = CountLandInWindow(map, dims, colStart: 44, colEnd: 92, rowStart: 4, rowEnd: 34);
                int australiaLand = CountLandInWindow(map, dims, colStart: 76, colEnd: 91, rowStart: 25, rowEnd: 36);
                int antarcticaLand = CountLandInWindow(map, dims, colStart: 0, colEnd: 95, rowStart: 42, rowEnd: 46);
                int atlanticOcean = CountOceanInWindow(map, dims, colStart: 36, colEnd: 44, rowStart: 12, rowEnd: 36);
                List<int> componentSizes = MeasureLandComponentSizes(map, dims);

                Assert.That(americasLand, Is.GreaterThanOrEqualTo(180), $"Americas too small for sample {i}");
                Assert.That(eurasiaAfricaLand, Is.GreaterThanOrEqualTo(420), $"Eurasia+Africa too small for sample {i}");
                Assert.That(australiaLand, Is.GreaterThanOrEqualTo(35), $"Australia too small for sample {i}");
                Assert.That(antarcticaLand, Is.GreaterThanOrEqualTo(120), $"Antarctica too small for sample {i}");
                Assert.That(atlanticOcean, Is.GreaterThanOrEqualTo(80), $"Atlantic Ocean missing for sample {i}");
                Assert.That(componentSizes[0], Is.GreaterThanOrEqualTo(500), $"Old World mega-continent fragmented for sample {i}: [{string.Join(',', componentSizes.Take(8))}]");
                Assert.That(componentSizes.Count(static sz => sz >= 40), Is.InRange(4, 7), $"Expected 4..7 major continents for sample {i}, got [{string.Join(',', componentSizes.Take(8))}]");
            }

            // Golden terrain & regional climate guard for default direct Earth map (kills biome/lobe/carve mutations).
            var terrainCounts = new Dictionary<TerrainKind, int>();
            for (int r = 0; r < dims.Height; r++)
            {
                for (int c = 0; c < dims.Width; c++)
                {
                    TerrainKind t = directMap.GetTerrain(c, r);
                    terrainCounts[t] = terrainCounts.GetValueOrDefault(t) + 1;
                }
            }

            Assert.That(terrainCounts[TerrainKind.Ocean], Is.EqualTo(2607));
            Assert.That(terrainCounts[TerrainKind.Coast], Is.EqualTo(553));
            Assert.That(terrainCounts[TerrainKind.Glacier], Is.EqualTo(351));
            Assert.That(terrainCounts[TerrainKind.Hills], Is.EqualTo(234));
            Assert.That(terrainCounts[TerrainKind.Jungle], Is.EqualTo(82));
            Assert.That(terrainCounts[TerrainKind.Mountain], Is.EqualTo(98));
            Assert.That(terrainCounts[TerrainKind.Forest], Is.EqualTo(82));
            Assert.That(terrainCounts[TerrainKind.Grassland], Is.EqualTo(93));
            Assert.That(terrainCounts[TerrainKind.Plains], Is.EqualTo(144));
            Assert.That(terrainCounts[TerrainKind.Tundra], Is.EqualTo(113));
            Assert.That(terrainCounts[TerrainKind.DesertDunes], Is.EqualTo(77));

            // Boundary check: TotalTiles == 1200 stays procedural #52 (identical regardless of useEarthTemplate), 1230 > 1200 activates Earth continents.
            var at1200 = new HexMapDimensions(40, 30, wrapsEastWest: true);
            var over1200 = new HexMapDimensions(41, 30, wrapsEastWest: true);
            PlanetMap mapAt1200 = PlanetMapGenerator.Generate(at1200, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV3, useEarthTemplate: true);
            PlanetMap mapAt1200False = PlanetMapGenerator.Generate(at1200, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV3, useEarthTemplate: false);
            PlanetMap mapOver1200 = PlanetMapGenerator.Generate(over1200, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV3, useEarthTemplate: true);
            PlanetMap mapOver1200False = PlanetMapGenerator.Generate(over1200, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV3, useEarthTemplate: false);
            Assert.That(CountTerrainDifferences(mapAt1200, mapAt1200False, at1200), Is.Zero);
            Assert.That(CountTerrainDifferences(mapOver1200, mapOver1200False, over1200), Is.GreaterThan(200));
        }
    }

    [Test]
    public void CurrentV4GiantEarth160x128ProducesTrueProportionContinentsFoothillsMarsCanyonsAndMoonCraters()
    {
        var giantDims = new HexMapDimensions(160, 128, wrapsEastWest: true);
        var sysDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);

        IReadOnlyList<string> templateRows = PlanetMapGenerator.GetEarthTemplateRows();
        Assert.That(templateRows, Has.Count.EqualTo(48));
        foreach (string row in templateRows)
        {
            Assert.That(row.Length, Is.EqualTo(80));
        }

        var v4Campaign = new MultiScaleCampaignSession(WorldSeed.Default, giantDims, sysDims, galDims, rivalCount: 0);
        PlanetMap seed42Earth = PlanetMapGenerator.Generate(giantDims, PlanetKind.EarthLike, new WorldSeed(42UL), generationVersion: WorldGenerationVersion.CurrentV4, useEarthTemplate: true);

        using (Assert.EnterMultipleScope())
        {
            PlanetMap[] earthMaps = [v4Campaign.HomePlanetMap, seed42Earth];
            foreach (PlanetMap map in earthMaps)
            {
                int americasLand = CountLandInWindow(map, giantDims, colStart: 12, colEnd: 62, rowStart: 13, rowEnd: 99);
                int africaLand = CountLandInWindow(map, giantDims, colStart: 70, colEnd: 104, rowStart: 37, rowEnd: 88);
                int eurasiaLand = CountLandInWindow(map, giantDims, colStart: 72, colEnd: 154, rowStart: 11, rowEnd: 67);
                int australiaLand = CountLandInWindow(map, giantDims, colStart: 128, colEnd: 150, rowStart: 67, rowEnd: 91);
                int greenlandLand = CountLandInWindow(map, giantDims, colStart: 48, colEnd: 64, rowStart: 5, rowEnd: 24);
                int antarcticaLand = CountLandInWindow(map, giantDims, colStart: 0, colEnd: 159, rowStart: 106, rowEnd: 126);
                int atlanticOcean = CountOceanInWindow(map, giantDims, colStart: 58, colEnd: 70, rowStart: 32, rowEnd: 88);

                Assert.That(americasLand, Is.GreaterThanOrEqualTo(800));
                Assert.That(africaLand, Is.GreaterThanOrEqualTo(420));
                Assert.That(eurasiaLand, Is.GreaterThanOrEqualTo(1450));
                Assert.That(australiaLand, Is.GreaterThanOrEqualTo(90));
                Assert.That(greenlandLand, Is.GreaterThanOrEqualTo(60));
                Assert.That(antarcticaLand, Is.GreaterThanOrEqualTo(450));
                Assert.That(atlanticOcean, Is.GreaterThanOrEqualTo(290));
                Assert.That(map.RiverPaths.Count, Is.GreaterThanOrEqualTo(10));

                // Irregular Antarctic coastline check: row 111 has both land peninsulas and ocean embayments.
                int row111Land = CountLandInWindow(map, giantDims, colStart: 0, colEnd: 159, rowStart: 111, rowEnd: 111);
                Assert.That(row111Land, Is.InRange(15, 145));

                // East Antarctica (~55E..160E, ~75S..85S) must be continuous ice-sheet land, not open ocean.
                int eastAntarcticaLand = CountLandInWindow(map, giantDims, colStart: 104, colEnd: 150, rowStart: 117, rowEnd: 123);
                Assert.That(eastAntarcticaLand, Is.GreaterThanOrEqualTo(260));

                // Mountain foothills (#58): mountains on EarthLike V4 that border flat-candidate biomes are ringed by Hills foothills (~75%).
                int boundaryMountains = 0;
                int boundaryMountainsWithHills = 0;
                int totalMountains = 0;
                for (int r = 0; r < giantDims.Height; r++)
                {
                    for (int c = 0; c < giantDims.Width; c++)
                    {
                        if (map.GetTerrain(c, r) != TerrainKind.Mountain)
                        {
                            continue;
                        }

                        totalMountains++;
                        HexCoord coord = HexCoord.FromOffset(c, r);
                        bool hasHillsNeighbor = false;
                        bool hasNonMountainNeighbor = false;
                        foreach (HexDirection dir in HexDirectionExtensions.All)
                        {
                            if (!giantDims.TryResolveNeighbor(coord, dir, out HexCoord nb))
                            {
                                continue;
                            }

                            TerrainKind nbTerrain = map.GetTerrain(nb);
                            if (nbTerrain == TerrainKind.Hills)
                            {
                                hasHillsNeighbor = true;
                            }

                            if (nbTerrain != TerrainKind.Mountain)
                            {
                                hasNonMountainNeighbor = true;
                            }
                        }

                        if (hasNonMountainNeighbor)
                        {
                            boundaryMountains++;
                            if (hasHillsNeighbor)
                            {
                                boundaryMountainsWithHills++;
                            }
                        }
                    }
                }

                Assert.That(totalMountains, Is.GreaterThan(0));
                Assert.That(boundaryMountains, Is.GreaterThan(0));
                Assert.That(boundaryMountainsWithHills, Is.GreaterThanOrEqualTo((boundaryMountains * 75) / 100));

                TerrainKind[] allTerrain = map.ToTerrainArray();
                Assert.That(allTerrain, Does.Contain(TerrainKind.Glacier));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Snow));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Jungle));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Desert));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Mountain));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Tundra));
            }

            // Golden terrain & biome diversity guard for V4 160x128 Giant Earth (seed 42).
            var earth42Counts = new Dictionary<TerrainKind, int>();
            foreach (TerrainKind t in seed42Earth.ToTerrainArray())
            {
                earth42Counts[t] = earth42Counts.GetValueOrDefault(t) + 1;
            }

            Assert.That(earth42Counts[TerrainKind.Ocean], Is.EqualTo(11654));
            Assert.That(earth42Counts[TerrainKind.Coast], Is.EqualTo(1307));
            Assert.That(earth42Counts[TerrainKind.Forest], Is.EqualTo(939));
            Assert.That(earth42Counts[TerrainKind.Grassland], Is.EqualTo(836));
            Assert.That(earth42Counts[TerrainKind.Plains], Is.EqualTo(645));
            Assert.That(earth42Counts[TerrainKind.Jungle], Is.EqualTo(577));
            Assert.That(earth42Counts[TerrainKind.Hills], Is.EqualTo(470));
            Assert.That(earth42Counts[TerrainKind.Mountain], Is.EqualTo(119));
            Assert.That(earth42Counts[TerrainKind.Desert], Is.EqualTo(164));
            Assert.That(earth42Counts[TerrainKind.DesertDunes], Is.EqualTo(202));
            Assert.That(earth42Counts[TerrainKind.Glacier], Is.EqualTo(220));
            Assert.That(earth42Counts[TerrainKind.Snow], Is.EqualTo(2365));
            Assert.That(earth42Counts[TerrainKind.Tundra], Is.EqualTo(886));

            // V4 Mars: dramatically lower mountain density (<= 10%), vast rust plains/dunes (>= 65%), volcano & polar ice caps.
            PlanetMap marsMap = PlanetMapGenerator.Generate(
                giantDims,
                PlanetKind.Mars,
                new WorldSeed(0x4D41_5253UL),
                includeSampleBorder: false,
                bodyKind: PlanetBodyKind.DesertWorld,
                generationVersion: WorldGenerationVersion.CurrentV4);
            TerrainKind[] marsTiles = marsMap.ToTerrainArray();
            var marsCounts = new Dictionary<TerrainKind, int>();
            foreach (TerrainKind t in marsTiles)
            {
                marsCounts[t] = marsCounts.GetValueOrDefault(t) + 1;
            }

            int marsMountains = marsCounts.GetValueOrDefault(TerrainKind.Mountain);
            int marsPlainsAndDunes = marsCounts.GetValueOrDefault(TerrainKind.Desert) + marsCounts.GetValueOrDefault(TerrainKind.DesertDunes);
            Assert.That(marsTiles.Count(static t => t.IsWaterTerrain()), Is.Zero);
            Assert.That(marsMountains, Is.InRange(10, (giantDims.TotalTiles * 10) / 100));
            Assert.That(marsPlainsAndDunes, Is.GreaterThanOrEqualTo((giantDims.TotalTiles * 65) / 100));
            Assert.That(marsCounts[TerrainKind.Desert], Is.EqualTo(4760));
            Assert.That(marsCounts[TerrainKind.DesertDunes], Is.EqualTo(11303));
            Assert.That(marsCounts[TerrainKind.Hills], Is.EqualTo(863));
            Assert.That(marsCounts[TerrainKind.Mountain], Is.EqualTo(33));
            Assert.That(marsCounts[TerrainKind.Volcano], Is.EqualTo(1));
            Assert.That(marsCounts[TerrainKind.Snow], Is.EqualTo(3371));
            Assert.That(marsCounts[TerrainKind.Glacier], Is.EqualTo(149));

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                PlanetMapGenerator.Generate(
                    new HexMapDimensions(24, 16, wrapsEastWest: true),
                    PlanetKind.EarthLike,
                    WorldSeed.Default,
                    generationVersion: WorldGenerationVersion.None));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _ = new MultiScaleCampaignSession(WorldSeed.Default, generationVersion: WorldGenerationVersion.None));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                GalaxyGenerator.Generate(galDims, WorldSeed.Default, WorldGenerationVersion.None));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                StarSystemGenerator.GenerateHomeSystem(sysDims, WorldSeed.Default, WorldGenerationVersion.None));
            Assert.That(v4Campaign.HomePlanetSession.GenerationVersion, Is.EqualTo(WorldGenerationVersion.CurrentV4));

            // Additional Mars seeds exercising cylindrical rift/shield wrap branches cleanly.
            foreach (ulong marsSeed in new[] { WorldSeed.Default.Value, 999UL })
            {
                PlanetMap altMars = PlanetMapGenerator.Generate(
                    new HexMapDimensions(48, 30, wrapsEastWest: true),
                    PlanetKind.Mars,
                    new WorldSeed(marsSeed),
                    includeSampleBorder: false,
                    bodyKind: PlanetBodyKind.DesertWorld,
                    generationVersion: WorldGenerationVersion.CurrentV4);
                TerrainKind[] altTiles = altMars.ToTerrainArray();
                Assert.That(altTiles.Count(static t => t == TerrainKind.Mountain), Is.LessThanOrEqualTo(144));
                Assert.That(altTiles, Does.Contain(TerrainKind.Volcano));
            }

            // V4 Moon: ZERO spiky mountains, ~45% Maria (DesertDunes), ~45% Regolith (Desert), ~10% uplands (Hills).
            PlanetMap moonMap = PlanetMapGenerator.Generate(
                giantDims,
                PlanetKind.AridMars,
                new WorldSeed(7001UL),
                includeSampleBorder: false,
                bodyKind: PlanetBodyKind.Moon,
                generationVersion: WorldGenerationVersion.CurrentV4);
            TerrainKind[] moonTiles = moonMap.ToTerrainArray();
            Assert.That(moonTiles.Count(static t => t == TerrainKind.Mountain), Is.Zero);
            Assert.That(moonTiles.Count(static t => t == TerrainKind.DesertDunes), Is.GreaterThanOrEqualTo((giantDims.TotalTiles * 25) / 100));
            Assert.That(moonTiles.Count(static t => t == TerrainKind.Desert), Is.GreaterThanOrEqualTo((giantDims.TotalTiles * 25) / 100));
            Assert.That(moonTiles.Count(static t => t == TerrainKind.Hills), Is.GreaterThanOrEqualTo((giantDims.TotalTiles * 4) / 100));
            Assert.That(moonTiles.Count(static t => t.IsWaterTerrain()), Is.Zero);
        }
    }

    [Test]
    public void MountainFoothillsOnlyApplyToLargeV4EarthLikeWorldsAndPreserveNonCandidateNeighbors()
    {
        var largeDims = new HexMapDimensions(48, 30, wrapsEastWest: true);
        var smallDims = new HexMapDimensions(40, 30, wrapsEastWest: true);
        var nonWrappingLarge = new HexMapDimensions(42, 30, wrapsEastWest: false);

        PlanetMap v3Earth = PlanetMapGenerator.Generate(largeDims, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV3);
        PlanetMap v4Earth = PlanetMapGenerator.Generate(largeDims, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV4);
        PlanetMap smallV4Earth = PlanetMapGenerator.Generate(smallDims, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV4);
        PlanetMap smallV3Earth = PlanetMapGenerator.Generate(smallDims, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV3);
        PlanetMap nonWrappingV3 = PlanetMapGenerator.Generate(nonWrappingLarge, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV3);
        PlanetMap nonWrappingV4 = PlanetMapGenerator.Generate(nonWrappingLarge, PlanetKind.EarthLike, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV4);
        PlanetMap iceWorldV3 = PlanetMapGenerator.Generate(largeDims, PlanetKind.IceWorld, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV3);
        PlanetMap iceWorldV4 = PlanetMapGenerator.Generate(largeDims, PlanetKind.IceWorld, WorldSeed.Default, generationVersion: WorldGenerationVersion.CurrentV4);

        (int convertedFlatNeighbors, int preservedProtectedNeighbors) = AssertFoothillsDifference(largeDims, v3Earth, v4Earth);
        (int nonWrappingConverted, int _) = AssertFoothillsDifference(nonWrappingLarge, nonWrappingV3, nonWrappingV4);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(convertedFlatNeighbors, Is.GreaterThan(0));
            Assert.That(preservedProtectedNeighbors, Is.GreaterThan(0));
            Assert.That(smallV4Earth.ToTerrainArray(), Is.EqualTo(smallV3Earth.ToTerrainArray()));
            Assert.That(nonWrappingConverted, Is.GreaterThan(0));
            Assert.That(iceWorldV4.ToTerrainArray(), Is.EqualTo(iceWorldV3.ToTerrainArray()));
        }
    }

    private static (int ConvertedFlatNeighbors, int PreservedProtectedNeighbors) AssertFoothillsDifference(
        HexMapDimensions dims,
        PlanetMap v3Map,
        PlanetMap v4Map)
    {
        int convertedFlatNeighbors = 0;
        int preservedProtectedNeighbors = 0;
        for (int r = 0; r < dims.Height; r++)
        {
            for (int c = 0; c < dims.Width; c++)
            {
                HexCoord coord = HexCoord.FromOffset(c, r);
                TerrainKind t3 = v3Map.GetTerrain(c, r);
                TerrainKind t4 = v4Map.GetTerrain(c, r);
                if (t3 != t4)
                {
                    Assert.That(t4, Is.EqualTo(TerrainKind.Hills));
                    Assert.That(t3, Is.AnyOf(TerrainKind.Grassland, TerrainKind.Plains, TerrainKind.Desert, TerrainKind.Tundra));
                    bool bordersMountain = false;
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (dims.TryResolveNeighbor(coord, dir, out HexCoord nb) &&
                            v3Map.GetTerrain(nb) == TerrainKind.Mountain)
                        {
                            bordersMountain = true;
                            break;
                        }
                    }

                    Assert.That(bordersMountain, Is.True, $"Converted tile ({c},{r}) must border a Mountain.");
                    convertedFlatNeighbors++;
                }

                if (t3 == TerrainKind.Mountain)
                {
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (!dims.TryResolveNeighbor(coord, dir, out HexCoord nb))
                        {
                            continue;
                        }

                        TerrainKind nb3 = v3Map.GetTerrain(nb);
                        if (nb3 is TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Marsh or TerrainKind.Coast or TerrainKind.Ocean or TerrainKind.Snow or TerrainKind.Glacier)
                        {
                            Assert.That(v4Map.GetTerrain(nb), Is.EqualTo(nb3));
                            preservedProtectedNeighbors++;
                        }
                    }
                }
            }
        }

        return (convertedFlatNeighbors, preservedProtectedNeighbors);
    }

    [Test]
    public void DeterministicIntegerSqrtAndSolGoldenLayoutRemainExact()
    {
        var sysDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        StarSystemMap sol = StarSystemGenerator.GenerateHomeSystem(sysDims, WorldSeed.Default, WorldGenerationVersion.CurrentV3);

        var objectCounts = new Dictionary<SpaceObjectKind, int>();
        HexCoord? gateCoord = null;
        for (int r = 0; r < sysDims.Height; r++)
        {
            for (int c = 0; c < sysDims.Width; c++)
            {
                SpaceObjectKind kind = sol.GetObject(c, r);
                objectCounts[kind] = objectCounts.GetValueOrDefault(kind) + 1;
                if (kind == SpaceObjectKind.JumpGate)
                {
                    gateCoord = HexCoord.FromOffset(c, r);
                }
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(DeterministicNoise.IntegerSqrt(-5L), Is.Zero);
            Assert.That(DeterministicNoise.IntegerSqrt(0L), Is.Zero);
            Assert.That(DeterministicNoise.IntegerSqrt(1L), Is.EqualTo(1L));
            Assert.That(DeterministicNoise.IntegerSqrt(3L), Is.EqualTo(1L));
            Assert.That(DeterministicNoise.IntegerSqrt(15L), Is.EqualTo(3L));
            Assert.That(DeterministicNoise.IntegerSqrt(16L), Is.EqualTo(4L));
            Assert.That(DeterministicNoise.IntegerSqrt(1_000_000L), Is.EqualTo(1_000L));
            Assert.That(DeterministicNoise.IntegerSqrt(90_000_000_000L), Is.EqualTo(300_000L));
            Assert.That(DeterministicNoise.IntegerSqrt((1L << 32) - 1L), Is.EqualTo(65_535L));

            Assert.That(sol.SunCoord, Is.EqualTo(new HexCoord(7, 14)));
            Assert.That(sol.EarthCoord, Is.EqualTo(new HexCoord(11, 10)));
            Assert.That(sol.MoonCoord, Is.EqualTo(new HexCoord(11, 9)));
            Assert.That(sol.MarsCoord, Is.EqualTo(new HexCoord(11, 8)));
            Assert.That(sol.Planets.Single(p => p.Name == "Mercury").SystemCoord, Is.EqualTo(new HexCoord(9, 13)));
            Assert.That(sol.Planets.Single(p => p.Name == "Venus").SystemCoord, Is.EqualTo(new HexCoord(7, 17)));
            Assert.That(sol.Planets.Single(p => p.Name == "Jupiter").SystemCoord, Is.EqualTo(new HexCoord(0, 15)));
            Assert.That(sol.Planets.Single(p => p.Name == "Saturn").SystemCoord, Is.EqualTo(new HexCoord(13, 17)));
            Assert.That(sol.Planets.Single(p => p.Name == "Uranus").SystemCoord, Is.EqualTo(new HexCoord(5, 6)));
            Assert.That(sol.Planets.Single(p => p.Name == "Neptune").SystemCoord, Is.EqualTo(new HexCoord(-4, 23)));
            Assert.That(gateCoord, Is.EqualTo(new HexCoord(0, 0)));
            Assert.That(objectCounts[SpaceObjectKind.AsteroidBelt], Is.EqualTo(13));
            Assert.That(objectCounts[SpaceObjectKind.Nebula], Is.EqualTo(44));

            // Compact 15x11 (height-constrained) and tall 15x22 (width-constrained) golden coordinates + 14x11 / 15x10 fallback boundary.
            StarSystemMap compactSol = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(15, 11, wrapsEastWest: false), WorldSeed.Default, WorldGenerationVersion.CurrentV3);
            Assert.That(compactSol.SunCoord, Is.EqualTo(new HexCoord(5, 5)));
            Assert.That(compactSol.EarthCoord, Is.EqualTo(new HexCoord(7, 3)));
            Assert.That(compactSol.MoonCoord, Is.EqualTo(new HexCoord(7, 2)));
            Assert.That(compactSol.MarsCoord, Is.EqualTo(new HexCoord(6, 2)));
            Assert.That(compactSol.Planets.Single(p => p.Name == "Mercury").SystemCoord, Is.EqualTo(new HexCoord(6, 4)));
            Assert.That(compactSol.Planets.Single(p => p.Name == "Venus").SystemCoord, Is.EqualTo(new HexCoord(4, 7)));
            Assert.That(compactSol.Planets.Single(p => p.Name == "Jupiter").SystemCoord, Is.EqualTo(new HexCoord(2, 5)));
            Assert.That(compactSol.Planets.Single(p => p.Name == "Saturn").SystemCoord, Is.EqualTo(new HexCoord(7, 7)));
            Assert.That(compactSol.Planets.Single(p => p.Name == "Uranus").SystemCoord, Is.EqualTo(new HexCoord(5, 1)));
            Assert.That(compactSol.Planets.Single(p => p.Name == "Neptune").SystemCoord, Is.EqualTo(new HexCoord(0, 8)));

            StarSystemMap tallSol = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(15, 22, wrapsEastWest: false), WorldSeed.Default, WorldGenerationVersion.CurrentV3);
            Assert.That(tallSol.SunCoord, Is.EqualTo(new HexCoord(2, 11)));
            Assert.That(tallSol.EarthCoord, Is.EqualTo(new HexCoord(4, 8)));
            Assert.That(tallSol.MoonCoord, Is.EqualTo(new HexCoord(4, 7)));
            Assert.That(tallSol.MarsCoord, Is.EqualTo(new HexCoord(2, 8)));
            Assert.That(tallSol.Planets.Single(p => p.Name == "Mercury").SystemCoord, Is.EqualTo(new HexCoord(3, 10)));
            Assert.That(tallSol.Planets.Single(p => p.Name == "Venus").SystemCoord, Is.EqualTo(new HexCoord(1, 13)));
            Assert.That(tallSol.Planets.Single(p => p.Name == "Jupiter").SystemCoord, Is.EqualTo(new HexCoord(-2, 11)));
            Assert.That(tallSol.Planets.Single(p => p.Name == "Saturn").SystemCoord, Is.EqualTo(new HexCoord(6, 12)));
            Assert.That(tallSol.Planets.Single(p => p.Name == "Uranus").SystemCoord, Is.EqualTo(new HexCoord(0, 7)));
            Assert.That(tallSol.Planets.Single(p => p.Name == "Neptune").SystemCoord, Is.EqualTo(new HexCoord(-4, 17)));

            StarSystemMap tooNarrow = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(14, 11, wrapsEastWest: false), WorldSeed.Default, WorldGenerationVersion.CurrentV3);
            StarSystemMap tooShort = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(15, 10, wrapsEastWest: false), WorldSeed.Default, WorldGenerationVersion.CurrentV3);
            Assert.That(tooNarrow.Planets.Select(p => p.Name), Does.Not.Contain("Neptune"));
            Assert.That(tooShort.Planets.Select(p => p.Name), Does.Not.Contain("Neptune"));
        }
    }

    [Test]
    public void JupiterAndProceduralEarthLikePlanetsDoNotCopyHomeEarthTemplate()
    {
        var planetDims = new HexMapDimensions(96, 48, wrapsEastWest: true);
        var sysDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        var galaxyDims = new HexMapDimensions(32, 24, wrapsEastWest: false);
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, planetDims, sysDims, galaxyDims, rivalCount: 0);

        Planet jupiter = campaign.Universe.HomeStarSystem.Planets.Single(p => p.Name == "Jupiter");
        PlanetMap jupiterMap = jupiter.Map.UnderlyingMap;
        PlanetMap proceduralEarthLike = PlanetMapGenerator.Generate(
            planetDims,
            PlanetKind.EarthLike,
            new WorldSeed(WorldSeed.Default.Value),
            useEarthTemplate: false);
        PlanetMap homeEarth = campaign.HomePlanetMap;

        Assert.That(jupiter.GenerationKind, Is.Not.EqualTo(PlanetKind.EarthLike));
        Assert.That(jupiter.BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));

        int oceanMatchesAgainstAtlantic = CountOceanInWindow(proceduralEarthLike, planetDims, colStart: 36, colEnd: 44, rowStart: 12, rowEnd: 36);
        int differingTiles = 0;
        for (int row = 0; row < planetDims.Height; row++)
        {
            for (int col = 0; col < planetDims.Width; col++)
            {
                if (proceduralEarthLike.GetTerrain(col, row) != homeEarth.GetTerrain(col, row))
                {
                    differingTiles++;
                }

                if (jupiterMap.GetTerrain(col, row) != homeEarth.GetTerrain(col, row))
                {
                    differingTiles++;
                }
            }
        }

        Assert.That(differingTiles, Is.GreaterThan(planetDims.TotalTiles / 2));
        Assert.That(oceanMatchesAgainstAtlantic, Is.GreaterThan(0));
    }

    [TestCase(15, 11)]
    [TestCase(24, 24)]
    [TestCase(28, 28)]
    public void CurrentV3HomeSolSystemHasAllEightRealPlanetsInStrictOrbitalOrderAcrossSizesAndSeeds(int width, int height)
    {
        var sysDims = new HexMapDimensions(width, height, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(24, 16, wrapsEastWest: true);
        var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);
        ulong[] seeds = [WorldSeed.Default.Value, 2026120938UL, 42UL];
        string[] expectedOrderedNames = ["Mercury", "Venus", "Earth", "Mars", "Jupiter", "Saturn", "Uranus", "Neptune"];

        using (Assert.EnterMultipleScope())
        {
            foreach (ulong seedValue in seeds)
            {
                var seed = new WorldSeed(seedValue);
                StarSystemMap solMap = StarSystemGenerator.GenerateHomeSystem(sysDims, seed, WorldGenerationVersion.CurrentV3);

                Assert.That(solMap.Planets, Has.Count.EqualTo(8));
                Assert.That(solMap.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(4));
                Assert.That(solMap.EarthCoord.DistanceTo(solMap.MarsCoord!.Value), Is.InRange(1, 3));
                Assert.That(solMap.EarthCoord.DistanceTo(solMap.MoonCoord), Is.EqualTo(1));

                (double SunX, double SunZ) = ToWorldPlane(solMap.SunCoord);
                double previousRadius = 0.0;
                foreach (string expectedName in expectedOrderedNames)
                {
                    PlanetDescriptor? p = solMap.Planets.FirstOrDefault(x => x.Name == expectedName);
                    Assert.That(p, Is.Not.Null, $"Missing Sol planet {expectedName} for {width}x{height} seed {seedValue}");
                    (double px, double pz) = ToWorldPlane(p!.SystemCoord);
                    double r = Math.Sqrt(((px - SunX) * (px - SunX)) + ((pz - SunZ) * (pz - SunZ)));
                    Assert.That(r, Is.GreaterThan(previousRadius), $"Expected {expectedName} orbit radius ({r:F3}) > previous ({previousRadius:F3}) for {width}x{height} seed {seedValue}");
                    previousRadius = r;
                }
            }

            if (width == 28 && height == 28)
            {
                GalaxyMap galaxy = GalaxyGenerator.Generate(galDims, WorldSeed.Default, WorldGenerationVersion.CurrentV3);
                StarSystemMap solMap = StarSystemGenerator.GenerateHomeSystem(sysDims, WorldSeed.Default, WorldGenerationVersion.CurrentV3);
                PlanetMap earthMap = solMap.Planets[0].GenerateMap(planetDims, includeSampleBorder: true);
                UniverseModel universe = UniverseBuilder.Build(WorldSeed.Default, galaxy, solMap, earthMap, generationVersion: WorldGenerationVersion.CurrentV3);
                StarSystem sol = universe.HomeStarSystem;

                Assert.That(sol.Name, Is.EqualTo("Sol"));
                Assert.That(sol.Planets, Has.Count.EqualTo(9)); // 8 planets + Luna
                Assert.That(sol.Planets.Single(p => p.Name == "Mercury").BodyKind, Is.EqualTo(PlanetBodyKind.Barren));
                Assert.That(sol.Planets.Single(p => p.Name == "Venus").BodyKind, Is.EqualTo(PlanetBodyKind.Volcanic));
                Assert.That(sol.Planets.Single(p => p.Name == "Earth").BodyKind, Is.EqualTo(PlanetBodyKind.Terrestrial));
                Assert.That(sol.Planets.Single(p => p.Name == "Luna").BodyKind, Is.EqualTo(PlanetBodyKind.Moon));
                Assert.That(sol.Planets.Single(p => p.Name == "Mars").BodyKind, Is.EqualTo(PlanetBodyKind.DesertWorld));
                Assert.That(sol.Planets.Single(p => p.Name == "Jupiter").BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
                Assert.That(sol.Planets.Single(p => p.Name == "Saturn").BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
                Assert.That(sol.Planets.Single(p => p.Name == "Uranus").BodyKind, Is.EqualTo(PlanetBodyKind.IceWorld));
                Assert.That(sol.Planets.Single(p => p.Name == "Neptune").BodyKind, Is.EqualTo(PlanetBodyKind.IceWorld));
            }

            Assert.That(PlanetBodyKind.Volcanic.SupportsWeather(), Is.True);
            Assert.That(PlanetBodyKind.Volcanic.SupportsBlizzards(), Is.False);
            Assert.That(PlanetBodyKind.Volcanic.SupportsRivers(PlanetKind.VolcanicToxic), Is.False);
            Assert.That(PlanetBodyKind.Volcanic.SupportsLivingDeposits(PlanetKind.VolcanicToxic), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => ((PlanetBodyKind)99).SupportsWeather());

            // LegacyV1 and CurrentV2 preserve exact historical home system coordinates.
            StarSystemMap legacyV1Sol = StarSystemGenerator.GenerateHomeSystem(
                new HexMapDimensions(24, 24, wrapsEastWest: false),
                new WorldSeed(2026120938UL),
                WorldGenerationVersion.LegacyV1);
            StarSystemMap legacyV2Sol = StarSystemGenerator.GenerateHomeSystem(
                new HexMapDimensions(24, 24, wrapsEastWest: false),
                WorldSeed.Default,
                WorldGenerationVersion.CurrentV2);
            Assert.That(legacyV1Sol.EarthCoord, Is.EqualTo(new HexCoord(9, 5)));
            Assert.That(legacyV2Sol.EarthCoord, Is.EqualTo(new HexCoord(3, 17)));
            Assert.That(legacyV2Sol.Planets.Select(p => p.Name), Does.Not.Contain("Neptune"));
        }
    }

    [Test]
    public void EnsureLargeContinentCountSplitsSupercontinentsAndTrimsExcessContinents()
    {
        var dims = new HexMapDimensions(24, 16, wrapsEastWest: true);
        var isLand = new bool[dims.TotalTiles];
        var elev = new long[dims.TotalTiles];

        // Build one huge N-S supercontinent across rows 2..13, cols 4..19 -> splits along N-S lowest-elevation channel.
        int superLandBefore = 0;
        for (int r = 2; r <= 13; r++)
        {
            for (int c = 4; c <= 19; c++)
            {
                int idx = (r * dims.Width) + c;
                isLand[idx] = true;
                elev[idx] = c == 11 ? 100L : 1000L;
                superLandBefore++;
            }
        }

        PlanetMapGenerator.EnsureLargeContinentCount(dims, isLand, elev, enforcePolarWater: true, minContinentTiles: 20, minContinents: 2, maxContinents: 4);
        int superLandAfter = isLand.Count(static x => x);

        // Build a full E-W equatorial ring spanning all columns -> N-S split fails so latitudinal carve runs.
        var fullBandLand = new bool[dims.TotalTiles];
        var fullBandElev = new long[dims.TotalTiles];
        int bandLandBefore = 0;
        for (int r = 3; r <= 12; r++)
        {
            for (int c = 0; c < dims.Width; c++)
            {
                int idx = (r * dims.Width) + c;
                fullBandLand[idx] = true;
                fullBandElev[idx] = r == 8 ? 10L : 900L;
                bandLandBefore++;
            }
        }

        PlanetMapGenerator.EnsureLargeContinentCount(dims, fullBandLand, fullBandElev, enforcePolarWater: true, minContinentTiles: 20, minContinents: 2, maxContinents: 4);
        int bandLandAfter = fullBandLand.Count(static x => x);

        // Also exercise trimming when largeCount > maxContinents (7 separate islands >= 10 tiles).
        var manyLand = new bool[dims.TotalTiles];
        var manyElev = new long[dims.TotalTiles];
        for (int island = 0; island < 7; island++)
        {
            int startCol = island * 3;
            for (int r = 2; r <= 6; r++)
            {
                for (int c = startCol; c <= startCol + 1; c++)
                {
                    int idx = (r * dims.Width) + c;
                    manyLand[idx] = true;
                    manyElev[idx] = (r * 10L) + c;
                }
            }
        }

        PlanetMapGenerator.EnsureLargeContinentCount(dims, manyLand, manyElev, enforcePolarWater: true, minContinentTiles: 10, minContinents: 2, maxContinents: 5);

        Assert.That(superLandAfter, Is.LessThan(superLandBefore));
        Assert.That(bandLandAfter, Is.LessThan(bandLandBefore));
        Assert.That(manyLand.Count(static x => x), Is.LessThan(70));
    }

    [Test]
    public void VersionBoundariesAndDescriptorTemplateOverridesBehaveExactly()
    {
        var dims = new HexMapDimensions(48, 28, wrapsEastWest: true);
        var descriptor = new PlanetDescriptor(
            Id: 0,
            Name: "Earth",
            Kind: PlanetKind.EarthLike,
            SystemCoord: new HexCoord(0, 0),
            PlanetSeed: WorldSeed.Default,
            BodyKind: PlanetBodyKind.Terrestrial,
            UseEarthTemplate: true);

        PlanetMap inherited = descriptor.GenerateMap(dims, includeSampleBorder: false, PlanetBodyKind.Terrestrial, WorldGenerationVersion.CurrentV3, useEarthTemplate: null);
        PlanetMap overridden = descriptor.GenerateMap(dims, includeSampleBorder: false, PlanetBodyKind.Terrestrial, WorldGenerationVersion.CurrentV3, useEarthTemplate: false);
        Assert.That(CountTerrainDifferences(inherited, overridden, dims), Is.GreaterThan(300));

        var homeV3 = new Planet(0, "Earth", WorldSeed.Default, new HexCoord(0, 0), PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, dims, isHomeworld: true, generationVersion: WorldGenerationVersion.CurrentV3);
        var homeV2 = new Planet(0, "EarthV2", WorldSeed.Default, new HexCoord(0, 0), PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, dims, isHomeworld: true, generationVersion: WorldGenerationVersion.CurrentV2);
        var outerV3 = new Planet(1, "OuterEarth", WorldSeed.Default, new HexCoord(0, 0), PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, dims, isHomeworld: false, generationVersion: WorldGenerationVersion.CurrentV3);

        Assert.That(CountTerrainDifferences(homeV3.Map.UnderlyingMap, homeV2.Map.UnderlyingMap, dims), Is.GreaterThan(300));
        Assert.That(CountTerrainDifferences(homeV3.Map.UnderlyingMap, outerV3.Map.UnderlyingMap, dims), Is.GreaterThan(300));
        Assert.That(CountTerrainDifferences(homeV2.Map.UnderlyingMap, outerV3.Map.UnderlyingMap, dims), Is.Zero);

        Assert.That(WeatherSimulation.ComputeTargetCounts(1600, allowBlizzards: true, WorldGenerationVersion.LegacyV1), Is.EqualTo((2, 1, 1, 0)));
        Assert.That(WeatherSimulation.ComputeTargetCounts(1600, allowBlizzards: true, WorldGenerationVersion.CurrentV2), Is.EqualTo((2, 2, 1, 2)));
        Assert.That(WeatherSimulation.ComputeTargetCounts(1600, allowBlizzards: true, WorldGenerationVersion.CurrentV3), Is.EqualTo((2, 2, 1, 2)));

        var sysDims = new HexMapDimensions(24, 24, wrapsEastWest: false);
        bool sawV1VsV2SunCountDiff = false;
        for (ulong s = 1; s <= 40; s++)
        {
            var outerSeed = new WorldSeed(s);
            HexCoord[] v1Suns = UniverseBuilder.BuildOuterSunCoords(outerSeed, sysDims, WorldGenerationVersion.LegacyV1);
            HexCoord[] v2Suns = UniverseBuilder.BuildOuterSunCoords(outerSeed, sysDims, WorldGenerationVersion.CurrentV2);
            HexCoord[] v3Suns = UniverseBuilder.BuildOuterSunCoords(outerSeed, sysDims, WorldGenerationVersion.CurrentV3);
            Assert.That(v3Suns, Is.EqualTo(v2Suns));
            if (v1Suns.Length != v2Suns.Length)
            {
                sawV1VsV2SunCountDiff = true;
            }
        }

        Assert.That(sawV1VsV2SunCountDiff, Is.True);
    }

    private static List<int> MeasureLandComponentSizes(PlanetMap map, HexMapDimensions dims)
    {
        var sizes = new List<int>();
        var visited = new HashSet<HexCoord>();
        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                HexCoord start = HexCoord.FromOffset(col, row);
                if (map.GetTerrain(col, row).IsWaterTerrain() || !visited.Add(start))
                {
                    continue;
                }

                int count = 0;
                var queue = new Queue<HexCoord>();
                queue.Enqueue(start);
                while (queue.TryDequeue(out HexCoord cur))
                {
                    count++;
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (!dims.TryResolveNeighbor(cur, dir, out HexCoord next))
                        {
                            continue;
                        }

                        (int nc, int nr) = next.ToOffset();
                        if (!map.GetTerrain(nc, nr).IsWaterTerrain() && visited.Add(next))
                        {
                            queue.Enqueue(next);
                        }
                    }
                }

                sizes.Add(count);
            }
        }

        sizes.Sort((a, b) => b.CompareTo(a));
        return sizes;
    }

    private static int CountLandInWindow(PlanetMap map, HexMapDimensions dims, int colStart, int colEnd, int rowStart, int rowEnd)
    {
        int count = 0;
        for (int row = Math.Max(0, rowStart); row <= Math.Min(dims.Height - 1, rowEnd); row++)
        {
            for (int col = Math.Max(0, colStart); col <= Math.Min(dims.Width - 1, colEnd); col++)
            {
                if (!map.GetTerrain(col, row).IsWaterTerrain())
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static int CountOceanInWindow(PlanetMap map, HexMapDimensions dims, int colStart, int colEnd, int rowStart, int rowEnd)
    {
        int count = 0;
        for (int row = Math.Max(0, rowStart); row <= Math.Min(dims.Height - 1, rowEnd); row++)
        {
            for (int col = Math.Max(0, colStart); col <= Math.Min(dims.Width - 1, colEnd); col++)
            {
                if (map.GetTerrain(col, row).IsWaterTerrain())
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static int CountTerrainDifferences(PlanetMap a, PlanetMap b, HexMapDimensions dims)
    {
        int diffs = 0;
        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                if (a.GetTerrain(col, row) != b.GetTerrain(col, row))
                {
                    diffs++;
                }
            }
        }

        return diffs;
    }

    private static (double X, double Z) ToWorldPlane(HexCoord coord) =>
        (Sqrt3 * (coord.Q + (0.5 * coord.R)), 1.5 * coord.R);
}
