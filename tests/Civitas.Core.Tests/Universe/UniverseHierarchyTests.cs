using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;
using UniverseModel = Civitas.Core.Universe.Universe;

namespace Civitas.Core.Tests.Universe;

[TestFixture]
internal sealed class UniverseHierarchyTests
{
    [Test]
    public void UniverseBuilderBuildsCompleteHierarchyWithInjectedHomeAndLazyOuterPlanets()
    {
        var planetDims = new HexMapDimensions(22, 14, wrapsEastWest: true);
        var spaceDims = new HexMapDimensions(15, 11, wrapsEastWest: false);
        WorldSeed seed = WorldSeed.Default;

        GalaxyMap galaxy = GalaxyGenerator.Generate(spaceDims, seed);
        StarSystemMap homeSysMap = StarSystemGenerator.Generate(spaceDims, seed);
        PlanetMap homePlanetMap = homeSysMap.Planets[0].GenerateMap(planetDims, includeSampleBorder: true);

        UniverseModel universe = UniverseBuilder.Build(seed, galaxy, homeSysMap, homePlanetMap);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(universe.Name, Is.Not.Null.And.Not.Empty);
            Assert.That(universe.Seed, Is.EqualTo(seed));
            Assert.That(universe.GalaxyMap, Is.SameAs(galaxy));
            Assert.That(universe.StarSystems, Has.Count.EqualTo(11));

            // Home star system & home planet match injected instances with zero duplication.
            StarSystem homeSys = universe.HomeStarSystem;
            Assert.That(homeSys.IsHomeSystem, Is.True);
            Assert.That(homeSys.Name, Is.EqualTo("Sol"));
            Assert.That(homeSys.Coord, Is.EqualTo(galaxy.HomeSystemCoord));
            Assert.That(homeSys.SpatialMap, Is.SameAs(homeSysMap));
            Assert.That(homeSys.Suns, Has.Count.EqualTo(1));
            Assert.That(homeSys.Suns[0].SpectralClass, Is.EqualTo(SunSpectralClass.ClassG));
            Assert.That(homeSys.Suns[0].Color, Is.EqualTo(StarColor.Yellow));
            Assert.That(homeSys.Suns[0].Size, Is.EqualTo(StarSize.Small));
            Assert.That(homeSys.PrimarySun, Is.SameAs(homeSys.Suns[0]));
            Assert.That(homeSys.Suns[0].RadiusScale, Is.EqualTo(1.0));
            Assert.That(homeSys.Suns[0].Luminosity, Is.EqualTo(1.0));

            Planet homePlanet = universe.HomePlanet;
            Assert.That(homePlanet.IsHomeworld, Is.True);
            Assert.That(homePlanet.Name, Is.EqualTo("Earth"));
            Assert.That(homePlanet.BodyKind, Is.EqualTo(PlanetBodyKind.Terrestrial));
            Assert.That(homePlanet.IsMapMaterialized, Is.True);
            Assert.That(homePlanet.Map.UnderlyingMap, Is.SameAs(homePlanetMap));
            Assert.That(homePlanet.Map.Dimensions, Is.EqualTo(planetDims));
            Assert.That(homePlanet.Map.Seed, Is.EqualTo(homePlanetMap.Seed));
            Assert.That(homePlanet.Map.Fields, Has.Count.EqualTo(planetDims.TotalTiles));

            // Outer planets & Luna remain unmaterialized until Map is accessed!
            Planet marsLike = homeSys.Planets[1];
            Assert.That(marsLike.IsHomeworld, Is.False);
            Assert.That(marsLike.IsMapMaterialized, Is.False);

            Planet? luna = homeSys.FindPlanetAt(homeSysMap.MoonCoord);
            Assert.That(luna, Is.Not.Null);
            Assert.That(luna!.Name, Is.EqualTo("Luna"));
            Assert.That(luna.BodyKind, Is.EqualTo(PlanetBodyKind.Moon));
            Assert.That(luna.IsMapMaterialized, Is.False);

            // Accessing Map materializes deterministically and caches the PlanetWorldMap.
            PlanetWorldMap lazyMarsMap = marsLike.Map;
            Assert.That(marsLike.IsMapMaterialized, Is.True);
            Assert.That(marsLike.Map, Is.SameAs(lazyMarsMap));
            PlanetMap expectedDirect = PlanetMapGenerator.Generate(planetDims, marsLike.GenerationKind, marsLike.PlanetSeed, includeSampleBorder: false);
            Assert.That(lazyMarsMap.UnderlyingMap.ToTerrainArray(), Is.EqualTo(expectedDirect.ToTerrainArray()));
            Assert.That(lazyMarsMap.UnderlyingMap.ToTerrainVariantArray(), Is.EqualTo(expectedDirect.ToTerrainVariantArray()));

            // Lookups across Universe & StarSystem work cleanly.
            Assert.That(universe.FindStarSystem(galaxy.HomeSystemCoord), Is.SameAs(homeSys));
            Assert.That(universe.FindStarSystem(HexCoord.FromOffset(-1, -1)), Is.Null);
            Assert.That(universe.FindStarSystem(HexCoord.FromOffset(0, 0)), Is.Null);
            Assert.That(universe.FindStarSystemById(homeSys.Id), Is.SameAs(homeSys));
            Assert.That(universe.FindStarSystemById(999), Is.Null);
            Assert.That(universe.FindPlanetBySeed(homePlanet.PlanetSeed), Is.SameAs(homePlanet));
            Assert.That(universe.FindPlanetBySeed(new WorldSeed(0x1234UL)), Is.Null);
            Assert.That(homeSys.FindHomeworld(), Is.SameAs(homePlanet));
            Assert.That(homeSys.FindPlanetById(0), Is.SameAs(homePlanet));
            Assert.That(homeSys.FindPlanetById(999), Is.Null);
            Assert.That(homeSys.FindPlanetAt(homeSysMap.SunCoord), Is.Null);
        }
    }

    [Test]
    public void UniverseSupportsBinaryAndTrinaryStarSystemsAndCustomNamesAcrossSeeds()
    {
        var planetDims = new HexMapDimensions(22, 14, wrapsEastWest: true);
        var spaceDims = new HexMapDimensions(24, 16, wrapsEastWest: false);

        bool sawSingle = false;
        bool sawBinary = false;
        bool sawTrinary = false;
        var seenClasses = new HashSet<SunSpectralClass>();
        var seenColors = new HashSet<StarColor>();
        var seenSizes = new HashSet<StarSize>();
        var seenBodyKinds = new HashSet<PlanetBodyKind>();

        for (ulong i = 1; i <= 12; i++)
        {
            WorldSeed seed = WorldSeed.Default.Derive(i * 101UL);
            GalaxyMap galaxy = GalaxyGenerator.Generate(spaceDims, seed);
            StarSystemMap homeSysMap = StarSystemGenerator.Generate(spaceDims, seed);
            PlanetMap homePlanetMap = homeSysMap.Planets[0].GenerateMap(planetDims, includeSampleBorder: true);

            UniverseModel universe = UniverseBuilder.Build(seed, galaxy, homeSysMap, homePlanetMap, universeName: i == 1 ? "Custom Cosmos" : null);
            if (i == 1)
            {
                Assert.That(universe.Name, Is.EqualTo("Custom Cosmos"));
            }

            foreach (StarSystem system in universe.StarSystems)
            {
                if (!system.IsHomeSystem)
                {
                    Assert.That(system.SpatialMap, Is.Null);
                    Assert.That(system.FindHomeworld(), Is.Null);
                }

                Assert.That(system.Suns.Count, Is.InRange(1, 3));
                Assert.That(system.Suns.Select(static s => s.Coord).Distinct().Count(), Is.EqualTo(system.Suns.Count));
                Assert.That(system.Suns, Does.Contain(system.PrimarySun));

                if (system.Suns.Count == 1) sawSingle = true;
                else if (system.Suns.Count == 2) sawBinary = true;
                else if (system.Suns.Count == 3) sawTrinary = true;

                foreach (Sun sun in system.Suns)
                {
                    seenClasses.Add(sun.SpectralClass);
                    seenColors.Add(sun.Color);
                    seenSizes.Add(sun.Size);
                    Assert.That(sun.Name, Is.Not.Empty);
                    Assert.That(sun.RadiusScale, Is.GreaterThan(0.0));
                    Assert.That(sun.Luminosity, Is.GreaterThan(0.0));
                    Assert.That((int)system.PrimarySun.Size, Is.GreaterThanOrEqualTo((int)sun.Size));
                }

                foreach (Planet planet in system.Planets)
                {
                    seenBodyKinds.Add(planet.BodyKind);
                }
            }
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sawSingle, Is.True);
            Assert.That(sawBinary, Is.True);
            Assert.That(sawTrinary, Is.True);
            Assert.That(seenClasses.Count, Is.GreaterThanOrEqualTo(5));
            Assert.That(seenColors, Is.EquivalentTo(Enum.GetValues<StarColor>()));
            Assert.That(seenSizes, Is.EquivalentTo(Enum.GetValues<StarSize>()));
            Assert.That(seenBodyKinds, Does.Contain(PlanetBodyKind.Terrestrial));
            Assert.That(seenBodyKinds, Does.Contain(PlanetBodyKind.DesertWorld));
            Assert.That(seenBodyKinds, Does.Contain(PlanetBodyKind.IceWorld));
            Assert.That(seenBodyKinds, Does.Contain(PlanetBodyKind.GasGiant));
            Assert.That(seenBodyKinds, Does.Contain(PlanetBodyKind.Moon));
            Assert.That(seenBodyKinds, Does.Contain(PlanetBodyKind.Barren));
        }
    }

    [Test]
    public void PlanetWorldMapAndHexFieldExposeStronglyTypedTilesAndWrapping()
    {
        var dims = new HexMapDimensions(22, 14, wrapsEastWest: true);
        PlanetMap map = PlanetMapGenerator.Generate(dims, PlanetKind.EarthLike, WorldSeed.Default);
        var worldMap = new PlanetWorldMap(map);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(worldMap.Dimensions, Is.EqualTo(dims));
            Assert.That(worldMap.Seed, Is.EqualTo(WorldSeed.Default));
            Assert.That(worldMap.Fields, Has.Count.EqualTo(dims.TotalTiles));

            HexCoord sampleCoord = map.StartingSettlerCoord;
            (int col, int row) = sampleCoord.ToOffset();
            HexField field = worldMap.GetField(sampleCoord);
            HexField offsetField = worldMap.GetField(col, row);
            Assert.That(offsetField, Is.SameAs(field));
            Assert.That(field.Coord, Is.EqualTo(sampleCoord));
            Assert.That(field.Terrain, Is.EqualTo(map.GetTerrain(sampleCoord)));
            Assert.That(field.Variant, Is.EqualTo(map.GetTerrainVariant(sampleCoord)));
            Assert.That(field.Deposit, Is.EqualTo(map.GetResourceDeposit(sampleCoord)));
            Assert.That(field.Improvement, Is.EqualTo(TileImprovementKind.None));
            Assert.That(field.Weather, Is.EqualTo(WeatherKind.Clear));
            Assert.That(field.HasRoad, Is.False);
            Assert.That(field.IsPassable, Is.True);
            Assert.That(field.IsWater, Is.False);
            Assert.That(field.VariantDisplayName, Is.EqualTo(field.Terrain.GetVariantDisplayName(field.Variant)));

            // East-West wrapping resolution works on PlanetWorldMap.
            HexCoord wrappedEast = HexCoord.FromOffset(col + dims.Width, row);
            Assert.That(worldMap.TryGetField(wrappedEast, out HexField? wrappedField), Is.True);
            Assert.That(wrappedField, Is.SameAs(field));

            // Out-of-bounds polar row returns false / throws cleanly.
            HexCoord northOut = HexCoord.FromOffset(0, -1);
            Assert.That(worldMap.TryGetField(northOut, out HexField? missing), Is.False);
            Assert.That(missing, Is.Null);
            Assert.Throws<ArgumentOutOfRangeException>(() => worldMap.GetField(northOut));
            Assert.Throws<ArgumentOutOfRangeException>(() => worldMap.GetField(-1, 0));

            // Explicit rich HexField construction preserves all fields.
            var deposit = new TileResourceDeposit(ResourceKind.Materials, 3, flavor: ResourceDepositFlavor.Iron);
            var customField = new HexField(
                HexCoord.Origin,
                TerrainKind.Hills,
                TerrainVariant.AlternateB,
                deposit,
                TileImprovementKind.Mine,
                WeatherKind.RainCloud,
                hasRoad: true);
            Assert.That(customField.Deposit, Is.EqualTo(deposit));
            Assert.That(customField.Improvement, Is.EqualTo(TileImprovementKind.Mine));
            Assert.That(customField.Weather, Is.EqualTo(WeatherKind.RainCloud));
            Assert.That(customField.HasRoad, Is.True);
            Assert.That(customField.IsPassable, Is.True);
            Assert.That(customField.IsWater, Is.False);
            Assert.That(customField.VariantDisplayName, Is.EqualTo("Twin Mounds"));
            Assert.That(customField.ResolveVariantDisplayName(PlanetBodyKind.Moon), Is.EqualTo("Twin Mounds"));

            var oceanField = new HexField(HexCoord.Origin, TerrainKind.Ocean, TerrainVariant.Standard);
            Assert.That(oceanField.IsWater, Is.True);
            Assert.That(oceanField.IsPassable, Is.False);
        }
    }

    [Test]
    public void MultiScaleCampaignSessionExposesUniverseAndAttachesMaterializedColonies()
    {
        var stockpile = new ResourceStockpile(food: 50, materials: 80, energy: 50, credits: 100, fusionFuel: 20);
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, initialStockpile: stockpile, rivalCount: 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.Universe, Is.Not.Null);
            Assert.That(campaign.Universe.HomePlanet.IsMapMaterialized, Is.True);
            Assert.That(campaign.Universe.HomePlanet.Map.UnderlyingMap, Is.SameAs(campaign.HomePlanetMap));
            Assert.That(campaign.Universe.HomeStarSystem.SpatialMap, Is.SameAs(campaign.HomeStarSystemSession.Map));

            Planet? luna = campaign.Universe.HomeStarSystem.FindPlanetAt(campaign.HomeStarSystemSession.Map.MoonCoord);
            Assert.That(luna, Is.Not.Null);
            Assert.That(luna!.IsMapMaterialized, Is.False);

            // Settle Earth, build Spaceport, launch ColonyShip, land on Luna -> Luna.Map attaches colonized map!
            Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
            Assert.That(campaign.TryBuildSpaceport(), Is.True);
            SpaceUnitState colonyShip = campaign.LaunchColonyShip()!;
            Assert.That(campaign.HomeStarSystemSession.TryMoveUnit(colonyShip.Id, luna.Coord), Is.True);
            Assert.That(campaign.TryLandColonyShip(colonyShip.Id, out ColonizedBody? moonColony), Is.True);
            Assert.That(luna.IsMapMaterialized, Is.True);
            Assert.That(luna.Map.UnderlyingMap, Is.SameAs(moonColony!.Map));

            // Launch probe, transit JumpGate to outer StarSystem, verify Universe outer system attaches SpatialMap.
            SpaceUnitState probe = campaign.LaunchSpaceProbe()!;
            HexCoord jumpGate = campaign.HomeStarSystemSession.FindJumpGateCoord()!.Value;
            HexPathResult toGate = SpacePathfinder.FindPath(
                campaign.StarSystemDimensions,
                campaign.HomeStarSystemSession.Map.Objects,
                probe.Position,
                jumpGate,
                campaign.StarSystemDimensions.TotalTiles);
            int idx = 0;
            while (idx < toGate.Steps.Count)
            {
                int batch = Math.Min(probe.MaxMovementPoints, toGate.Steps.Count - idx);
                Assert.That(campaign.HomeStarSystemSession.TryMoveUnitAlongPath(probe.Id, [.. toGate.Steps.Skip(idx).Take(batch)]), Is.True);
                idx += batch;
                if (idx < toGate.Steps.Count)
                {
                    campaign.EndTurn();
                }
            }

            Assert.That(campaign.TryTransitJumpGateToGalaxy(probe.Id, out SpaceUnitState? galProbe), Is.True);
            StarSystem targetSys = campaign.Universe.StarSystems.First(s => !s.IsHomeSystem);
            Assert.That(targetSys.SpatialMap, Is.Null);

            HexPathResult galPath = SpacePathfinder.FindPath(
                campaign.GalaxyDimensions,
                campaign.GalaxySession.Map.Objects,
                galProbe!.Position,
                targetSys.Coord,
                campaign.GalaxyDimensions.TotalTiles);
            int gIdx = 0;
            while (gIdx < galPath.Steps.Count)
            {
                SpaceUnitState live = campaign.GalaxySession.TryGetUnit(galProbe.Id, out SpaceUnitState? found) ? found! : galProbe;
                if (live.MovementPoints == 0)
                {
                    campaign.EndTurn();
                    continue;
                }

                int batch = Math.Min(live.MovementPoints, galPath.Steps.Count - gIdx);
                Assert.That(campaign.GalaxySession.TryMoveUnitAlongPath(galProbe.Id, [.. galPath.Steps.Skip(gIdx).Take(batch)]), Is.True);
                gIdx += batch;
                if (gIdx < galPath.Steps.Count)
                {
                    campaign.EndTurn();
                }
            }

            Assert.That(campaign.TryEnterStarSystemFromGalaxy(galProbe.Id, out _), Is.True);
            Assert.That(targetSys.SpatialMap, Is.SameAs(campaign.ActiveStarSystemSession.Map));
            Assert.That(campaign.TrySwitchStarSystem(campaign.GalaxySession.Map.HomeSystemCoord), Is.True);
        }
    }

    [Test]
    public void UniverseDomainConstructorsValidateAllArguments()
    {
        var dims = new HexMapDimensions(4, 4, wrapsEastWest: true);
        PlanetMap map = PlanetMapGenerator.Generate(dims, PlanetKind.EarthLike, WorldSeed.Default, includeSampleBorder: false);
        GalaxyMap galaxy = GalaxyGenerator.Generate(new HexMapDimensions(5, 5, false), WorldSeed.Default);
        StarSystemMap sysMap = StarSystemGenerator.Generate(new HexMapDimensions(5, 5, false), WorldSeed.Default);

        var sun = new Sun(0, "Sol", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0);
        var sunCompanion = new Sun(1, "Alpha B", SunSpectralClass.ClassB, new HexCoord(1, 0), 1.8, 3.2, StarColor.Blue, StarSize.Large);
        var sunSmallTieA = new Sun(0, "Tie A", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0, StarColor.Yellow, StarSize.Small);
        var sunSmallTieB = new Sun(1, "Tie B", SunSpectralClass.ClassG, new HexCoord(1, 0), 1.0, 1.4, StarColor.Yellow, StarSize.Small);
        var sunSmallTieC = new Sun(2, "Tie C", SunSpectralClass.ClassG, new HexCoord(0, 1), 1.0, 1.4, StarColor.Yellow, StarSize.Small);
        var sunExtra = new Sun(3, "Extra", SunSpectralClass.ClassM, new HexCoord(-1, 0), 0.6, 0.2);
        var planet = new Planet(0, "Earth", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, dims, isHomeworld: true, existingMap: map);
        var otherPlanet = new Planet(1, "Other", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.DesertWorld, PlanetKind.AridMars, dims);
        var system = new StarSystem(0, "Sol", WorldSeed.Default, galaxy.HomeSystemCoord, [sun], [planet]);

        using (Assert.EnterMultipleScope())
        {
            foreach (SunSpectralClass sc in Enum.GetValues<SunSpectralClass>())
            {
                Assert.That(sc.GetDisplayName(), Is.Not.Empty);
                Assert.That(Enum.IsDefined(sc.GetStarColor()), Is.True);
                Assert.That(Enum.IsDefined(sc.GetStarSize()), Is.True);
                (double r, double l) = sc.GetBaselineProfile();
                Assert.That(r, Is.GreaterThan(0.0));
                Assert.That(l, Is.GreaterThan(0.0));
            }

            // PrimarySun selects largest Size, then RadiusScale, then Luminosity, then lowest Id.
            var binaryWithLargeSecond = new StarSystem(10, "Binary", WorldSeed.Default, HexCoord.Origin, [sun, sunCompanion], [planet]);
            Assert.That(binaryWithLargeSecond.PrimarySun, Is.SameAs(sunCompanion));

            var tieBreakSystem = new StarSystem(11, "Tie", WorldSeed.Default, HexCoord.Origin, [sunSmallTieC, sunSmallTieB, sunSmallTieA], [planet]);
            Assert.That(tieBreakSystem.PrimarySun, Is.SameAs(sunSmallTieB));

            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetDisplayName());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetStarColor());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetStarSize());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SunSpectralClass)99).GetBaselineProfile());

            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(-1, "Sol", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0));
            Assert.Throws<ArgumentException>(() => new Sun(0, " ", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Sol", (SunSpectralClass)99, HexCoord.Origin, 1.0, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Sol", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0, color: (StarColor)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Sol", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 1.0, size: (StarSize)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Sol", SunSpectralClass.ClassG, HexCoord.Origin, 0.0, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Sol", SunSpectralClass.ClassG, HexCoord.Origin, double.NaN, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Sol", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, 0.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Sun(0, "Sol", SunSpectralClass.ClassG, HexCoord.Origin, 1.0, double.PositiveInfinity));

            Assert.Throws<ArgumentOutOfRangeException>(() => new HexField(HexCoord.Origin, (TerrainKind)99, TerrainVariant.Standard));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HexField(HexCoord.Origin, TerrainKind.Grassland, TerrainVariant.Standard, improvement: (TileImprovementKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HexField(HexCoord.Origin, TerrainKind.Grassland, TerrainVariant.Standard, weather: (WeatherKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HexField(HexCoord.Origin, TerrainKind.Grassland, TerrainVariant.Standard, new TileResourceDeposit(ResourceKind.Food, 0)));

            Assert.Throws<ArgumentNullException>(() => new PlanetWorldMap(null!));

            Assert.Throws<ArgumentOutOfRangeException>(() => new Planet(-1, "Earth", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, dims));
            Assert.Throws<ArgumentException>(() => new Planet(0, "", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, dims));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Planet(0, "Earth", WorldSeed.Default, HexCoord.Origin, (PlanetBodyKind)99, PlanetKind.EarthLike, dims));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Planet(0, "Earth", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.Terrestrial, (PlanetKind)99, dims));
            Assert.Throws<ArgumentNullException>(() => new Planet(0, "Earth", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, null!));
            Assert.Throws<ArgumentException>(() => new Planet(0, "Earth", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, new HexMapDimensions(6, 6), existingMap: map));

            // Mismatched dimensions AttachMaterializedMap is ignored safely without mutating.
            Planet unmaterialized = new(2, "Vesper", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.IceWorld, PlanetKind.IceWorld, new HexMapDimensions(8, 8));
            unmaterialized.AttachMaterializedMap(map);
            Assert.That(unmaterialized.IsMapMaterialized, Is.False);

            Assert.Throws<ArgumentOutOfRangeException>(() => new StarSystem(-1, "Sol", WorldSeed.Default, HexCoord.Origin, [sun], [planet]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, " ", WorldSeed.Default, HexCoord.Origin, [sun], [planet]));
            Assert.Throws<ArgumentNullException>(() => new StarSystem(0, "Sol", WorldSeed.Default, HexCoord.Origin, null!, [planet]));
            Assert.Throws<ArgumentNullException>(() => new StarSystem(0, "Sol", WorldSeed.Default, HexCoord.Origin, [sun], null!));
            var sunDupId = new Sun(0, "DupId", SunSpectralClass.ClassM, new HexCoord(2, 0), 0.6, 0.2);
            var planetDupId = new Planet(0, "DupId", WorldSeed.Default, new HexCoord(2, 0), PlanetBodyKind.Barren, PlanetKind.VolcanicToxic, dims);
            var planetDupCoord = new Planet(2, "DupCoord", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.Barren, PlanetKind.VolcanicToxic, dims);
            var systemDupId = new StarSystem(0, "SysDupId", WorldSeed.Default, new HexCoord(2, 2), [sun], [planet]);
            var systemDupCoord = new StarSystem(2, "SysDupCoord", WorldSeed.Default, galaxy.HomeSystemCoord, [sun], [planet]);

            Assert.Throws<ArgumentException>(() => new StarSystem(0, "Sol", WorldSeed.Default, HexCoord.Origin, [], [planet]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "Quad", WorldSeed.Default, HexCoord.Origin, [sunSmallTieA, sunSmallTieB, sunSmallTieC, sunExtra], [planet]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "DupCoord", WorldSeed.Default, HexCoord.Origin, [sun, sunSmallTieA], [planet]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "DupSunId", WorldSeed.Default, HexCoord.Origin, [sun, sunDupId], [planet]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "DupPlanetId", WorldSeed.Default, HexCoord.Origin, [sun], [planet, planetDupId]));
            Assert.Throws<ArgumentException>(() => new StarSystem(0, "DupPlanetCoord", WorldSeed.Default, HexCoord.Origin, [sun], [planet, planetDupCoord]));
            Assert.Throws<ArgumentNullException>(() => new StarSystem(0, "Sol", WorldSeed.Default, HexCoord.Origin, [null!], [planet]));
            Assert.Throws<ArgumentNullException>(() => new StarSystem(0, "Sol", WorldSeed.Default, HexCoord.Origin, [sun], [null!]));

            Assert.Throws<ArgumentException>(() => new UniverseModel(" ", WorldSeed.Default, galaxy, [system], system, planet));
            Assert.Throws<ArgumentNullException>(() => new UniverseModel("Cosmos", WorldSeed.Default, null!, [system], system, planet));
            Assert.Throws<ArgumentNullException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, null!, system, planet));
            Assert.Throws<ArgumentNullException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, [system], null!, planet));
            Assert.Throws<ArgumentNullException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, [system], system, null!));
            Assert.Throws<ArgumentException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, [], system, planet));
            Assert.Throws<ArgumentNullException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, [null!], system, planet));
            Assert.Throws<ArgumentException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, [system, systemDupId], system, planet));
            Assert.Throws<ArgumentException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, [system, systemDupCoord], system, planet));

            var otherSystem = new StarSystem(1, "Other", WorldSeed.Default, HexCoord.Origin, [sun], [otherPlanet]);
            Assert.Throws<ArgumentException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, [system], otherSystem, otherPlanet));
            Assert.Throws<ArgumentException>(() => new UniverseModel("Cosmos", WorldSeed.Default, galaxy, [system], system, otherPlanet));

            Assert.Throws<ArgumentNullException>(() => UniverseBuilder.Build(WorldSeed.Default, null!, sysMap, map));
            Assert.Throws<ArgumentNullException>(() => UniverseBuilder.Build(WorldSeed.Default, galaxy, null!, map));
            Assert.Throws<ArgumentNullException>(() => UniverseBuilder.Build(WorldSeed.Default, galaxy, sysMap, null!));

            // UniverseBuilder validates missing home star system on GalaxyMap or missing homeworld descriptor.
            var emptyObjects = new SpaceObjectKind[galaxy.Dimensions.TotalTiles];
            var emptyGalaxy = new GalaxyMap(galaxy.Dimensions, WorldSeed.Default, emptyObjects, new FogGrid(galaxy.Dimensions), galaxy.HomeSystemCoord);
            Assert.Throws<ArgumentException>(() => UniverseBuilder.Build(WorldSeed.Default, emptyGalaxy, sysMap, map));

            var noPlanetsSys = new StarSystemMap(
                sysMap.Dimensions,
                sysMap.Seed,
                sysMap.ToObjectArray(),
                sysMap.ToResourceDepositArray(),
                sysMap.Fog,
                sysMap.SunCoord,
                sysMap.EarthCoord,
                sysMap.MoonCoord,
                []);
            Assert.Throws<ArgumentException>(() => UniverseBuilder.Build(WorldSeed.Default, galaxy, noPlanetsSys, map));
        }
    }
}
