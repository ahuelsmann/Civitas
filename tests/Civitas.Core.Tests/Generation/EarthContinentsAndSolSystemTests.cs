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
internal sealed partial class EarthContinentsAndSolSystemTests
{
    private const double Sqrt3 = 1.7320508075688772;
    private static readonly int[] ExpectedOuterStarCounts = [1, 2, 3];

    [Test]
    public void Earth256x128And320x160ProduceUnstretched2To1ContinentsAndPreserveMarsAndMoon()
    {
        HexMapDimensions earthDims = HexMapDimensions.Earth;
        HexMapDimensions earthLargeDims = HexMapDimensions.EarthLarge;
        var legacyDims = new HexMapDimensions(160, 128, wrapsEastWest: true);
        var sysDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);

        IReadOnlyList<string> templateRows = PlanetMapGenerator.GetEarthTemplateRows();
        Assert.That(templateRows, Has.Count.EqualTo(80));
        foreach (string row in templateRows)
        {
            Assert.That(row.Length, Is.EqualTo(160));
        }

        // Verify hex-grid aspect ratio compensation: equal 10-degree spans across [-60..+70] map to equal world XZ units,
        // and full [-90..+90] poles remain unclipped.
        foreach (HexMapDimensions dims in new[] { earthDims, earthLargeDims })
        {
            (double lon0Col, double lat0Row) = PlanetMapGenerator.ProjectEarthLonLatToOffset(0.0, 0.0, dims);
            (double lon10Col, double lat10Row) = PlanetMapGenerator.ProjectEarthLonLatToOffset(10.0, 10.0, dims);
            double worldDx = Math.Abs(lon10Col - lon0Col) * Sqrt3;
            double worldDz = Math.Abs(lat10Row - lat0Row) * 1.5;
            Assert.That(worldDx / worldDz, Is.EqualTo(1.0).Within(0.015), $"Hex aspect compensation failed on {dims.Width}x{dims.Height}.");

            (_, double northPoleRow) = PlanetMapGenerator.ProjectEarthLonLatToOffset(0.0, 90.0, dims);
            (_, double northGreenlandRow) = PlanetMapGenerator.ProjectEarthLonLatToOffset(-35.0, 81.5, dims);
            (_, double southPoleRow) = PlanetMapGenerator.ProjectEarthLonLatToOffset(0.0, -90.0, dims);
            Assert.That(northPoleRow, Is.EqualTo(0.0).Within(1e-6));
            Assert.That(northGreenlandRow, Is.InRange(1.5, 6.5));
            Assert.That(southPoleRow, Is.EqualTo(dims.Height - 1.0).Within(1e-6));
        }

        // Legacy squarer 160x128 dimensions also project cleanly without clipping poles.
        (_, double legacyNorthRow) = PlanetMapGenerator.ProjectEarthLonLatToOffset(0.0, 90.0, legacyDims);
        (_, double legacySouthRow) = PlanetMapGenerator.ProjectEarthLonLatToOffset(0.0, -90.0, legacyDims);
        Assert.That(legacyNorthRow, Is.EqualTo(0.0).Within(1e-6));
        Assert.That(legacySouthRow, Is.EqualTo(legacyDims.Height - 1.0).Within(1e-6));

        Assert.Throws<ArgumentNullException>(() => PlanetMapGenerator.ProjectEarthLonLatToOffset(0.0, 0.0, null!));
        (double negLonCol, double negLonRow) = PlanetMapGenerator.ProjectEarthLonLatToOffset(-190.0, 0.0, earthDims);
        (double wrappedLonCol, double wrappedLonRow) = PlanetMapGenerator.ProjectEarthLonLatToOffset(170.0, 0.0, earthDims);
        Assert.That(negLonCol, Is.EqualTo(wrappedLonCol).Within(1e-9));
        Assert.That(negLonRow, Is.EqualTo(wrappedLonRow).Within(1e-9));

        var defaultCampaign = new MultiScaleCampaignSession(WorldSeed.Default, earthDims, sysDims, galDims, rivalCount: 0);
        PlanetMap seed42Earth = PlanetMapGenerator.Generate(earthDims, PlanetKind.EarthLike, new WorldSeed(42UL), useEarthTemplate: true);
        PlanetMap largeEarth320 = PlanetMapGenerator.GenerateParallel(earthLargeDims, PlanetKind.EarthLike, WorldSeed.Default, useEarthTemplate: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(earthDims, Is.EqualTo(new HexMapDimensions(256, 128, wrapsEastWest: true)));
            Assert.That((earthDims.ChunkColumns, earthDims.ChunkRows), Is.EqualTo((8, 4)));
            Assert.That(earthLargeDims, Is.EqualTo(new HexMapDimensions(320, 160, wrapsEastWest: true)));
            Assert.That((earthLargeDims.ChunkColumns, earthLargeDims.ChunkRows), Is.EqualTo((10, 5)));

            PlanetMap[] earthMaps = [defaultCampaign.HomePlanetMap, seed42Earth, largeEarth320];
            foreach (PlanetMap map in earthMaps)
            {
                HexMapDimensions dims = map.Dimensions;
                int northAmerica = CountLandInLonLatWindow(map, dims, -135, -60, 22, 65);
                int southAmerica = CountLandInLonLatWindow(map, dims, -78, -36, -52, 8);
                int europe = CountLandInLonLatWindow(map, dims, -9, 32, 37, 68);
                int africa = CountLandInLonLatWindow(map, dims, -16, 48, -33, 35);
                int asia = CountLandInLonLatWindow(map, dims, 45, 145, 8, 72);
                int australia = CountLandInLonLatWindow(map, dims, 114, 153, -38, -12);
                int greenland = CountLandInLonLatWindow(map, dims, -54, -20, 61, 83);
                int northernGreenland = CountLandInLonLatWindow(map, dims, -48, -20, 79.5, 83);
                int greatBritain = CountLandInLonLatWindow(map, dims, -5.5, 1.5, 51, 58);
                int japan = CountLandInLonLatWindow(map, dims, 130, 145, 32, 45);
                int madagascar = CountLandInLonLatWindow(map, dims, 44, 50, -25, -13);
                int antarctica = CountLandInLonLatWindow(map, dims, -180, 180, -89, -64);

                int englishChannelWater = CountOceanInLonLatWindow(map, dims, -4, 1.5, 48.8, 50.6);
                int gibraltarWater = CountOceanInLonLatWindow(map, dims, -7, -4.5, 35.4, 36.6);
                int mediterraneanWater = CountOceanInLonLatWindow(map, dims, 4, 32, 32.5, 39);
                int mozambiqueChannel = CountOceanInLonLatWindow(map, dims, 39.5, 43.5, -22, -14);
                int atlanticOcean = CountOceanInLonLatWindow(map, dims, -45, -18, 5, 45);
                int pacificOcean = CountOceanInLonLatWindow(map, dims, -170, -120, -30, 30);

                double scaleFactor = dims.TotalTiles / (double)earthDims.TotalTiles;
                Assert.That(northAmerica, Is.GreaterThanOrEqualTo((int)(850 * scaleFactor)));
                Assert.That(southAmerica, Is.GreaterThanOrEqualTo((int)(620 * scaleFactor)));
                Assert.That(europe, Is.GreaterThanOrEqualTo((int)(380 * scaleFactor)));
                Assert.That(africa, Is.GreaterThanOrEqualTo((int)(1100 * scaleFactor)));
                Assert.That(asia, Is.GreaterThanOrEqualTo((int)(2000 * scaleFactor)));
                Assert.That(australia, Is.GreaterThanOrEqualTo((int)(280 * scaleFactor)));
                Assert.That(greenland, Is.GreaterThanOrEqualTo((int)(160 * scaleFactor)));
                Assert.That(northernGreenland, Is.GreaterThanOrEqualTo((int)(8 * scaleFactor)));
                Assert.That(greatBritain, Is.GreaterThanOrEqualTo((int)(12 * scaleFactor)));
                Assert.That(japan, Is.GreaterThanOrEqualTo((int)(15 * scaleFactor)));
                Assert.That(madagascar, Is.GreaterThanOrEqualTo((int)(15 * scaleFactor)));
                Assert.That(antarctica, Is.GreaterThanOrEqualTo((int)(1800 * scaleFactor)));

                Assert.That(englishChannelWater, Is.GreaterThanOrEqualTo((int)(4 * scaleFactor)));
                Assert.That(gibraltarWater, Is.GreaterThanOrEqualTo((int)(2 * scaleFactor)));
                Assert.That(mediterraneanWater, Is.GreaterThanOrEqualTo((int)(85 * scaleFactor)));
                Assert.That(mozambiqueChannel, Is.GreaterThanOrEqualTo((int)(12 * scaleFactor)));
                Assert.That(atlanticOcean, Is.GreaterThanOrEqualTo((int)(550 * scaleFactor)));
                Assert.That(pacificOcean, Is.GreaterThanOrEqualTo((int)(1400 * scaleFactor)));
                Assert.That(map.RiverPaths.Count, Is.GreaterThanOrEqualTo(12));

                // Arctic Ocean at row 0 remains water while Antarctica reaches the south pole naturally as Snow/Glacier.
                Assert.That(CountOceanInWindow(map, dims, 0, dims.Width - 1, 0, 0), Is.EqualTo(dims.Width));
                Assert.That(map.GetTerrain(0, dims.Height - 1), Is.AnyOf(TerrainKind.Snow, TerrainKind.Glacier));

                // True 6-neighbor connectivity: Panama links Americas; geographically bounded ocean straits; islands exist & stay separated.
                Assert.That(
                    ProbeSixNeighborPath(map, dims, (-100, 38), (-60, -14), static t => !t.IsWaterTerrain()),
                    Is.EqualTo((true, true, true)),
                    "Panama land bridge broken.");
                Assert.That(
                    ProbeSixNeighborPath(map, dims, (-9.5, 36.0), (2.0, 37.0), static t => t.IsWaterTerrain(), (-11.0, 5.0, 34.0, 38.0)),
                    Is.EqualTo((true, true, true)),
                    "Gibraltar strait blocked.");
                Assert.That(
                    ProbeSixNeighborPath(map, dims, (-6.0, 49.5), (3.5, 53.0), static t => t.IsWaterTerrain(), (-7.0, 5.0, 48.0, 54.0)),
                    Is.EqualTo((true, true, true)),
                    "English Channel blocked.");
                Assert.That(
                    ProbeSixNeighborPath(map, dims, (41.0, -25.0), (43.0, -12.0), static t => t.IsWaterTerrain(), (38.0, 46.0, -26.0, -11.0)),
                    Is.EqualTo((true, true, true)),
                    "Mozambique Channel blocked.");

                Assert.That(ProbeSixNeighborPath(map, dims, (-2.0, 53.5), (10.0, 50.0), static t => !t.IsWaterTerrain()), Is.EqualTo((true, true, false)), "Great Britain missing or fused to Europe.");
                Assert.That(ProbeSixNeighborPath(map, dims, (46.5, -19.0), (22.0, 5.0), static t => !t.IsWaterTerrain()), Is.EqualTo((true, true, false)), "Madagascar missing or fused to Africa.");
                Assert.That(ProbeSixNeighborPath(map, dims, (138.0, 36.5), (116.0, 36.0), static t => !t.IsWaterTerrain()), Is.EqualTo((true, true, false)), "Japan missing or fused to Asia.");
                Assert.That(ProbeSixNeighborPath(map, dims, (-42.0, 72.0), (-100.0, 50.0), static t => !t.IsWaterTerrain()), Is.EqualTo((true, true, false)), "Greenland missing or fused to North America.");
                Assert.That(ProbeSixNeighborPath(map, dims, (134.0, -25.0), (102.0, 16.0), static t => !t.IsWaterTerrain()), Is.EqualTo((true, true, false)), "Australia missing or fused to Asia.");

                // East-West antimeridian 6-neighbor wrap continuity for both Antarctica and Chukotka.
                Assert.That(HasSixNeighborAntimeridianLandLink(map, dims, dims.Height - 10, dims.Height - 1), Is.True, "Antarctica antimeridian wrap broken.");
                Assert.That(HasSixNeighborAntimeridianLandLink(map, dims, 6, 22), Is.True, "Chukotka antimeridian wrap broken.");

                // Playable starting tile has passable neighbors and is on land.
                TerrainKind startTerrain = map.GetTerrain(map.StartingSettlerCoord);
                Assert.That(startTerrain.IsPassableByLandUnit(), Is.True);

                // Iconic mountain ranges (Andes, Rockies, Alps, Himalayas) produce Mountain or Hills elevation.
                Assert.That(CountMatchingInLonLatWindow(map, dims, 75, 95, 27, 36, static t => t is TerrainKind.Mountain or TerrainKind.Hills), Is.GreaterThan(0));
                Assert.That(CountMatchingInLonLatWindow(map, dims, -76, -67, -45, 5, static t => t is TerrainKind.Mountain or TerrainKind.Hills), Is.GreaterThan(0));
                Assert.That(CountMatchingInLonLatWindow(map, dims, -128, -105, 33, 60, static t => t is TerrainKind.Mountain or TerrainKind.Hills), Is.GreaterThan(0));
                Assert.That(CountMatchingInLonLatWindow(map, dims, 6, 16, 44.5, 47.5, static t => t is TerrainKind.Mountain or TerrainKind.Hills), Is.GreaterThan(0));

                // Iconic biomes: Sahara desert, Amazon jungle, Congo jungle, Greenland/Antarctica ice.
                Assert.That(CountMatchingInLonLatWindow(map, dims, -12, 30, 16, 30, static t => t is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Oasis), Is.GreaterThan(50));
                Assert.That(CountMatchingInLonLatWindow(map, dims, -70, -50, -12, 4, static t => t == TerrainKind.Jungle), Is.GreaterThan(50));
                Assert.That(CountMatchingInLonLatWindow(map, dims, 13, 27, -5, 4, static t => t == TerrainKind.Jungle), Is.GreaterThan(20));

                // Mountain foothills (#58): mountains on EarthLike V4 that border flat-candidate biomes are ringed by Hills foothills (~75%).
                (int boundaryMountains, int boundaryMountainsWithHills, int totalMountains) = MeasureEarthBoundaryMountains(dims, map);

                Assert.That(totalMountains, Is.GreaterThan(25));
                Assert.That(boundaryMountains, Is.GreaterThan(0));
                Assert.That(boundaryMountainsWithHills, Is.GreaterThanOrEqualTo((boundaryMountains * 75) / 100));

                TerrainKind[] allTerrain = map.ToTerrainArray();
                Assert.That(allTerrain, Does.Contain(TerrainKind.Glacier));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Snow));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Jungle));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Desert));
                Assert.That(allTerrain, Does.Contain(TerrainKind.DesertDunes));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Mountain));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Tundra));
                Assert.That(allTerrain, Does.Contain(TerrainKind.Marsh));
            }

            // Additional seeds at both 256x128 and 320x160 preserve Panama land bridge, Chukotka wrap, and separated islands.
            foreach (HexMapDimensions dims in new[] { earthDims, earthLargeDims })
            {
                foreach (ulong seedVal in new ulong[] { 1UL, 6UL, 8UL, 9UL, 11UL, 12UL, 15UL, 23UL, 128UL, 131UL, 244UL, 314UL, 333UL, 399UL, 405UL })
                {
                    PlanetMap seededEarth = PlanetMapGenerator.GenerateParallel(dims, PlanetKind.EarthLike, new WorldSeed(seedVal), useEarthTemplate: true);
                    Assert.That(
                        ProbeSixNeighborPath(seededEarth, dims, (-100, 38), (-60, -14), static t => !t.IsWaterTerrain()),
                        Is.EqualTo((true, true, true)),
                        $"Panama land bridge broke on {dims.Width}x{dims.Height} for seed {seedVal}.");
                    Assert.That(
                        HasSixNeighborAntimeridianLandLink(seededEarth, dims, 6, 22),
                        Is.True,
                        $"Chukotka antimeridian wrap broke on {dims.Width}x{dims.Height} for seed {seedVal}.");
                    Assert.That(
                        ProbeSixNeighborPath(seededEarth, dims, (138.0, 36.5), (116.0, 36.0), static t => !t.IsWaterTerrain()),
                        Is.EqualTo((true, true, false)),
                        $"Japan island check failed on {dims.Width}x{dims.Height} for seed {seedVal}.");
                    Assert.That(
                        ProbeSixNeighborPath(seededEarth, dims, (-2.0, 53.5), (10.0, 50.0), static t => !t.IsWaterTerrain()),
                        Is.EqualTo((true, true, false)),
                        $"Great Britain island check failed on {dims.Width}x{dims.Height} for seed {seedVal}.");
                }
            }

            // Mars: dramatically lower mountain density (<= 10%), vast rust plains/dunes (>= 65%), volcano & polar ice caps.
            PlanetMap marsMap = PlanetMapGenerator.Generate(
                legacyDims,
                PlanetKind.Mars,
                new WorldSeed(0x4D41_5253UL),
                includeSampleBorder: false,
                bodyKind: PlanetBodyKind.DesertWorld);
            TerrainKind[] marsTiles = marsMap.ToTerrainArray();
            var marsCounts = new Dictionary<TerrainKind, int>();
            foreach (TerrainKind t in marsTiles)
            {
                marsCounts[t] = marsCounts.GetValueOrDefault(t) + 1;
            }

            int marsMountains = marsCounts.GetValueOrDefault(TerrainKind.Mountain);
            int marsPlainsAndDunes = marsCounts.GetValueOrDefault(TerrainKind.Desert) + marsCounts.GetValueOrDefault(TerrainKind.DesertDunes);
            Assert.That(marsTiles.Count(static t => t.IsWaterTerrain()), Is.Zero);
            Assert.That(marsMountains, Is.InRange(10, (legacyDims.TotalTiles * 10) / 100));
            Assert.That(marsPlainsAndDunes, Is.GreaterThanOrEqualTo((legacyDims.TotalTiles * 65) / 100));
            Assert.That(marsCounts[TerrainKind.Desert], Is.EqualTo(4760));
            Assert.That(marsCounts[TerrainKind.DesertDunes], Is.EqualTo(11303));
            Assert.That(marsCounts[TerrainKind.Hills], Is.EqualTo(863));
            Assert.That(marsCounts[TerrainKind.Mountain], Is.EqualTo(33));
            Assert.That(marsCounts[TerrainKind.Volcano], Is.EqualTo(1));
            Assert.That(marsCounts[TerrainKind.Snow], Is.EqualTo(3371));
            Assert.That(marsCounts[TerrainKind.Glacier], Is.EqualTo(149));

            // Additional Mars seeds exercising cylindrical rift/shield wrap branches cleanly.
            foreach (ulong marsSeed in new[] { WorldSeed.Default.Value, 999UL })
            {
                PlanetMap altMars = PlanetMapGenerator.Generate(
                    new HexMapDimensions(48, 30, wrapsEastWest: true),
                    PlanetKind.Mars,
                    new WorldSeed(marsSeed),
                    includeSampleBorder: false,
                    bodyKind: PlanetBodyKind.DesertWorld);
                TerrainKind[] altTiles = altMars.ToTerrainArray();
                Assert.That(altTiles.Count(static t => t == TerrainKind.Mountain), Is.LessThanOrEqualTo(144));
                Assert.That(altTiles, Does.Contain(TerrainKind.Volcano));
            }

            // Moon: ZERO spiky mountains, ~45% Maria (DesertDunes), ~45% Regolith (Desert), ~10% uplands (Hills).
            PlanetMap moonMap = PlanetMapGenerator.Generate(
                legacyDims,
                PlanetKind.AridMars,
                new WorldSeed(7001UL),
                includeSampleBorder: false,
                bodyKind: PlanetBodyKind.Moon);
            TerrainKind[] moonTiles = moonMap.ToTerrainArray();
            Assert.That(moonTiles.Count(static t => t == TerrainKind.Mountain), Is.Zero);
            Assert.That(moonTiles.Count(static t => t == TerrainKind.DesertDunes), Is.GreaterThanOrEqualTo((legacyDims.TotalTiles * 25) / 100));
            Assert.That(moonTiles.Count(static t => t == TerrainKind.Desert), Is.GreaterThanOrEqualTo((legacyDims.TotalTiles * 25) / 100));
            Assert.That(moonTiles.Count(static t => t == TerrainKind.Hills), Is.GreaterThanOrEqualTo((legacyDims.TotalTiles * 4) / 100));
            Assert.That(moonTiles.Count(static t => t.IsWaterTerrain()), Is.Zero);
        }
    }

    [Test]
    public void MountainFoothillsOnlyApplyToLargeEarthLikeWorldsAndPreserveNonCandidateNeighbors()
    {
        var largeDims = new HexMapDimensions(48, 30, wrapsEastWest: true);
        var smallDims = new HexMapDimensions(40, 30, wrapsEastWest: true);
        var nonWrappingLarge = new HexMapDimensions(42, 30, wrapsEastWest: false);

        PlanetMap largeEarth = PlanetMapGenerator.Generate(largeDims, PlanetKind.EarthLike, WorldSeed.Default);
        PlanetMap smallEarth = PlanetMapGenerator.Generate(smallDims, PlanetKind.EarthLike, WorldSeed.Default);
        PlanetMap nonWrappingEarth = PlanetMapGenerator.Generate(nonWrappingLarge, PlanetKind.EarthLike, WorldSeed.Default);
        PlanetMap iceWorld = PlanetMapGenerator.Generate(largeDims, PlanetKind.IceWorld, WorldSeed.Default);

        (int largeBoundaryMtns, int largeWithHills, int largeTotalHills, int largeProtectedNeighbors) = MeasureMountainFoothills(largeDims, largeEarth);
        (int nonWrapBoundaryMtns, int nonWrapWithHills, _, int nonWrapProtectedNeighbors) = MeasureMountainFoothills(nonWrappingLarge, nonWrappingEarth);
        (_, _, int smallTotalHills, _) = MeasureMountainFoothills(smallDims, smallEarth);
        (_, _, int iceTotalHills, _) = MeasureMountainFoothills(largeDims, iceWorld);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(largeBoundaryMtns, Is.GreaterThan(0));
            Assert.That(largeWithHills, Is.GreaterThanOrEqualTo((largeBoundaryMtns * 75) / 100));
            Assert.That(largeProtectedNeighbors, Is.GreaterThan(0));
            Assert.That(largeTotalHills, Is.GreaterThan(smallTotalHills));
            Assert.That(nonWrapBoundaryMtns, Is.GreaterThan(0));
            Assert.That(nonWrapWithHills, Is.GreaterThanOrEqualTo((nonWrapBoundaryMtns * 75) / 100));
            Assert.That(nonWrapProtectedNeighbors, Is.GreaterThan(0));
            // Small (<=1200 tiles) EarthLike and non-EarthLike IceWorld omit foothills, preserving flat/tundra mountain neighbors.
            Assert.That(HasFlatNonHillsMountainNeighbor(smallDims, smallEarth), Is.True);
            Assert.That(HasFlatNonHillsMountainNeighbor(largeDims, iceWorld), Is.True);
            Assert.That(iceTotalHills, Is.LessThan(largeTotalHills));
        }
    }
}
