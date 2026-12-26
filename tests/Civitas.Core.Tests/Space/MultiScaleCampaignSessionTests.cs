using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Space;

[TestFixture]
internal sealed class MultiScaleCampaignSessionTests
{
    [Test]
    public void CampaignCoordinatesSpaceportLaunchLandingSwitchingJumpGateAndUnifiedEndTurn()
    {
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MultiScaleCampaignSession(WorldSeed.Default, rivalCount: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => campaign.SetActiveScale((MapScale)99));

            Assert.That(campaign.ActiveScale, Is.EqualTo(MapScale.Planet));
            Assert.That(campaign.IsOnHomePlanet, Is.True);
            Assert.That(campaign.TurnNumber, Is.EqualTo(1));

            // Cannot build Spaceport before founding a settlement.
            Assert.That(campaign.CanBuildSpaceport(), Is.False);
            Assert.That(campaign.TryBuildSpaceport(), Is.False);
            Assert.That(campaign.LaunchSpaceProbe(), Is.Null);
            Assert.That(campaign.LaunchColonyShip(), Is.Null);

            // Settle Earth (PioneerCamp) -> upgrade to Outpost (tent stage) -> CanBuildSpaceport stays true -> upgrade to City -> build Spaceport.
            Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
            Assert.That(campaign.CanBuildSpaceport(), Is.True);
            Assert.That(campaign.HomePlanetSession.TryUpgradeSettlementStage(campaign.HomePlanetSession.Settler.Position), Is.True);
            Assert.That(campaign.HomePlanetSession.GetSettlementStage(campaign.HomePlanetSession.Settler.Position), Is.EqualTo(SettlementStage.Outpost));
            Assert.That(campaign.CanBuildSpaceport(), Is.True);
            Assert.That(campaign.HomePlanetSession.TryUpgradeCampToCity(campaign.HomePlanetSession.Settler.Position), Is.True);
            Assert.That(campaign.CanBuildSpaceport(), Is.True);
            Assert.That(campaign.TryBuildSpaceport(), Is.True);
            Assert.That(campaign.CanBuildSpaceport(), Is.False);
            Assert.That(campaign.TryBuildSpaceport(), Is.False);
            Assert.That(campaign.HomePlanetSession.HasSpaceport, Is.True);
            Assert.That(campaign.HomeStarSystemSession.HasSpaceport, Is.True);

            SpaceUnitState? probe = campaign.LaunchSpaceProbe(autoExplore: true);
            Assert.That(probe, Is.Not.Null);

            // Advance 3 turns via single EndTurn() cadence -> Planet, StarSystem, and Galaxy all reach Turn 4!
            campaign.EndTurn();
            campaign.EndTurn();
            campaign.EndTurn();

            Assert.That(campaign.TurnNumber, Is.EqualTo(4));
            Assert.That(campaign.HomePlanetSession.TurnNumber, Is.EqualTo(4));
            Assert.That(campaign.HomeStarSystemSession.TurnNumber, Is.EqualTo(4));
            Assert.That(campaign.GalaxySession.TurnNumber, Is.EqualTo(4));
            Assert.That(campaign.EmpireStockpile.Get(ResourceKind.FusionFuel), Is.GreaterThanOrEqualTo(6));

            // Launch ColonyShip and land on Moon.
            SpaceUnitState? colonyShip = campaign.LaunchColonyShip();
            Assert.That(colonyShip, Is.Not.Null);
            HexCoord moonCoord = campaign.HomeStarSystemSession.Map.MoonCoord;
            Assert.That(campaign.HomeStarSystemSession.TryMoveUnit(colonyShip!.Id, moonCoord), Is.True);
            Assert.That(campaign.TryLandColonyShip(colonyShip.Id, out ColonizedBody? moonColony), Is.True);
            Assert.That(moonColony, Is.Not.Null);

            // Switch active planet to Moon, settle on Moon, then switch back to Earth -> state preserved!
            Assert.That(campaign.TrySwitchPlanet(moonCoord), Is.True);
            Assert.That(campaign.IsOnHomePlanet, Is.False);
            Assert.That(campaign.ActivePlanetDescriptor.Name, Is.EqualTo("Luna"));
            Assert.That(campaign.ActivePlanetSession.TrySettle(), Is.True);

            campaign.SwitchToHomePlanet();
            Assert.That(campaign.IsOnHomePlanet, Is.True);
            Assert.That(campaign.ActivePlanetSession, Is.SameAs(campaign.HomePlanetSession));

            Assert.That(campaign.TrySwitchPlanet(moonCoord), Is.True);
            Assert.That(campaign.ActivePlanetSession.CountSettlements(SettlementStage.PioneerCamp), Is.EqualTo(1));
            Assert.That(campaign.TrySwitchPlanet(campaign.HomeStarSystemSession.Map.SunCoord), Is.False);

            // Available planets & Freighter transfer between Earth and Luna.
            IReadOnlyList<AvailablePlanetSummary> planets = campaign.GetAvailablePlanets();
            Assert.That(planets, Has.Count.EqualTo(2));
            int moonFoodBefore = moonColony!.Session.Stockpile.Get(ResourceKind.Food);
            Assert.That(campaign.TryTransferResources(
                campaign.HomeStarSystemSession.Map.EarthCoord,
                moonCoord,
                ResourceKind.Food,
                4,
                out FreighterTransferStatus transferStatus), Is.True);
            Assert.That(transferStatus, Is.EqualTo(FreighterTransferStatus.Succeeded));
            Assert.That(moonColony.Session.Stockpile.Get(ResourceKind.Food), Is.EqualTo(moonFoodBefore + 4));
            Assert.That(campaign.TryTransferResources(
                campaign.HomeStarSystemSession.Map.SunCoord,
                moonCoord,
                ResourceKind.Materials,
                1,
                out _), Is.False);

            // Combined turn yield includes Earth, Moon colony, and Sol space deposits.
            ResourceYield combinedYield = campaign.CalculateCombinedTurnYield();
            Assert.That(combinedYield.TotalPlanetary, Is.GreaterThan(0));
            Assert.That(combinedYield.TotalSpace, Is.GreaterThan(0));

            // Advance one more turn: Moon colony advances too!
            int moonTurnBefore = moonColony.Session.TurnNumber;
            campaign.EndTurn();
            Assert.That(moonColony.Session.TurnNumber, Is.EqualTo(moonTurnBefore + 1));
        }
    }

    [Test]
    public void JumpGateTransitMovesProbeBetweenStarSystemAndGalaxyAndSwitchesSystems()
    {
        var stockpile = new ResourceStockpile(food: 50, materials: 80, energy: 50, credits: 100, fusionFuel: 20);
        var campaign = new MultiScaleCampaignSession(WorldSeed.Default, initialStockpile: stockpile, rivalCount: 0);
        campaign.SetActiveScale(MapScale.StarSystem);

        // Give Earth a Camp + Spaceport and launch a probe.
        Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
        Assert.That(campaign.TryBuildSpaceport(), Is.True);
        SpaceUnitState probe = campaign.LaunchSpaceProbe()!;

        HexCoord? jumpGate = campaign.HomeStarSystemSession.FindJumpGateCoord();
        Assert.That(jumpGate, Is.Not.Null);

        // Cannot transit when not on JumpGate or when unit doesn't exist.
        Assert.That(campaign.TryTransitJumpGateToGalaxy(probe.Id, out _), Is.False);
        Assert.That(campaign.TryTransitJumpGateToGalaxy(999, out _), Is.False);

        // Move probe to the StarSystem JumpGate across turns.
        HexPathResult path = SpacePathfinder.FindPath(
            campaign.StarSystemDimensions,
            campaign.HomeStarSystemSession.Map.Objects,
            probe.Position,
            jumpGate!.Value,
            campaign.StarSystemDimensions.TotalTiles);
        Assert.That(path.IsReachable, Is.True);

        int idx = 0;
        while (idx < path.Steps.Count)
        {
            int batch = Math.Min(probe.MaxMovementPoints, path.Steps.Count - idx);
            HexCoord[] slice = [.. path.Steps.Skip(idx).Take(batch)];
            Assert.That(campaign.HomeStarSystemSession.TryMoveUnitAlongPath(probe.Id, slice), Is.True);
            idx += batch;
            if (idx < path.Steps.Count)
            {
                campaign.EndTurn();
            }
        }

        // Transit JumpGate -> Galaxy!
        Assert.That(campaign.TryTransitJumpGateToGalaxy(probe.Id, out SpaceUnitState? galaxyProbe), Is.True);
        Assert.That(galaxyProbe, Is.Not.Null);
        Assert.That(campaign.HomeStarSystemSession.TryGetUnit(probe.Id, out _), Is.False);
        Assert.That(campaign.GalaxySession.Units, Has.Count.EqualTo(1));

        // Fly galaxyProbe to a neighbor StarSystem and enter it!
        HexCoord? targetSystem = FindOtherGalaxyStarSystem(campaign.GalaxySession.Map);
        Assert.That(targetSystem, Is.Not.Null);
        HexPathResult galPath = SpacePathfinder.FindPath(
            campaign.GalaxyDimensions,
            campaign.GalaxySession.Map.Objects,
            galaxyProbe!.Position,
            targetSystem!.Value,
            campaign.GalaxyDimensions.TotalTiles);
        Assert.That(galPath.IsReachable, Is.True);

        int galIdx = 0;
        while (galIdx < galPath.Steps.Count)
        {
            SpaceUnitState current = campaign.GalaxySession.TryGetUnit(galaxyProbe.Id, out SpaceUnitState? live) ? live! : galaxyProbe;
            if (current.MovementPoints == 0)
            {
                campaign.EndTurn();
                continue;
            }

            int batch = Math.Min(current.MovementPoints, galPath.Steps.Count - galIdx);
            HexCoord[] slice = [.. galPath.Steps.Skip(galIdx).Take(batch)];
            Assert.That(campaign.GalaxySession.TryMoveUnitAlongPath(galaxyProbe.Id, slice), Is.True);
            galIdx += batch;
            if (galIdx < galPath.Steps.Count)
            {
                campaign.EndTurn();
            }
        }

        Assert.That(campaign.TryEnterStarSystemFromGalaxy(galaxyProbe.Id, out SpaceUnitState? enteredUnit), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(enteredUnit, Is.Not.Null);
            Assert.That(campaign.ActiveStarSystemCoord, Is.EqualTo(targetSystem.Value));
            Assert.That(campaign.ActiveStarSystemSession.Units, Has.Count.EqualTo(1));
            Assert.That(campaign.TryEnterStarSystemFromGalaxy(999, out _), Is.False);

            // Switch back to Home Star System and verify invalid switch target is rejected.
            Assert.That(campaign.TrySwitchStarSystem(campaign.GalaxySession.Map.HomeSystemCoord), Is.True);
            Assert.That(campaign.ActiveStarSystemSession, Is.SameAs(campaign.HomeStarSystemSession));
            Assert.That(campaign.TrySwitchStarSystem(HexCoord.FromOffset(-1, -1)), Is.False);
            Assert.That(campaign.TrySwitchStarSystem(HexCoord.FromOffset(0, 0)), Is.False);
        }
    }

    private static HexCoord? FindOtherGalaxyStarSystem(GalaxyMap map)
    {
        for (int row = 0; row < map.Dimensions.Height; row++)
        {
            for (int col = 0; col < map.Dimensions.Width; col++)
            {
                HexCoord c = HexCoord.FromOffset(col, row);
                if (c != map.HomeSystemCoord && map.GetObject(col, row) == SpaceObjectKind.StarSystem)
                {
                    return c;
                }
            }
        }

        return null;
    }
}
