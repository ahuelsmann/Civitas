using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Space;

[TestFixture]
internal sealed class SpaceCoverageAndEdgeCasesTests
{
    [Test]
    public void SpaceUnitRosterRejectsSunSpawnOverBudgetAndUnexploredObstacles()
    {
        var dimensions = new HexMapDimensions(7, 5, wrapsEastWest: false);
        StarSystemMap map = StarSystemGenerator.Generate(dimensions, WorldSeed.Default);
        var stockpile = new ResourceStockpile(materials: 80, energy: 40, credits: 100, fusionFuel: 20);
        var session = new StarSystemTurnSession(map, stockpile: stockpile, hasSpaceport: true);

        SpaceUnitState probe = session.LaunchSpaceProbe(stockpile)!;
        SpaceUnitState ship = session.LaunchColonyShip(stockpile)!;

        // Exercise 1-arg TryLandColonyShip success on Moon + non-null TryGetUnit on multiple units.
        Assert.That(session.TryMoveUnit(ship.Id, map.MoonCoord), Is.True);
        Assert.That(session.TryLandColonyShip(ship.Id), Is.True);
        Assert.That(session.TryGetUnit(probe.Id, out SpaceUnitState? fetched), Is.True);
        Assert.That(fetched, Is.Not.Null);

        // Over-budget path, null path, and path through Sun are rejected atomically.
        Assert.Throws<ArgumentNullException>(() => session.TryMoveUnitAlongPath(probe.Id, null!));
        Assert.That(session.TryMoveUnitAlongPath(999, [map.MoonCoord]), Is.False);
        Assert.That(session.TryMoveUnitAlongPath(probe.Id, [map.SunCoord]), Is.False);

        // Exhaust all 6 MP and verify GetValidMoveTargets / TryMoveUnit return empty/false.
        HexCoord stepA = session.GetValidMoveTargets(probe.Id)[0];
        for (int i = 0; i < probe.MaxMovementPoints; i++)
        {
            IReadOnlyList<HexCoord> targets = session.GetValidMoveTargets(probe.Id);
            HexCoord next = targets[0] == stepA && targets.Count > 1 ? targets[1] : targets[0];
            Assert.That(session.TryMoveUnit(probe.Id, next), Is.True);
            stepA = next;
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.GetValidMoveTargets(probe.Id), Is.Empty);
            Assert.That(session.TryMoveUnit(probe.Id, map.EarthCoord), Is.False);
            Assert.That(session.TryMoveUnitAlongPath(probe.Id, [map.EarthCoord]), Is.False);
        }

        // Completely explore the tiny 7x5 system so AutoExplore gracefully idles when 0 unexplored tiles remain.
        Assert.That(session.TrySetAutoExplore(probe.Id, true), Is.True);
        for (int turn = 0; turn < 12; turn++)
        {
            session.EndTurn();
        }

        Assert.That(session.Fog.CountStates(VisibilityState.Unexplored), Is.Zero);
        HexCoord settledProbePos = session.Units[0].Position;
        session.EndTurn();
        Assert.That(session.Units[0].Position, Is.EqualTo(settledProbePos));

        // Tiny 3x3 StarSystem has no JumpGate -> FindJumpGateCoord returns null, and ReceiveTransferredUnit on Sun throws.
        var tinyDims = new HexMapDimensions(3, 3, wrapsEastWest: false);
        StarSystemMap tinyMap = StarSystemGenerator.Generate(tinyDims, WorldSeed.Default);
        var tinySession = new StarSystemTurnSession(tinyMap);
        Assert.That(tinySession.FindJumpGateCoord(), Is.Null);
        Assert.Throws<ArgumentException>(() => tinySession.ReceiveTransferredUnit(probe, tinyMap.SunCoord));
    }

    [Test]
    public void SpaceUnitRosterStopsBeforeHiddenSunAndGalaxyTryMoveUnitWorks()
    {
        // Synthetic GalaxyMap where a Sun tile exists under Unexplored Fog (never happens in normal Galaxy, tests Fog-masked prefix guard).
        var dims = new HexMapDimensions(5, 3, wrapsEastWest: false);
        var galaxyMap = GalaxyGenerator.Generate(dims, WorldSeed.Default);
        var galaxySession = new GalaxyTurnSession(galaxyMap);

        var probe = new SpaceUnitState(1, SpaceUnitKind.SpaceProbe, "player", HexCoord.FromOffset(0, 0), 6, 6, 1, MapScale.StarSystem);
        SpaceUnitState galProbe = galaxySession.EnterUnitFromJumpGate(probe);

        HexCoord east = galProbe.Position.Neighbor(HexDirection.East);
        Assert.That(galaxySession.TryMoveUnit(galProbe.Id, east), Is.True);
        Assert.That(galaxySession.TryMoveUnit(999, galProbe.Position), Is.False);

        // Unexplored StarSystem cannot be materialized until revealed.
        HexCoord? hiddenSystem = null;
        for (int r = 0; r < dims.Height; r++)
        {
            for (int c = 0; c < dims.Width; c++)
            {
                if (galaxyMap.GetObject(c, r) == SpaceObjectKind.StarSystem &&
                    galaxySession.Fog.GetVisibility(c, r) == VisibilityState.Unexplored)
                {
                    hiddenSystem = HexCoord.FromOffset(c, r);
                    break;
                }
            }
        }

        if (hiddenSystem.HasValue)
        {
            Assert.That(galaxySession.TryGetOrMaterializeStarSystem(hiddenSystem.Value, out _), Is.False);
        }

        // Verify SpacePathfinder rejects Fog-masked Sun when actually traversed by TryMoveUnit.
        var objectsWithSun = new SpaceObjectKind[dims.TotalTiles];
        Array.Fill(objectsWithSun, SpaceObjectKind.Empty);
        HexCoord start = HexCoord.FromOffset(0, 1);
        HexCoord hiddenSun = HexCoord.FromOffset(2, 1);
        HexCoord beyondSun = HexCoord.FromOffset(3, 1);
        objectsWithSun[dims.ResolveAxialIndex(hiddenSun, out _)] = SpaceObjectKind.Sun;

        var fog = new FogGrid(dims);
        fog.RevealRadius(start, 1);
        var roster = new SpaceUnitRoster(MapScale.StarSystem, dims, objectsWithSun, fog);
        SpaceUnitState scout = roster.Spawn(SpaceUnitKind.SpaceProbe, start, visionRadius: 1);

        // Path plans through hiddenSun to beyondSun, but stops cleanly at (1, 1) before entering hiddenSun!
        Assert.That(roster.TryMoveUnit(scout.Id, beyondSun), Is.True);
        Assert.That(roster.TryGetUnit(scout.Id, out SpaceUnitState? stopped), Is.True);
        Assert.That(stopped!.Position, Is.EqualTo(HexCoord.FromOffset(1, 1)));
        Assert.That(roster.TryRemoveUnit(999, out _), Is.False);
    }

    [Test]
    public void MultiScaleCampaignHandlesOuterSystemColonySpaceportAndErrorBranches()
    {
        var lowStock = new ResourceStockpile(food: 10, materials: 2, energy: 1, credits: 5);
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, initialStockpile: lowStock, rivalCount: 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.WorldSeed, Is.EqualTo(WorldSeed.Default));
            Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
            // Fails due to insufficient Materials/Energy.
            Assert.That(campaign.TryBuildSpaceport(), Is.False);
            Assert.That(campaign.LaunchFreighter(), Is.Null);
        }

        // Top up stockpile -> build Spaceport -> launch Freighter & ColonyShip -> land on Moon -> build Moon Spaceport -> switch to outer system.
        campaign.EmpireStockpile.AddYields(new ResourceYield(materials: 120, energy: 80, credits: 150, fusionFuel: 40));
        Assert.That(campaign.TryBuildSpaceport(), Is.True);

        SpaceUnitState? freighter = campaign.LaunchFreighter();
        SpaceUnitState? probe = campaign.LaunchSpaceProbe();
        Assert.That(freighter, Is.Not.Null);
        Assert.That(probe, Is.Not.Null);

        // AvailablePlanetSummary properties + TryTransferResources edge cases.
        IReadOnlyList<AvailablePlanetSummary> initialPlanets = campaign.GetAvailablePlanets();
        Assert.That(initialPlanets, Has.Count.EqualTo(1));
        Assert.That(initialPlanets[0].IsHomeworld, Is.True);
        Assert.That(initialPlanets[0].SystemCoord, Is.EqualTo(campaign.HomeStarSystemSession.Map.EarthCoord));
        Assert.That(initialPlanets[0].Session, Is.SameAs(campaign.HomePlanetSession));

        Assert.That(campaign.TryTransferResources(
            campaign.HomeStarSystemSession.Map.EarthCoord,
            campaign.HomeStarSystemSession.Map.EarthCoord,
            ResourceKind.Food,
            1,
            out FreighterTransferStatus sameStatus), Is.False);
        Assert.That(sameStatus, Is.EqualTo(FreighterTransferStatus.SameStockpile));

        // Transit probe to Galaxy and enter an outer StarSystem; colonize its Moon and build Spaceport there!
        HexCoord jumpGate = campaign.HomeStarSystemSession.FindJumpGateCoord()!.Value;
        HexPathResult toGate = SpacePathfinder.FindPath(
            campaign.StarSystemDimensions,
            campaign.HomeStarSystemSession.Map.Objects,
            probe!.Position,
            jumpGate,
            campaign.StarSystemDimensions.TotalTiles);
        MoveAcrossTurns(campaign, campaign.HomeStarSystemSession, probe.Id, toGate.Steps);
        Assert.That(campaign.TryTransitJumpGateToGalaxy(probe.Id, out SpaceUnitState? galProbe), Is.True);

        // Also send a ColonyShip through the JumpGate into an outer StarSystem.
        SpaceUnitState outerShip = campaign.LaunchColonyShip()!;
        MoveAcrossTurns(campaign, campaign.HomeStarSystemSession, outerShip.Id, toGate.Steps);
        Assert.That(campaign.TryTransitJumpGateToGalaxy(outerShip.Id, out SpaceUnitState? galShip), Is.True);

        HexCoord targetSysCoord = FindNearestOuterSystem(campaign.GalaxySession.Map);
        Assert.That(campaign.TrySwitchStarSystem(targetSysCoord), Is.False);
        HexPathResult galPath = SpacePathfinder.FindPath(
            campaign.GalaxyDimensions,
            campaign.GalaxySession.Map.Objects,
            galShip!.Position,
            targetSysCoord,
            campaign.GalaxyDimensions.TotalTiles);
        MoveAcrossTurns(campaign, campaign.GalaxySession, galShip.Id, galPath.Steps);

        // Before colonizing the outer system, IsOnHomePlanet remains true (ActivePlanetSession stays Earth)
        // and outer system yields are included in CalculateCombinedTurnYield() once outer spaceport is built.
        Assert.That(campaign.TrySwitchStarSystem(targetSysCoord), Is.True);
        Assert.That(campaign.TryEnterStarSystemFromGalaxy(galShip.Id, out SpaceUnitState? sysShip), Is.True);
        Assert.That(sysShip, Is.Not.Null);
        Assert.That(campaign.IsOnHomePlanet, Is.True);

        StarSystemTurnSession outerSystem = campaign.ActiveStarSystemSession;
        HexPathResult toOuterMoon = SpacePathfinder.FindPath(
            campaign.StarSystemDimensions,
            outerSystem.Map.Objects,
            sysShip!.Position,
            outerSystem.Map.MoonCoord,
            campaign.StarSystemDimensions.TotalTiles);
        MoveAcrossTurns(campaign, outerSystem, sysShip.Id, toOuterMoon.Steps);

        Assert.That(campaign.TryLandColonyShip(sysShip.Id, out ColonizedBody? outerMoon), Is.True);
        Assert.That(outerMoon, Is.Not.Null);
        Assert.That(campaign.TrySwitchPlanet(outerSystem.Map.MoonCoord), Is.True);
        Assert.That(campaign.IsOnHomePlanet, Is.False);
        Assert.That(campaign.ActivePlanetSession.TrySettle(), Is.True);
        ResourceYield beforeOuterSpaceport = campaign.CalculateCombinedTurnYield();
        Assert.That(campaign.TryBuildSpaceport(), Is.True);
        ResourceYield afterOuterSpaceport = campaign.CalculateCombinedTurnYield();
        Assert.That(afterOuterSpaceport.TotalSpace, Is.GreaterThan(beforeOuterSpaceport.TotalSpace));

        // Zero-MP unit entering JumpGate keeps 0 MP (does not gain free MP).
        var zeroMpProbe = new SpaceUnitState(99, SpaceUnitKind.SpaceProbe, "player", HexCoord.FromOffset(0, 0), 0, 6, 2, MapScale.StarSystem);
        SpaceUnitState zeroMpGal = campaign.GalaxySession.EnterUnitFromJumpGate(zeroMpProbe);
        Assert.That(zeroMpGal.MovementPoints, Is.Zero);

        // Switching back to Home then back to outer system auto-selects its colonized body and syncs HasSpaceport on EndTurn.
        campaign.SwitchToHomePlanet();
        Assert.That(campaign.TrySwitchStarSystem(targetSysCoord), Is.True);
        Assert.That(campaign.ActivePlanetSession, Is.SameAs(outerMoon!.Session));
        campaign.EndTurn();
        Assert.That(outerSystem.HasSpaceport, Is.True);

        // Cover outer-system planet switching, transfer rejections, and invalid Galaxy moves.
        Assert.That(campaign.TrySwitchPlanet(campaign.HomeStarSystemSession.Map.EarthCoord), Is.False);
        Assert.That(campaign.TrySwitchPlanet(HexCoord.FromOffset(-1, -1)), Is.False);
        Assert.That(campaign.TryTransferResources(outerSystem.Map.MoonCoord, HexCoord.FromOffset(-1, -1), ResourceKind.Food, 1, out _), Is.False);
        Assert.That(HasPlanetSummary(campaign, outerMoon.Descriptor), Is.True);

        // Galaxy TryMoveUnitAlongPath false branch + TryEnterStarSystemFromGalaxy on non-StarSystem tile.
        Assert.That(campaign.GalaxySession.TryMoveUnitAlongPath(galProbe!.Id, []), Is.False);
        HexCoord emptyGalHex = galProbe.Position.Neighbor(HexDirection.East);
        if (campaign.GalaxySession.Map.GetObject(emptyGalHex) != SpaceObjectKind.StarSystem)
        {
            Assert.That(campaign.GalaxySession.TryMoveUnit(galProbe.Id, emptyGalHex), Is.True);
            Assert.That(campaign.TryEnterStarSystemFromGalaxy(galProbe.Id, out _), Is.False);
        }

        // Explicit dimension constructor + StarSystemTurnSession failure paths.
        var explicitCampaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(22, 14, wrapsEastWest: true),
            new HexMapDimensions(15, 11, wrapsEastWest: false),
            new HexMapDimensions(15, 11, wrapsEastWest: false),
            rivalCount: 0);
        Assert.That(explicitCampaign.HomePlanetSession.TrySettle(), Is.True);
        Assert.That(explicitCampaign.TryBuildSpaceport(), Is.True);
        explicitCampaign.EmpireStockpile.Add(ResourceKind.FusionFuel, 5);
        SpaceUnitState explicitShip = explicitCampaign.LaunchColonyShip()!;
        Assert.That(explicitCampaign.HomeStarSystemSession.TryLandColonyShip(explicitShip.Id, out _), Is.False);
        Assert.That(explicitCampaign.HomeStarSystemSession.TryLandColonyShip(999, out _), Is.False);
        Assert.That(explicitCampaign.HomeStarSystemSession.TryLandColonyShip(999), Is.False);
    }

    private static bool HasPlanetSummary(MultiScaleCampaignSession campaign, PlanetDescriptor expected)
    {
        IReadOnlyList<AvailablePlanetSummary> list = campaign.GetAvailablePlanets();
        return list.Any(p => p.Descriptor == expected && !p.IsHomeworld);
    }

    private static void MoveAcrossTurns(
        MultiScaleCampaignSession campaign,
        StarSystemTurnSession system,
        int unitId,
        IReadOnlyList<HexCoord> steps)
    {
        int idx = 0;
        while (idx < steps.Count)
        {
            SpaceUnitState u = system.TryGetUnit(unitId, out SpaceUnitState? cur) ? cur! : throw new InvalidOperationException();
            if (u.MovementPoints == 0)
            {
                campaign.EndTurn();
                continue;
            }

            int batch = Math.Min(u.MovementPoints, steps.Count - idx);
            Assert.That(system.TryMoveUnitAlongPath(unitId, [.. steps.Skip(idx).Take(batch)]), Is.True);
            idx += batch;
        }
    }

    private static void MoveAcrossTurns(
        MultiScaleCampaignSession campaign,
        GalaxyTurnSession galaxy,
        int unitId,
        IReadOnlyList<HexCoord> steps)
    {
        int idx = 0;
        while (idx < steps.Count)
        {
            SpaceUnitState u = galaxy.TryGetUnit(unitId, out SpaceUnitState? cur) ? cur! : throw new InvalidOperationException();
            if (u.MovementPoints == 0)
            {
                campaign.EndTurn();
                continue;
            }

            int batch = Math.Min(u.MovementPoints, steps.Count - idx);
            Assert.That(galaxy.TryMoveUnitAlongPath(unitId, [.. steps.Skip(idx).Take(batch)]), Is.True);
            idx += batch;
        }
    }

    private static HexCoord FindNearestOuterSystem(GalaxyMap map)
    {
        HexCoord best = default;
        int bestDist = int.MaxValue;
        for (int row = 0; row < map.Dimensions.Height; row++)
        {
            for (int col = 0; col < map.Dimensions.Width; col++)
            {
                HexCoord c = HexCoord.FromOffset(col, row);
                if (c != map.HomeSystemCoord && map.GetObject(col, row) == SpaceObjectKind.StarSystem)
                {
                    int dist = map.HomeSystemCoord.DistanceTo(c);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = c;
                    }
                }
            }
        }

        return best;
    }
}
