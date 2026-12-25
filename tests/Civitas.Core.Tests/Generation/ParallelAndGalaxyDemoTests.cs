using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;
using UniverseModel = Civitas.Core.Universe.Universe;

namespace Civitas.Core.Tests.Generation;

[TestFixture]
internal sealed class ParallelAndGalaxyDemoTests
{
    [TestCase(48, 32, true, PlanetKind.EarthLike, false, null, true)]
    [TestCase(48, 32, true, PlanetKind.AridMars, false, PlanetBodyKind.Moon, false)]
    [TestCase(48, 32, true, PlanetKind.IceWorld, false, PlanetBodyKind.IceWorld, false)]
    [TestCase(48, 32, true, PlanetKind.VolcanicToxic, false, PlanetBodyKind.Volcanic, false)]
    [TestCase(16, 12, false, PlanetKind.EarthLike, false, PlanetBodyKind.Terrestrial, true)]
    public void ParallelPlanetMapGenerationIsBitForBitIdenticalToSequential(
        int width,
        int height,
        bool wrapsEastWest,
        PlanetKind kind,
        bool useEarthTemplate,
        PlanetBodyKind? bodyKind,
        bool includeSampleBorder)
    {
        var dims = new HexMapDimensions(width, height, wrapsEastWest);
        WorldSeed seed = WorldSeed.Default.Derive(0x5041_5241_4C4C_454CUL);

        PlanetMap sequential = PlanetMapGenerator.Generate(dims, kind, seed, includeSampleBorder, bodyKind, useEarthTemplate);
        PlanetMap parallel = PlanetMapGenerator.GenerateParallel(dims, kind, seed, includeSampleBorder, bodyKind, useEarthTemplate);

        AssertBitForBitIdenticalPlanetMaps(sequential, parallel);
    }

    [Test]
    public void ParallelEarth256x128AndMars256x128MatchSequentialBitForBit()
    {
        HexMapDimensions earthDims = HexMapDimensions.Earth;

        PlanetMap earthSeq = PlanetMapGenerator.Generate(
            earthDims,
            PlanetKind.EarthLike,
            WorldSeed.Default,
            includeSampleBorder: true,
            bodyKind: PlanetBodyKind.Terrestrial,
            useEarthTemplate: true);
        PlanetMap earthPar = PlanetMapGenerator.GenerateParallel(
            earthDims,
            PlanetKind.EarthLike,
            WorldSeed.Default,
            includeSampleBorder: true,
            bodyKind: PlanetBodyKind.Terrestrial,
            useEarthTemplate: true);

        PlanetMap marsSeq = PlanetMapGenerator.Generate(
            earthDims,
            PlanetKind.Mars,
            new WorldSeed(42UL),
            includeSampleBorder: false,
            bodyKind: PlanetBodyKind.DesertWorld,
            useEarthTemplate: false);
        PlanetMap marsPar = PlanetMapGenerator.GenerateParallel(
            earthDims,
            PlanetKind.Mars,
            new WorldSeed(42UL),
            includeSampleBorder: false,
            bodyKind: PlanetBodyKind.DesertWorld,
            useEarthTemplate: false);

        AssertBitForBitIdenticalPlanetMaps(earthSeq, earthPar);
        AssertBitForBitIdenticalPlanetMaps(marsSeq, marsPar);
    }

    [Test]
    [Category("GalaxyWide")]
    public async Task GalaxyWidePreloadSequentialAndParallelAreBitForBitIdenticalAndCoverAllSystems()
    {
        HexMapDimensions homeDims = HexMapDimensions.Earth;
        var sysDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);

        var seqCampaign = new MultiScaleCampaignSession(WorldSeed.Default, homeDims, sysDims, galDims, rivalCount: 0);
        var parCampaign = new MultiScaleCampaignSession(WorldSeed.Default, homeDims, sysDims, galDims, rivalCount: 0);

        UniversePreloadReport seqReport = await UniversePreloader.PreloadAllAsync(seqCampaign.Universe, useParallel: false).ConfigureAwait(false);
        UniversePreloadReport parReport = await UniversePreloader.PreloadAllAsync(parCampaign.Universe, useParallel: true).ConfigureAwait(false);
        UniversePreloadReport repeatPar = await UniversePreloader.PreloadAllAsync(parCampaign.Universe, useParallel: true).ConfigureAwait(false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(seqCampaign.OuterPlanetDimensions, Is.EqualTo(StarSystemTurnSession.DefaultDemoPlanetDimensions));
            Assert.That(parCampaign.OuterPlanetDimensions, Is.EqualTo(new HexMapDimensions(64, 48, wrapsEastWest: true)));
            Assert.That(parReport, Is.EqualTo(seqReport));
            Assert.That(repeatPar, Is.EqualTo(parReport));
            Assert.That(parReport.StarSystemCount, Is.EqualTo(23));
            Assert.That(parReport.PlanetCount, Is.GreaterThanOrEqualTo(180));
            Assert.That(parReport.TotalTiles, Is.EqualTo((15L * 32_768L) + ((parReport.PlanetCount - 15L) * 3_072L)));

            for (int s = 0; s < seqCampaign.Universe.StarSystems.Count; s++)
            {
                StarSystem sysA = seqCampaign.Universe.StarSystems[s];
                StarSystem sysB = parCampaign.Universe.StarSystems[s];
                Assert.That(sysA.SpatialMap, Is.Not.Null);
                Assert.That(sysB.SpatialMap, Is.Not.Null);
                Assert.That(sysB.SpatialMap!.ToObjectArray(), Is.EqualTo(sysA.SpatialMap!.ToObjectArray()));

                for (int p = 0; p < sysA.Planets.Count; p++)
                {
                    Planet pA = sysA.Planets[p];
                    Planet pB = sysB.Planets[p];
                    HexMapDimensions expectedDims = sysA.IsHomeSystem
                        ? homeDims
                        : StarSystemTurnSession.DefaultDemoPlanetDimensions;
                    Assert.That(pA.MapDimensions, Is.EqualTo(expectedDims));
                    AssertBitForBitIdenticalPlanetMaps(pA.Map.UnderlyingMap, pB.Map.UnderlyingMap);
                }
            }
        }
    }

    [Test]
    [Category("GalaxyWide")]
    public void GalaxyWideDemoTraversalCanZoomIntoEveryStarSystemAndEveryPlanetSurface()
    {
        HexMapDimensions homeDims = HexMapDimensions.Earth;
        var sysDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, homeDims, sysDims, galDims, rivalCount: 0);

        // Unexplored outer systems are blocked when allowUnexplored is false.
        StarSystem farSystem = campaign.Universe.StarSystems.Last(static s => !s.IsHomeSystem);
        Assert.That(campaign.TrySelectStarSystem(farSystem.Coord), Is.False);
        Assert.That(campaign.TrySelectStarSystem(farSystem.Coord, allowUnexplored: true), Is.True);

        // Before RevealAllSystemsAndBodiesForDemo, outer planets in that system require allowUnexplored: true.
        HexCoord outerUnexploredPlanet = campaign.ActiveStarSystemSession.Map.Planets[1].SystemCoord;
        Assert.That(campaign.TrySelectPlanet(outerUnexploredPlanet, allowUnexplored: false), Is.False);
        Assert.That(campaign.TrySelectPlanet(outerUnexploredPlanet, allowUnexplored: true), Is.True);
        Assert.That(campaign.ActivePlanetMap.Dimensions, Is.EqualTo(StarSystemTurnSession.DefaultDemoPlanetDimensions));
        Assert.That(
            campaign.ActivePlanetSession.Settler.IsAlive,
            Is.EqualTo(campaign.ActivePlanetSession.BodyKind.SupportsTerrestrialSettler()));

        // Reveal entire galaxy and verify EVERY star system and EVERY planet/moon across the entire galaxy are reachable
        // without manual per-system reveal calls.
        campaign.RevealAllSystemsAndBodiesForDemo();

        int visitedSystems = 0;
        int visitedSurfaces = 0;
        int expectedTotalBodies = campaign.Universe.StarSystems.Sum(static s => s.Planets.Count);
        foreach (StarSystem sys in campaign.Universe.StarSystems)
        {
            Assert.That(campaign.TrySelectStarSystem(sys.Coord, allowUnexplored: false), Is.True);
            visitedSystems++;

            foreach (Planet body in sys.Planets)
            {
                Assert.That(campaign.TrySelectPlanet(body.Coord, allowUnexplored: false), Is.True);
                visitedSurfaces++;

                HexMapDimensions expectedDims = sys.IsHomeSystem
                    ? homeDims
                    : StarSystemTurnSession.DefaultDemoPlanetDimensions;
                Assert.That(campaign.ActivePlanetMap.Dimensions, Is.EqualTo(expectedDims));
                Assert.That(campaign.ActivePlanetSession.Dimensions, Is.EqualTo(expectedDims));
                Assert.That(
                    campaign.ActivePlanetSession.Settler.IsAlive,
                    Is.EqualTo(body.BodyKind.SupportsTerrestrialSettler()));
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(visitedSystems, Is.EqualTo(23));
            Assert.That(expectedTotalBodies, Is.EqualTo(191));
            Assert.That(visitedSurfaces, Is.EqualTo(191));
        }
    }

    [Test]
    public void SpacecraftEntryAndCatalogPreloadPreserveDemoRevealAndCatalog()
    {
        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(64, 40, wrapsEastWest: true),
            new HexMapDimensions(28, 28, wrapsEastWest: false),
            new HexMapDimensions(32, 24, wrapsEastWest: false),
            rivalCount: 0);
        campaign.RevealAllSystemsAndBodiesForDemo();

        HexCoord outerSystemCoord = campaign.Universe.StarSystems.First(static s => !s.IsHomeSystem).Coord;
        SpaceUnitState probe = campaign.GalaxySession.EnterUnitFromJumpGate(
            new SpaceUnitState(
                1,
                SpaceUnitKind.SpaceProbe,
                PlanetTurnSession.PlayerCivilizationId,
                HexCoord.Origin,
                4,
                4,
                2,
                MapScale.Galaxy),
            outerSystemCoord);

        Assert.That(campaign.TryEnterStarSystemFromGalaxy(probe.Id, out SpaceUnitState? enteredUnit), Is.True);
        Assert.That(enteredUnit, Is.Not.Null);
        Assert.That(
            campaign.ActiveStarSystemSession.Fog.GetVisibility(campaign.ActiveStarSystemSession.Map.MoonCoord),
            Is.EqualTo(VisibilityState.Visible));

        // Verify UniversePreloader preserves the Universe ContentCatalog when preloading outer systems.
        var cataloged = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(16, 12, wrapsEastWest: true),
            new HexMapDimensions(15, 11, wrapsEastWest: false),
            new HexMapDimensions(15, 11, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: GameContentCatalog.Default);
        UniversePreloadReport report = UniversePreloader.PreloadAll(cataloged.Universe, useParallel: true);
        Assert.That(cataloged.Universe.ContentCatalog, Is.SameAs(GameContentCatalog.Default));
        Assert.That(report.StarSystemCount, Is.EqualTo(cataloged.Universe.StarSystems.Count));
    }

    [Test]
    public void OffThreadPreparationSpecsAndPrebuiltAttachmentRespectValidationAndNeighborQueries()
    {
        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(64, 40, wrapsEastWest: true),
            new HexMapDimensions(28, 28, wrapsEastWest: false),
            new HexMapDimensions(32, 24, wrapsEastWest: false),
            rivalCount: 0);

        HexCoord earthCoord = campaign.HomeStarSystemSession.Map.EarthCoord;
        HexCoord moonCoord = campaign.HomeStarSystemSession.Map.MoonCoord;
        HexCoord sunCoord = campaign.HomeStarSystemSession.Map.SunCoord;
        HexCoord neptuneCoord = campaign.HomeStarSystemSession.Map.Planets.Single(static p => p.Name == "Neptune").SystemCoord;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.OuterPlanetDimensions, Is.EqualTo(campaign.PlanetDimensions));

            // Preparation specs for Earth (already materialized), Moon, Sun (invalid), Neptune (fog-gated).
            Assert.That(campaign.TryCreatePlanetPreparationSpec(earthCoord, allowUnexplored: false, out PlanetSurfacePreparationSpec earthSpec), Is.True);
            Assert.That(earthSpec.IsAlreadyMaterialized, Is.True);
            Assert.That(campaign.TrySelectPreparedPlanet(earthSpec, prebuiltMap: null), Is.True);

            Assert.That(campaign.TryCreatePlanetPreparationSpec(sunCoord, allowUnexplored: true, out _), Is.False);
            Assert.That(campaign.TryCreatePlanetPreparationSpec(neptuneCoord, allowUnexplored: false, out _), Is.False);
            Assert.That(campaign.TryCreatePlanetPreparationSpec(neptuneCoord, allowUnexplored: true, out PlanetSurfacePreparationSpec nepSpec), Is.True);
            Assert.That(nepSpec.IsAlreadyMaterialized, Is.False);

            PlanetMap prebuiltNep = MultiScaleCampaignSession.GeneratePreparedPlanetMap(in nepSpec, campaign.ContentCatalog);
            PlanetMap descParallelNep = nepSpec.Descriptor.GenerateMapParallel(
                nepSpec.Dimensions,
                includeSampleBorder: false,
                bodyKind: nepSpec.BodyKind,
                useEarthTemplate: false,
                contentCatalog: campaign.ContentCatalog);
            AssertBitForBitIdenticalPlanetMaps(descParallelNep, prebuiltNep);
            Assert.That(campaign.TrySelectPreparedPlanet(nepSpec, prebuiltNep, allowUnexplored: true), Is.True);
            Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo("Neptune"));
            Assert.That(campaign.ActivePlanetMap, Is.SameAs(prebuiltNep));

            // Attaching a prebuilt map when the surface is already materialized preserves the existing surface.
            Assert.That(campaign.TrySelectPreparedPlanet(nepSpec, prebuiltNep, allowUnexplored: true), Is.True);

            // Re-selecting already-materialized Moon via TryCreatePlanetPreparationSpec + mismatched map is handled safely.
            Assert.That(campaign.TryCreatePlanetPreparationSpec(moonCoord, allowUnexplored: false, out PlanetSurfacePreparationSpec moonSpec), Is.True);
            PlanetMap wrongDimsMap = PlanetMapGenerator.Generate(new HexMapDimensions(16, 12, true), PlanetKind.AridMars, WorldSeed.Default);
            Assert.That(campaign.TrySelectPreparedPlanet(moonSpec, wrongDimsMap, allowUnexplored: false), Is.True);
            Assert.That(campaign.ActivePlanetMap.Dimensions, Is.EqualTo(moonSpec.Dimensions));

            // Second attachment returns existing surface.
            Assert.That(campaign.TrySelectPreparedPlanet(moonSpec, prebuiltMap: null, allowUnexplored: false), Is.True);

            // Invalid/unexplored/stale specs return false cleanly without mutating active planet.
            var staleSpec = nepSpec with { StarSystemCoord = HexCoord.FromOffset(0, 0) };
            Assert.That(campaign.TrySelectPreparedPlanet(staleSpec, prebuiltNep, allowUnexplored: true), Is.False);
            var invalidPlanetSpec = nepSpec with { PlanetCoord = sunCoord };
            Assert.That(campaign.TrySelectPreparedPlanet(invalidPlanetSpec, prebuiltNep, allowUnexplored: true), Is.False);
            Assert.That(campaign.TrySelectPreparedPlanet(invalidPlanetSpec, prebuiltMap: null, allowUnexplored: true), Is.False);
            Assert.That(campaign.TryCreatePlanetPreparationSpec(new HexCoord(999, 999), allowUnexplored: true, out _), Is.False);

            // Neighbor queries respect maxCount and allowUnexplored.
            IReadOnlyList<HexCoord> zeroNeighbors = campaign.GetNeighboringPlanetCoords(earthCoord, maxCount: 0);
            Assert.That(zeroNeighbors, Is.Empty);
            IReadOnlyList<HexCoord> revealedNeighbors = campaign.GetNeighboringPlanetCoords(earthCoord, maxCount: 5, allowUnexplored: false);
            Assert.That(revealedNeighbors, Does.Contain(moonCoord));
            IReadOnlyList<HexCoord> allNeighbors = campaign.GetNeighboringPlanetCoords(earthCoord, maxCount: 5, allowUnexplored: true);
            Assert.That(allNeighbors, Has.Count.EqualTo(5));
        }
    }

    [Test]
    public async Task ParallelGenerationAndPreloaderValidateArgumentsAndCancellation()
    {
        var dims = new HexMapDimensions(32, 24, wrapsEastWest: true);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync().ConfigureAwait(false);

        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, rivalCount: 0);
        var descriptor = campaign.HomePlanetDescriptor;
        Planet unmaterializedPlanet = campaign.Universe.HomeStarSystem.Planets.Single(static p => p.Name == "Mercury");

        Assert.Throws<ArgumentNullException>(() => PlanetMapGenerator.GenerateParallel(null!, PlanetKind.EarthLike, WorldSeed.Default));
        Assert.Throws<ArgumentNullException>(() => UniversePreloader.PreloadAll(null!));
        Assert.Throws<ArgumentNullException>(() => UniversePreloader.PreloadAllAsync(null!));
        Assert.Throws<ArgumentNullException>(() => MultiScaleCampaignSession.RevealAllBodiesInSystem(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => campaign.GetNeighboringPlanetCoords(HexCoord.Origin, maxCount: -1));

        Assert.Catch<OperationCanceledException>(() =>
            PlanetMapGenerator.GenerateParallel(dims, PlanetKind.EarthLike, WorldSeed.Default, cancellationToken: cts.Token));
        Assert.Catch<OperationCanceledException>(() =>
            descriptor.GenerateMapParallel(dims, cancellationToken: cts.Token));
        Assert.Catch<OperationCanceledException>(() =>
            unmaterializedPlanet.MaterializeMap(useParallel: true, cts.Token));
        _ = await Assert.CatchAsync<OperationCanceledException>(async () =>
            await UniversePreloader.PreloadAllAsync(campaign.Universe, useParallel: true, cts.Token).ConfigureAwait(false)).ConfigureAwait(false);
        _ = await Assert.CatchAsync<OperationCanceledException>(async () =>
            await UniversePreloader.PreloadAllAsync(campaign.Universe, useParallel: false, cts.Token).ConfigureAwait(false)).ConfigureAwait(false);
    }

    [Test]
    public async Task SynchronousPreloadAllCompletesAndSupportsCancellation()
    {
        var (universe, expected) = VerifySynchronousPreload();
        UniversePreloadReport report = await UniversePreloader.PreloadAllAsync(universe, useParallel: true).ConfigureAwait(false);
        Assert.That(report, Is.EqualTo(expected));
    }

    private static (UniverseModel Universe, UniversePreloadReport Report) VerifySynchronousPreload()
    {
        using var syncCts = new CancellationTokenSource();
        var smallDims = new HexMapDimensions(16, 12, true);
        var sysDims = new HexMapDimensions(15, 11, false);
        var syncCampaignSeq = new MultiScaleCampaignSession(WorldSeed.Default, smallDims, sysDims, sysDims, rivalCount: 0);
        var syncCampaignPar = new MultiScaleCampaignSession(WorldSeed.Default, smallDims, sysDims, sysDims, rivalCount: 0);
        UniversePreloadReport syncReport = UniversePreloader.PreloadAll(syncCampaignSeq.Universe, useParallel: false, syncCts.Token);
        UniversePreloadReport parReport = UniversePreloader.PreloadAll(syncCampaignPar.Universe, useParallel: true, syncCts.Token);
        Assert.That(parReport, Is.EqualTo(syncReport));
        Assert.That(syncReport.StarSystemCount, Is.EqualTo(syncCampaignSeq.Universe.StarSystems.Count));

        // Repeat preload hits already-materialized branch cleanly.
        UniversePreloadReport repeatReport = UniversePreloader.PreloadAll(syncCampaignPar.Universe, useParallel: true, syncCts.Token);
        Assert.That(repeatReport, Is.EqualTo(parReport));

        syncCts.Cancel();
        Assert.Catch<OperationCanceledException>(() =>
            UniversePreloader.PreloadAll(syncCampaignSeq.Universe, useParallel: true, syncCts.Token));

        return (syncCampaignPar.Universe, parReport);
    }

    private static void AssertBitForBitIdenticalPlanetMaps(PlanetMap expected, PlanetMap actual)
    {
        Assert.That(actual.Dimensions, Is.EqualTo(expected.Dimensions));
        Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
        Assert.That(actual.Seed, Is.EqualTo(expected.Seed));
        Assert.That(actual.StartingSettlerCoord, Is.EqualTo(expected.StartingSettlerCoord));
        Assert.That(actual.SampleCrossingCoord, Is.EqualTo(expected.SampleCrossingCoord));
        Assert.That(actual.ToTerrainArray(), Is.EqualTo(expected.ToTerrainArray()));
        Assert.That(actual.ToTerrainVariantArray(), Is.EqualTo(expected.ToTerrainVariantArray()));
        Assert.That(actual.ToRiverArray(), Is.EqualTo(expected.ToRiverArray()));
        Assert.That(actual.RiverPaths.Count, Is.EqualTo(expected.RiverPaths.Count));
        int sharedRiverCount = Math.Min(actual.RiverPaths.Count, expected.RiverPaths.Count);
        for (int i = 0; i < sharedRiverCount; i++)
        {
            Assert.That(actual.RiverPaths[i].MouthWaterCoord, Is.EqualTo(expected.RiverPaths[i].MouthWaterCoord));
            Assert.That(actual.RiverPaths[i].LandTiles, Is.EqualTo(expected.RiverPaths[i].LandTiles));
        }
        Assert.That(actual.ToResourceDepositArray(), Is.EqualTo(expected.ToResourceDepositArray()));
        Assert.That(actual.Borders.Tiles.ToArray(), Is.EqualTo(expected.Borders.Tiles.ToArray()));
    }
}
