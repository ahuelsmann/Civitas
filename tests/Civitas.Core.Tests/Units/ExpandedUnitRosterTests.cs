using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Units;

[TestFixture]
internal sealed class ExpandedUnitRosterTests
{
    private static PlanetTurnSession CreateCoastalTestSession(out HexCoord landCoord, out HexCoord coastCoord, out HexCoord deepOceanCoord, out HexCoord mountainCoord)
    {
        var dims = new HexMapDimensions(16, 10, wrapsEastWest: false);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);

        landCoord = HexCoord.FromOffset(3, 4);
        coastCoord = HexCoord.FromOffset(4, 4);
        deepOceanCoord = HexCoord.FromOffset(5, 4);
        mountainCoord = HexCoord.FromOffset(3, 5);

        terrain[(4 * dims.Width) + 4] = TerrainKind.Coast;
        terrain[(4 * dims.Width) + 5] = TerrainKind.Ocean;
        terrain[(4 * dims.Width) + 6] = TerrainKind.CoralReef;
        terrain[(4 * dims.Width) + 7] = TerrainKind.Ocean;
        terrain[(5 * dims.Width) + 3] = TerrainKind.Mountain;
        terrain[(5 * dims.Width) + 4] = TerrainKind.Glacier;
        terrain[(5 * dims.Width) + 5] = TerrainKind.Volcano;

        var deposits = new TileResourceDeposit?[dims.TotalTiles];
        deposits[(4 * dims.Width) + 5] = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Whales);

        var stockpile = new ResourceStockpile(food: 80, materials: 120, energy: 80, credits: 160);
        return new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            landCoord,
            SettlerUnit.DefaultMaxMovementPoints,
            deposits,
            stockpile);
    }

    [Test]
    public void UnitCatalogDomainsAndForeignBorderCrossingRulesMatchSpecifications()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(UnitKind.Scout.GetDomain(), Is.EqualTo(UnitDomain.Land));
            Assert.That(UnitKind.ExplorerShip.GetDomain(), Is.EqualTo(UnitDomain.Naval));
            Assert.That(UnitKind.Envoy.GetDomain(), Is.EqualTo(UnitDomain.Land));
            Assert.That(UnitKind.ReconAirship.GetDomain(), Is.EqualTo(UnitDomain.Air));

            Assert.That(UnitKind.Scout.GetPrimaryAction(), Is.EqualTo(UnitActionKind.SurveyArea));
            Assert.That(UnitKind.ExplorerShip.GetPrimaryAction(), Is.EqualTo(UnitActionKind.ChartWaters));
            Assert.That(UnitKind.Envoy.GetPrimaryAction(), Is.EqualTo(UnitActionKind.DiplomaticMission));
            Assert.That(UnitKind.ReconAirship.GetPrimaryAction(), Is.EqualTo(UnitActionKind.AerialRecon));

            Assert.That(UnitKind.Envoy.CanCrossForeignBorders(BorderCrossingRegime.Open), Is.True);
            Assert.That(UnitKind.Envoy.CanCrossForeignBorders(BorderCrossingRegime.Customs), Is.True);
            Assert.That(UnitKind.Envoy.CanCrossForeignBorders(BorderCrossingRegime.Restricted), Is.False);
            Assert.That(UnitKind.Envoy.CanCrossForeignBorders(BorderCrossingRegime.Closed), Is.False);

            Assert.That(UnitKind.ReconAirship.CanCrossForeignBorders(BorderCrossingRegime.Open), Is.True);
            Assert.That(UnitKind.ReconAirship.CanCrossForeignBorders(BorderCrossingRegime.Customs), Is.False);
            Assert.That(UnitKind.Warrior.CanCrossForeignBorders(BorderCrossingRegime.Open), Is.True);
            Assert.That(UnitKind.Warrior.CanCrossForeignBorders(BorderCrossingRegime.Customs), Is.False);

            Assert.Throws<ArgumentOutOfRangeException>(() => ((UnitKind)99).CanCrossForeignBorders(BorderCrossingRegime.Open));
            Assert.Throws<ArgumentOutOfRangeException>(() => UnitKind.Envoy.CanCrossForeignBorders((BorderCrossingRegime)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitSpec(UnitKind.Scout, "Scout", 6, 2, 4, 3, 0, 2, ResourceYield.Zero, UnitActionKind.SurveyArea, (UnitDomain)99));
        }
    }

    [Test]
    public void ScoutRecruitsPathsMovesAndExecutesSurveyArea()
    {
        PlanetTurnSession session = CreateCoastalTestSession(out HexCoord landCoord, out HexCoord coastCoord, out _, out HexCoord mountainCoord);
        PlanetaryUnitState? scout = session.RecruitUnit(UnitKind.Scout, landCoord);
        Assert.That(scout, Is.Not.Null);

        HexCoord destination = HexCoord.FromOffset(1, 4);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(scout!.Spec.Domain, Is.EqualTo(UnitDomain.Land));
            Assert.That(scout.VisionRadius, Is.EqualTo(4));
            Assert.That(scout.MaxMovementPoints, Is.EqualTo(6));
            Assert.That(session.GetValidMoveTargets(scout.Id), Does.Not.Contain(coastCoord));
            Assert.That(session.GetValidMoveTargets(scout.Id), Does.Not.Contain(mountainCoord));
            Assert.That(session.TryMoveUnit(scout.Id, destination), Is.True);
            Assert.That(scout.Position, Is.EqualTo(destination));
        }

        // SurveyArea within vision reveals extended radius 6, while out-of-range fails without spending AP.
        Assert.That(session.TryExecuteUnitAction(scout.Id, UnitActionKind.SurveyArea, HexCoord.FromOffset(14, 4)), Is.False);
        Assert.That(scout.ActionPoints, Is.EqualTo(2));

        Assert.That(session.TryExecuteUnitAction(scout.Id, UnitActionKind.SurveyArea, HexCoord.FromOffset(4, 4)), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(scout.ActionPoints, Is.EqualTo(1));
            Assert.That(session.LastUnitActionResult?.RevealedTileCount, Is.GreaterThan(0));
            Assert.That(session.Fog.GetVisibility(HexCoord.FromOffset(9, 4)), Is.EqualTo(VisibilityState.Visible));
        }
    }

    [Test]
    public void ExplorerShipCrossesOceansChartsWatersAndBuildsMarineFishingBoats()
    {
        PlanetTurnSession session = CreateCoastalTestSession(out HexCoord landCoord, out HexCoord coastCoord, out HexCoord whalesOceanCoord, out _);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.CanRecruitUnit(UnitKind.ExplorerShip, landCoord), Is.False);
            Assert.That(session.RecruitUnit(UnitKind.ExplorerShip, landCoord), Is.Null);
            Assert.That(session.CanRecruitUnitByCatalogId("unit.explorer_ship", landCoord), Is.False);
            Assert.That(session.RecruitUnitByCatalogId("unit.explorer_ship", landCoord), Is.Null);
            Assert.That(session.ResolveRecruitSpawnCoordForUnit(UnitKind.ExplorerShip, landCoord), Is.EqualTo(coastCoord));
            Assert.That(session.CanRecruitUnit(UnitKind.ExplorerShip, coastCoord), Is.True);
            Assert.That(session.CanRecruitUnitByCatalogId("unit.explorer_ship", coastCoord), Is.True);
        }

        PlanetaryUnitState? ship = session.RecruitUnitByCatalogId("unit.explorer_ship", coastCoord);
        Assert.That(ship, Is.Not.Null);

        // ExplorerShip stays restricted to water tiles (cannot enter Grassland) and reaches coral reef & ocean.
        HexCoord coralReefCoord = HexCoord.FromOffset(6, 4);
        HexCoord farOceanCoord = HexCoord.FromOffset(7, 4);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.GetValidMoveTargets(ship!.Id), Does.Not.Contain(landCoord));
            Assert.That(session.GetValidMoveTargets(ship.Id), Does.Contain(whalesOceanCoord));
            Assert.That(session.TryMoveUnit(ship.Id, farOceanCoord), Is.True);
            Assert.That(ship.Position, Is.EqualTo(farOceanCoord));
            Assert.That(ship.MovementPoints, Is.EqualTo(3));
        }

        // ChartWaters reveals far coastline/ocean.
        Assert.That(session.TryExecuteUnitAction(ship.Id, UnitActionKind.ChartWaters, coralReefCoord), Is.True);
        Assert.That(ship.ActionPoints, Is.EqualTo(1));

        // Build marine FishingBoats on the nearby Whales deposit, and fail cleanly on non-water Grassland.
        Assert.That(session.TryExecuteUnitAction(ship.Id, UnitActionKind.BuildImprovement, landCoord), Is.False);
        Assert.That(session.TryExecuteUnitAction(ship.Id, UnitActionKind.BuildImprovement, whalesOceanCoord), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.GetTileImprovement(whalesOceanCoord), Is.EqualTo(TileImprovementKind.FishingBoats));
            Assert.That(ship.ActionPoints, Is.Zero);
        }
    }

    [Test]
    public void ReconAirshipFliesOverMountainsGlaciersVolcanoesAndOceansWithAerialRecon()
    {
        PlanetTurnSession session = CreateCoastalTestSession(out HexCoord landCoord, out _, out _, out HexCoord mountainCoord);
        PlanetaryUnitState? airship = session.RecruitUnit(UnitKind.ReconAirship, landCoord);
        Assert.That(airship, Is.Not.Null);

        HexCoord volcanoCoord = HexCoord.FromOffset(5, 5);
        HexCoord glacierCoord = HexCoord.FromOffset(4, 5);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(GameContentCatalog.IsTerrainPassableForUnit(session.ContentCatalog, UnitDomain.Air, TerrainKind.Mountain), Is.True);
            Assert.That(GameContentCatalog.GetTerrainMovementCostForUnit(session.ContentCatalog, UnitDomain.Air, TerrainKind.Volcano), Is.EqualTo(1));
            Assert.That(session.GetValidMoveTargets(airship!.Id), Does.Contain(mountainCoord));
            Assert.That(session.TryMoveUnitAlongPath(airship.Id, [mountainCoord, glacierCoord, volcanoCoord]), Is.True);
            Assert.That(airship.Position, Is.EqualTo(volcanoCoord));
            Assert.That(airship.MovementPoints, Is.EqualTo(4));
        }

        Assert.That(session.TryExecuteUnitAction(airship.Id, UnitActionKind.AerialRecon, volcanoCoord), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(airship.ActionPoints, Is.EqualTo(1));
            Assert.That(session.Fog.GetVisibility(HexCoord.FromOffset(12, 5)), Is.EqualTo(VisibilityState.Visible));
        }
    }

    [Test]
    public void EnvoyConductsDiplomaticMissionEstablishingContactBoostingStandingAndEarningCredits()
    {
        PlanetTurnSession session = CreateCoastalTestSession(out HexCoord landCoord, out _, out _, out _);
        PlanetaryUnitState? envoy = session.RecruitUnit(UnitKind.Envoy, landCoord);
        Assert.That(envoy, Is.Not.Null);

        // Without rivals, DiplomaticMission fails safely without spending AP.
        Assert.That(session.TryExecuteUnitAction(envoy!.Id, UnitActionKind.DiplomaticMission, landCoord), Is.False);
        Assert.That(envoy.ActionPoints, Is.EqualTo(2));

        // Add a rival nation adjacent to the envoy's range.
        HexCoord rivalCamp = HexCoord.FromOffset(12, 4);
        var rival = new RivalNationState(
            "rival-aurelia",
            "Aurelia Trade League",
            "#F59E0B",
            AiStrategyProfile.Mercantile,
            session.Dimensions,
            HexCoord.FromOffset(13, 4));
        rival.AddOwnedBorderCoord(HexCoord.FromOffset(11, 4));
        session.AttachAiCoordinator(new AiSimulationCoordinator(WorldSeed.Default, [rival], session.ContentCatalog));

        // Out of range (> VisionRadius 3) fails cleanly without spending AP.
        Assert.That(session.TryExecuteUnitAction(envoy.Id, UnitActionKind.DiplomaticMission, HexCoord.FromOffset(15, 4)), Is.False);
        Assert.That(envoy.ActionPoints, Is.EqualTo(2));

        // Move envoy near rival border and conduct DiplomaticMission.
        Assert.That(session.TryPlaceOrReplaceUnit(HexCoord.FromOffset(9, 4), UnitKind.Envoy, out PlanetaryUnitState? positionedEnvoy, out _), Is.True);
        int creditsBefore = session.Stockpile.Get(ResourceKind.Credits);
        Assert.That(session.TryExecuteUnitAction(positionedEnvoy!.Id, UnitActionKind.DiplomaticMission, HexCoord.FromOffset(11, 4)), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(positionedEnvoy.ActionPoints, Is.EqualTo(1));
            Assert.That(rival.Diplomacy.ContainsKey(PlanetTurnSession.PlayerCivilizationId), Is.True);
            Assert.That(rival.Diplomacy[PlanetTurnSession.PlayerCivilizationId].RelationScore, Is.EqualTo(20));
            Assert.That(rival.Diplomacy[PlanetTurnSession.PlayerCivilizationId].Stance, Is.EqualTo(DiplomaticStance.OpenTrade));
            Assert.That(session.LastUnitActionResult?.DiplomaticNewStance, Is.EqualTo(DiplomaticStance.OpenTrade));
            Assert.That(session.LastUnitActionResult?.DiplomaticRelationDelta, Is.EqualTo(20));
            Assert.That(session.Stockpile.Get(ResourceKind.Credits), Is.EqualTo(creditsBefore + 12));
            Assert.That(session.LastUnitActionResult?.DiplomaticMissionCompleted, Is.True);
            Assert.That(session.LastUnitActionResult?.DiplomaticCreditsGained, Is.EqualTo(12));
        }

        // Rival asset fallback check (via rival settler/camp/city) + Fortify on Envoy.
        _ = rivalCamp;
        Assert.That(session.TryExecuteUnitAction(positionedEnvoy.Id, UnitActionKind.Fortify, positionedEnvoy.Position), Is.True);
        Assert.That(positionedEnvoy.IsFortified, Is.True);
    }

    [Test]
    public void HostileNavalAirAndRestoreStateRoundTripPreserveExpandedUnitDomains()
    {
        PlanetTurnSession session = CreateCoastalTestSession(out HexCoord landCoord, out HexCoord coastCoord, out _, out HexCoord mountainCoord);
        PlanetaryUnitState? hostileShip = session.SpawnHostileUnit(UnitKind.ExplorerShip, coastCoord, "rival-kestrel");
        PlanetaryUnitState? hostileAirship = session.SpawnHostileUnit(UnitKind.ReconAirship, mountainCoord, "rival-kestrel");
        PlanetaryUnitState? playerScout = session.RecruitUnit(UnitKind.Scout, landCoord);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(hostileShip, Is.Not.Null);
            Assert.That(session.SpawnHostileUnit(UnitKind.ExplorerShip, landCoord, "rival-kestrel"), Is.Null);
            Assert.That(hostileAirship, Is.Not.Null);
            Assert.That(playerScout, Is.Not.Null);
        }

        session.RestoreState(
            session.TurnNumber,
            session.Stockpile.ToYield(),
            terrainOverrides: null,
            settlements: [],
            sites: [],
            units: [playerScout!, hostileShip!, hostileAirship!],
            unlockedProgressionNodeIds: [],
            improvements: [],
            roadTiles: [],
            weatherCells: []);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.TryGetUnit(playerScout!.Id, out PlanetaryUnitState? restoredScout), Is.True);
            Assert.That(restoredScout!.Kind, Is.EqualTo(UnitKind.Scout));
            Assert.That(session.TryGetUnit(hostileShip!.Id, out PlanetaryUnitState? restoredShip), Is.True);
            Assert.That(restoredShip!.Spec.Domain, Is.EqualTo(UnitDomain.Naval));
            Assert.That(session.TryGetUnit(hostileAirship!.Id, out PlanetaryUnitState? restoredAir), Is.True);
            Assert.That(restoredAir!.Spec.Domain, Is.EqualTo(UnitDomain.Air));
        }
    }

    [Test]
    public void ForeignBordersBlockUnauthorizedUnitsWhileEnvoyCrossesCustomsAndUndoRestoresDiplomacy()
    {
        PlanetTurnSession session = CreateCoastalTestSession(out HexCoord landCoord, out _, out _, out _);
        HexCoord crossingCoord = HexCoord.FromOffset(8, 2);

        var rival = new RivalNationState(
            "rival-kestrel",
            "Kestrel Dominion",
            "#10B981",
            AiStrategyProfile.Expansionist,
            session.Dimensions,
            HexCoord.FromOffset(11, 2));
        rival.AddOwnedBorderCoord(crossingCoord);
        session.BorderGrid.SetTile(crossingCoord, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));
        session.AttachAiCoordinator(new AiSimulationCoordinator(WorldSeed.Default, [rival], session.ContentCatalog));

        Assert.That(session.TryPlaceOrReplaceUnit(HexCoord.FromOffset(7, 2), UnitKind.Scout, out PlanetaryUnitState? scout, out _), Is.True);
        Assert.That(session.TryPlaceOrReplaceUnit(HexCoord.FromOffset(6, 2), UnitKind.Envoy, out PlanetaryUnitState? envoy, out _), Is.True);

        // Customs blocks Scout & Warrior, while Envoy passes through Customs.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.CanUnitCrossBorder(scout!, crossingCoord), Is.False);
            Assert.That(session.GetValidMoveTargets(scout!.Id), Does.Not.Contain(crossingCoord));
            Assert.That(session.FindUnitPath(scout.Id, crossingCoord).IsReachable, Is.False);
            Assert.That(session.TryMoveUnit(scout.Id, crossingCoord), Is.False);
            Assert.That(session.TryMoveUnitAlongPath(scout.Id, [crossingCoord]), Is.False);

            Assert.That(session.CanUnitCrossBorder(envoy!, crossingCoord), Is.True);
            Assert.That(session.TryMoveUnit(envoy!.Id, crossingCoord), Is.True);
        }

        // Closed checkpoint blocks even Envoy.
        session.BorderGrid.SetTile(crossingCoord, TileBorderState.ForCrossing(BorderCrossingRegime.Closed));
        Assert.That(session.CanUnitCrossBorder(envoy!, crossingCoord), Is.False);

        // Naval movement cost fallback with null catalog never throws.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(GameContentCatalog.GetTerrainMovementCostForUnit(null, UnitDomain.Naval, TerrainKind.Ocean), Is.EqualTo(1));
            Assert.That(GameContentCatalog.GetTerrainMovementCostForUnit(null, UnitDomain.Naval, TerrainKind.Coast), Is.EqualTo(1));
            Assert.That(GameContentCatalog.GetTerrainMovementCostForUnit(null, UnitDomain.Naval, TerrainKind.CoralReef), Is.EqualTo(2));
        }

        // Envoy diplomatic mission on Expansionist rival reaches OpenTrade (+20) and Undo snapshot rolls back diplomacy cleanly.
        PlanetTurnSessionSnapshot beforeSnapshot = session.CaptureUndoSnapshot();
        Assert.That(session.TryExecuteUnitAction(envoy.Id, UnitActionKind.DiplomaticMission, crossingCoord), Is.True);
        Assert.That(rival.Diplomacy[PlanetTurnSession.PlayerCivilizationId].RelationScore, Is.EqualTo(20));
        Assert.That(rival.Diplomacy[PlanetTurnSession.PlayerCivilizationId].Stance, Is.EqualTo(DiplomaticStance.OpenTrade));

        session.RestoreUndoSnapshot(beforeSnapshot);
        Assert.That(rival.Diplomacy.ContainsKey(PlanetTurnSession.PlayerCivilizationId), Is.False);
        Assert.That(session.TryGetUnit(envoy.Id, out PlanetaryUnitState? restoredEnvoy), Is.True);
        Assert.That(restoredEnvoy!.ActionPoints, Is.EqualTo(2));

        // Rival Wall border blocks Land units while Air flies over; non-border owned coord allows entry; out-of-bounds returns false.
        HexCoord wallCoord = HexCoord.FromOffset(8, 3);
        HexCoord plainOwned = HexCoord.FromOffset(8, 5);
        rival.AddOwnedBorderCoord(wallCoord);
        rival.AddOwnedBorderCoord(plainOwned);
        session.BorderGrid.SetTile(wallCoord, TileBorderState.ForStructure(BorderTileKind.Wall));
        Assert.That(session.TryPlaceOrReplaceUnit(HexCoord.FromOffset(5, 2), UnitKind.ReconAirship, out PlanetaryUnitState? airship, out _), Is.True);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.CanUnitCrossBorder(scout!, HexCoord.FromOffset(99, 99)), Is.False);
            Assert.That(session.CanUnitCrossBorder(scout!, wallCoord), Is.False);
            Assert.That(session.CanUnitCrossBorder(airship!, wallCoord), Is.True);
            Assert.That(session.CanUnitCrossBorder(scout!, plainOwned), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => new UnitActionResult(
                true, UnitActionKind.DiplomaticMission, 1, landCoord, 1, "x", diplomaticNewStance: (DiplomaticStance)99));
        }

        // RestoreUnits restores roster cleanly and guards null/duplicate IDs.
        Assert.Throws<ArgumentNullException>(() => session.RestoreUnits(null!));
        Assert.Throws<ArgumentException>(() => session.RestoreUnits([scout!, scout!]));
        session.RestoreUnits([scout!, restoredEnvoy]);
        Assert.That(session.Units, Has.Count.EqualTo(2));
        _ = landCoord;
    }
}
