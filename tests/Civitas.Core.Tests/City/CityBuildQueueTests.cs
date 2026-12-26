using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.City;

[TestFixture]
internal sealed class CityBuildQueueTests
{
    [Test]
    public void NewLandmarksAndCityBuildQueueItemValidateAllBoundaryConditions()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CityLandmarkKind.Library.GetDisplayName(), Is.EqualTo("Library"));
            Assert.That(CityLandmarkKind.Workshop.GetDisplayName(), Is.EqualTo("Workshop"));
            Assert.That(CityLandmarkKind.CityWall.GetDisplayName(), Is.EqualTo("City Wall"));

            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.Library), Is.EqualTo(new ResourceYield(materials: 4, credits: 12)));
            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.Workshop), Is.EqualTo(new ResourceYield(materials: 5, credits: 8)));
            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.CityWall), Is.EqualTo(new ResourceYield(materials: 8, credits: 10)));

            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.Library), Is.EqualTo(new ResourceYield(credits: 3)));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.Workshop), Is.EqualTo(new ResourceYield(materials: 3)));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.CityWall), Is.EqualTo(new ResourceYield(materials: 1, credits: 1)));

            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.Granary), Is.EqualTo(2));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.Marketplace), Is.EqualTo(2));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.Workshop), Is.EqualTo(2));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.Library), Is.EqualTo(2));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.Barracks), Is.EqualTo(3));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.CityWall), Is.EqualTo(3));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.University), Is.EqualTo(4));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.PowerPlant), Is.EqualTo(4));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.Spaceport), Is.EqualTo(5));

            Assert.Throws<ArgumentOutOfRangeException>(() => CityMap.GetLandmarkBuildTurns((CityLandmarkKind)99));
            Assert.Throws<ArgumentException>(() => CityMap.GetLandmarkBuildTurns(CityLandmarkKind.None));
            Assert.Throws<ArgumentException>(() => CityMap.GetLandmarkBuildTurns(CityLandmarkKind.TownHall));
            Assert.Throws<ArgumentOutOfRangeException>(() => CityMap.GetLandmarkDefenseBonus((CityLandmarkKind)99));
            Assert.That(CityMap.GetLandmarkDefenseBonus(CityLandmarkKind.CityWall), Is.EqualTo(5));
            Assert.That(CityMap.GetLandmarkDefenseBonus(CityLandmarkKind.Barracks), Is.EqualTo(3));
            Assert.That(CityMap.GetLandmarkDefenseBonus(CityLandmarkKind.Granary), Is.Zero);

            Assert.Throws<ArgumentOutOfRangeException>(() => new CityBuildQueueItem((CityLandmarkKind)99, HexCoord.Origin, 2, 2, ResourceYield.Zero));
            Assert.Throws<ArgumentException>(() => new CityBuildQueueItem(CityLandmarkKind.None, HexCoord.Origin, 2, 2, ResourceYield.Zero));
            Assert.Throws<ArgumentException>(() => new CityBuildQueueItem(CityLandmarkKind.TownHall, HexCoord.Origin, 2, 2, ResourceYield.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CityBuildQueueItem(CityLandmarkKind.Granary, HexCoord.Origin, 0, 1, ResourceYield.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CityBuildQueueItem(CityLandmarkKind.Granary, HexCoord.Origin, 2, 0, ResourceYield.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CityBuildQueueItem(CityLandmarkKind.Granary, HexCoord.Origin, 2, 3, ResourceYield.Zero));

            var item = new CityBuildQueueItem(CityLandmarkKind.Barracks, HexCoord.FromOffset(2, 2), 3, 2, new ResourceYield(materials: 6, credits: 12));
            Assert.That(item.CompletedTurns, Is.EqualTo(1));
        }
    }

    [Test]
    public void BuildQueueEnqueueReorderCancelCompleteAndSnapshotsWorkDeterministically()
    {
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(5, 5));
        var rich = new ResourceStockpile(food: 20, materials: 100, energy: 40, credits: 200);
        var broke = new ResourceStockpile();

        HexCoord lotA = HexCoord.FromOffset(0, 0);
        HexCoord lotB = HexCoord.FromOffset(0, 1);
        HexCoord lotC = HexCoord.FromOffset(0, 2);
        HexCoord oob = HexCoord.FromOffset(-1, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => cityMap.TryEnqueueBuilding(lotA, CityLandmarkKind.Granary, null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => cityMap.TryEnqueueBuilding(lotA, (CityLandmarkKind)99, rich));
            Assert.Throws<ArgumentOutOfRangeException>(() => cityMap.IsLandmarkQueued((CityLandmarkKind)99));
            Assert.Throws<ArgumentNullException>(() => cityMap.TryCancelQueuedBuilding(0, null!));

            Assert.That(cityMap.IsLandmarkQueued(CityLandmarkKind.None), Is.False);
            Assert.That(cityMap.IsLandmarkQueued(CityLandmarkKind.Granary), Is.False);
            Assert.That(cityMap.TryGetQueuedItemAt(oob, out _), Is.False);

            Assert.That(cityMap.TryEnqueueBuilding(lotA, CityLandmarkKind.None, rich), Is.False);
            Assert.That(cityMap.TryEnqueueBuilding(lotA, CityLandmarkKind.TownHall, rich), Is.False);
            Assert.That(cityMap.TryEnqueueBuilding(oob, CityLandmarkKind.Granary, rich), Is.False);
            Assert.That(cityMap.TryEnqueueBuilding(cityMap.TownHallCoord, CityLandmarkKind.Granary, rich), Is.False);
            Assert.That(cityMap.TryEnqueueBuilding(lotA, CityLandmarkKind.Granary, broke), Is.False);
            Assert.That(cityMap.BuildQueue, Is.Empty);

            // Enqueue Granary (2 turns) at lotA and Workshop (2 turns) at lotB.
            int matBefore = rich.Get(ResourceKind.Materials);
            int crBefore = rich.Get(ResourceKind.Credits);
            Assert.That(cityMap.TryEnqueueBuilding(lotA, CityLandmarkKind.Granary, rich), Is.True);
            Assert.That(rich.Get(ResourceKind.Materials), Is.EqualTo(matBefore - 4));
            Assert.That(rich.Get(ResourceKind.Credits), Is.EqualTo(crBefore - 8));

            Assert.That(cityMap.IsLandmarkQueued(CityLandmarkKind.Granary), Is.True);
            Assert.That(cityMap.HasQueuedItemAt(lotA), Is.True);
            Assert.That(cityMap.TryGetQueuedItemAt(lotA, out CityBuildQueueItem? queuedA), Is.True);
            Assert.That(queuedA!.Landmark, Is.EqualTo(CityLandmarkKind.Granary));

            // Guard against double-queueing, building over queued hex, or direct-building queued landmark.
            Assert.That(cityMap.TryEnqueueBuilding(lotB, CityLandmarkKind.Granary, rich), Is.False);
            Assert.That(cityMap.TryEnqueueBuilding(lotA, CityLandmarkKind.Workshop, rich), Is.False);
            Assert.That(cityMap.TryBuildRoad(lotA, rich), Is.False);
            Assert.That(cityMap.TryAssignZone(lotA, CityZoneKind.Residential, rich), Is.False);
            Assert.That(cityMap.TryBuildLandmark(lotA, CityLandmarkKind.Workshop, rich), Is.False);
            Assert.That(cityMap.TryBuildLandmark(lotB, CityLandmarkKind.Granary, rich), Is.False);

            Assert.That(cityMap.TryEnqueueBuilding(lotB, CityLandmarkKind.Workshop, rich), Is.True);
            Assert.That(cityMap.TryEnqueueBuilding(lotC, CityLandmarkKind.CityWall, rich), Is.True);
            Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(3));

            // Reordering moves Workshop to index 0; invalid moves are rejected.
            Assert.That(cityMap.TryMoveQueuedBuilding(-1, 0), Is.False);
            Assert.That(cityMap.TryMoveQueuedBuilding(0, 3), Is.False);
            Assert.That(cityMap.TryMoveQueuedBuilding(1, 1), Is.False);
            Assert.That(cityMap.TryMoveQueuedBuilding(1, 0), Is.True);
            Assert.That(cityMap.BuildQueue[0].Landmark, Is.EqualTo(CityLandmarkKind.Workshop));

            // Cancel CityWall (index 2) refunds paid resources cleanly.
            int matBeforeCancel = rich.Get(ResourceKind.Materials);
            int crBeforeCancel = rich.Get(ResourceKind.Credits);
            Assert.That(cityMap.TryCancelQueuedBuilding(-1, rich), Is.False);
            Assert.That(cityMap.TryCancelQueuedBuilding(5, rich), Is.False);
            Assert.That(cityMap.TryCancelQueuedBuilding(2, rich), Is.True);
            Assert.That(rich.Get(ResourceKind.Materials), Is.EqualTo(matBeforeCancel + 8));
            Assert.That(rich.Get(ResourceKind.Credits), Is.EqualTo(crBeforeCancel + 10));
            Assert.That(cityMap.HasQueuedItemAt(lotC), Is.False);
            Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(2));

            // Capture snapshot mid-queue, advance turn 1 -> 0 remaining, verify Snapshot restore brings queue back.
            CityMapSnapshot snap = cityMap.CaptureSnapshot();
            Assert.That(cityMap.AdvanceTurnAndCollectCompleted(), Is.Null);
            Assert.That(cityMap.BuildQueue[0].RemainingTurns, Is.EqualTo(1));
            Assert.That(cityMap.BuildQueue[1].RemainingTurns, Is.EqualTo(2));

            // Turn 2 completes Workshop!
            CityBuildQueueItem? completedWorkshop = cityMap.AdvanceTurnAndCollectCompleted();
            Assert.That(completedWorkshop, Is.Not.Null);
            Assert.That(completedWorkshop!.Landmark, Is.EqualTo(CityLandmarkKind.Workshop));
            Assert.That(cityMap.HasLandmark(CityLandmarkKind.Workshop), Is.True);
            Assert.That(cityMap.GetTile(lotB).Landmark, Is.EqualTo(CityLandmarkKind.Workshop));
            Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(1));

            // Restore snapshot resets queue & removes completed landmark.
            cityMap.RestoreSnapshot(snap);
            Assert.That(cityMap.HasLandmark(CityLandmarkKind.Workshop), Is.False);
            Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(2));
            Assert.That(cityMap.BuildQueue[0].RemainingTurns, Is.EqualTo(2));
        }
    }

    [Test]
    public void SessionQueueAndEndTurnEmitDomainEventsAndRollUpNewLandmarkYieldsAndDefense()
    {
        var dims = new HexMapDimensions(12, 10, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        var session = new PlanetTurnSession(
            dims,
            terrain,
            new BorderGrid(dims),
            HexCoord.FromOffset(5, 5),
            SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 120, energy: 40, credits: 250),
            progressionGraph: null,
            worldSeed: WorldSeed.Default);

        HexCoord settlement = session.Settler.Position;
        Assert.That(session.TrySettle(), Is.True);
        CityMap cityMap = session.GetOrCreateCityMap(settlement);

        // Find connected open lots for Industrial + Commercial zones.
        var openConnected = new List<HexCoord>();
        foreach (CityTileState tile in cityMap.Tiles)
        {
            if (tile.IsEmpty && cityMap.IsConnectedToTownHall(tile.Coord))
            {
                openConnected.Add(tile.Coord);
            }
        }

        Assert.That(cityMap.TryAssignZone(openConnected[0], CityZoneKind.Industrial, session.Stockpile), Is.True);
        Assert.That(cityMap.TryAssignZone(openConnected[1], CityZoneKind.Commercial, session.Stockpile), Is.True);

        Assert.That(session.TryEnqueueCityBuilding(settlement, HexCoord.FromOffset(0, 0), CityLandmarkKind.Workshop), Is.True);
        Assert.That(session.TryEnqueueCityBuilding(settlement, HexCoord.FromOffset(0, 1), CityLandmarkKind.Library), Is.True);
        Assert.That(session.TryEnqueueCityBuilding(settlement, HexCoord.FromOffset(0, 2), CityLandmarkKind.CityWall), Is.True);

        // Reorder & cancel via session methods.
        Assert.That(session.TryMoveQueuedCityBuilding(settlement, 2, 1), Is.True);
        Assert.That(cityMap.BuildQueue[1].Landmark, Is.EqualTo(CityLandmarkKind.CityWall));
        Assert.That(session.TryCancelQueuedCityBuilding(settlement, 1), Is.True);
        Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(2));

        // Re-enqueue CityWall at (0, 2)
        Assert.That(session.TryEnqueueCityBuilding(settlement, HexCoord.FromOffset(0, 2), CityLandmarkKind.CityWall), Is.True);

        IReadOnlyList<IDomainEvent> queuedEvents = session.Events.Drain();
        List<CityBuildingQueuedEvent> queuedCityEvents = queuedEvents.OfType<CityBuildingQueuedEvent>().ToList();
        Assert.That(queuedCityEvents, Has.Count.EqualTo(4));
        Assert.That(queuedCityEvents[0].PlanetCoord, Is.EqualTo(settlement));
        Assert.That(queuedCityEvents[0].CityTileCoord, Is.EqualTo(HexCoord.FromOffset(0, 0)));
        Assert.That(queuedCityEvents[0].LandmarkKind, Is.EqualTo(CityLandmarkKind.Workshop));
        Assert.That(queuedCityEvents[0].BuildTurns, Is.EqualTo(2));
        Assert.That(queuedCityEvents[0].PlanetName, Is.EqualTo(session.PlanetName));
        Assert.That(queuedCityEvents[0].EventType, Is.EqualTo(CityBuildingQueuedEvent.TypeName));
        Assert.That(queuedCityEvents[0].LocalizationKey, Is.EqualTo(CityBuildingQueuedEvent.DefaultLocalizationKey));

        // 2 turns finish Workshop; 2 more turns finish Library; 3 more turns finish CityWall.
        session.EndTurn();
        session.EndTurn();
        IReadOnlyList<IDomainEvent> turn2Events = session.Events.Drain();
        CityBuildingCompletedEvent? workshopDone = turn2Events.OfType<CityBuildingCompletedEvent>().FirstOrDefault();
        Assert.That(workshopDone, Is.Not.Null);
        Assert.That(workshopDone!.PlanetCoord, Is.EqualTo(settlement));
        Assert.That(workshopDone.CityTileCoord, Is.EqualTo(HexCoord.FromOffset(0, 0)));
        Assert.That(workshopDone.LandmarkKind, Is.EqualTo(CityLandmarkKind.Workshop));
        Assert.That(workshopDone.PlanetName, Is.EqualTo(session.PlanetName));
        Assert.That(workshopDone.EventType, Is.EqualTo(CityBuildingCompletedEvent.TypeName));
        Assert.That(workshopDone.LocalizationKey, Is.EqualTo(CityBuildingCompletedEvent.DefaultLocalizationKey));

        session.EndTurn();
        session.EndTurn();
        session.EndTurn();
        session.EndTurn();
        session.EndTurn();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.HasLandmark(CityLandmarkKind.Workshop), Is.True);
            Assert.That(cityMap.HasLandmark(CityLandmarkKind.Library), Is.True);
            Assert.That(cityMap.HasLandmark(CityLandmarkKind.CityWall), Is.True);
            Assert.That(cityMap.CalculateDefenseBonus(session.ContentCatalog), Is.EqualTo(5));

            // Industrial L1 (+1 +1 Workshop = 2M) + Commercial L1 (+1 +1 Library = 2C)
            // + Workshop (+3M) + Library (+3C) + CityWall (+1M, +1C) = 6M, 6C
            ResourceYield cityYield = cityMap.CalculateTurnYield(session.ContentCatalog);
            Assert.That(cityYield, Is.EqualTo(new ResourceYield(materials: 6, credits: 6)));
        }

        // Session wrapper failure paths on unsettled coordinate
        HexCoord unsettled = HexCoord.FromOffset(1, 1);
        Assert.Throws<ArgumentException>(() => session.TryEnqueueCityBuilding(unsettled, HexCoord.FromOffset(0, 0), CityLandmarkKind.Granary));
        Assert.Throws<ArgumentException>(() => session.TryCancelQueuedCityBuilding(unsettled, 0));
        Assert.Throws<ArgumentException>(() => session.TryMoveQueuedCityBuilding(unsettled, 0, 1));

        // Enqueue and complete Granary + Spaceport to verify completion side-effects
        Assert.That(session.TryEnqueueCityBuilding(settlement, HexCoord.FromOffset(0, 3), CityLandmarkKind.Granary), Is.True);
        Assert.That(session.TryEnqueueCityBuilding(settlement, HexCoord.FromOffset(0, 4), CityLandmarkKind.Spaceport), Is.True);
        for (int t = 0; t < 7; t++)
        {
            session.EndTurn();
        }

        Assert.That(cityMap.HasLandmark(CityLandmarkKind.Granary), Is.True);
        Assert.That(cityMap.HasLandmark(CityLandmarkKind.Spaceport), Is.True);
        Assert.That(cityMap.HasSpaceport, Is.True);
    }

    [Test]
    public void CatalogDefaultsValidationAndPersistedStateRestoreRejectInvalidInputs()
    {
        GameContentCatalog catalog = GameContentCatalog.Default;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(catalog.CityBuildings, Has.Count.EqualTo(9));
            Assert.That(catalog.TryGetCityBuilding("city.library", out CityBuildingDefinition? lib), Is.True);
            Assert.That(lib!.BuildTurns, Is.EqualTo(2));
            Assert.That(catalog.TryGetCityBuilding("   ", out _), Is.False);
            Assert.That(catalog.TryGetCityBuildingByLandmark(CityLandmarkKind.CityWall, out CityBuildingDefinition? wall), Is.True);
            Assert.That(wall!.DefenseBonus, Is.EqualTo(5));

            var scoped = GameContentCatalog.ScopeToPlanet(catalog, "planet.earth_like");
            Assert.That(scoped.CityBuildings, Has.Count.EqualTo(9));
            Assert.That(scoped.TryGetCityBuilding("city.workshop", out _), Is.True);
            Assert.That(scoped.TryGetCityBuildingByLandmark(CityLandmarkKind.Workshop, out _), Is.True);

            // Catalog overrides take precedence in CityMap helpers.
            var customBuildings = new List<CityBuildingDefinition>(catalog.CityBuildings);
            int granaryIdx = customBuildings.FindIndex(static b => b.LandmarkKind == CityLandmarkKind.Granary);
            customBuildings[granaryIdx] = new CityBuildingDefinition(
                "city.granary",
                CityLandmarkKind.Granary,
                "enum.city_landmark.Granary",
                new ResourceYield(materials: 9, credits: 15),
                buildTurns: 6,
                new ResourceYield(food: 7),
                populationBonus: 150,
                defenseBonus: 2);
            var customCatalog = new GameContentCatalog(
                catalog.Biomes,
                catalog.Units,
                catalog.Sites,
                catalog.Techs,
                catalog.PlanetArchetypes,
                customBuildings);
            Assert.That(CityMap.GetLandmarkCost(CityLandmarkKind.Granary, customCatalog), Is.EqualTo(new ResourceYield(materials: 9, credits: 15)));
            Assert.That(CityMap.GetLandmarkBuildTurns(CityLandmarkKind.Granary, customCatalog), Is.EqualTo(6));
            Assert.That(CityMap.GetLandmarkBonusYield(CityLandmarkKind.Granary, customCatalog), Is.EqualTo(new ResourceYield(food: 7)));
            Assert.That(CityMap.GetLandmarkDefenseBonus(CityLandmarkKind.Granary, customCatalog), Is.EqualTo(2));
        }

        // Validator failure cases
        IReadOnlyList<string> nullCollectionErrors = GameContentCatalogValidator.Validate(
            new InvalidBuildingsCatalogView(catalog, null!));
        Assert.That(nullCollectionErrors, Has.Some.Contains("CityBuildings collection must not be null"));

        IReadOnlyList<string> badEntryErrors = GameContentCatalogValidator.Validate(
            new InvalidBuildingsCatalogView(catalog,
            [
                null!,
                new CityBuildingDefinition("b1", CityLandmarkKind.None, "k", ResourceYield.Zero, 1, ResourceYield.Zero),
                new CityBuildingDefinition("b1", CityLandmarkKind.TownHall, "", ResourceYield.Zero, 0, ResourceYield.Zero, -1, -2, " ", [""]),
                new CityBuildingDefinition("b2", CityLandmarkKind.Granary, "k2", ResourceYield.Zero, 1, ResourceYield.Zero, unlockTechId: "tech.missing"),
                new CityBuildingDefinition("b3", CityLandmarkKind.Granary, "k3", ResourceYield.Zero, 1, ResourceYield.Zero),
            ]));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(badEntryErrors, Has.Some.Contains("must not be null"));
            Assert.That(badEntryErrors, Has.Some.Contains("invalid LandmarkKind"));
            Assert.That(badEntryErrors, Has.Some.Contains("Duplicate CityBuilding Id 'b1'"));
            Assert.That(badEntryErrors, Has.Some.Contains("BuildTurns >= 1"));
            Assert.That(badEntryErrors, Has.Some.Contains("negative PopulationBonus"));
            Assert.That(badEntryErrors, Has.Some.Contains("negative DefenseBonus"));
            Assert.That(badEntryErrors, Has.Some.Contains("UnlockTechId must be null"));
            Assert.That(badEntryErrors, Has.Some.Contains("unknown UnlockTechId 'tech.missing'"));
            Assert.That(badEntryErrors, Has.Some.Contains("Duplicate LandmarkKind 'Granary'"));
            Assert.That(badEntryErrors, Has.Some.Contains("empty or whitespace tag"));
        }

        // RestorePersistedState validation
        var cityMap = new CityMap(WorldSeed.Default, HexCoord.FromOffset(2, 2));
        HexCoord lotA = HexCoord.FromOffset(0, 0);
        Assert.Throws<ArgumentNullException>(() => cityMap.RestorePersistedState(null!, 100, false, []));
        Assert.Throws<ArgumentNullException>(() => cityMap.RestorePersistedState([], 100, false, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => cityMap.RestorePersistedState([], -1, false, []));
        Assert.Throws<ArgumentException>(() => cityMap.RestorePersistedState(
            [new CityTileState(lotA, landmark: CityLandmarkKind.Granary), new CityTileState(HexCoord.FromOffset(0, 1), landmark: CityLandmarkKind.Granary)],
            100, false, []));
        Assert.Throws<ArgumentException>(() => cityMap.RestorePersistedState(
            [new CityTileState(lotA, hasRoad: true)],
            100, false,
            [new CityBuildQueueItem(CityLandmarkKind.Granary, lotA, 2, 2, ResourceYield.Zero)]));
        Assert.Throws<ArgumentException>(() => cityMap.RestorePersistedState(
            [new CityTileState(lotA, landmark: CityLandmarkKind.Granary)],
            100, false,
            [new CityBuildQueueItem(CityLandmarkKind.Granary, HexCoord.FromOffset(0, 1), 2, 2, ResourceYield.Zero)]));
        Assert.Throws<ArgumentException>(() => cityMap.RestorePersistedState(
            [],
            100, false,
            [
                new CityBuildQueueItem(CityLandmarkKind.Granary, lotA, 2, 2, ResourceYield.Zero),
                new CityBuildQueueItem(CityLandmarkKind.Library, lotA, 2, 2, ResourceYield.Zero),
            ]));

        // Valid RestorePersistedState preserves tiles, TownHall fallback, population floor, spaceport, and build queue.
        HexCoord lotB = HexCoord.FromOffset(0, 1);
        cityMap.RestorePersistedState(
            [new CityTileState(lotA, landmark: CityLandmarkKind.Library)],
            population: 350,
            hasSpaceport: true,
            buildQueue: [new CityBuildQueueItem(CityLandmarkKind.CityWall, lotB, 3, 2, new ResourceYield(materials: 8, credits: 10))]);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.GetTile(cityMap.TownHallCoord).Landmark, Is.EqualTo(CityLandmarkKind.TownHall));
            Assert.That(cityMap.GetTile(lotA).Landmark, Is.EqualTo(CityLandmarkKind.Library));
            Assert.That(cityMap.Population, Is.EqualTo(350));
            Assert.That(cityMap.HasSpaceport, Is.True);
            Assert.That(cityMap.BuildQueue, Has.Count.EqualTo(1));
            Assert.That(cityMap.BuildQueue[0].Landmark, Is.EqualTo(CityLandmarkKind.CityWall));
            Assert.That(cityMap.BuildQueue[0].RemainingTurns, Is.EqualTo(2));
        }

        // Duplicate tile coordinates and off-center TownHall must be rejected.
        Assert.Throws<ArgumentException>(() => cityMap.RestorePersistedState(
            [
                new CityTileState(lotA, hasRoad: true),
                new CityTileState(lotA, zone: CityZoneKind.Residential),
            ],
            100, false, []));
        Assert.Throws<ArgumentException>(() => cityMap.RestorePersistedState(
            [new CityTileState(lotA, landmark: CityLandmarkKind.TownHall)],
            100, false, []));

        // Restoring with TownHall explicitly present and population below computed resets to computed floor.
        HexCoord connectedNeighbor = default;
        foreach (CityTileState tile in cityMap.Tiles)
        {
            if (tile.IsEmpty && cityMap.IsConnectedToTownHall(tile.Coord))
            {
                connectedNeighbor = tile.Coord;
                break;
            }
        }
        cityMap.RestorePersistedState(
            [
                new CityTileState(cityMap.TownHallCoord, hasRoad: true, landmark: CityLandmarkKind.TownHall),
                new CityTileState(connectedNeighbor, hasRoad: false, zone: CityZoneKind.Residential, developmentLevel: 1),
            ],
            population: 0,
            hasSpaceport: false,
            buildQueue: []);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cityMap.HasSpaceport, Is.False);
            Assert.That(cityMap.Population, Is.EqualTo(250));
            Assert.That(cityMap.BuildQueue, Is.Empty);
        }

        // CityMapSnapshot collections are frozen against caller mutation.
        CityMapSnapshot snap = cityMap.CaptureSnapshot();
        Assert.Throws<NotSupportedException>(() => ((IList<CityTileState>)snap.Tiles)[0] = new CityTileState(HexCoord.Origin));
    }

    [Test]
    public void CatalogOverridesOverflowClampingTechGateDeterministicOrderAndCityCombatDefenseWork()
    {
        GameContentCatalog baseCat = GameContentCatalog.Default;
        var buildings = new List<CityBuildingDefinition>(baseCat.CityBuildings);
        int workshopIdx = buildings.FindIndex(static b => b.LandmarkKind == CityLandmarkKind.Workshop);
        buildings[workshopIdx] = new CityBuildingDefinition(
            "city.workshop",
            CityLandmarkKind.Workshop,
            "enum.city_landmark.Workshop",
            new ResourceYield(materials: 1),
            buildTurns: 1,
            new ResourceYield(materials: 1_500_000_000, energy: 4, credits: 1),
            populationBonus: 500,
            defenseBonus: 1_500_000_000,
            unlockTechId: "tech_agriculture");

        int wallIdx = buildings.FindIndex(static b => b.LandmarkKind == CityLandmarkKind.CityWall);
        buildings[wallIdx] = new CityBuildingDefinition(
            "city.city_wall",
            CityLandmarkKind.CityWall,
            "enum.city_landmark.CityWall",
            new ResourceYield(materials: 1),
            buildTurns: 1,
            new ResourceYield(materials: 1_500_000_000),
            populationBonus: 0,
            defenseBonus: 1_500_000_000);

        var extremeCatalog = new GameContentCatalog(
            baseCat.Biomes, baseCat.Units, baseCat.Sites, baseCat.Techs, baseCat.PlanetArchetypes, buildings);

        var dims = new HexMapDimensions(14, 12, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        var session = new PlanetTurnSession(
            dims, terrain, new BorderGrid(dims),
            HexCoord.FromOffset(3, 3), SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 20, credits: 500),
            progressionGraph: null,
            worldSeed: WorldSeed.Default,
            contentCatalog: extremeCatalog);

        HexCoord cityA = HexCoord.FromOffset(3, 3);
        HexCoord cityB = HexCoord.FromOffset(8, 6);
        Assert.That(session.TrySettle(), Is.True);
        PlanetaryUnitState? settlerB = session.RecruitUnit(UnitKind.Settler, cityB);
        Assert.That(settlerB, Is.Not.Null);
        Assert.That(session.TryExecuteUnitAction(settlerB!.Id, UnitActionKind.FoundSettlement), Is.True);

        // Tech-gated Workshop is rejected until unlockTechId is unlocked.
        Assert.That(session.TryEnqueueCityBuilding(cityA, HexCoord.FromOffset(0, 0), CityLandmarkKind.Workshop), Is.False);
        Assert.That(session.TryUnlockProgressionNode("tech_fire"), Is.True);
        Assert.That(session.TryUnlockProgressionNode("tech_agriculture"), Is.True);
        Assert.That(session.TryEnqueueCityBuilding(cityA, HexCoord.FromOffset(0, 0), CityLandmarkKind.Workshop), Is.True);
        Assert.That(session.TryEnqueueCityBuilding(cityA, HexCoord.FromOffset(0, 1), CityLandmarkKind.CityWall), Is.True);

        // Stale identity cancel/move rejected cleanly.
        Assert.That(session.TryCancelQueuedCityBuilding(cityA, 0, CityLandmarkKind.CityWall, HexCoord.FromOffset(0, 1)), Is.False);
        Assert.That(session.TryMoveQueuedCityBuilding(cityA, 0, 1, CityLandmarkKind.CityWall, HexCoord.FromOffset(0, 1)), Is.False);

        // Run 2 turns so Workshop (1t, cityA) completes first, then CityWall (1t, cityA) completes on turn 2.
        session.EndTurn();
        session.EndTurn();
        CityMap mapA = session.GetOrCreateCityMap(cityA);
        Assert.That(mapA.HasLandmark(CityLandmarkKind.Workshop), Is.True);
        Assert.That(mapA.HasLandmark(CityLandmarkKind.CityWall), Is.True);

        // Overflow clamping: 1.5B + 1.5B clamps cleanly to int.MaxValue without throwing OverflowException.
        ResourceYield clampedYield = mapA.CalculateTurnYield(extremeCatalog);
        int clampedDefense = mapA.CalculateDefenseBonus(extremeCatalog);
        Assert.That(clampedYield.Materials, Is.EqualTo(int.MaxValue));
        Assert.That(clampedDefense, Is.EqualTo(int.MaxValue));
        Assert.That(mapA.Population, Is.GreaterThanOrEqualTo(CityMap.BasePopulation + 500));

        // Verify deterministic canonical completion order when two cities complete on the same turn.
        var sessionOrder = new PlanetTurnSession(
            dims, terrain, new BorderGrid(dims),
            HexCoord.FromOffset(9, 8), SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 20, credits: 500));
        HexCoord higherCoord = HexCoord.FromOffset(9, 8);
        HexCoord lowerCoord = HexCoord.FromOffset(2, 2);
        Assert.That(sessionOrder.TrySettle(), Is.True);
        PlanetaryUnitState? lowerSettler = sessionOrder.RecruitUnit(UnitKind.Settler, lowerCoord);
        Assert.That(lowerSettler, Is.Not.Null);
        Assert.That(sessionOrder.TryExecuteUnitAction(lowerSettler!.Id, UnitActionKind.FoundSettlement), Is.True);
        _ = sessionOrder.GetOrCreateCityMap(higherCoord);
        _ = sessionOrder.GetOrCreateCityMap(lowerCoord);
        Assert.That(sessionOrder.TryEnqueueCityBuilding(higherCoord, HexCoord.FromOffset(0, 0), CityLandmarkKind.Granary), Is.True);
        Assert.That(sessionOrder.TryEnqueueCityBuilding(lowerCoord, HexCoord.FromOffset(0, 0), CityLandmarkKind.Library), Is.True);
        sessionOrder.Events.Drain();
        sessionOrder.EndTurn();
        sessionOrder.EndTurn();
        List<CityBuildingCompletedEvent> completedEvents = sessionOrder.Events.Drain().OfType<CityBuildingCompletedEvent>().ToList();
        Assert.That(completedEvents, Has.Count.EqualTo(2));
        Assert.That(completedEvents[0].PlanetCoord, Is.EqualTo(lowerCoord));
        Assert.That(completedEvents[1].PlanetCoord, Is.EqualTo(higherCoord));

        // Garrison defense bonus reduces combat damage taken by a unit defending on a fortified city tile.
        var combatSessionA = new PlanetTurnSession(
            dims, terrain, new BorderGrid(dims),
            HexCoord.FromOffset(5, 5), SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 20, credits: 500));
        HexCoord fortCity = HexCoord.FromOffset(5, 5);
        Assert.That(combatSessionA.TrySettle(), Is.True);
        PlanetaryUnitState? defenderA = combatSessionA.RecruitUnit(UnitKind.Warrior, fortCity);
        PlanetaryUnitState? attackerA = combatSessionA.SpawnHostileUnit(UnitKind.Warrior, HexCoord.FromOffset(5, 6), "civ.rival");
        Assert.That(defenderA, Is.Not.Null);
        Assert.That(attackerA, Is.Not.Null);
        int hpBeforeUnwalled = defenderA!.Health;
        Assert.That(combatSessionA.TryExecuteUnitAction(attackerA!.Id, UnitActionKind.Attack, fortCity), Is.True);
        int unwalledDamage = hpBeforeUnwalled - defenderA.Health;

        var combatSessionB = new PlanetTurnSession(
            dims, terrain, new BorderGrid(dims),
            HexCoord.FromOffset(5, 5), SettlerUnit.DefaultMaxMovementPoints,
            resourceDeposits: null,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 20, credits: 500));
        Assert.That(combatSessionB.TrySettle(), Is.True);
        CityMap walledCity = combatSessionB.GetOrCreateCityMap(fortCity);
        Assert.That(walledCity.TryBuildLandmark(HexCoord.FromOffset(0, 0), CityLandmarkKind.CityWall, combatSessionB.Stockpile), Is.True);
        Assert.That(walledCity.TryBuildLandmark(HexCoord.FromOffset(0, 1), CityLandmarkKind.Barracks, combatSessionB.Stockpile), Is.True);
        PlanetaryUnitState? defenderB = combatSessionB.RecruitUnit(UnitKind.Warrior, fortCity);
        PlanetaryUnitState? attackerB = combatSessionB.SpawnHostileUnit(UnitKind.Warrior, HexCoord.FromOffset(5, 6), "civ.rival");
        int hpBeforeWalled = defenderB!.Health;
        Assert.That(combatSessionB.TryExecuteUnitAction(attackerB!.Id, UnitActionKind.Attack, fortCity), Is.True);
        int walledDamage = hpBeforeWalled - defenderB.Health;

        Assert.That(walledDamage, Is.LessThan(unwalledDamage));
    }

    [Test]
    public void SnapshotStructuralEqualsAndQueueGuardBranchesCoverAllEdges()
    {
        var mapA = new CityMap(WorldSeed.Default, HexCoord.FromOffset(2, 2));
        var mapDifferentSeed = new CityMap(new WorldSeed(99999UL), HexCoord.FromOffset(2, 2));
        var mapDifferentCoord = new CityMap(WorldSeed.Default, HexCoord.FromOffset(3, 2));
        var stock = new ResourceStockpile(food: 50, materials: 100, energy: 40, credits: 200);

        CityMapSnapshot snapBase = mapA.CaptureSnapshot();
        CityMapSnapshot snapCopy = mapA.CaptureSnapshot();
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => snapBase.StructuralEquals(null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => CityMap.GetLandmarkPopulationBonus((CityLandmarkKind)99));
            Assert.That(CityMap.GetLandmarkPopulationBonus(CityLandmarkKind.Granary), Is.EqualTo(100));
            Assert.That(CityMap.GetLandmarkPopulationBonus(CityLandmarkKind.Workshop), Is.Zero);
            Assert.That(snapBase.StructuralEquals(snapCopy), Is.True);
            Assert.That(snapBase.StructuralEquals(mapDifferentCoord.CaptureSnapshot()), Is.False);
            Assert.That(snapBase.StructuralEquals(mapDifferentSeed.CaptureSnapshot()), Is.False);
        }

        HexCoord lotA = HexCoord.FromOffset(0, 0);
        HexCoord lotB = HexCoord.FromOffset(0, 1);
        Assert.That(mapA.TryEnqueueBuilding(lotA, CityLandmarkKind.Library, stock), Is.True);
        CityMapSnapshot snapWithQueue = mapA.CaptureSnapshot();
        Assert.That(snapBase.StructuralEquals(snapWithQueue), Is.False);

        // Same queue count, different queue item
        mapA.TryCancelQueuedBuilding(0, stock);
        mapA.TryEnqueueBuilding(lotA, CityLandmarkKind.Workshop, stock);
        Assert.That(snapWithQueue.StructuralEquals(mapA.CaptureSnapshot()), Is.False);

        // Tile diff (Spaceport changes both HasSpaceport and Tile)
        var mapWithSpaceport = new CityMap(WorldSeed.Default, HexCoord.FromOffset(2, 2));
        Assert.That(mapWithSpaceport.TryBuildLandmark(lotA, CityLandmarkKind.Spaceport, stock), Is.True);
        Assert.That(snapBase.StructuralEquals(mapWithSpaceport.CaptureSnapshot()), Is.False);

        var mapWithRoad = new CityMap(WorldSeed.Default, HexCoord.FromOffset(2, 2));
        Assert.That(mapWithRoad.TryBuildRoad(lotB, stock), Is.True);
        Assert.That(snapBase.StructuralEquals(mapWithRoad.CaptureSnapshot()), Is.False);

        // Population-only diff (restore same tiles with higher population floor)
        var mapPopFloor = new CityMap(WorldSeed.Default, HexCoord.FromOffset(2, 2));
        mapPopFloor.RestorePersistedState([], population: 500, hasSpaceport: false, buildQueue: []);
        Assert.That(snapBase.StructuralEquals(mapPopFloor.CaptureSnapshot()), Is.False);

        // Session guarded cancel/move boundary checks + matching targetCoord/landmark
        var dims = new HexMapDimensions(12, 10, wrapsEastWest: true);
        var terrain = new TerrainKind[dims.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        var session = new PlanetTurnSession(
            dims, terrain, new BorderGrid(dims),
            HexCoord.FromOffset(4, 4), SettlerUnit.DefaultMaxMovementPoints,
            initialStockpile: new ResourceStockpile(food: 50, materials: 100, energy: 40, credits: 200));
        HexCoord cityCoord = HexCoord.FromOffset(4, 4);
        Assert.That(session.TrySettle(), Is.True);
        Assert.That(session.TryEnqueueCityBuilding(cityCoord, lotA, CityLandmarkKind.Library), Is.True);
        Assert.That(session.TryEnqueueCityBuilding(cityCoord, lotB, CityLandmarkKind.Workshop), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(session.TryCancelQueuedCityBuilding(cityCoord, -1, CityLandmarkKind.Library, lotA), Is.False);
            Assert.That(session.TryCancelQueuedCityBuilding(cityCoord, 5, CityLandmarkKind.Library, lotA), Is.False);
            Assert.That(session.TryCancelQueuedCityBuilding(cityCoord, 0, CityLandmarkKind.Library, lotB), Is.False);
            Assert.That(session.TryMoveQueuedCityBuilding(cityCoord, -1, 0, CityLandmarkKind.Library, lotA), Is.False);
            Assert.That(session.TryMoveQueuedCityBuilding(cityCoord, 5, 0, CityLandmarkKind.Library, lotA), Is.False);
            Assert.That(session.TryMoveQueuedCityBuilding(cityCoord, 0, 1, CityLandmarkKind.Library, lotB), Is.False);
            Assert.That(session.TryMoveQueuedCityBuilding(cityCoord, 0, 1, CityLandmarkKind.Library, lotA), Is.True);
            Assert.That(session.TryCancelQueuedCityBuilding(cityCoord, 1, CityLandmarkKind.Library, lotA), Is.True);
            Assert.That(session.ResolveCityGarrisonDefenseBonus(HexCoord.FromOffset(1, 1), "civ.rival"), Is.Zero);
        }
    }

    private sealed class InvalidBuildingsCatalogView(
        IGameContentCatalog inner,
        IReadOnlyList<CityBuildingDefinition> cityBuildings) : IGameContentCatalog
    {
        public IReadOnlyList<BiomeDefinition> Biomes => inner.Biomes;
        public IReadOnlyList<UnitDefinition> Units => inner.Units;
        public IReadOnlyList<SiteDefinition> Sites => inner.Sites;
        public IReadOnlyList<TechDefinition> Techs => inner.Techs;
        public IReadOnlyList<PlanetArchetypeDefinition> PlanetArchetypes => inner.PlanetArchetypes;
        public IReadOnlyList<CityBuildingDefinition> CityBuildings => cityBuildings;

        public bool TryGetBiome(string id, [NotNullWhen(true)] out BiomeDefinition? biome) => inner.TryGetBiome(id, out biome);
        public bool TryGetBiomeByTerrain(TerrainKind terrainType, [NotNullWhen(true)] out BiomeDefinition? biome) => inner.TryGetBiomeByTerrain(terrainType, out biome);
        public bool TryGetUnit(string id, [NotNullWhen(true)] out UnitDefinition? unit) => inner.TryGetUnit(id, out unit);
        public IReadOnlyList<UnitDefinition> GetUnitsForCivilization(string? civilizationId) => inner.GetUnitsForCivilization(civilizationId);
        public bool TryGetUnitVariant(UnitKind unitType, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit) => inner.TryGetUnitVariant(unitType, civilizationId, out unit);
        public IReadOnlyList<UnitDefinition> GetUnitsByArchetype(string archetypeId) => inner.GetUnitsByArchetype(archetypeId);
        public bool TryGetUnitByArchetype(string archetypeId, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit) => inner.TryGetUnitByArchetype(archetypeId, civilizationId, out unit);
        public bool TryGetSite(string id, [NotNullWhen(true)] out SiteDefinition? site) => inner.TryGetSite(id, out site);
        public bool TryGetSiteByKind(Core.Sites.SpecializedSiteKind siteKind, [NotNullWhen(true)] out SiteDefinition? site) => inner.TryGetSiteByKind(siteKind, out site);
        public bool TryGetTech(string id, [NotNullWhen(true)] out TechDefinition? tech) => inner.TryGetTech(id, out tech);
        public bool TryGetPlanetArchetype(string id, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) => inner.TryGetPlanetArchetype(id, out planet);
        public bool TryGetPlanetArchetypeByKind(PlanetKind planetType, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) => inner.TryGetPlanetArchetypeByKind(planetType, out planet);
        public bool TryGetCityBuilding(string id, [NotNullWhen(true)] out CityBuildingDefinition? building) { building = null; return false; }
        public bool TryGetCityBuildingByLandmark(CityLandmarkKind landmarkKind, [NotNullWhen(true)] out CityBuildingDefinition? building) { building = null; return false; }
    }
}
