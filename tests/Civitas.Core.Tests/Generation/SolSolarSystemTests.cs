using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Generation;

[TestFixture]
internal sealed class SolSolarSystemTests
{
    private static readonly string[] OrderedSolPlanets =
    [
        "Mercury",
        "Venus",
        "Earth",
        "Mars",
        "Jupiter",
        "Saturn",
        "Uranus",
        "Neptune",
    ];

    private static readonly (string MoonName, string ParentPlanetName, string ExpectedArchetypeId)[] ExpectedSolMoons =
    [
        ("Luna", "Earth", "planet.lunar_moon"),
        ("Io", "Jupiter", "planet.volcanic_moon"),
        ("Europa", "Jupiter", "planet.ice_moon"),
        ("Ganymede", "Jupiter", "planet.basalt_moon"),
        ("Titan", "Saturn", "planet.desert_moon"),
        ("Enceladus", "Saturn", "planet.ice_moon"),
        ("Triton", "Neptune", "planet.ice_moon"),
    ];

    [Test]
    public void Full48x48SolSystemContainsAll8PlanetsInOrbitalOrderRingsAndAll7IconicMoons()
    {
        var sysDims = new HexMapDimensions(48, 48, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(24, 16, wrapsEastWest: true);
        var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);

        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            planetDims,
            sysDims,
            galDims,
            rivalCount: 0,
            contentCatalog: GameContentCatalog.Default);

        StarSystemMap solMap = campaign.HomeStarSystemSession.Map;
        StarSystem sol = campaign.Universe.HomeStarSystem;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sol.IsHomeSystem, Is.True);
            Assert.That(sol.Name, Is.EqualTo("Sol"));
            Assert.That(solMap.Planets, Has.Count.EqualTo(8));
            Assert.That(solMap.Moons, Has.Count.EqualTo(7));
            Assert.That(sol.Planets, Has.Count.EqualTo(15));

            // All 15 bodies + Sun occupy distinct in-bounds coordinates.
            var occupied = new HashSet<HexCoord> { solMap.SunCoord };
            foreach (Planet body in sol.Planets)
            {
                (int col, int row) = body.Coord.ToOffset();
                Assert.That(sysDims.IsOffsetInBounds(col, row), Is.True);
                Assert.That(occupied.Add(body.Coord), Is.True, $"Duplicate Sol coordinate on {body.Name}.");
            }

            // Earth starting planet invariants stay intact.
            Planet earth = sol.Planets.Single(static p => p.Name == "Earth");
            Assert.That(earth.IsHomeworld, Is.True);
            Assert.That(earth.Coord, Is.EqualTo(solMap.EarthCoord));
            Assert.That(earth.Map.UnderlyingMap, Is.SameAs(campaign.HomePlanetMap));
            Assert.That(solMap.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(4));

            // Strict ascending orbital radii for all 8 planets around Sol.
            double prevDist = 0.0;
            foreach (string planetName in OrderedSolPlanets)
            {
                Planet planet = sol.Planets.Single(p => p.Name == planetName);
                double dist = HexWorldRadius(solMap.SunCoord, planet.Coord);
                Assert.That(dist, Is.GreaterThan(prevDist), $"Expected {planetName} further from Sol than previous planet.");
                prevDist = dist;
                Assert.That(planet.ParentPlanetId, Is.Null);
            }

            // Rings metadata: Saturn and Uranus have rings; others do not.
            Assert.That(sol.Planets.Single(static p => p.Name == "Saturn").HasRings, Is.True);
            Assert.That(sol.Planets.Single(static p => p.Name == "Uranus").HasRings, Is.True);
            foreach (string ringless in new[] { "Mercury", "Venus", "Earth", "Mars", "Jupiter", "Neptune" })
            {
                Assert.That(sol.Planets.Single(p => p.Name == ringless).HasRings, Is.False);
            }

            // All 7 iconic moons are adjacent (hex distance 1) to their parent planet and have valid archetypes & surfaces.
            foreach ((string moonName, string parentName, string expectedArchId) in ExpectedSolMoons)
            {
                Planet parent = sol.Planets.Single(p => p.Name == parentName);
                Planet moon = sol.Planets.Single(p => p.Name == moonName);
                PlanetDescriptor? moonDesc = solMap.FindMoonAt(moon.Coord);

                Assert.That(moonDesc, Is.Not.Null);
                Assert.That(moonDesc!.Name, Is.EqualTo(moonName));
                Assert.That(solMap.GetObject(moon.Coord), Is.EqualTo(SpaceObjectKind.Moon));
                Assert.That(moon.BodyKind, Is.EqualTo(PlanetBodyKind.Moon));
                Assert.That(moon.ParentPlanetId, Is.EqualTo(parent.Id));
                Assert.That(moon.HasRings, Is.False);
                Assert.That(moon.PlanetArchetypeId, Is.EqualTo(expectedArchId));
                Assert.That(moon.Coord.DistanceTo(parent.Coord), Is.EqualTo(1));
                Assert.That(sol.GetMoonsOf(parent.Id), Does.Contain(moon));
            }

            Assert.That(solMap.FindMoonAt(HexCoord.FromOffset(-1, -1)), Is.Null);
            Assert.That(solMap.FindMoonAt(solMap.SunCoord), Is.Null);

            // Every planet and iconic moon in Sol can be entered; terrestrial worlds/moons get a live Settler, gas giants do not (#99).
            foreach (Planet body in sol.Planets)
            {
                Assert.That(campaign.TrySelectPlanet(body.Coord, allowUnexplored: true), Is.True, $"Failed to enter {body.Name}.");
                Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo(body.Name));
                Assert.That(
                    campaign.ActivePlanetSession.Settler.IsAlive,
                    Is.EqualTo(body.BodyKind.SupportsTerrestrialSettler()),
                    $"Unexpected Settler.IsAlive state for {body.Name} ({body.BodyKind}).");
            }

            // Background preparation spec propagates IsHomeSystem = true for Sol worlds,
            // and Jupiter/Saturn/Uranus/Neptune resolve giant archetypes cleanly with zero liquid oceans.
            Planet jupiter = sol.Planets.Single(static p => p.Name == "Jupiter");
            Planet saturn = sol.Planets.Single(static p => p.Name == "Saturn");
            Planet uranus = sol.Planets.Single(static p => p.Name == "Uranus");
            Planet neptune = sol.Planets.Single(static p => p.Name == "Neptune");
            Assert.That(jupiter.PlanetArchetypeId, Is.EqualTo("planet.gas_giant"));
            Assert.That(saturn.PlanetArchetypeId, Is.EqualTo("planet.gas_giant"));
            Assert.That(uranus.PlanetArchetypeId, Is.EqualTo("planet.ringed_ice_giant"));
            Assert.That(neptune.PlanetArchetypeId, Is.EqualTo("planet.ringed_ice_giant"));
            Assert.That(jupiter.Map.UnderlyingMap.ToTerrainArray().Any(static t => t.IsWaterTerrain()), Is.False);
            Assert.That(uranus.Map.UnderlyingMap.ToTerrainArray().Any(static t => t.IsWaterTerrain()), Is.False);
            Assert.That(neptune.Map.UnderlyingMap.ToTerrainArray().Any(static t => t.IsWaterTerrain()), Is.False);
            Assert.That(campaign.TryCreatePlanetPreparationSpec(jupiter.Coord, allowUnexplored: true, out PlanetSurfacePreparationSpec jupSpec), Is.True);
            Assert.That(jupSpec.IsHomeSystem, Is.True);

            // Outer system metadata: GetMoonsOf(0) returns outer inner-world moon and HasRings aligns across map & domain.
            StarSystem? outerSys = campaign.Universe.StarSystems.FirstOrDefault(static s => !s.IsHomeSystem);
            Assert.That(outerSys, Is.Not.Null);
            Assert.That(outerSys!.GetMoonsOf(0).Any(static m => m.BodyKind == PlanetBodyKind.Moon), Is.True);
            StarSystemMap outerPreview = StarSystemGenerator.GenerateOuterSystem(
                sysDims,
                outerSys.SystemSeed,
                [.. outerSys.Suns.Select(static s => s.Coord)],
                GameContentCatalog.Default,
                minPlanetOrbitDistance: outerSys.IsMultiTile ? 3 : 2);
            foreach (PlanetDescriptor outerDesc in outerPreview.Planets)
            {
                Assert.That(outerSys.FindPlanetAt(outerDesc.SystemCoord)!.HasRings, Is.EqualTo(outerDesc.HasRings));
            }

            // Compact 15x11 Sol keeps AsteroidBelt tiles present, while normal Sol layouts (48x48, 28x28, 15x22)
            // place every AsteroidBelt tile strictly between Mars and Jupiter orbits.
            StarSystemMap compactSol = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(15, 11, wrapsEastWest: false), WorldSeed.Default);
            Assert.That(Enumerable.Range(0, compactSol.Dimensions.TotalTiles).Count(i => compactSol.GetObject(i % 15, i / 15) == SpaceObjectKind.AsteroidBelt), Is.GreaterThan(0));
            foreach ((HexMapDimensions beltDims, ulong beltSeed) in new[]
            {
                (sysDims, WorldSeed.Default.Value),
                (new HexMapDimensions(28, 28, wrapsEastWest: false), WorldSeed.Default.Value),
                (new HexMapDimensions(15, 22, wrapsEastWest: false), WorldSeed.Default.Value),
                (new HexMapDimensions(15, 22, wrapsEastWest: false), 0UL),
            })
            {
                StarSystemMap beltSol = StarSystemGenerator.GenerateHomeSystem(beltDims, new WorldSeed(beltSeed));
                double marsR = HexWorldRadius(beltSol.SunCoord, beltSol.MarsCoord!.Value);
                double jupR = HexWorldRadius(beltSol.SunCoord, beltSol.Planets.Single(static p => p.Name == "Jupiter").SystemCoord);
                int beltCount = 0;
                for (int r = 0; r < beltDims.Height; r++)
                {
                    for (int c = 0; c < beltDims.Width; c++)
                    {
                        if (beltSol.GetObject(c, r) == SpaceObjectKind.AsteroidBelt)
                        {
                            beltCount++;
                            double br = HexWorldRadius(beltSol.SunCoord, HexCoord.FromOffset(c, r));
                            Assert.That(br, Is.GreaterThan(marsR).And.LessThan(jupR));
                        }
                    }
                }

                Assert.That(beltCount, Is.GreaterThan(0));
            }

            // Custom outer GasGiant + IceWorld archetype preserves HasRings = true even on even planet ID (2).
            var customIceGiantCatalog = new GameContentCatalog(
                GameContentCatalog.Default.Biomes,
                GameContentCatalog.Default.Units,
                GameContentCatalog.Default.Sites,
                GameContentCatalog.Default.Techs,
                [
                    .. GameContentCatalog.Default.PlanetArchetypes.Where(static p => p.Id is not ("planet.gas_giant" or "planet.ringed_ice_giant")),
                    new("planet.custom_ice_giant_a", PlanetKind.IceWorld, "Custom Ice Giant A", 24, 16, true, false, ["biome.snow", "biome.glacier"], ["ice_giant"], PlanetBodyKind.GasGiant),
                    new("planet.custom_ice_giant_b", PlanetKind.IceWorld, "Custom Ice Giant B", 24, 16, true, false, ["biome.snow", "biome.glacier"], ["ice_giant"], PlanetBodyKind.GasGiant),
                ]);
            StarSystemMap customOuterMap = StarSystemGenerator.GenerateOuterSystem(
                new HexMapDimensions(24, 20, wrapsEastWest: false),
                WorldSeed.Default,
                [new HexCoord(6, 6)],
                customIceGiantCatalog);
            PlanetDescriptor evenIdCustomIceGiant = customOuterMap.Planets.Single(static p => p.Id == 2);
            Assert.That(evenIdCustomIceGiant.BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
            Assert.That(evenIdCustomIceGiant.Kind, Is.EqualTo(PlanetKind.IceWorld));
            Assert.That(evenIdCustomIceGiant.HasRings, Is.True);
        }
    }

    [Test]
    public void MinimalCatalogFallbackAndConstructorValidationHandleMoonsCleanly()
    {
        var minimalPlanets = GameContentCatalog.Default.PlanetArchetypes
            .Where(static p => p.Id is "planet.earth_like" or "planet.mars" or "planet.arid_mars" or "planet.ice_world" or "planet.volcanic_toxic" or "planet.barren_rock")
            .ToList();
        var minimalCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            minimalPlanets);

        var sysDims = new HexMapDimensions(24, 20, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(16, 10, wrapsEastWest: true);
        StarSystemMap solMap = StarSystemGenerator.GenerateHomeSystem(sysDims, WorldSeed.Default, minimalCatalog);

        // Reduced catalog keeping customized planet.lunar_moon (14x10) while omitting exotic moons
        // resolves Io, Ganymede, Titan, and AridMars outer fallback moons without hijacking them to planet.lunar_moon.
        PlanetArchetypeDefinition origLunar = GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.lunar_moon");
        var customLunar = new PlanetArchetypeDefinition(
            origLunar.Id, origLunar.PlanetType, origLunar.DisplayNameKey, 14, 10,
            origLunar.HasAtmosphere, origLunar.HasOcean, origLunar.AllowedBiomeIds, origLunar.Tags, origLunar.BodyKind);
        var lunarOnlyPlanets = minimalPlanets
            .Append(customLunar)
            .ToList();
        var lunarOnlyCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            lunarOnlyPlanets);
        var lunarCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            planetDims,
            sysDims,
            new HexMapDimensions(12, 10, wrapsEastWest: false),
            rivalCount: 0,
            contentCatalog: lunarOnlyCatalog);
        Planet domainIo = lunarCampaign.Universe.HomeStarSystem.Planets.Single(static p => p.Name == "Io");
        Planet domainGanymede = lunarCampaign.Universe.HomeStarSystem.Planets.Single(static p => p.Name == "Ganymede");
        Planet domainTitan = lunarCampaign.Universe.HomeStarSystem.Planets.Single(static p => p.Name == "Titan");
        Planet domainLuna = lunarCampaign.Universe.HomeStarSystem.Planets.Single(static p => p.Name == "Luna");
        // Materialize and assert domain maps BEFORE TrySelectPlanet so UniverseBuilder -> Planet is tested independently of session caching.
        PlanetMap domainIoMap = domainIo.Map.UnderlyingMap;
        PlanetMap domainGanymedeMap = domainGanymede.Map.UnderlyingMap;
        PlanetMap domainTitanMap = domainTitan.Map.UnderlyingMap;
        PlanetMap domainLunaMap = domainLuna.Map.UnderlyingMap;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(domainIo.GenerationKind, Is.EqualTo(PlanetKind.VolcanicToxic));
            Assert.That(domainIo.PlanetArchetypeId, Is.Null);
            Assert.That(domainIoMap.PlanetArchetypeId, Is.Null);
            Assert.That(domainLuna.PlanetArchetypeId, Is.EqualTo("planet.lunar_moon"));
            Assert.That(domainLunaMap.Dimensions, Is.EqualTo(new HexMapDimensions(14, 10, wrapsEastWest: true)));
            Assert.That(domainGanymede.PlanetArchetypeId, Is.Null);
            Assert.That(domainGanymedeMap.Dimensions, Is.EqualTo(planetDims));
            Assert.That(domainGanymedeMap.PlanetArchetypeId, Is.Null);
            Assert.That(domainTitan.PlanetArchetypeId, Is.Null);
            Assert.That(domainTitanMap.Dimensions, Is.EqualTo(planetDims));
            Assert.That(domainTitanMap.PlanetArchetypeId, Is.Null);
        }

        Assert.That(lunarCampaign.TrySelectPlanet(domainLuna.Coord, allowUnexplored: true), Is.True);
        var lunaDimensions = lunarCampaign.ActivePlanetMap.Dimensions;
        Assert.That(lunarCampaign.TrySelectPlanet(domainGanymede.Coord, allowUnexplored: true), Is.True);
        HexMapDimensions ganymedeDimensions = lunarCampaign.ActivePlanetMap.Dimensions;
        string? ganymedeActiveArch = lunarCampaign.ActivePlanetMap.PlanetArchetypeId;
        Assert.That(lunarCampaign.TrySelectPlanet(domainTitan.Coord, allowUnexplored: true), Is.True);
        HexMapDimensions titanDimensions = lunarCampaign.ActivePlanetMap.Dimensions;
        string? titanActiveArch = lunarCampaign.ActivePlanetMap.PlanetArchetypeId;
        Assert.That(lunarCampaign.TrySelectPlanet(domainIo.Coord, allowUnexplored: true), Is.True);
        StarSystemMap fallbackOuter = StarSystemGenerator.GenerateOuterSystem(sysDims, new WorldSeed(4245UL), [new HexCoord(5, 5)], lunarOnlyCatalog);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(solMap.Moons, Has.Count.EqualTo(7));
            Assert.That(solMap.Moons.All(static m => m.ArchetypeId is null), Is.True);
            Assert.That(solMap.Planets.Single(static p => p.Name == "Jupiter").ArchetypeId, Is.Null);
            Assert.That(lunaDimensions, Is.EqualTo(new HexMapDimensions(14, 10, wrapsEastWest: true)));
            Assert.That(ganymedeActiveArch, Is.Null);
            Assert.That(ganymedeDimensions, Is.EqualTo(planetDims));
            Assert.That(titanActiveArch, Is.Null);
            Assert.That(titanDimensions, Is.EqualTo(planetDims));
            Assert.That(fallbackOuter.FindMoonAt(fallbackOuter.MoonCoord)?.ParentPlanetId, Is.EqualTo(0));
            for (ulong s = 4243UL; s <= 4252UL; s++)
            {
                StarSystemMap extraFallbackOuter = StarSystemGenerator.GenerateOuterSystem(sysDims, new WorldSeed(s), [new HexCoord(5, 5)], lunarOnlyCatalog);
                Assert.That(extraFallbackOuter.FindMoonAt(extraFallbackOuter.MoonCoord)?.ParentPlanetId, Is.EqualTo(0));
            }
            var fallbackOuterSession = new StarSystemTurnSession(fallbackOuter, planetDims, contentCatalog: lunarOnlyCatalog);
            Assert.That(fallbackOuterSession.TryGetOrCreatePlanetSurface(fallbackOuter.MoonCoord, out ColonizedBody? outerMoonBody, allowUnexplored: true), Is.True);
            Assert.That(outerMoonBody!.Map.PlanetArchetypeId, Is.Null);
            Assert.That(outerMoonBody.Map.Dimensions, Is.EqualTo(planetDims));
            Assert.That(lunarCampaign.ActivePlanetMap.Kind, Is.EqualTo(domainIoMap.Kind));
            Assert.That(lunarCampaign.ActivePlanetMap.PlanetArchetypeId, Is.Null);
            Assert.That(lunarCampaign.ActivePlanetMap.ToTerrainArray(), Is.EqualTo(domainIoMap.ToTerrainArray()));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new Planet(0, "BadMoon", WorldSeed.Default, HexCoord.Origin, PlanetBodyKind.Moon, PlanetKind.AridMars, planetDims, parentPlanetId: -1));
        }
    }

    private static double HexWorldRadius(HexCoord sun, HexCoord body)
    {
        double sx = Math.Sqrt(3.0) * (sun.Q + (0.5 * sun.R));
        double sz = 1.5 * sun.R;
        double bx = Math.Sqrt(3.0) * (body.Q + (0.5 * body.R));
        double bz = 1.5 * body.R;
        return Math.Sqrt(((bx - sx) * (bx - sx)) + ((bz - sz) * (bz - sz)));
    }
}
