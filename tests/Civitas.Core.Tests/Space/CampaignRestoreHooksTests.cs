using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Space;

[TestFixture]
internal sealed class CampaignRestoreHooksTests
{
    [Test]
    public void PlanetTurnSessionRestoreStateRestoresAllFieldsAndUpdatesIdSequences()
    {
        var campaign = new MultiScaleCampaignSession(
            new WorldSeed(123456789UL),
            planetDimensions: new HexMapDimensions(20, 14, wrapsEastWest: true),
            rivalCount: 0);

        PlanetTurnSession planet = campaign.HomePlanetSession;
        HexCoord startCoord = planet.Settler.Position;
        HexCoord neighbor = FindPassableNeighbor(planet, startCoord);
        HexCoord thirdTile = FindPassableNeighbor(planet, neighbor, startCoord);

        var restoredStockpile = new ResourceYield(food: 55, materials: 44, energy: 33, credits: 222, spaceMetals: 7, fusionFuel: 5, exotics: 3);
        var site = new SpecializedSiteState(
            id: 14,
            kind: SpecializedSiteKind.Outpost,
            ownerCivId: PlanetTurnSession.PlayerCivilizationId,
            position: thirdTile,
            name: "Restored Outpost",
            foundedTurn: 3,
            isConcealed: false,
            isRevealedToRivals: false);
        var nonSettlerUnit = new PlanetaryUnitState(
            id: 9,
            kind: UnitKind.Warrior,
            position: neighbor,
            ownerCivId: PlanetaryUnitState.DefaultPlayerCivId,
            movementPoints: 2,
            maxMovementPoints: 4,
            actionPoints: 1,
            maxActionPoints: 1,
            health: 80,
            isFortified: true,
            isStealthed: false);

        string firstNodeId = FindFirstAvailableNodeId(planet.Progression);
        var weatherCell = new WeatherCell(neighbor, WeatherKind.RainCloud, remainingTurns: 2);

        planet.RestoreState(
            turnNumber: 6,
            stockpileBalances: restoredStockpile,
            terrainOverrides: [(neighbor, TerrainKind.Plains)],
            settlements: [(startCoord, SettlementStage.City), (neighbor, SettlementStage.None)],
            sites: [site],
            units: [nonSettlerUnit],
            unlockedProgressionNodeIds: [firstNodeId],
            improvements: [(neighbor, TileImprovementKind.Farm), (startCoord, TileImprovementKind.None)],
            roadTiles: [neighbor],
            weatherCells: [weatherCell],
            hasSpaceport: true);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(planet.TurnNumber, Is.EqualTo(6));
            Assert.That(planet.Stockpile.ToYield(), Is.EqualTo(restoredStockpile));
            Assert.That(planet.GetTerrain(neighbor), Is.EqualTo(TerrainKind.Plains));
            Assert.That(planet.GetSettlementStage(startCoord), Is.EqualTo(SettlementStage.City));
            Assert.That(planet.GetSettlementStage(neighbor), Is.EqualTo(SettlementStage.None));
            Assert.That(planet.Sites.Count, Is.EqualTo(1));
            Assert.That(planet.Sites.TryGetSiteById(14, out SpecializedSiteState? restoredSite), Is.True);
            Assert.That(restoredSite!.Name, Is.EqualTo("Restored Outpost"));
            Assert.That(planet.Units, Has.Count.EqualTo(1));
            Assert.That(planet.Units[0].Id, Is.EqualTo(9));
            Assert.That(planet.Units[0].Health, Is.EqualTo(80));
            Assert.That(planet.Units[0].IsFortified, Is.True);
            Assert.That(planet.Settler.IsAlive, Is.False);
            Assert.That(planet.Progression.IsUnlocked(firstNodeId), Is.True);
            Assert.That(planet.GetTileImprovement(neighbor), Is.EqualTo(TileImprovementKind.Farm));
            Assert.That(planet.GetTileImprovement(startCoord), Is.EqualTo(TileImprovementKind.None));
            Assert.That(planet.RoadTiles, Does.Contain(neighbor));
            Assert.That(planet.GetWeatherAt(neighbor), Is.EqualTo(WeatherKind.RainCloud));
            Assert.That(planet.HasSpaceport, Is.True);
        }

        // Verify next unit ID and next site ID do not collide with restored IDs.
        PlanetaryUnitState? recruited = planet.RecruitUnit(UnitKind.RoadBuilder, startCoord);
        Assert.That(recruited, Is.Not.Null);
        Assert.That(recruited!.Id, Is.GreaterThan(9));
    }

    [Test]
    public void PlanetTurnSessionRestoreStatePreservesLivingPrimarySettlerAndCanonicalizesWrappedCoords()
    {
        var campaign = new MultiScaleCampaignSession(
            new WorldSeed(4242UL),
            planetDimensions: new HexMapDimensions(20, 14, wrapsEastWest: true),
            rivalCount: 0);
        PlanetTurnSession planet = campaign.HomePlanetSession;

        HexCoord startCoord = planet.Settler.Position;
        HexCoord wrappedCoord = new(startCoord.Q + planet.Dimensions.Width, startCoord.R);
        var settlerUnit = new PlanetaryUnitState(
            id: 3,
            kind: UnitKind.Settler,
            position: wrappedCoord,
            ownerCivId: PlanetaryUnitState.DefaultPlayerCivId,
            movementPoints: 15,
            maxMovementPoints: SettlerUnit.DefaultMaxMovementPoints);

        planet.RestoreState(
            turnNumber: 2,
            stockpileBalances: new ResourceYield(food: 10, materials: 10, energy: 10, credits: 10),
            terrainOverrides: null,
            settlements: [],
            sites: [],
            units: [settlerUnit],
            unlockedProgressionNodeIds: [],
            improvements: [],
            roadTiles: [wrappedCoord],
            weatherCells: []);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(planet.Settler.IsAlive, Is.True);
            Assert.That(planet.Settler.Position, Is.EqualTo(startCoord));
            Assert.That(planet.Settler.MovementPoints, Is.EqualTo(15));
            Assert.That(planet.Units, Has.Count.EqualTo(1));
            Assert.That(planet.Units[0].Position, Is.EqualTo(startCoord));
            Assert.That(planet.RoadTiles, Does.Contain(startCoord));
            Assert.That(planet.HasSpaceport, Is.False);
        }
    }

    [Test]
    public void RestoreHooksValidateArgumentsAndRejectInvalidInputsWithoutMutatingState()
    {
        var campaign = new MultiScaleCampaignSession(new WorldSeed(99UL), rivalCount: 0);
        PlanetTurnSession planet = campaign.HomePlanetSession;
        HexCoord validCoord = planet.Settler.Position;

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => campaign.RestoreTurnNumber(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => planet.RestoreState(0, ResourceYield.Zero, null, [], [], [], [], [], [], []));
            Assert.Throws<ArgumentNullException>(() => planet.RestoreState(1, ResourceYield.Zero, null, null!, [], [], [], [], [], []));
            Assert.Throws<ArgumentNullException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], null!, [], [], [], [], []));
            Assert.Throws<ArgumentNullException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], null!, [], [], [], []));
            Assert.Throws<ArgumentNullException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [], null!, [], [], []));
            Assert.Throws<ArgumentNullException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [], [], null!, [], []));
            Assert.Throws<ArgumentNullException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [], [], [], null!, []));
            Assert.Throws<ArgumentNullException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [], [], [], [], null!));

            Assert.Throws<ArgumentOutOfRangeException>(() => planet.RestoreState(1, ResourceYield.Zero, [(validCoord, (TerrainKind)999)], [], [], [], [], [], [], []));
            Assert.Throws<ArgumentOutOfRangeException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [(validCoord, (SettlementStage)999)], [], [], [], [], [], []));
            Assert.Throws<ArgumentOutOfRangeException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [], [], [(validCoord, (TileImprovementKind)999)], [], []));
            Assert.Throws<ArgumentOutOfRangeException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [], [], [], [], [new WeatherCell(validCoord, (WeatherKind)999, 1)]));
            Assert.Throws<ArgumentOutOfRangeException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [], [], [], [], [new WeatherCell(validCoord, WeatherKind.RainCloud, -1)]));
            Assert.Throws<ArgumentNullException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [null!], [], [], [], []));

            Assert.Throws<ArgumentNullException>(() => planet.Sites.RestoreSites(null!));
            Assert.Throws<ArgumentNullException>(() => planet.Sites.RestoreSites([null!]));
            Assert.Throws<ArgumentOutOfRangeException>(() => planet.Sites.RestoreSites([
                new SpecializedSiteState(1, (SpecializedSiteKind)999, PlanetTurnSession.PlayerCivilizationId, validCoord, "Bad", 1, false, false),
            ]));

            Assert.Throws<ArgumentNullException>(() => planet.Progression.RestoreUnlockedNodes(null!));
            Assert.Throws<ArgumentException>(() => planet.Progression.RestoreUnlockedNodes([" "]));
            Assert.Throws<KeyNotFoundException>(() => planet.Progression.RestoreUnlockedNodes(["non-existent-node"]));

            // Duplicate site IDs, duplicate site coordinates, and duplicate unit IDs are rejected.
            HexCoord secondCoord = FindPassableNeighbor(planet, validCoord);
            Assert.Throws<ArgumentException>(() => planet.Sites.RestoreSites([
                new SpecializedSiteState(5, SpecializedSiteKind.Outpost, PlanetTurnSession.PlayerCivilizationId, validCoord, "One", 1, false, false),
                new SpecializedSiteState(5, SpecializedSiteKind.BorderPost, PlanetTurnSession.PlayerCivilizationId, secondCoord, "Two", 1, false, false),
            ]));
            Assert.Throws<ArgumentException>(() => planet.Sites.RestoreSites([
                new SpecializedSiteState(5, SpecializedSiteKind.Outpost, PlanetTurnSession.PlayerCivilizationId, validCoord, "One", 1, false, false),
                new SpecializedSiteState(6, SpecializedSiteKind.BorderPost, PlanetTurnSession.PlayerCivilizationId, validCoord, "Two", 1, false, false),
            ]));
            Assert.Throws<ArgumentException>(() => planet.RestoreState(1, ResourceYield.Zero, null, [], [], [
                new PlanetaryUnitState(2, UnitKind.Warrior, validCoord),
                new PlanetaryUnitState(2, UnitKind.RoadBuilder, secondCoord),
            ], [], [], [], []));
        }

        // Verify atomicity: invalid progression node ID does not mutate existing Sites.
        Assert.That(planet.TryEstablishSpecializedSite(validCoord, SpecializedSiteKind.Outpost, "Atomic Site"), Is.True);
        Assert.Throws<KeyNotFoundException>(() => planet.RestoreState(
            1,
            ResourceYield.Zero,
            null,
            [],
            [],
            [],
            ["non-existent-node"],
            [],
            [],
            []));
        Assert.That(planet.Sites.Count, Is.EqualTo(1));
    }

    [Test]
    public void MultiScaleCampaignSessionRestoresTurnNumberAndActiveLocationsAcrossEarthMarsAndOuterSystems()
    {
        var campaign = new MultiScaleCampaignSession(new WorldSeed(555666777UL), rivalCount: 0);
        HexCoord marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        HexCoord homeSystemCoord = campaign.GalaxySession.Map.HomeSystemCoord;
        HexCoord outerSystemCoord = FindOuterStarSystemCoord(campaign.GalaxySession.Map);

        Assert.That(campaign.TryRestoreActiveLocation(homeSystemCoord, marsCoord, markColonized: true), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.IsOnHomePlanet, Is.False);
            Assert.That(campaign.ActivePlanetCoord, Is.EqualTo(marsCoord));
            Assert.That(campaign.HomeStarSystemSession.ColonizedPlanets.ContainsKey(marsCoord), Is.True);
        }

        // Restore into an initially unexplored outer star system (with fallback HomePlanetSession and with an outer planet), then back to Earth.
        Assert.That(campaign.TryRestoreActiveLocation(outerSystemCoord, campaign.HomeStarSystemSession.Map.EarthCoord, markColonized: false), Is.True);
        HexCoord outerInnerWorldCoord = campaign.ActiveStarSystemSession.Map.EarthCoord;
        Assert.That(campaign.TryRestoreActiveLocation(outerSystemCoord, outerInnerWorldCoord, markColonized: false), Is.True);
        campaign.RestoreTurnNumber(8);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.ActiveStarSystemCoord, Is.EqualTo(outerSystemCoord));
            Assert.That(campaign.ActivePlanetCoord, Is.EqualTo(outerInnerWorldCoord));
            Assert.That(campaign.TurnNumber, Is.EqualTo(8));
            Assert.That(campaign.GalaxySession.TurnNumber, Is.EqualTo(8));
            Assert.That(campaign.ActiveStarSystemSession.TurnNumber, Is.EqualTo(8));
            Assert.That(campaign.HomeStarSystemSession.TurnNumber, Is.EqualTo(8));
        }

        Assert.That(campaign.TryRestoreActiveLocation(homeSystemCoord, campaign.HomeStarSystemSession.Map.EarthCoord), Is.True);
        Assert.That(campaign.IsOnHomePlanet, Is.True);

        // Out-of-bounds or invalid planet coordinates fail cleanly.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(campaign.TryRestoreActiveLocation(new HexCoord(999, 999), marsCoord), Is.False);
            Assert.That(campaign.TryRestoreActiveLocation(homeSystemCoord, new HexCoord(999, 999)), Is.False);
            Assert.That(campaign.TryRestoreActiveLocation(homeSystemCoord, campaign.HomeStarSystemSession.Map.SunCoord), Is.False);
            Assert.That(campaign.TryRestoreActiveLocation(FindNonStarSystemGalaxyCoord(campaign.GalaxySession.Map), marsCoord), Is.False);
        }
    }

    private static HexCoord FindPassableNeighbor(
        PlanetTurnSession planet,
        HexCoord center,
        HexCoord? excluded = null)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (planet.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                neighbor != excluded &&
                planet.GetTerrain(neighbor).IsPassableByLandUnit())
            {
                return neighbor;
            }
        }

        throw new InvalidOperationException("Expected at least one passable neighbor.");
    }

    private static string FindFirstAvailableNodeId(ProgressionState progression)
    {
        foreach (ProgressionNode node in progression.Graph.Nodes)
        {
            if (progression.EvaluateNode(node.Id) == ProgressionNodeStatus.Available)
            {
                return node.Id;
            }
        }

        throw new InvalidOperationException("Expected at least one available progression node.");
    }

    private static HexCoord FindOuterStarSystemCoord(GalaxyMap map)
    {
        for (int row = 0; row < map.Dimensions.Height; row++)
        {
            for (int col = 0; col < map.Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (coord != map.HomeSystemCoord &&
                    map.GetObject(col, row) == SpaceObjectKind.StarSystem)
                {
                    return coord;
                }
            }
        }

        throw new InvalidOperationException("Expected at least one outer star system.");
    }

    private static HexCoord FindNonStarSystemGalaxyCoord(GalaxyMap map)
    {
        for (int row = 0; row < map.Dimensions.Height; row++)
        {
            for (int col = 0; col < map.Dimensions.Width; col++)
            {
                if (map.GetObject(col, row) != SpaceObjectKind.StarSystem)
                {
                    return HexCoord.FromOffset(col, row);
                }
            }
        }

        throw new InvalidOperationException("Expected at least one empty galaxy coordinate.");
    }
}
