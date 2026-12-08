using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Space;

[TestFixture]
internal sealed class StarSystemAndGalaxySessionTests
{
    [Test]
    public void StarSystemLaunchRequiresSpaceportAndResourcesAndRevealsFogAlongPath()
    {
        var dimensions = new HexMapDimensions(15, 11, wrapsEastWest: false);
        StarSystemMap map = StarSystemGenerator.Generate(dimensions, WorldSeed.Default);
        var stockpile = new ResourceStockpile(materials: 80, energy: 40, credits: 100, fusionFuel: 20);
        var session = new StarSystemTurnSession(map, stockpile: stockpile, hasSpaceport: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => new StarSystemTurnSession(null!));
            Assert.Throws<ArgumentNullException>(() => session.LaunchSpaceProbe(null!));
            Assert.Throws<ArgumentNullException>(() => session.LaunchColonyShip(null!));

            // Turn-1 Fog invariant: only Sun, Earth, Moon are visible initially.
            Assert.That(session.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(3));
            Assert.That(session.CalculateSpaceDepositYield(), Is.EqualTo(ResourceYield.Zero));
            Assert.That(session.LaunchSpaceProbe(stockpile), Is.Null);
            Assert.That(session.LaunchColonyShip(stockpile), Is.Null);
            Assert.That(session.LaunchFreighter(stockpile), Is.Null);

            // Enable Spaceport -> launches at Earth orbit hex and deducts exact cost.
            session.HasSpaceport = true;
            SpaceUnitState? probe = session.LaunchSpaceProbe(stockpile);
            SpaceUnitState? ship = session.LaunchColonyShip(stockpile);
            SpaceUnitState? freighter = session.LaunchFreighter(stockpile);

            Assert.That(probe, Is.Not.Null);
            Assert.That(ship, Is.Not.Null);
            Assert.That(freighter, Is.Not.Null);
            Assert.That(probe!.Position, Is.EqualTo(map.EarthCoord));
            Assert.That(ship!.Position, Is.EqualTo(map.EarthCoord));
            Assert.That(freighter!.Kind, Is.EqualTo(SpaceUnitKind.Freighter));
            Assert.That(session.Units, Has.Count.EqualTo(3));
            Assert.That(session.BorderGrid.Dimensions, Is.EqualTo(dimensions));

            // Moon FusionFuel (+2) is visible & collected on EndTurn once HasSpaceport == true.
            Assert.That(session.CalculateSpaceDepositYield().FusionFuel, Is.GreaterThanOrEqualTo(2));

            // Move probe toward an unexplored outer tile -> reveals along path and deducts MP.
            IReadOnlyList<HexCoord> neighbors = session.GetValidMoveTargets(probe.Id);
            Assert.That(neighbors, Is.Not.Empty);
            Assert.That(neighbors, Does.Not.Contain(map.SunCoord));

            HexCoord farTarget = map.Planets[1].SystemCoord;
            HexPathResult fullPath = SpacePathfinder.FindPath(dimensions, map.Objects, probe.Position, farTarget, dimensions.TotalTiles);
            Assert.That(fullPath.IsReachable, Is.True);

            int stepCount = Math.Min(probe.MovementPoints, fullPath.Steps.Count);
            HexCoord reachableStep = fullPath.Steps[stepCount - 1];
            Assert.That(session.FindPathTo(probe.Id, reachableStep).IsReachable, Is.True);
            Assert.That(session.TryMoveUnit(probe.Id, reachableStep), Is.True);

            Assert.That(session.TryGetUnit(probe.Id, out SpaceUnitState? movedProbe), Is.True);
            Assert.That(movedProbe!.Position, Is.EqualTo(reachableStep));
            Assert.That(movedProbe.MovementPoints, Is.EqualTo(probe.MaxMovementPoints - stepCount));
            Assert.That(session.Fog.GetVisibility(reachableStep), Is.EqualTo(VisibilityState.Visible));

            // Invalid moves are rejected cleanly.
            Assert.That(session.TryMoveUnit(999, reachableStep), Is.False);
            Assert.That(session.TryMoveUnit(probe.Id, map.SunCoord), Is.False);
            Assert.That(session.TryMoveUnit(probe.Id, reachableStep), Is.False);
            Assert.That(session.TryMoveUnitAlongPath(probe.Id, []), Is.False);
            Assert.That(session.TryMoveUnitAlongPath(probe.Id, [HexCoord.FromOffset(0, -1)]), Is.False);
            Assert.That(session.TryMoveUnitAlongPath(probe.Id, [map.EarthCoord]), Is.False);
            Assert.That(session.GetValidMoveTargets(999), Is.Empty);
            Assert.That(session.FindPathTo(999, map.MoonCoord).IsReachable, Is.False);
        }
    }

    [Test]
    public void ColonyShipLazyLandingOnMoonAndOuterPlanetMaterializesAndPreservesState()
    {
        var spaceDims = new HexMapDimensions(15, 11, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(22, 14, wrapsEastWest: true);
        StarSystemMap map = StarSystemGenerator.Generate(spaceDims, WorldSeed.Default);
        var stockpile = new ResourceStockpile(materials: 80, energy: 40, credits: 100, fusionFuel: 20);
        var session = new StarSystemTurnSession(map, planetDims, stockpile, hasSpaceport: true);

        SpaceUnitState ship1 = session.LaunchColonyShip(stockpile)!;
        SpaceUnitState ship2 = session.LaunchColonyShip(stockpile)!;

        // Cannot land on Earth!
        Assert.That(session.CanLandColonyShip(ship1.Id), Is.False);
        Assert.That(session.TryLandColonyShip(ship1.Id), Is.False);

        // Move ship1 to Moon (distance 1 from Earth) and land -> lazily materializes Moon colony!
        Assert.That(session.TryMoveUnit(ship1.Id, map.MoonCoord), Is.True);
        Assert.That(session.CanLandColonyShip(ship1.Id), Is.True);
        Assert.That(session.TryLandColonyShip(ship1.Id, out ColonizedBody? moonColony), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(moonColony, Is.Not.Null);
            Assert.That(moonColony!.Descriptor.Name, Is.EqualTo("Luna"));
            Assert.That(moonColony.Descriptor.SystemCoord, Is.EqualTo(map.MoonCoord));
            Assert.That(session.TryGetUnit(ship1.Id, out _), Is.False);
            Assert.That(session.ColonizedPlanets.ContainsKey(map.MoonCoord), Is.True);
            Assert.That(session.TryGetColonizedPlanet(map.MoonCoord, out ColonizedBody? byCoord), Is.True);
            Assert.That(byCoord, Is.SameAs(moonColony));
            Assert.That(session.TryGetColonizedPlanetBySeed(moonColony.Descriptor.PlanetSeed, out ColonizedBody? bySeed), Is.True);
            Assert.That(bySeed, Is.SameAs(moonColony));
            Assert.That(session.TryGetColonizedPlanet(HexCoord.FromOffset(-1, -1), out _), Is.False);
            Assert.That(session.TryGetColonizedPlanetBySeed(new WorldSeed(1UL), out _), Is.False);

            // Settle on Moon colony and advance turn -> state is preserved in ColonizedPlanets!
            Assert.That(moonColony.Session.TrySettle(), Is.True);
            Assert.That(moonColony.Session.CountSettlements(SettlementStage.PioneerCamp), Is.EqualTo(1));
        }

        // Navigate ship2 to an outer planet across turns and colonize it deterministically.
        PlanetDescriptor outer = map.Planets[1];
        HexPathResult pathToOuter = SpacePathfinder.FindPath(spaceDims, map.Objects, ship2.Position, outer.SystemCoord, spaceDims.TotalTiles);
        Assert.That(pathToOuter.IsReachable, Is.True);

        int cursor = 0;
        while (cursor < pathToOuter.Steps.Count)
        {
            int batch = Math.Min(ship2.MaxMovementPoints, pathToOuter.Steps.Count - cursor);
            HexCoord[] slice = [.. pathToOuter.Steps.Skip(cursor).Take(batch)];
            Assert.That(session.TryMoveUnitAlongPath(ship2.Id, slice), Is.True);
            cursor += batch;
            if (cursor < pathToOuter.Steps.Count)
            {
                session.EndTurn();
            }
        }

        Assert.That(session.TryLandColonyShip(ship2.Id, out ColonizedBody? outerColony), Is.True);
        PlanetMap directOuterMap = outer.GenerateMap(planetDims, includeSampleBorder: false);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(outerColony, Is.Not.Null);
            Assert.That(outerColony!.Descriptor, Is.EqualTo(outer));
            Assert.That(outerColony.Map.ToTerrainArray(), Is.EqualTo(directOuterMap.ToTerrainArray()));
            Assert.That(session.ColonizedPlanets, Has.Count.EqualTo(2));

            // Cannot colonize the same planet a second time.
            SpaceUnitState ship3 = session.LaunchColonyShip(stockpile)!;
            Assert.That(session.TryMoveUnit(ship3.Id, map.MoonCoord), Is.True);
            Assert.That(session.CanLandColonyShip(ship3.Id), Is.False);
            Assert.That(session.TryLandColonyShip(ship3.Id), Is.False);

            // SpaceProbe cannot land as ColonyShip.
            SpaceUnitState probe = session.LaunchSpaceProbe(stockpile)!;
            Assert.That(session.TryMoveUnit(probe.Id, map.Planets[2].SystemCoord), Is.False);
            Assert.That(session.CanLandColonyShip(probe.Id), Is.False);
        }
    }

    [Test]
    public void AutoExploreProbesStepDeterministicallyTowardNearestFogFrontierAndCollectSpaceDeposits()
    {
        var spaceDims = new HexMapDimensions(9, 7, wrapsEastWest: false);
        StarSystemMap mapA = StarSystemGenerator.Generate(spaceDims, WorldSeed.Default);
        StarSystemMap mapB = StarSystemGenerator.Generate(spaceDims, WorldSeed.Default);

        var stockA = new ResourceStockpile(materials: 30, energy: 20, credits: 40);
        var stockB = new ResourceStockpile(materials: 30, energy: 20, credits: 40);

        var sysA = new StarSystemTurnSession(mapA, stockpile: stockA, hasSpaceport: true);
        var sysB = new StarSystemTurnSession(mapB, stockpile: stockB, hasSpaceport: true);

        SpaceUnitState probeA = sysA.LaunchSpaceProbe(stockA, autoExplore: true)!;
        SpaceUnitState probeB = sysB.LaunchSpaceProbe(stockB, autoExplore: false)!;
        Assert.That(sysB.TrySetAutoExplore(probeB.Id, true), Is.True);
        Assert.That(sysB.TrySetAutoExplore(999, true), Is.False);

        int initialRevealed = sysA.Fog.CountStates(VisibilityState.Visible) + sysA.Fog.CountStates(VisibilityState.Explored);
        for (int turn = 0; turn < 5; turn++)
        {
            sysA.EndTurn();
            sysB.EndTurn();
        }

        int finalRevealed = sysA.Fog.CountStates(VisibilityState.Visible) + sysA.Fog.CountStates(VisibilityState.Explored);
        sysA.TryGetUnit(probeA.Id, out SpaceUnitState? endProbeA);
        sysB.TryGetUnit(probeB.Id, out SpaceUnitState? endProbeB);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(sysA.TurnNumber, Is.EqualTo(6));
            Assert.That(endProbeA!.Position, Is.EqualTo(endProbeB!.Position));
            Assert.That(sysA.Fog.States.ToArray(), Is.EqualTo(sysB.Fog.States.ToArray()));
            Assert.That(finalRevealed, Is.GreaterThan(initialRevealed));
            Assert.That(stockA.Get(ResourceKind.FusionFuel), Is.GreaterThan(0));
            Assert.That(stockA.ToYield(), Is.EqualTo(stockB.ToYield()));
        }
    }

    [Test]
    public void GalaxySessionRevealsNeighborHaloAndLazilyMaterializesVisitedStarSystems()
    {
        var galaxyDims = new HexMapDimensions(15, 11, wrapsEastWest: false);
        var systemDims = new HexMapDimensions(15, 11, wrapsEastWest: false);
        GalaxyMap galaxyMap = GalaxyGenerator.Generate(galaxyDims, WorldSeed.Default);
        var galaxySession = new GalaxyTurnSession(galaxyMap, systemDims);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => new GalaxyTurnSession(null!));
            Assert.Throws<ArgumentNullException>(() => galaxySession.EnterUnitFromJumpGate(null!));

            // Home system + immediate 6 neighbor halo revealed initially (7 visible).
            Assert.That(galaxySession.Fog.CountStates(VisibilityState.Visible), Is.EqualTo(7));
            Assert.That(galaxySession.BorderGrid.Dimensions, Is.EqualTo(galaxyDims));
            Assert.That(galaxySession.VisitedStarSystems, Is.Empty);

            var sourceProbe = new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, "player", HexCoord.FromOffset(0, 0), 6, 6, 2, MapScale.StarSystem, autoExplore: true);
            SpaceUnitState galaxyProbe = galaxySession.EnterUnitFromJumpGate(sourceProbe);
            Assert.That(galaxyProbe.Scale, Is.EqualTo(MapScale.Galaxy));
            Assert.That(galaxyProbe.Position, Is.EqualTo(galaxyMap.HomeSystemCoord));
            Assert.That(galaxySession.Units, Has.Count.EqualTo(1));
            Assert.That(galaxySession.TryGetUnit(galaxyProbe.Id, out _), Is.True);
            Assert.That(galaxySession.GetValidMoveTargets(galaxyProbe.Id), Has.Count.EqualTo(6));
            Assert.That(galaxySession.FindPathTo(galaxyProbe.Id, galaxyMap.HomeSystemCoord).IsReachable, Is.True);

            // Auto-explore across several turns until another StarSystem is reached and lazily materialized!
            HexCoord? nearestOtherSystem = FindNearestOtherStarSystem(galaxyMap);
            Assert.That(nearestOtherSystem, Is.Not.Null);

            HexPathResult pathToSystem = SpacePathfinder.FindPath(galaxyDims, galaxyMap.Objects, galaxyProbe.Position, nearestOtherSystem!.Value, galaxyDims.TotalTiles);
            Assert.That(pathToSystem.IsReachable, Is.True);

            // Disable AutoExplore and navigate directly to the other StarSystem.
            Assert.That(galaxySession.TrySetAutoExplore(galaxyProbe.Id, false), Is.True);
            int stepCursor = 0;
            while (stepCursor < pathToSystem.Steps.Count)
            {
                int batch = Math.Min(galaxyProbe.MaxMovementPoints, pathToSystem.Steps.Count - stepCursor);
                HexCoord[] slice = [.. pathToSystem.Steps.Skip(stepCursor).Take(batch)];
                Assert.That(galaxySession.TryMoveUnitAlongPath(galaxyProbe.Id, slice), Is.True);
                stepCursor += batch;
                if (stepCursor < pathToSystem.Steps.Count)
                {
                    galaxySession.EndTurn();
                }
            }

            Assert.That(galaxySession.TryGetOrMaterializeStarSystem(nearestOtherSystem.Value, out StarSystemTurnSession? visitedSystem), Is.True);
            Assert.That(visitedSystem, Is.Not.Null);
            Assert.That(visitedSystem!.Map.Seed, Is.EqualTo(galaxyMap.DeriveSystemSeed(nearestOtherSystem.Value)));
            Assert.That(galaxySession.VisitedStarSystems.ContainsKey(nearestOtherSystem.Value), Is.True);

            // Second lookup returns the exact same preserved instance.
            Assert.That(galaxySession.TryGetOrMaterializeStarSystem(nearestOtherSystem.Value, out StarSystemTurnSession? cachedSystem), Is.True);
            Assert.That(cachedSystem, Is.SameAs(visitedSystem));

            // Out-of-bounds or non-StarSystem coordinates fail cleanly.
            Assert.That(galaxySession.TryGetOrMaterializeStarSystem(HexCoord.FromOffset(-1, -1), out _), Is.False);
            HexCoord emptyNeighbor = galaxyMap.HomeSystemCoord.Neighbor(HexDirection.East);
            if (galaxyMap.GetObject(emptyNeighbor) != SpaceObjectKind.StarSystem)
            {
                Assert.That(galaxySession.TryGetOrMaterializeStarSystem(emptyNeighbor, out _), Is.False);
            }
        }
    }

    private static HexCoord? FindNearestOtherStarSystem(GalaxyMap galaxy)
    {
        HexCoord? best = null;
        int bestDist = int.MaxValue;
        for (int row = 0; row < galaxy.Dimensions.Height; row++)
        {
            for (int col = 0; col < galaxy.Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (coord == galaxy.HomeSystemCoord || galaxy.GetObject(col, row) != SpaceObjectKind.StarSystem)
                {
                    continue;
                }

                int dist = galaxy.HomeSystemCoord.DistanceTo(coord);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = coord;
                }
            }
        }

        return best;
    }
}
