using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Generation;

[TestFixture]
internal sealed class WorldGenerationTests
{
    [Test]
    public void WorldSeedDeriveAndStreamsAreDeterministicAndValidated()
    {
        WorldSeed baseSeed = WorldSeed.Default;
        WorldSeed derivedA1 = baseSeed.Derive(1UL);
        WorldSeed derivedA2 = baseSeed.Derive(1UL);
        WorldSeed derivedB = baseSeed.Derive(2UL);
        WorldSeed zeroSeed = new(0UL);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(derivedA1, Is.EqualTo(derivedA2));
            Assert.That(derivedA1, Is.Not.EqualTo(derivedB));
            Assert.That(derivedA1, Is.Not.EqualTo(baseSeed));
            Assert.That(zeroSeed.Derive(0UL).Value, Is.Not.Zero);
            Assert.That(baseSeed.ToString(), Is.EqualTo("4349564954415301"));
            Assert.That(WorldSeed.SplitMix64(0UL), Is.EqualTo(0xE220_A839_7B1D_CDAFUL));
            Assert.That(WorldSeed.SplitMix64(1UL), Is.EqualTo(0x910A_2DEC_8902_5CC1UL));
            Assert.That(derivedA1.Value, Is.EqualTo(0x9F21_62B5_1497_B415UL));
            Assert.That(baseSeed.NextUInt64(0UL), Is.EqualTo(0xFAEB_B59B_50BF_3BF7UL));

            double unit = baseSeed.NextUnitDouble(42UL);
            Assert.That(unit, Is.GreaterThanOrEqualTo(0.0).And.LessThan(1.0));
            Assert.That(baseSeed.NextUnitDouble(42UL), Is.EqualTo(unit));
            Assert.That(baseSeed.NextUnitDouble(0UL), Is.EqualTo((0xFAEB_B59B_50BF_3BF7UL >> 11) * (1.0 / (1UL << 53))));

            int rolled = baseSeed.NextInt(7UL, 10);
            Assert.That(rolled, Is.EqualTo(3));
            Assert.That(baseSeed.NextInt(7UL, 10), Is.EqualTo(rolled));
            Assert.That(baseSeed.NextInt(7UL, 1), Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => baseSeed.NextInt(0UL, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => baseSeed.NextInt(0UL, -5));
        }
    }

    [Test]
    public void PlanetMapGeneratorIsDeterministicAndDistinctAcrossSeeds()
    {
        var dimensions = new HexMapDimensions(22, 14, wrapsEastWest: true);
        var seedA = new WorldSeed(1001UL);
        var seedB = new WorldSeed(2002UL);

        PlanetMap mapA1 = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedA);
        PlanetMap mapA2 = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedA);
        PlanetMap mapB = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seedB);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(mapA1.Dimensions, Is.EqualTo(dimensions));
            Assert.That(mapA1.Kind, Is.EqualTo(PlanetKind.EarthLike));
            Assert.That(mapA1.Seed, Is.EqualTo(seedA));
            Assert.That(mapA1.ToTerrainArray(), Is.EqualTo(mapA2.ToTerrainArray()));
            Assert.That(mapA1.StartingSettlerCoord, Is.EqualTo(mapA2.StartingSettlerCoord));
            Assert.That(mapA1.SampleCrossingCoord, Is.EqualTo(mapA2.SampleCrossingCoord));
            Assert.That(mapA1.Borders.Tiles.ToArray(), Is.EqualTo(mapA2.Borders.Tiles.ToArray()));
            Assert.That(mapA1.ToTerrainArray(), Is.Not.EqualTo(mapB.ToTerrainArray()));

            // Defensive copy does not mutate internal map state.
            TerrainKind[] copy = mapA1.ToTerrainArray();
            TerrainKind original = mapA1.GetTerrain(0, 0);
            copy[0] = original == TerrainKind.Mountain ? TerrainKind.Grassland : TerrainKind.Mountain;
            Assert.That(mapA1.GetTerrain(0, 0), Is.EqualTo(original));
            Assert.That(mapA1.GetTerrain(HexCoord.FromOffset(0, 0)), Is.EqualTo(original));
            Assert.That(mapA1.TerrainTiles.Length, Is.EqualTo(dimensions.TotalTiles));

            Assert.Throws<ArgumentNullException>(() => PlanetMapGenerator.Generate(null!, PlanetKind.EarthLike, seedA));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlanetMapGenerator.Generate(dimensions, (PlanetKind)99, seedA));
        }
    }

    [Test]
    public void PlanetMapEnforcesPolarWaterRealisticCoastlinesPassableStartAndStarterBorders()
    {
        var dimensions = new HexMapDimensions(22, 14, wrapsEastWest: true);
        PlanetKind[] kinds = [PlanetKind.EarthLike, PlanetKind.AridMars, PlanetKind.IceWorld, PlanetKind.VolcanicToxic];

        using (Assert.EnterMultipleScope())
        {
            foreach (PlanetKind kind in kinds)
            {
                PlanetMap map = PlanetMapGenerator.Generate(dimensions, kind, new WorldSeed(777UL));

                // Polar ocean/coast borders.
                for (int col = 0; col < dimensions.Width; col++)
                {
                    Assert.That(map.GetTerrain(col, 0), Is.AnyOf(TerrainKind.Ocean, TerrainKind.Coast));
                    Assert.That(map.GetTerrain(col, dimensions.Height - 1), Is.AnyOf(TerrainKind.Ocean, TerrainKind.Coast));
                }

                // Coastlines: Coast always touches land; Ocean never touches land.
                for (int row = 0; row < dimensions.Height; row++)
                {
                    for (int col = 0; col < dimensions.Width; col++)
                    {
                        TerrainKind cell = map.GetTerrain(col, row);
                        if (!cell.IsWaterTerrain())
                        {
                            continue;
                        }

                        HexCoord coord = HexCoord.FromOffset(col, row);
                        bool touchesLand = false;
                        foreach (HexDirection dir in HexDirectionExtensions.All)
                        {
                            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
                            {
                                TerrainKind neighborTerrain = map.GetTerrain(neighbor);
                                if (!neighborTerrain.IsWaterTerrain())
                                {
                                    touchesLand = true;
                                    break;
                                }
                            }
                        }

                        if (cell is TerrainKind.Coast or TerrainKind.CoralReef)
                        {
                            Assert.That(touchesLand, Is.True, $"{cell} at ({col},{row}) on {kind} must touch land.");
                        }
                        else
                        {
                            Assert.That(touchesLand, Is.False, $"Ocean at ({col},{row}) on {kind} must not touch land.");
                        }
                    }
                }

                // Guaranteed passable Grassland Settler spawn with >= 2 passable neighbors.
                Assert.That(map.GetTerrain(map.StartingSettlerCoord), Is.EqualTo(TerrainKind.Grassland));
                int passableNeighbors = CountPassableNeighbors(dimensions, map, map.StartingSettlerCoord);
                Assert.That(passableNeighbors, Is.GreaterThanOrEqualTo(2));

                // Starter session boots cleanly on generated map.
                var session = new PlanetTurnSession(dimensions, map.ToTerrainArray(), map.Borders, map.StartingSettlerCoord);
                Assert.That(session.GetValidMoveTargets().Count, Is.GreaterThanOrEqualTo(2));

                // Sample border & crossing tiles sit exclusively on passable tiles.
                Assert.That(map.Borders.CountBorderTiles(), Is.GreaterThanOrEqualTo(3));
                Assert.That(map.SampleCrossingCoord, Is.Not.Null);
                Assert.That(map.Borders.GetTile(map.SampleCrossingCoord!.Value).IsCrossing, Is.True);
                Assert.That(map.Borders.GetTile(map.StartingSettlerCoord).IsBorderTile, Is.False);

                for (int row = 0; row < dimensions.Height; row++)
                {
                    for (int col = 0; col < dimensions.Width; col++)
                    {
                        if (map.Borders.GetTile(col, row).IsBorderTile)
                        {
                            Assert.That(map.GetTerrain(col, row).IsPassableByLandUnit(), Is.True);
                            Assert.That(map.Borders.GetConnectionMask(col, row), Is.Not.EqualTo(HexEdgeMask.None));
                        }
                    }
                }
            }
        }
    }

    [Test]
    public void PlanetKindsProduceDistinctBiomesAndSeamlessEastWestWrapping()
    {
        var dimensions = new HexMapDimensions(64, 32, wrapsEastWest: true);
        WorldSeed seed = WorldSeed.Default;

        PlanetMap earth = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seed, includeSampleBorder: false);
        PlanetMap arid = PlanetMapGenerator.Generate(dimensions, PlanetKind.AridMars, seed, includeSampleBorder: false);
        PlanetMap ice = PlanetMapGenerator.Generate(dimensions, PlanetKind.IceWorld, seed, includeSampleBorder: false);
        PlanetMap volcanic = PlanetMapGenerator.Generate(dimensions, PlanetKind.VolcanicToxic, seed, includeSampleBorder: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(earth.SampleCrossingCoord, Is.Null);
            Assert.That(earth.Borders.CountBorderTiles(), Is.Zero);

            Assert.That(CountTerrain(arid, TerrainKind.Ocean), Is.LessThan(CountTerrain(ice, TerrainKind.Ocean)));
            Assert.That(CountTerrain(volcanic, TerrainKind.Mountain) + CountTerrain(volcanic, TerrainKind.Volcano), Is.GreaterThan(CountTerrain(earth, TerrainKind.Mountain)));
            Assert.That(CountTerrain(volcanic, TerrainKind.Volcano), Is.GreaterThan(0));
            Assert.That(CountTerrain(earth, TerrainKind.Forest) + CountTerrain(earth, TerrainKind.Jungle), Is.GreaterThan(CountTerrain(arid, TerrainKind.Forest)));

            // All 17 terrain types appear on a standard EarthLike planet.
            foreach (TerrainKind kind in Enum.GetValues<TerrainKind>())
            {
                Assert.That(CountTerrain(earth, kind), Is.GreaterThan(0), $"Missing {kind} on EarthLike map.");
            }

            // Latitude climate bands: polar rows host cold biomes while equatorial rows host warm deserts/jungles/oases.
            int polarColdCount = 0;
            int equatorialWarmCount = 0;
            for (int row = 0; row < dimensions.Height; row++)
            {
                for (int col = 0; col < dimensions.Width; col++)
                {
                    TerrainKind t = earth.GetTerrain(col, row);
                    if (row <= 4 || row >= dimensions.Height - 5)
                    {
                        if (t is TerrainKind.Snow or TerrainKind.Glacier or TerrainKind.Tundra)
                        {
                            polarColdCount++;
                        }
                    }

                    if (row >= 11 && row <= 20)
                    {
                        if (t is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Oasis or TerrainKind.Jungle)
                        {
                            equatorialWarmCount++;
                        }
                    }
                }
            }

            Assert.That(polarColdCount, Is.GreaterThan(0));
            Assert.That(equatorialWarmCount, Is.GreaterThan(0));

            // Continents wrap continuously across the col = 0 / col = Width - 1 cylindrical seam.
            bool foundSeamLandLink = false;
            for (ulong offset = 0; offset < 12 && !foundSeamLandLink; offset++)
            {
                PlanetMap candidate = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seed.Derive(offset + 100UL), includeSampleBorder: false);
                for (int row = 2; row < dimensions.Height - 2; row++)
                {
                    if (candidate.GetTerrain(0, row).IsPassableByLandUnit() &&
                        candidate.GetTerrain(dimensions.Width - 1, row).IsPassableByLandUnit())
                    {
                        foundSeamLandLink = true;
                        break;
                    }
                }
            }

            Assert.That(foundSeamLandLink, Is.True);
        }
    }

    [Test]
    public void PlanetMapGeneratorHandlesTinyAndNonWrappingDimensionsSafely()
    {
        var tiny2x2 = new HexMapDimensions(2, 2, wrapsEastWest: true);
        var tiny3x3 = new HexMapDimensions(3, 3, wrapsEastWest: false);
        var tiny4x4 = new HexMapDimensions(4, 4, wrapsEastWest: false);
        var smallBounded = new HexMapDimensions(12, 8, wrapsEastWest: false);

        using (Assert.EnterMultipleScope())
        {
            foreach (HexMapDimensions dims in new[] { tiny2x2, tiny3x3, tiny4x4, smallBounded })
            {
                PlanetMap map = PlanetMapGenerator.Generate(dims, PlanetKind.VolcanicToxic, new WorldSeed(9999UL));
                Assert.That(map.GetTerrain(map.StartingSettlerCoord), Is.EqualTo(TerrainKind.Grassland));
                Assert.That(CountPassableNeighbors(dims, map, map.StartingSettlerCoord), Is.GreaterThanOrEqualTo(2));
            }
        }
    }

    [Test]
    public void StarSystemGeneratorEnforcesTurn1FogAndLazyPlanetSeedGeneration()
    {
        var dimensions = new HexMapDimensions(15, 11, wrapsEastWest: false);
        WorldSeed seedA = new(12345UL);
        WorldSeed seedB = new(67890UL);

        StarSystemMap sysA1 = StarSystemGenerator.Generate(dimensions, seedA);
        StarSystemMap sysA2 = StarSystemGenerator.Generate(dimensions, seedA);
        StarSystemMap sysB = StarSystemGenerator.Generate(dimensions, seedB);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => StarSystemGenerator.Generate(null!, seedA));

            Assert.That(sysA1.Dimensions, Is.EqualTo(dimensions));
            Assert.That(sysA1.Seed, Is.EqualTo(seedA));
            Assert.That(sysA1.ToObjectArray(), Is.EqualTo(sysA2.ToObjectArray()));
            Assert.That(sysA1.Planets, Is.EqualTo(sysA2.Planets));
            Assert.That(sysA1.ToObjectArray(), Is.Not.EqualTo(sysB.ToObjectArray()));

            // Turn-1 Fog invariant: ONLY Sun, Earth, and Moon are visible.
            Assert.That(sysA1.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(3));
            Assert.That(sysA1.Fog.CountStates(VisibilityState.Explored), Is.Zero);
            Assert.That(sysA1.Fog.CountStates(VisibilityState.Unexplored), Is.EqualTo(dimensions.TotalTiles - 3));
            Assert.That(sysA1.Fog.GetVisibility(sysA1.SunCoord), Is.EqualTo(VisibilityState.Visible));
            Assert.That(sysA1.Fog.GetVisibility(sysA1.EarthCoord), Is.EqualTo(VisibilityState.Visible));
            Assert.That(sysA1.Fog.GetVisibility(sysA1.MoonCoord), Is.EqualTo(VisibilityState.Visible));

            Assert.That(sysA1.GetObject(sysA1.SunCoord), Is.EqualTo(SpaceObjectKind.Sun));
            Assert.That(sysA1.GetObject(sysA1.EarthCoord), Is.EqualTo(SpaceObjectKind.Earth));
            Assert.That(sysA1.GetObject(sysA1.MoonCoord), Is.EqualTo(SpaceObjectKind.Moon));
            Assert.That(sysA1.EarthCoord.DistanceTo(sysA1.MoonCoord), Is.EqualTo(1));

            (int sunCol, int sunRow) = sysA1.SunCoord.ToOffset();
            Assert.That(sysA1.GetObject(sunCol, sunRow), Is.EqualTo(SpaceObjectKind.Sun));
            Assert.That(sysA1.Objects.Length, Is.EqualTo(dimensions.TotalTiles));

            // Unexplored system features are populated under Fog.
            Assert.That(sysA1.Planets.Count, Is.EqualTo(7));
            Assert.That(sysA1.Planets[0].Name, Is.EqualTo("Earth"));
            Assert.That(sysA1.Planets[0].Kind, Is.EqualTo(PlanetKind.EarthLike));
            Assert.That(sysA1.Planets.Select(static p => p.Name).All(static n => !string.IsNullOrWhiteSpace(n)), Is.True);
            Assert.That(sysA1.Planets.Select(static p => p.Name).Distinct().Count(), Is.EqualTo(sysA1.Planets.Count));
            Assert.That(sysA1.EarthCoord.DistanceTo(sysA1.SunCoord), Is.InRange(2, 3));
            Assert.That(sysA1.MoonCoord, Is.Not.EqualTo(sysA1.SunCoord));
            Assert.That(sysA1.MoonCoord, Is.Not.EqualTo(sysA1.EarthCoord));
            Assert.That(sysA1.FindPlanetAt(sysA1.EarthCoord), Is.EqualTo(sysA1.Planets[0]));
            Assert.That(sysA1.FindPlanetAt(sysA1.SunCoord), Is.Null);
            Assert.That(sysA1.FindPlanetAt(HexCoord.FromOffset(0, -1)), Is.Null);

            // Lazy planet generation matches direct PlanetMapGenerator invocation.
            var planetDims = new HexMapDimensions(22, 14, wrapsEastWest: true);
            PlanetDescriptor outer = sysA1.Planets[1];
            Assert.That(outer.Id, Is.EqualTo(1));
            Assert.That(outer.Name, Is.Not.Empty);
            Assert.That(outer.SystemCoord, Is.Not.EqualTo(sysA1.EarthCoord));
            Assert.That(outer.PlanetSeed, Is.Not.EqualTo(seedA));
            PlanetMap lazyMap = outer.GenerateMap(planetDims);
            PlanetMap directMap = PlanetMapGenerator.Generate(planetDims, outer.Kind, outer.PlanetSeed);
            Assert.That(lazyMap.ToTerrainArray(), Is.EqualTo(directMap.ToTerrainArray()));

            Assert.That(sysA1.ToObjectArray(), Does.Contain(SpaceObjectKind.Planet));
            Assert.That(sysA1.ToObjectArray(), Does.Contain(SpaceObjectKind.JumpGate));
            Assert.That(sysA1.ToObjectArray(), Does.Contain(SpaceObjectKind.AsteroidBelt));
            Assert.That(sysA1.ToObjectArray(), Does.Contain(SpaceObjectKind.Nebula));

            // Edge dimensions exercise threshold branches cleanly.
            foreach (HexMapDimensions edgeDims in new[]
            {
                new HexMapDimensions(2, 2, wrapsEastWest: false),
                new HexMapDimensions(3, 3, wrapsEastWest: false),
                new HexMapDimensions(7, 5, wrapsEastWest: false),
                new HexMapDimensions(5, 7, wrapsEastWest: false),
            })
            {
                StarSystemMap edgeSys = StarSystemGenerator.Generate(edgeDims, seedA);
                Assert.That(edgeSys.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(3));
            }
        }
    }

    [Test]
    public void GalaxyGeneratorRevealsOnlyHomeSystemAndPopulatesUnexploredSector()
    {
        var dimensions = new HexMapDimensions(15, 11, wrapsEastWest: false);
        WorldSeed seedA = new(55555UL);
        WorldSeed seedB = new(99999UL);

        GalaxyMap galA1 = GalaxyGenerator.Generate(dimensions, seedA);
        GalaxyMap galA2 = GalaxyGenerator.Generate(dimensions, seedA);
        GalaxyMap galB = GalaxyGenerator.Generate(dimensions, seedB);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => GalaxyGenerator.Generate(null!, seedA));

            Assert.That(galA1.Dimensions, Is.EqualTo(dimensions));
            Assert.That(galA1.Seed, Is.EqualTo(seedA));
            Assert.That(galA1.Objects.Length, Is.EqualTo(dimensions.TotalTiles));
            Assert.That(galA1.ToObjectArray(), Is.EqualTo(galA2.ToObjectArray()));
            Assert.That(galA1.ToObjectArray(), Is.Not.EqualTo(galB.ToObjectArray()));

            // Turn-1 Fog invariant: only HomeSystemCoord on the outer spiral arm is visible.
            Assert.That(galA1.HomeSystemCoord, Is.EqualTo(galA2.HomeSystemCoord));
            Assert.That(galA1.HomeSystemCoord, Is.Not.EqualTo(HexCoord.FromOffset(dimensions.Width / 2, dimensions.Height / 2)));
            Assert.That(galA1.GetObject(galA1.HomeSystemCoord), Is.EqualTo(SpaceObjectKind.StarSystem));
            (int hCol, int hRow) = galA1.HomeSystemCoord.ToOffset();
            Assert.That(galA1.GetObject(hCol, hRow), Is.EqualTo(SpaceObjectKind.StarSystem));
            Assert.That(galA1.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(1));
            Assert.That(galA1.Fog.CountStates(VisibilityState.Unexplored), Is.EqualTo(dimensions.TotalTiles - 1));
            Assert.That(galA1.Fog.GetVisibility(galA1.HomeSystemCoord), Is.EqualTo(VisibilityState.Visible));

            SpaceObjectKind[] allObjects = galA1.ToObjectArray();
            Assert.That(allObjects.Count(static o => o == SpaceObjectKind.StarSystem), Is.EqualTo(11));
            Assert.That(allObjects.Count(static o => o == SpaceObjectKind.JumpGate), Is.InRange(1, 4));
            Assert.That(allObjects, Does.Contain(SpaceObjectKind.Nebula));

            // Star systems obey minimum galactic spacing >= 3 on 15x11.
            var systemCoords = new List<HexCoord>();
            for (int r = 0; r < dimensions.Height; r++)
            {
                for (int c = 0; c < dimensions.Width; c++)
                {
                    if (galA1.GetObject(c, r) == SpaceObjectKind.StarSystem)
                    {
                        systemCoords.Add(HexCoord.FromOffset(c, r));
                    }
                }
            }

            for (int i = 0; i < systemCoords.Count; i++)
            {
                for (int j = i + 1; j < systemCoords.Count; j++)
                {
                    Assert.That(systemCoords[i].DistanceTo(systemCoords[j]), Is.GreaterThanOrEqualTo(3));
                }
            }

            // Deterministic per-system seed derivation.
            HexCoord altCoord = HexCoord.FromOffset(1, 1);
            Assert.That(galA1.DeriveSystemSeed(galA1.HomeSystemCoord), Is.EqualTo(galA2.DeriveSystemSeed(galA2.HomeSystemCoord)));
            Assert.That(galA1.DeriveSystemSeed(galA1.HomeSystemCoord), Is.Not.EqualTo(galA1.DeriveSystemSeed(altCoord)));

            // Small & large edge dimensions exercise spacing and JumpGate caps.
            foreach (HexMapDimensions edgeDims in new[]
            {
                new HexMapDimensions(2, 2, wrapsEastWest: false),
                new HexMapDimensions(9, 5, wrapsEastWest: false),
                new HexMapDimensions(7, 7, wrapsEastWest: false),
                new HexMapDimensions(24, 16, wrapsEastWest: false),
            })
            {
                GalaxyMap edgeGal = GalaxyGenerator.Generate(edgeDims, seedA);
                Assert.That(edgeGal.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(1));
            }
        }
    }

    [Test]
    public void PlanetMapGeneratorIceWorldSmallMapsTriggerValidSettlerFallbackSafely()
    {
        var smallPolarDims = new HexMapDimensions(4, 4, wrapsEastWest: false);
        using (Assert.EnterMultipleScope())
        {
            for (ulong s = 1; s <= 6; s++)
            {
                PlanetMap map = PlanetMapGenerator.Generate(smallPolarDims, PlanetKind.IceWorld, new WorldSeed(s));
                Assert.That(map.GetTerrain(map.StartingSettlerCoord), Is.EqualTo(TerrainKind.Grassland));
                Assert.That(CountPassableNeighbors(smallPolarDims, map, map.StartingSettlerCoord), Is.GreaterThanOrEqualTo(2));
            }
        }
    }

    [Test]
    public void PlanetMapGeneratorPreservesStarterDeterminismAcrossMultipleSeeds()
    {
        var dimensions = new HexMapDimensions(22, 14, wrapsEastWest: true);
        using (Assert.EnterMultipleScope())
        {
            for (ulong i = 0; i < 4; i++)
            {
                WorldSeed seed = WorldSeed.Default.Derive(i + 500UL);
                PlanetMap map = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, seed);
                Assert.That(map.GetTerrain(map.StartingSettlerCoord), Is.EqualTo(TerrainKind.Grassland));
                Assert.That(CountPassableNeighbors(dimensions, map, map.StartingSettlerCoord), Is.GreaterThanOrEqualTo(2));
                Assert.That(map.SampleCrossingCoord, Is.Not.Null);
            }
        }
    }

    [Test]
    public void DeterministicNoiseMatchesTrigonometryAndWrapsCylindrically()
    {
        double[] angles = [-5.0, -Math.PI, -2.0, -1.0, 0.0, 0.7, Math.PI / 2.0, 2.5, Math.PI, 4.2, 5.5, Math.PI * 2.0, 8.1];
        using (Assert.EnterMultipleScope())
        {
            foreach (double angle in angles)
            {
                long angleQ30 = (long)Math.Round(angle * DeterministicNoise.One);
                double cosApprox = (double)DeterministicNoise.CosQ30(angleQ30) / DeterministicNoise.One;
                double sinApprox = (double)DeterministicNoise.SinQ30(angleQ30) / DeterministicNoise.One;
                Assert.That(cosApprox, Is.EqualTo(Math.Cos(angle)).Within(1e-6), $"CosQ30({angle})");
                Assert.That(sinApprox, Is.EqualTo(Math.Sin(angle)).Within(1e-6), $"SinQ30({angle})");
            }

            Assert.That((double)DeterministicNoise.CosQ30(DeterministicNoise.HalfPiQ30) / DeterministicNoise.One, Is.EqualTo(0.0).Within(1e-6));
            Assert.That((double)DeterministicNoise.CosQ30(-DeterministicNoise.HalfPiQ30) / DeterministicNoise.One, Is.EqualTo(0.0).Within(1e-6));
            Assert.That((double)DeterministicNoise.CosQ30(DeterministicNoise.PiQ30) / DeterministicNoise.One, Is.EqualTo(-1.0).Within(1e-6));

            long fbmZero = DeterministicNoise.SampleCylinderFbmQ30(
                WorldSeed.Default,
                0L,
                DeterministicNoise.One / 4L,
                (275L * DeterministicNoise.One) / 100L,
                (280L * DeterministicNoise.One) / 100L,
                octaves: 4);
            long fbmTwoPi = DeterministicNoise.SampleCylinderFbmQ30(
                WorldSeed.Default,
                DeterministicNoise.TwoPiQ30,
                DeterministicNoise.One / 4L,
                (275L * DeterministicNoise.One) / 100L,
                (280L * DeterministicNoise.One) / 100L,
                octaves: 4);
            Assert.That(fbmZero, Is.InRange(0L, DeterministicNoise.One));
            Assert.That(fbmTwoPi, Is.EqualTo(fbmZero));

            long vA = DeterministicNoise.SampleValue3DQ30(WorldSeed.Default, -(DeterministicNoise.One * 5L) / 4L, DeterministicNoise.One / 2L, (11L * DeterministicNoise.One) / 4L);
            long vB = DeterministicNoise.SampleValue3DQ30(WorldSeed.Default, -(DeterministicNoise.One * 5L) / 4L, DeterministicNoise.One / 2L, (11L * DeterministicNoise.One) / 4L);
            long vC = DeterministicNoise.SampleValue3DQ30(WorldSeed.Default, -DeterministicNoise.One / 4L, (3L * DeterministicNoise.One) / 2L, (15L * DeterministicNoise.One) / 4L);
            Assert.That(vA, Is.InRange(0L, DeterministicNoise.One));
            Assert.That(vA, Is.EqualTo(vB));
            Assert.That(vA, Is.Not.EqualTo(vC));
        }
    }

    [Test]
    public void SeamSideStarterBorderSelectionWrapsAcrossEastWestSeam()
    {
        var dimensions = new HexMapDimensions(22, 14, wrapsEastWest: true);
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Ocean);

        // Place passable land ONLY near the East-West seam (cols 0..2 and 19..21, rows 5..9).
        for (int row = 5; row <= 9; row++)
        {
            foreach (int col in new[] { 19, 20, 21, 0, 1, 2 })
            {
                terrain[(row * dimensions.Width) + col] = TerrainKind.Grassland;
            }
        }

        // Settler at col=0, row=7; western passable tiles (col=20..21) are wrapped distance 1..2!
        var settlerAtSeam = HexCoord.FromOffset(0, 7);
        var borders = new BorderGrid(dimensions);
        HexCoord? crossing = PlanetMapGenerator.PopulateSampleBorderLine(dimensions, terrain, borders, settlerAtSeam);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(crossing, Is.Not.Null);
            Assert.That(borders.CountBorderTiles(), Is.GreaterThanOrEqualTo(5));
        }
    }

    [Test]
    public void DefaultSeedProducesExactCrossPlatformGoldenMaps()
    {
        var planetDims = new HexMapDimensions(22, 14, wrapsEastWest: true);
        var spaceDims = new HexMapDimensions(15, 11, wrapsEastWest: false);

        PlanetMap planet = PlanetMapGenerator.Generate(planetDims, PlanetKind.EarthLike, WorldSeed.Default, includeSampleBorder: true);
        StarSystemMap starSystem = StarSystemGenerator.Generate(spaceDims, WorldSeed.Default);
        PlanetMap clientEarth = starSystem.Planets[0].GenerateMap(planetDims, includeSampleBorder: true);
        GalaxyMap galaxy = GalaxyGenerator.Generate(spaceDims, WorldSeed.Default);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(HashBuffer(planet.ToTerrainArray()), Is.EqualTo(4_516_707_732_676_410_880UL));
            Assert.That(HashBorders(planet.Borders), Is.EqualTo(17_325_870_806_283_149_655UL));
            Assert.That(planet.StartingSettlerCoord, Is.EqualTo(new HexCoord(1, 7)));
            Assert.That(planet.SampleCrossingCoord, Is.EqualTo(new HexCoord(3, 7)));
            Assert.That(planet.Borders.CountBorderTiles(), Is.EqualTo(7));

            Assert.That(HashBuffer(clientEarth.ToTerrainArray()), Is.EqualTo(17_393_718_868_991_805_091UL));
            Assert.That(HashBorders(clientEarth.Borders), Is.EqualTo(6_984_894_506_404_411_311UL));
            Assert.That(clientEarth.StartingSettlerCoord, Is.EqualTo(new HexCoord(14, 6)));
            Assert.That(clientEarth.SampleCrossingCoord, Is.EqualTo(new HexCoord(16, 6)));
            Assert.That(clientEarth.Borders.CountBorderTiles(), Is.EqualTo(7));

            Assert.That(HashBuffer(starSystem.ToObjectArray()), Is.EqualTo(0x8EAD_220D_DCEC_A337UL));
            Assert.That(starSystem.SunCoord, Is.EqualTo(new HexCoord(5, 5)));
            Assert.That(starSystem.EarthCoord, Is.EqualTo(new HexCoord(5, 7)));
            Assert.That(starSystem.MoonCoord, Is.EqualTo(new HexCoord(5, 6)));
            Assert.That(starSystem.Planets, Has.Count.EqualTo(7));

            Assert.That(HashBuffer(galaxy.ToObjectArray()), Is.EqualTo(15_356_631_556_430_715_825UL));
            Assert.That(galaxy.HomeSystemCoord, Is.EqualTo(new HexCoord(2, 8)));
            Assert.That(galaxy.DeriveSystemSeed(galaxy.HomeSystemCoord).Value, Is.EqualTo(16_722_862_726_867_805_542UL));
        }
    }

    private static ulong HashBorders(BorderGrid borders)
    {
        ulong hash = 14695981039346656037UL;
        foreach (TileBorderState tile in borders.Tiles)
        {
            int regime = tile.CrossingRegime.HasValue ? ((int)tile.CrossingRegime.Value + 1) : 0;
            int value = ((int)tile.Kind * 16) + regime;
            hash ^= (ulong)value;
            hash = unchecked(hash * 1099511628211UL);
        }

        return hash;
    }

    private static ulong HashBuffer<TEnum>(TEnum[] values)
        where TEnum : struct, Enum
    {
        ulong hash = 14695981039346656037UL;
        foreach (TEnum value in values)
        {
            hash ^= (ulong)Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
            hash = unchecked(hash * 1099511628211UL);
        }

        return hash;
    }

    private static int CountPassableNeighbors(HexMapDimensions dimensions, PlanetMap map, HexCoord coord)
    {
        var seen = new HashSet<HexCoord>();
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                neighbor != coord &&
                seen.Add(neighbor) &&
                map.GetTerrain(neighbor).IsPassableByLandUnit())
            {
                count++;
            }
        }

        return count;
    }

    private static int CountTerrain(PlanetMap map, TerrainKind kind)
    {
        int count = 0;
        foreach (TerrainKind tile in map.TerrainTiles)
        {
            if (tile == kind)
            {
                count++;
            }
        }

        return count;
    }

    [Test]
    public void EarthLikePlanetEnforcesVisualCalmSmoothContinentsStrictClimateBandsAndRarityBudgets()
    {
        var dimensions = new HexMapDimensions(40, 28, wrapsEastWest: true);
        using (Assert.EnterMultipleScope())
        {
            for (ulong offset = 1; offset <= 4; offset++)
            {
                PlanetMap map = PlanetMapGenerator.Generate(dimensions, PlanetKind.EarthLike, new WorldSeed(offset * 1001UL));
                int landCount = 0;
                int calmCount = 0;
                int mountainCount = 0;
                int volcanoCount = 0;
                int coastCount = 0;
                int reefCount = 0;
                var volcanoCoords = new List<HexCoord>();
                var seaLifeCoords = new List<HexCoord>();

                for (int row = 0; row < dimensions.Height; row++)
                {
                    double absLat = Math.Abs(((2.0 * row) - (dimensions.Height - 1)) / (dimensions.Height - 1));
                    for (int col = 0; col < dimensions.Width; col++)
                    {
                        TerrainKind t = map.GetTerrain(col, row);
                        HexCoord coord = HexCoord.FromOffset(col, row);

                        if (t.IsWaterTerrain())
                        {
                            if (t is TerrainKind.Coast or TerrainKind.CoralReef)
                            {
                                coastCount++;
                                if (t == TerrainKind.CoralReef)
                                {
                                    reefCount++;
                                }
                            }

                            if (row > 0 && row < dimensions.Height - 1)
                            {
                                int landNeighbors = 0;
                                foreach (HexDirection dir in HexDirectionExtensions.All)
                                {
                                    if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord n) &&
                                        !map.GetTerrain(n).IsWaterTerrain())
                                    {
                                        landNeighbors++;
                                    }
                                }

                                Assert.That(landNeighbors, Is.LessThan(5), $"Swiss-cheese 1-hex water puddle at ({col},{row}).");
                            }
                        }
                        else
                        {
                            landCount++;
                            if (t is TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Forest)
                            {
                                calmCount++;
                            }

                            if (t == TerrainKind.Mountain)
                            {
                                mountainCount++;
                            }

                            if (t == TerrainKind.Volcano)
                            {
                                volcanoCount++;
                                volcanoCoords.Add(coord);
                            }

                            if (t is TerrainKind.Snow or TerrainKind.Glacier)
                            {
                                Assert.That(absLat, Is.GreaterThanOrEqualTo(0.86));
                                foreach (HexDirection dir in HexDirectionExtensions.All)
                                {
                                    if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord n))
                                    {
                                        TerrainKind nt = map.GetTerrain(n);
                                        Assert.That(nt, Is.Not.EqualTo(TerrainKind.Grassland));
                                        Assert.That(nt, Is.Not.EqualTo(TerrainKind.Volcano));
                                    }
                                }
                            }

                            if (t is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Oasis or TerrainKind.Jungle)
                            {
                                Assert.That(absLat, Is.LessThanOrEqualTo(0.35));
                            }
                        }

                        Civitas.Core.Economy.TileResourceDeposit? dep = map.GetResourceDeposit(col, row);
                        if (dep.HasValue && dep.Value.Flavor is
                            Civitas.Core.Economy.ResourceDepositFlavor.Whales or
                            Civitas.Core.Economy.ResourceDepositFlavor.Sharks or
                            Civitas.Core.Economy.ResourceDepositFlavor.TunaSchools)
                        {
                            seaLifeCoords.Add(coord);
                        }
                    }
                }

                Assert.That(calmCount / (double)landCount, Is.GreaterThanOrEqualTo(0.62));
                Assert.That(mountainCount / (double)landCount, Is.LessThanOrEqualTo(0.08));
                Assert.That(volcanoCount, Is.InRange(1, 2));
                Assert.That(reefCount, Is.LessThanOrEqualTo(Math.Max(2, (coastCount * 8) / 100)));

                for (int i = 0; i < volcanoCoords.Count; i++)
                {
                    for (int j = i + 1; j < volcanoCoords.Count; j++)
                    {
                        int dist = GetWrappedHexDist(dimensions, volcanoCoords[i], volcanoCoords[j]);
                        Assert.That(dist, Is.GreaterThanOrEqualTo(4));
                    }
                }

                for (int i = 0; i < seaLifeCoords.Count; i++)
                {
                    for (int j = i + 1; j < seaLifeCoords.Count; j++)
                    {
                        int dist = GetWrappedHexDist(dimensions, seaLifeCoords[i], seaLifeCoords[j]);
                        Assert.That(dist, Is.GreaterThanOrEqualTo(4));
                    }
                }
            }
        }
    }

    private static int GetWrappedHexDist(HexMapDimensions dims, HexCoord a, HexCoord b)
    {
        int direct = a.DistanceTo(b);
        (int bCol, int bRow) = b.ToOffset();
        int east = a.DistanceTo(HexCoord.FromOffset(bCol + dims.Width, bRow));
        int west = a.DistanceTo(HexCoord.FromOffset(bCol - dims.Width, bRow));
        return Math.Min(direct, Math.Min(east, west));
    }
}
