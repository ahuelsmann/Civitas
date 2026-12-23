using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;
using UniverseModel = Civitas.Core.Universe.Universe;

namespace Civitas.Core.Tests.Generation;

internal sealed partial class EarthContinentsAndSolSystemTests
{
    [Test]
    public void DeterministicIntegerSqrtAndSolGoldenLayoutRemainExact()
    {
        var sysDims = new HexMapDimensions(28, 28, wrapsEastWest: false);
        StarSystemMap sol = StarSystemGenerator.GenerateHomeSystem(sysDims, WorldSeed.Default);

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
            Assert.That(objectCounts[SpaceObjectKind.AsteroidBelt], Is.EqualTo(12));
            Assert.That(objectCounts[SpaceObjectKind.Nebula], Is.EqualTo(44));

            StarSystemMap compactSol = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(15, 11, wrapsEastWest: false), WorldSeed.Default);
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

            StarSystemMap tallSol = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(15, 22, wrapsEastWest: false), WorldSeed.Default);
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

            StarSystemMap tooNarrow = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(14, 11, wrapsEastWest: false), WorldSeed.Default);
            StarSystemMap tooShort = StarSystemGenerator.GenerateHomeSystem(new HexMapDimensions(15, 10, wrapsEastWest: false), WorldSeed.Default);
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
    public void HomeSolSystemHasAllEightRealPlanetsInStrictOrbitalOrderAcrossSizesAndSeeds(int width, int height)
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
                StarSystemMap solMap = StarSystemGenerator.GenerateHomeSystem(sysDims, seed);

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
                GalaxyMap galaxy = GalaxyGenerator.Generate(galDims, WorldSeed.Default);
                StarSystemMap solMap = StarSystemGenerator.GenerateHomeSystem(sysDims, WorldSeed.Default);
                PlanetMap earthMap = solMap.Planets[0].GenerateMap(planetDims, includeSampleBorder: true);
                UniverseModel universe = UniverseBuilder.Build(WorldSeed.Default, galaxy, solMap, earthMap);
                StarSystem sol = universe.HomeStarSystem;

                Assert.That(sol.Name, Is.EqualTo("Sol"));
                Assert.That(sol.Planets, Has.Count.EqualTo(15)); // 8 planets + 7 iconic moons
                Assert.That(sol.Planets.Single(p => p.Name == "Mercury").BodyKind, Is.EqualTo(PlanetBodyKind.Barren));
                Assert.That(sol.Planets.Single(p => p.Name == "Venus").BodyKind, Is.EqualTo(PlanetBodyKind.Volcanic));
                Assert.That(sol.Planets.Single(p => p.Name == "Earth").BodyKind, Is.EqualTo(PlanetBodyKind.Terrestrial));
                Assert.That(sol.Planets.Single(p => p.Name == "Luna").BodyKind, Is.EqualTo(PlanetBodyKind.Moon));
                Assert.That(sol.Planets.Single(p => p.Name == "Mars").BodyKind, Is.EqualTo(PlanetBodyKind.DesertWorld));
                Assert.That(sol.Planets.Single(p => p.Name == "Jupiter").BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
                Assert.That(sol.Planets.Single(p => p.Name == "Saturn").BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
                Assert.That(sol.Planets.Single(p => p.Name == "Uranus").BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
                Assert.That(sol.Planets.Single(p => p.Name == "Neptune").BodyKind, Is.EqualTo(PlanetBodyKind.GasGiant));
            }

            Assert.That(PlanetBodyKind.Volcanic.SupportsWeather(), Is.True);
            Assert.That(PlanetBodyKind.Volcanic.SupportsBlizzards(), Is.False);
            Assert.That(PlanetBodyKind.Volcanic.SupportsRivers(PlanetKind.VolcanicToxic), Is.False);
            Assert.That(PlanetBodyKind.Volcanic.SupportsLivingDeposits(PlanetKind.VolcanicToxic), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => ((PlanetBodyKind)99).SupportsWeather());
        }
    }

    [Test]
    public void EnsureLargeContinentCountSplitsSupercontinentsAndTrimsExcessContinents()
    {
        var dims = new HexMapDimensions(24, 16, wrapsEastWest: true);
        var isLand = new bool[dims.TotalTiles];
        var elev = new long[dims.TotalTiles];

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
    public void DescriptorTemplateOverridesAndOuterSunCountsBehaveExactly()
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

        PlanetMap inherited = descriptor.GenerateMap(dims, includeSampleBorder: false, PlanetBodyKind.Terrestrial, useEarthTemplate: null);
        PlanetMap overridden = descriptor.GenerateMap(dims, includeSampleBorder: false, PlanetBodyKind.Terrestrial, useEarthTemplate: false);
        Assert.That(CountTerrainDifferences(inherited, overridden, dims), Is.GreaterThan(300));

        var at1200 = new HexMapDimensions(40, 30, wrapsEastWest: true);
        var over1200 = new HexMapDimensions(41, 30, wrapsEastWest: true);
        PlanetMap mapAt1200 = PlanetMapGenerator.Generate(at1200, PlanetKind.EarthLike, WorldSeed.Default, useEarthTemplate: true);
        PlanetMap mapAt1200False = PlanetMapGenerator.Generate(at1200, PlanetKind.EarthLike, WorldSeed.Default, useEarthTemplate: false);
        PlanetMap mapOver1200 = PlanetMapGenerator.Generate(over1200, PlanetKind.EarthLike, WorldSeed.Default, useEarthTemplate: true);
        PlanetMap mapOver1200False = PlanetMapGenerator.Generate(over1200, PlanetKind.EarthLike, WorldSeed.Default, useEarthTemplate: false);
        Assert.That(CountTerrainDifferences(mapAt1200, mapAt1200False, at1200), Is.Zero);
        Assert.That(CountTerrainDifferences(mapOver1200, mapOver1200False, over1200), Is.GreaterThan(200));

        var homeEarth = new Planet(0, "Earth", WorldSeed.Default, new HexCoord(0, 0), PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, dims, isHomeworld: true);
        var outerEarth = new Planet(1, "OuterEarth", WorldSeed.Default, new HexCoord(0, 0), PlanetBodyKind.Terrestrial, PlanetKind.EarthLike, dims, isHomeworld: false);

        Assert.That(CountTerrainDifferences(homeEarth.Map.UnderlyingMap, outerEarth.Map.UnderlyingMap, dims), Is.GreaterThan(300));
        Assert.That(WeatherSimulation.ComputeTargetCounts(1600, allowBlizzards: true), Is.EqualTo((2, 2, 1, 2)));

        var sysDims = new HexMapDimensions(24, 24, wrapsEastWest: false);
        var seenStarCounts = new HashSet<int>();
        for (ulong s = 1; s <= 40; s++)
        {
            HexCoord[] suns = UniverseBuilder.BuildOuterSunCoords(new WorldSeed(s), sysDims);
            seenStarCounts.Add(suns.Length);
        }

        Assert.That(seenStarCounts, Is.EquivalentTo(ExpectedOuterStarCounts));
    }

    private static (int BoundaryMountains, int BoundaryMountainsWithHills, int TotalMountains) MeasureEarthBoundaryMountains(
        HexMapDimensions dims,
        PlanetMap map)
    {
        int boundaryMountains = 0;
        int boundaryMountainsWithHills = 0;
        int totalMountains = 0;
        for (int r = 0; r < dims.Height; r++)
        {
            for (int c = 0; c < dims.Width; c++)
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
                    if (!dims.TryResolveNeighbor(coord, dir, out HexCoord nb))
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

        return (boundaryMountains, boundaryMountainsWithHills, totalMountains);
    }

    private static (int BoundaryMountains, int BoundaryMountainsWithHills, int TotalHills, int ProtectedNeighbors) MeasureMountainFoothills(
        HexMapDimensions dims,
        PlanetMap map)
    {
        int boundaryMountains = 0;
        int boundaryMountainsWithHills = 0;
        int totalHills = 0;
        int protectedNeighbors = 0;
        for (int r = 0; r < dims.Height; r++)
        {
            for (int c = 0; c < dims.Width; c++)
            {
                TerrainKind t = map.GetTerrain(c, r);
                if (t == TerrainKind.Hills)
                {
                    totalHills++;
                    continue;
                }

                if (t != TerrainKind.Mountain)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(c, r);
                bool hasHillsNeighbor = false;
                bool hasNonMountainNeighbor = false;
                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (!dims.TryResolveNeighbor(coord, dir, out HexCoord nb))
                    {
                        continue;
                    }

                    TerrainKind nbTerrain = map.GetTerrain(nb);
                    if (nbTerrain == TerrainKind.Hills)
                    {
                        hasHillsNeighbor = true;
                    }

                    if (nbTerrain is TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Marsh or TerrainKind.Coast or TerrainKind.Ocean or TerrainKind.Snow or TerrainKind.Glacier)
                    {
                        protectedNeighbors++;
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

        return (boundaryMountains, boundaryMountainsWithHills, totalHills, protectedNeighbors);
    }

    private static bool HasFlatNonHillsMountainNeighbor(HexMapDimensions dims, PlanetMap map)
    {
        for (int r = 0; r < dims.Height; r++)
        {
            for (int c = 0; c < dims.Width; c++)
            {
                if (map.GetTerrain(c, r) != TerrainKind.Mountain)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(c, r);
                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (dims.TryResolveNeighbor(coord, dir, out HexCoord nb) &&
                        map.GetTerrain(nb) is TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Desert or TerrainKind.Tundra)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static int CountLandInLonLatWindow(
        PlanetMap map,
        HexMapDimensions dims,
        double minLon,
        double maxLon,
        double minLat,
        double maxLat) =>
        CountMatchingInLonLatWindow(map, dims, minLon, maxLon, minLat, maxLat, static t => !t.IsWaterTerrain());

    private static int CountOceanInLonLatWindow(
        PlanetMap map,
        HexMapDimensions dims,
        double minLon,
        double maxLon,
        double minLat,
        double maxLat) =>
        CountMatchingInLonLatWindow(map, dims, minLon, maxLon, minLat, maxLat, static t => t.IsWaterTerrain());

    private static int CountMatchingInLonLatWindow(
        PlanetMap map,
        HexMapDimensions dims,
        double minLon,
        double maxLon,
        double minLat,
        double maxLat,
        Func<TerrainKind, bool> predicate)
    {
        (double cMin, double rMax) = PlanetMapGenerator.ProjectEarthLonLatToOffset(minLon, minLat, dims);
        (double cMax, double rMin) = PlanetMapGenerator.ProjectEarthLonLatToOffset(maxLon, maxLat, dims);
        int colStart = minLon <= -180.0 && maxLon >= 180.0 ? 0 : Math.Clamp((int)Math.Floor(cMin), 0, dims.Width - 1);
        int colEnd = minLon <= -180.0 && maxLon >= 180.0 ? dims.Width - 1 : Math.Clamp((int)Math.Ceiling(cMax), 0, dims.Width - 1);
        int rowStart = Math.Clamp((int)Math.Floor(rMin), 0, dims.Height - 1);
        int rowEnd = Math.Clamp((int)Math.Ceiling(rMax), 0, dims.Height - 1);

        int count = 0;
        for (int row = rowStart; row <= rowEnd; row++)
        {
            for (int col = colStart; col <= colEnd; col++)
            {
                if (predicate(map.GetTerrain(col, row)))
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

    private static (bool FoundStart, bool FoundGoal, bool Connected) ProbeSixNeighborPath(
        PlanetMap map,
        HexMapDimensions dims,
        (double LonDeg, double LatDeg) startLonLat,
        (double LonDeg, double LatDeg) goalLonLat,
        Func<TerrainKind, bool> traversable,
        (double MinLon, double MaxLon, double MinLat, double MaxLat)? searchWindow = null)
    {
        int minWinCol = 0;
        int maxWinCol = dims.Width - 1;
        int minWinRow = 0;
        int maxWinRow = dims.Height - 1;
        bool hasWindow = searchWindow is not null;
        if (searchWindow is { } win)
        {
            (double c0, double r1) = PlanetMapGenerator.ProjectEarthLonLatToOffset(win.MinLon, win.MinLat, dims);
            (double c1, double r0) = PlanetMapGenerator.ProjectEarthLonLatToOffset(win.MaxLon, win.MaxLat, dims);
            minWinCol = Math.Clamp((int)Math.Floor(c0 - 0.5), 0, dims.Width - 1);
            maxWinCol = Math.Clamp((int)Math.Ceiling(c1), 0, dims.Width - 1);
            minWinRow = Math.Clamp((int)Math.Floor(r0), 0, dims.Height - 1);
            maxWinRow = Math.Clamp((int)Math.Ceiling(r1), 0, dims.Height - 1);
        }

        bool IsInsideWindow(HexCoord coord)
        {
            if (!hasWindow)
            {
                return true;
            }

            (int c, int r) = coord.ToOffset();
            return r >= minWinRow && r <= maxWinRow && c >= minWinCol && c <= maxWinCol;
        }

        bool foundStart = TryFindMatchingTileNearLonLat(
            map,
            dims,
            startLonLat.LonDeg,
            startLonLat.LatDeg,
            (c, t) => IsInsideWindow(c) && traversable(t),
            out HexCoord start);
        bool foundGoal = TryFindMatchingTileNearLonLat(
            map,
            dims,
            goalLonLat.LonDeg,
            goalLonLat.LatDeg,
            (c, t) => IsInsideWindow(c) && traversable(t),
            out HexCoord goal);
        if (!foundStart || !foundGoal)
        {
            return (foundStart, foundGoal, false);
        }

        var visited = new HashSet<HexCoord> { start };
        var queue = new Queue<HexCoord>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            HexCoord current = queue.Dequeue();
            if (current == goal)
            {
                return (true, true, true);
            }

            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!dims.TryResolveNeighbor(current, dir, out HexCoord next) ||
                    visited.Contains(next) ||
                    !IsInsideWindow(next) ||
                    !traversable(map.GetTerrain(next)))
                {
                    continue;
                }

                visited.Add(next);
                queue.Enqueue(next);
            }
        }

        return (true, true, false);
    }

    private static bool HasSixNeighborAntimeridianLandLink(PlanetMap map, HexMapDimensions dims, int minRow, int maxRow)
    {
        for (int r = Math.Max(0, minRow); r <= Math.Min(dims.Height - 1, maxRow); r++)
        {
            HexCoord westEdge = HexCoord.FromOffset(0, r);
            if (map.GetTerrain(westEdge).IsWaterTerrain())
            {
                continue;
            }

            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!dims.TryResolveNeighbor(westEdge, dir, out HexCoord nb))
                {
                    continue;
                }

                (int nbCol, _) = nb.ToOffset();
                if (nbCol == dims.Width - 1 && !map.GetTerrain(nb).IsWaterTerrain())
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryFindMatchingTileNearLonLat(
        PlanetMap map,
        HexMapDimensions dims,
        double lonDeg,
        double latDeg,
        Func<HexCoord, TerrainKind, bool> predicate,
        out HexCoord match)
    {
        (double colD, double rowD) = PlanetMapGenerator.ProjectEarthLonLatToOffset(lonDeg, latDeg, dims);
        int centerRow = Math.Clamp((int)Math.Round(rowD), 0, dims.Height - 1);
        int centerCol = dims.WrapOffsetColumn((int)Math.Round(colD - ((centerRow & 1) * 0.5)));

        for (int radius = 0; radius <= 2; radius++)
        {
            for (int dr = -radius; dr <= radius; dr++)
            {
                int row = centerRow + dr;
                if (row < 0 || row >= dims.Height)
                {
                    continue;
                }

                for (int dc = -radius; dc <= radius; dc++)
                {
                    int col = dims.WrapOffsetColumn(centerCol + dc);
                    HexCoord candidate = HexCoord.FromOffset(col, row);
                    if (predicate(candidate, map.GetTerrain(col, row)))
                    {
                        match = candidate;
                        return true;
                    }
                }
            }
        }

        match = default;
        return false;
    }

    private static (double X, double Z) ToWorldPlane(HexCoord coord) =>
        (Sqrt3 * (coord.Q + (0.5 * coord.R)), 1.5 * coord.R);
}
