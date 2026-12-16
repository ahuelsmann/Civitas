using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;
using UniverseModel = Civitas.Core.Universe.Universe;

namespace Civitas.Core.Tests.Universe;

[TestFixture]
internal sealed class SupergiantAndLargerScalesTests
{
    [Test]
    public void SunSpectralClassesColorsAndSizesExposeAllProfilesAndValidateInputs()
    {
        using (Assert.EnterMultipleScope())
        {
            foreach (SunSpectralClass spectral in Enum.GetValues<SunSpectralClass>())
            {
                string display = spectral.GetDisplayName();
                StarColor color = spectral.GetStarColor();
                StarSize size = spectral.GetStarSize();
                int footprint = spectral.GetGalaxyFootprintSize();
                (double radius, double luminosity) = spectral.GetBaselineProfile();

                Assert.That(display, Is.Not.Null.And.Not.Empty);
                Assert.That(Enum.IsDefined(color), Is.True);
                Assert.That(Enum.IsDefined(size), Is.True);
                Assert.That(footprint, Is.EqualTo(spectral == SunSpectralClass.RedSupergiant ? 4 : 1));
                Assert.That(radius, Is.GreaterThan(0.0));
                Assert.That(luminosity, Is.GreaterThan(0.0));

                var sun = new Sun(0, "TestStar", spectral, HexCoord.Origin, radius, luminosity);
                Assert.That(sun.FootprintSize, Is.EqualTo(footprint));
                Assert.That(sun.Color, Is.EqualTo(color));
                Assert.That(sun.Size, Is.EqualTo(size));
            }

            var overridden = new Sun(
                1,
                "Custom",
                SunSpectralClass.ClassG,
                HexCoord.FromOffset(2, 3),
                1.5,
                2.5,
                color: StarColor.Cyan,
                size: StarSize.Supergiant);
            Assert.That(overridden.Color, Is.EqualTo(StarColor.Cyan));
            Assert.That(overridden.Size, Is.EqualTo(StarSize.Supergiant));

            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(-1, "Bad", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0));
            Assert.Throws<ArgumentException>(() => new Sun(0, " ", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Bad", (SunSpectralClass)99, HexCoord.Origin, 1.0, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Bad", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0, color: (StarColor)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Bad", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0, size: (StarSize)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Bad", SunSpectralClass.ClassG, HexCoord.Origin, 0.0, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Bad", SunSpectralClass.ClassG, HexCoord.Origin, double.NaN, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Bad", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Bad", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, double.PositiveInfinity));

            Assert.That(SunSpectralClass.RedSupergiant.GetStarSize(), Is.EqualTo(StarSize.Supergiant));
            Assert.That(SunSpectralClass.RedSupergiant.GetStarColor(), Is.EqualTo(StarColor.Red));
            Assert.That(SunSpectralClass.BlueHypergiant.GetStarColor(), Is.EqualTo(StarColor.Blue));
            Assert.That(SunSpectralClass.OrangeDwarf.GetStarColor(), Is.EqualTo(StarColor.Orange));
            Assert.That(SunSpectralClass.WhiteDwarf.GetStarColor(), Is.EqualTo(StarColor.White));
            Assert.That(SunSpectralClass.NeutronStar.GetStarColor(), Is.EqualTo(StarColor.Cyan));

            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetDisplayName());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetStarColor());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetStarSize());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetGalaxyFootprintSize());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetBaselineProfile());
        }
    }

    [Test]
    public void Large64x48GalaxyReservesCollisionFree4TileRedSupergiantsAndExpandsAllScales()
    {
        var galDims = new HexMapDimensions(64, 48, wrapsEastWest: false);
        var sysDims = new HexMapDimensions(48, 48, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(160, 128, wrapsEastWest: true);

        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            planetDims,
            sysDims,
            galDims,
            rivalCount: 0);

        UniverseModel universe = campaign.Universe;
        GalaxyMap galMap = universe.GalaxyMap;
        var allOccupiedTiles = new HashSet<HexCoord>();
        var supergiants = new List<StarSystem>();

        foreach (StarSystem sys in universe.StarSystems)
        {
            if (sys.IsMultiTile)
            {
                supergiants.Add(sys);
            }

            foreach (HexCoord tile in sys.FootprintTiles)
            {
                Assert.That(allOccupiedTiles.Add(tile), Is.True, $"Overlapping footprint tile {tile} on {sys.Name}.");
                Assert.That(galMap.GetObject(tile), Is.EqualTo(SpaceObjectKind.StarSystem));
                Assert.That(galMap.TryResolveStarSystemAnchor(tile, out HexCoord resolvedAnchor), Is.True);
                Assert.That(resolvedAnchor, Is.EqualTo(sys.Coord));
                Assert.That(galMap.DeriveSystemSeed(tile), Is.EqualTo(galMap.DeriveSystemSeed(sys.Coord)));
                Assert.That(universe.FindStarSystem(tile), Is.SameAs(sys));
                Assert.That(sys.ContainsGalaxyCoord(tile), Is.True);
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CityMap.DefaultWidth, Is.EqualTo(15));
            Assert.That(CityMap.DefaultHeight, Is.EqualTo(15));
            Assert.That(StarSystemTurnSession.DefaultDemoPlanetDimensions, Is.EqualTo(new HexMapDimensions(64, 48, wrapsEastWest: true)));
            Assert.That(campaign.HomePlanetMap.Dimensions, Is.EqualTo(planetDims));
            Assert.That(universe.StarSystems.Count, Is.EqualTo(65));
            Assert.That(supergiants.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(supergiants[0].Planets, Has.Count.EqualTo(11));
            Assert.That(universe.StarSystems.Select(static s => s.Name), Is.All.Not.Null.And.Not.Empty);
            Assert.That(universe.StarSystems.Select(static s => s.Name).Distinct().Count(), Is.EqualTo(universe.StarSystems.Count));

            int jumpGateCount = 0;
            for (int i = 0; i < galMap.Objects.Length; i++)
            {
                if (galMap.Objects[i] == SpaceObjectKind.JumpGate)
                {
                    jumpGateCount++;
                }
            }

            Assert.That(jumpGateCount, Is.EqualTo(8));

            string[] supergiantNames = ["Betelgeuse", "Antares", "Mu Cephei", "VY Canis Majoris", "UY Scuti", "Aldebaran"];
            foreach (StarSystem sg in supergiants)
            {
                Assert.That(supergiantNames, Does.Contain(sg.Name));
                Assert.That(sg.FootprintSize, Is.EqualTo(4));
                Assert.That(sg.PrimarySun.SpectralClass, Is.EqualTo(SunSpectralClass.RedSupergiant));
                Assert.That(sg.PrimarySun.Size, Is.EqualTo(StarSize.Supergiant));
                Assert.That(sg.PrimarySun.FootprintSize, Is.EqualTo(4));
                for (int s = 1; s < sg.Suns.Count; s++)
                {
                    Assert.That(sg.Suns[0].Coord.DistanceTo(sg.Suns[s].Coord), Is.GreaterThanOrEqualTo(2));
                }
                Assert.That(sg.ContainsGalaxyCoord(galMap.HomeSystemCoord), Is.False);
                Assert.That(galMap.IsMultiTileStarSystem(sg.Coord), Is.True);
                Assert.That(galMap.GetStarSystemFootprint(sg.Coord), Has.Count.EqualTo(4));

                (int anchorCol, int anchorRow) = sg.Coord.ToOffset();
                Assert.That(anchorCol, Is.InRange(1, galDims.Width - 3));
                Assert.That(anchorRow, Is.InRange(1, galDims.Height - 3));

                // Minimum spacing of 4 hexes from every tile of a supergiant to every tile of all other systems,
                // and >= 8 hexes between distinct supergiant tiles on >= 40-wide galaxies.
                foreach (StarSystem other in universe.StarSystems)
                {
                    if (ReferenceEquals(other, sg))
                    {
                        continue;
                    }

                    int requiredDist = other.IsMultiTile ? 8 : 4;
                    foreach (HexCoord sgTile in sg.FootprintTiles)
                    {
                        foreach (HexCoord otherTile in other.FootprintTiles)
                        {
                            Assert.That(
                                sgTile.DistanceTo(otherTile),
                                Is.GreaterThanOrEqualTo(requiredDist),
                                $"System {other.Name} ({otherTile}) too close to supergiant {sg.Name} ({sgTile}).");
                        }
                    }
                }
            }

            GalaxyMap thresholdPass = GalaxyGenerator.Generate(new HexMapDimensions(20, 16, wrapsEastWest: false), WorldSeed.Default);
            GalaxyMap thresholdNarrow = GalaxyGenerator.Generate(new HexMapDimensions(19, 16, wrapsEastWest: false), WorldSeed.Default);
            GalaxyMap thresholdShort = GalaxyGenerator.Generate(new HexMapDimensions(20, 15, wrapsEastWest: false), WorldSeed.Default);
            Assert.That(CountMultiTileSystems(thresholdPass), Is.GreaterThanOrEqualTo(1));
            Assert.That(CountMultiTileSystems(thresholdNarrow), Is.EqualTo(0));
            Assert.That(CountMultiTileSystems(thresholdShort), Is.EqualTo(0));

            // Home Sol system remains single-tile and non-supergiant lookup returns 1 tile / false.
            Assert.That(universe.HomeStarSystem.IsMultiTile, Is.False);
            Assert.That(universe.HomeStarSystem.FootprintSize, Is.EqualTo(1));
            Assert.That(galMap.IsMultiTileStarSystem(galMap.HomeSystemCoord), Is.False);
            Assert.That(galMap.GetStarSystemFootprint(galMap.HomeSystemCoord), Has.Count.EqualTo(1));

            // Out-of-bounds or empty/nebula tiles fail TryResolveStarSystemAnchor cleanly.
            Assert.That(galMap.TryResolveStarSystemAnchor(HexCoord.FromOffset(-1, 0), out _), Is.False);
            Assert.That(galMap.GetStarSystemFootprint(HexCoord.FromOffset(-1, 0)), Is.Empty);
        }
    }

    [Test]
    public void ClickingOrRevealingAnyOfThe4SupergiantTilesResolvesToCanonicalSystemAndKeepsWideOrbitClearance()
    {
        var galDims = new HexMapDimensions(24, 16, wrapsEastWest: false);
        var sysDims = new HexMapDimensions(24, 18, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(22, 14, wrapsEastWest: true);
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, planetDims, sysDims, galDims, rivalCount: 0);

        StarSystem supergiant = campaign.Universe.StarSystems.First(static s => s.IsMultiTile);
        HexCoord anchor = supergiant.Coord;
        HexCoord fourthTile = supergiant.FootprintTiles[3];

        // While all 4 tiles are unexplored, selecting any footprint tile without allowUnexplored is rejected.
        Assert.That(campaign.GalaxySession.TryGetOrMaterializeStarSystem(fourthTile, out _), Is.False);

        // Revealing only the 4th corner tile unlocks materialization & reveals all 4 footprint tiles immediately!
        campaign.GalaxySession.Fog.RevealRadius(fourthTile, 0);
        Assert.That(campaign.TrySelectStarSystem(fourthTile, allowUnexplored: false), Is.True);
        Assert.That(campaign.ActiveStarSystemCoord, Is.EqualTo(anchor));
        Assert.That(campaign.GalaxySession.VisitedStarSystems.ContainsKey(anchor), Is.True);
        Assert.That(campaign.GalaxySession.VisitedStarSystems.ContainsKey(fourthTile), Is.False);
        foreach (HexCoord tile in supergiant.FootprintTiles)
        {
            Assert.That(campaign.GalaxySession.Fog.GetVisibility(tile), Is.EqualTo(VisibilityState.Visible));
        }

        // Selecting via TrySwitchStarSystem on tile[1] or tile[2] switches cleanly to the same anchor session.
        campaign.SwitchToHomePlanet();
        Assert.That(campaign.TrySwitchStarSystem(supergiant.FootprintTiles[1]), Is.True);
        Assert.That(campaign.ActiveStarSystemCoord, Is.EqualTo(anchor));
        Assert.That(campaign.ActiveStarSystemSession.Map.Planets, Has.Count.GreaterThanOrEqualTo(6));

        // Verify wide orbital clearance around the Red Supergiant star (minPlanetOrbitDistance = 4).
        HexCoord sunCoord = campaign.ActiveStarSystemSession.Map.SunCoord;
        foreach (PlanetDescriptor p in campaign.ActiveStarSystemSession.Map.Planets)
        {
            Assert.That(
                sunCoord.DistanceTo(p.SystemCoord),
                Is.GreaterThanOrEqualTo(4),
                $"Planet {p.Name} too close to Red Supergiant star.");
        }

        // Entering from Galaxy while unit sits on tile[2] enters the canonical anchor system.
        campaign.GalaxySession.Fog.RevealRadius(anchor, 0);
        var probe = new SpaceUnitState(91, SpaceUnitKind.SpaceProbe, PlanetTurnSession.PlayerCivilizationId, HexCoord.Origin, 6, 6, 2, MapScale.StarSystem);
        SpaceUnitState galProbe = campaign.GalaxySession.EnterUnitFromJumpGate(probe, supergiant.FootprintTiles[2]);
        Assert.That(campaign.TryEnterStarSystemFromGalaxy(galProbe.Id, out SpaceUnitState? sysProbe), Is.True);
        Assert.That(sysProbe, Is.Not.Null);
        Assert.That(campaign.ActiveStarSystemCoord, Is.EqualTo(anchor));

        // EndTurn refreshes active vision across ALL 4 footprint tiles of the visited supergiant.
        campaign.GalaxySession.EndTurn();
        foreach (HexCoord tile in supergiant.FootprintTiles)
        {
            Assert.That(campaign.GalaxySession.Fog.GetVisibility(tile), Is.EqualTo(VisibilityState.Visible));
        }

        // RevealAllSystemsAndBodiesForDemo unlocks every system and planet for zero-gate demo traversal.
        campaign.RevealAllSystemsAndBodiesForDemo();
        Assert.That(campaign.IsDemoGalaxyRevealed, Is.True);
        StarSystem farSystem = campaign.Universe.StarSystems.Last(static s => !s.IsHomeSystem);
        Assert.That(campaign.TrySelectStarSystem(farSystem.Coord, allowUnexplored: false), Is.True);
        Assert.That(campaign.TrySelectPlanet(farSystem.Planets[0].Coord, allowUnexplored: false), Is.True);
    }

    [Test]
    public void StarSystemAndUniverseEnforceFootprintValidationAndPreloaderHandlesNullHomeSpatialMap()
    {
        var galDims = new HexMapDimensions(24, 16, wrapsEastWest: false);
        var sysDims = new HexMapDimensions(15, 11, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(22, 14, wrapsEastWest: true);

        GalaxyMap gal = GalaxyGenerator.Generate(galDims, WorldSeed.Default);
        StarSystemMap homeMap = StarSystemGenerator.Generate(sysDims, WorldSeed.Default);
        PlanetMap earthMap = homeMap.Planets[0].GenerateMap(planetDims, includeSampleBorder: false);
        UniverseModel universe = UniverseBuilder.Build(WorldSeed.Default, gal, homeMap, earthMap);

        StarSystem sampleSg = universe.StarSystems.First(static s => s.IsMultiTile);
        HexCoord[] fourTiles = [.. sampleSg.FootprintTiles];

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "Empty", WorldSeed.Default, fourTiles[0], sampleSg.Suns, sampleSg.Planets, footprintTiles: []));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "Dup", WorldSeed.Default, fourTiles[0], sampleSg.Suns, sampleSg.Planets, footprintTiles: [fourTiles[0], fourTiles[0], fourTiles[1], fourTiles[2]]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "NoAnchor", WorldSeed.Default, fourTiles[0], sampleSg.Suns, sampleSg.Planets, footprintTiles: [fourTiles[1], fourTiles[2], fourTiles[3], HexCoord.FromOffset(0, 0)]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "NullSgFootprint", WorldSeed.Default, fourTiles[0], sampleSg.Suns, sampleSg.Planets, footprintTiles: null));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "WrongSize", WorldSeed.Default, gal.HomeSystemCoord, universe.HomeStarSystem.Suns, universe.HomeStarSystem.Planets, footprintTiles: [gal.HomeSystemCoord, HexCoord.FromOffset(0, 0)]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "Disconnected", WorldSeed.Default, fourTiles[0], sampleSg.Suns, sampleSg.Planets, footprintTiles: [fourTiles[0], fourTiles[1], fourTiles[2], HexCoord.FromOffset(23, 15)]));
            Assert.Throws<ArgumentOutOfRangeException>(() => StarSystemGenerator.GenerateOuterSystem(sysDims, WorldSeed.Default, [HexCoord.FromOffset(7, 5)], minPlanetOrbitDistance: 0));

            // 10x10 compact supergiant system still respects minPlanetOrbitDistance = 4 for its primary inner planet.
            StarSystemMap compactSg = StarSystemGenerator.GenerateOuterSystem(new HexMapDimensions(10, 10, false), WorldSeed.Default, [HexCoord.FromOffset(5, 5)], minPlanetOrbitDistance: 4);
            Assert.That(compactSg.SunCoord.DistanceTo(compactSg.EarthCoord), Is.GreaterThanOrEqualTo(4));

            // Two StarSystems sharing any footprint tile or disagreeing with GalaxyMap are rejected by Universe.
            var sysA = new StarSystem(0, "SgA", WorldSeed.Default, fourTiles[0], sampleSg.Suns, sampleSg.Planets, footprintTiles: fourTiles);
            var sysB = new StarSystem(1, "SgB", WorldSeed.Default, fourTiles[0], sampleSg.Suns, sampleSg.Planets, footprintTiles: fourTiles);
            Assert.Throws<ArgumentException>(() => new UniverseModel("BadDup", WorldSeed.Default, gal, [sysA, sysB], sysA, universe.HomePlanet));
            var sysBadMap = new StarSystem(1, "BadAnchor", WorldSeed.Default, fourTiles[1], sampleSg.Suns, sampleSg.Planets, footprintTiles: [fourTiles[1], fourTiles[0], fourTiles[2], fourTiles[3]]);
            Assert.Throws<ArgumentException>(() => new UniverseModel("BadMap", WorldSeed.Default, gal, [universe.HomeStarSystem, sysBadMap], universe.HomeStarSystem, universe.HomePlanet));

            // Universe with SpatialMap == null falls back cleanly to 48x48 and preloads supergiant systems.
            var detachedHome = new StarSystem(0, "Sol", WorldSeed.Default, gal.HomeSystemCoord, universe.HomeStarSystem.Suns, universe.HomeStarSystem.Planets, spatialMap: null, isHomeSystem: true);
            var detachedOuter = new StarSystem(1, sampleSg.Name, sampleSg.SystemSeed, sampleSg.Coord, sampleSg.Suns, sampleSg.Planets, spatialMap: null, isHomeSystem: false, footprintTiles: sampleSg.FootprintTiles);
            var detachedUniverse = new UniverseModel("Fallback", WorldSeed.Default, gal, [detachedHome, detachedOuter], detachedHome, universe.HomePlanet);
            UniversePreloadReport preloadReport = UniversePreloader.PreloadAll(detachedUniverse, useParallel: false);
            Assert.That(preloadReport.StarSystemCount, Is.EqualTo(2));
            Assert.That(detachedHome.SpatialMap!.Dimensions, Is.EqualTo(new HexMapDimensions(48, 48, wrapsEastWest: false)));
            Assert.That(detachedOuter.SpatialMap!.Dimensions, Is.EqualTo(new HexMapDimensions(48, 48, wrapsEastWest: false)));

            UniversePreloadReport parallelReport = UniversePreloader.PreloadAll(universe, useParallel: true);
            Assert.That(parallelReport.StarSystemCount, Is.EqualTo(universe.StarSystems.Count));
            long expectedTotalTiles = universe.StarSystems.Sum(static s => s.Planets.Sum(static p => (long)p.MapDimensions.TotalTiles));
            int expectedPlanetCount = universe.StarSystems.Sum(static s => s.Planets.Count);
            Assert.That(parallelReport.PlanetCount, Is.EqualTo(expectedPlanetCount));
            Assert.That(parallelReport.TotalTiles, Is.EqualTo(expectedTotalTiles));

            // Non-supergiant detached outer system uses minOrbitDistance = 2 (when preloaded at same 15x11 sysDims, inner planet < 4 hexes from sun).
            StarSystem regularWithClosePlanet = universe.StarSystems.First(
                s => !s.IsHomeSystem && !s.IsMultiTile && s.Planets.Any(p => s.Suns[0].Coord.DistanceTo(p.Coord) < 4));
            var sizedHome = new StarSystem(0, "Sol", WorldSeed.Default, gal.HomeSystemCoord, universe.HomeStarSystem.Suns, universe.HomeStarSystem.Planets, spatialMap: homeMap, isHomeSystem: true);
            var detachedRegular = new StarSystem(2, regularWithClosePlanet.Name, regularWithClosePlanet.SystemSeed, regularWithClosePlanet.Coord, regularWithClosePlanet.Suns, regularWithClosePlanet.Planets, spatialMap: null, isHomeSystem: false);
            var regUniverse = new UniverseModel("Reg", WorldSeed.Default, gal, [sizedHome, detachedRegular], sizedHome, universe.HomePlanet);
            UniversePreloadReport regReport = UniversePreloader.PreloadAll(regUniverse, useParallel: false);
            Assert.That(regReport.StarSystemCount, Is.EqualTo(2));
            Assert.That(detachedRegular.SpatialMap!.Planets.Any(p => detachedRegular.SpatialMap.SunCoord.DistanceTo(p.SystemCoord) < 4), Is.True);
            Assert.That(detachedOuter.SpatialMap!.Planets.All(p => detachedOuter.SpatialMap.SunCoord.DistanceTo(p.SystemCoord) >= 4), Is.True);
        }
    }

    [Test]
    public void GalaxyGeneratorEnforcesDimensionThresholdsSpacingAndMargins()
    {
        using (Assert.EnterMultipleScope())
        {
            // TotalTiles >= 2000 boundary: 50x40 = 2000 -> 48 systems, max 8 gates, minSpacing 4.
            GalaxyMap at2000 = GalaxyGenerator.Generate(new HexMapDimensions(50, 40, wrapsEastWest: false), WorldSeed.Default);
            GalaxyMap below2000 = GalaxyGenerator.Generate(new HexMapDimensions(50, 39, wrapsEastWest: false), WorldSeed.Default);
            Assert.That(CountSystems(at2000), Is.EqualTo(49));
            Assert.That(CountJumpGates(at2000), Is.EqualTo(8));
            Assert.That(CountSystems(below2000), Is.EqualTo(23));
            Assert.That(CountJumpGates(below2000), Is.EqualTo(4));

            // TotalTiles >= 500 boundary: 25x20 = 500 -> 15+1 systems vs 25x19 = 475 -> 12+1 systems.
            GalaxyMap at500 = GalaxyGenerator.Generate(new HexMapDimensions(25, 20, wrapsEastWest: false), WorldSeed.Default);
            GalaxyMap below500 = GalaxyGenerator.Generate(new HexMapDimensions(25, 19, wrapsEastWest: false), WorldSeed.Default);
            Assert.That(CountSystems(at500), Is.GreaterThan(CountSystems(below500)));

            // Width >= 40 supergiant spacing boundary: 40x24 uses minSpacing + 4 (7) vs 39x24 uses minSpacing (3).
            GalaxyMap atWidth40 = GalaxyGenerator.Generate(new HexMapDimensions(40, 24, wrapsEastWest: false), WorldSeed.Default);
            AssertMinInterSupergiantDistance(atWidth40, 7);

            // Width >= 24 && Height >= 18 supergiant margin = 1 boundary.
            GalaxyMap withMargin = GalaxyGenerator.Generate(new HexMapDimensions(24, 18, wrapsEastWest: false), WorldSeed.Default);
            foreach (HexCoord anchor in GetSupergiantAnchors(withMargin))
            {
                (int c, int r) = anchor.ToOffset();
                Assert.That(c, Is.InRange(1, 24 - 3));
                Assert.That(r, Is.InRange(1, 18 - 3));
            }

            // Width >= 9 && Height >= 7 minSpacing = 3 vs (8,7) / (9,6) minSpacing = 2.
            GalaxyMap small9x7 = GalaxyGenerator.Generate(new HexMapDimensions(9, 7, wrapsEastWest: false), WorldSeed.Default);
            GalaxyMap small8x7 = GalaxyGenerator.Generate(new HexMapDimensions(8, 7, wrapsEastWest: false), WorldSeed.Default);
            GalaxyMap small9x6 = GalaxyGenerator.Generate(new HexMapDimensions(9, 6, wrapsEastWest: false), WorldSeed.Default);
            AssertMinAllSystemDistance(small9x7, 3);
            AssertMinAllSystemDistance(small8x7, 2);
            AssertMinAllSystemDistance(small9x6, 2);

            // BuildOuterSunCoords uses wide separation (>= 2) only on >= 15x15.
            HexCoord[] smallSunCoords = UniverseBuilder.BuildOuterSunCoords(new WorldSeed(7UL), new HexMapDimensions(14, 14, wrapsEastWest: false), isSupergiant: true);
            if (smallSunCoords.Length > 1)
            {
                Assert.That(smallSunCoords[0].DistanceTo(smallSunCoords[1]), Is.EqualTo(1));
            }
        }
    }

    [Test]
    public void StarSystemAndGalaxySessionValidateArgumentsPrimarySunPriorityAndOrbitSpacing()
    {
        var galDims = new HexMapDimensions(24, 16, wrapsEastWest: false);
        var sysDims = new HexMapDimensions(24, 18, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(22, 14, wrapsEastWest: true);
        var outerDims = new HexMapDimensions(30, 20, wrapsEastWest: true);

        GalaxyMap gal = GalaxyGenerator.Generate(galDims, WorldSeed.Default);
        StarSystemMap homeMap = StarSystemGenerator.Generate(sysDims, WorldSeed.Default);
        PlanetMap earthMap = homeMap.Planets[0].GenerateMap(planetDims, includeSampleBorder: false);
        UniverseModel universe = UniverseBuilder.Build(WorldSeed.Default, gal, homeMap, earthMap, outerPlanetDimensions: outerDims);

        StarSystem regularOuter = universe.StarSystems.First(
            s => !s.IsHomeSystem && !s.IsMultiTile && s.Planets.Any(p => s.Suns[0].Coord.DistanceTo(p.Coord) < 4));
        StarSystem supergiant = universe.StarSystems.First(static s => s.IsMultiTile);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => new GalaxyTurnSession(null!, sysDims, planetDims));

            var galaxySession = new GalaxyTurnSession(gal, starSystemDimensions: sysDims, planetDimensions: planetDims, outerPlanetDimensions: outerDims);
            galaxySession.Fog.RevealRadius(regularOuter.Coord, 0);
            galaxySession.Fog.RevealRadius(supergiant.Coord, 0);

            Assert.That(galaxySession.TryGetOrMaterializeStarSystem(regularOuter.Coord, out StarSystemTurnSession? regSession), Is.True);
            Assert.That(regSession!.PlanetDimensions, Is.EqualTo(outerDims));
            Assert.That(regSession.Map.Planets.Any(p => regSession.Map.SunCoord.DistanceTo(p.SystemCoord) < 4), Is.True);

            Assert.That(galaxySession.TryGetOrMaterializeStarSystem(supergiant.FootprintTiles[2], out StarSystemTurnSession? sgSession), Is.True);
            Assert.That(sgSession!.Map.Planets.All(p => sgSession.Map.SunCoord.DistanceTo(p.SystemCoord) >= 4), Is.True);

            // PrimarySun priority ranks Supergiant > Large > Small regardless of sun list order.
            var smallSun = new Sun(0, "Small", SunSpectralClass.ClassM, HexCoord.Origin, 0.6, 0.2);
            var largeSun = new Sun(1, "Large", SunSpectralClass.ClassO, HexCoord.FromOffset(1, 0), 2.1, 4.5);
            var sgSun = new Sun(2, "Giant", SunSpectralClass.RedSupergiant, HexCoord.FromOffset(2, 0), 3.4, 8.5);
            var prioritySys = new StarSystem(9, "Priority", WorldSeed.Default, supergiant.Coord, [smallSun, largeSun, sgSun], regularOuter.Planets, footprintTiles: supergiant.FootprintTiles);
            Assert.That(prioritySys.PrimarySun, Is.SameAs(sgSun));
            Assert.That(prioritySys.FindPlanetAt(new HexCoord(999, 999)), Is.Null);
            Assert.Throws<ArgumentNullException>(() => prioritySys.AttachSpatialMap(null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StarSystem(-1, "Neg", WorldSeed.Default, gal.HomeSystemCoord, [smallSun], regularOuter.Planets));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, " ", WorldSeed.Default, gal.HomeSystemCoord, [smallSun], regularOuter.Planets));
            Assert.Throws<ArgumentOutOfRangeException>(() => new StarSystem(0, "BadQuad", WorldSeed.Default, gal.HomeSystemCoord, [smallSun], regularOuter.Planets, quadrant: (GalacticQuadrant)99));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "NoSuns", WorldSeed.Default, gal.HomeSystemCoord, [], regularOuter.Planets));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "DupSunCoord", WorldSeed.Default, gal.HomeSystemCoord, [smallSun, new Sun(1, "S2", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0)], regularOuter.Planets));
            Assert.Throws<ArgumentNullException>(() => new StarSystem(0, "NullPlanets", WorldSeed.Default, gal.HomeSystemCoord, [smallSun], null!));
        }
    }

    private static int CountMultiTileSystems(GalaxyMap map)
    {
        var seen = new HashSet<HexCoord>();
        for (int row = 0; row < map.Dimensions.Height; row++)
        {
            for (int col = 0; col < map.Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (map.IsMultiTileStarSystem(coord) &&
                    map.TryResolveStarSystemAnchor(coord, out HexCoord anchor))
                {
                    seen.Add(anchor);
                }
            }
        }

        return seen.Count;
    }

    private static int CountSystems(GalaxyMap map)
    {
        var seen = new HashSet<HexCoord>();
        for (int row = 0; row < map.Dimensions.Height; row++)
        {
            for (int col = 0; col < map.Dimensions.Width; col++)
            {
                if (map.TryResolveStarSystemAnchor(HexCoord.FromOffset(col, row), out HexCoord anchor))
                {
                    seen.Add(anchor);
                }
            }
        }

        return seen.Count;
    }

    private static int CountJumpGates(GalaxyMap map)
    {
        int count = 0;
        for (int i = 0; i < map.Objects.Length; i++)
        {
            if (map.Objects[i] == SpaceObjectKind.JumpGate)
            {
                count++;
            }
        }

        return count;
    }

    private static List<HexCoord> GetSupergiantAnchors(GalaxyMap map)
    {
        var anchors = new HashSet<HexCoord>();
        for (int row = 0; row < map.Dimensions.Height; row++)
        {
            for (int col = 0; col < map.Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (map.IsMultiTileStarSystem(coord) && map.TryResolveStarSystemAnchor(coord, out HexCoord anchor))
                {
                    anchors.Add(anchor);
                }
            }
        }

        return [.. anchors];
    }

    private static void AssertMinInterSupergiantDistance(GalaxyMap map, int minDist)
    {
        List<HexCoord> anchors = GetSupergiantAnchors(map);
        for (int i = 0; i < anchors.Count; i++)
        {
            IReadOnlyList<HexCoord> fpA = map.GetStarSystemFootprint(anchors[i]);
            for (int j = i + 1; j < anchors.Count; j++)
            {
                IReadOnlyList<HexCoord> fpB = map.GetStarSystemFootprint(anchors[j]);
                foreach (HexCoord a in fpA)
                {
                    foreach (HexCoord b in fpB)
                    {
                        Assert.That(a.DistanceTo(b), Is.GreaterThanOrEqualTo(minDist));
                    }
                }
            }
        }
    }

    private static void AssertMinAllSystemDistance(GalaxyMap map, int minDist)
    {
        var tiles = new List<HexCoord>();
        for (int row = 0; row < map.Dimensions.Height; row++)
        {
            for (int col = 0; col < map.Dimensions.Width; col++)
            {
                HexCoord c = HexCoord.FromOffset(col, row);
                if (map.GetObject(c) == SpaceObjectKind.StarSystem)
                {
                    tiles.Add(c);
                }
            }
        }

        for (int i = 0; i < tiles.Count; i++)
        {
            for (int j = i + 1; j < tiles.Count; j++)
            {
                Assert.That(tiles[i].DistanceTo(tiles[j]), Is.GreaterThanOrEqualTo(minDist));
            }
        }
    }
}
