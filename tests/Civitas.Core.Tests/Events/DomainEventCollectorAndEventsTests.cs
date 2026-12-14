using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Events;

[TestFixture]
internal sealed class DomainEventCollectorAndEventsTests
{
    private static readonly long[] ExpectedSeq123 = [1L, 2L, 3L];
    private static readonly long[] ExpectedSeq345 = [3L, 4L, 5L];
    private static readonly long[] ExpectedSeq2Only = [2L];

    private sealed record CustomTestEvent(
        long SequenceNumber,
        int TurnNumber,
        string Payload) : IDomainEvent
    {
        public string EventType => "test.custom";

        public string LocalizationKey => "chronicle.event.custom";
    }

    [Test]
    public void CollectorValidatesCapacityAndTracksMonotonicSequenceAcrossRecordDrainAndClear()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DomainEventCollector(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DomainEventCollector(-5));

        var collector = new DomainEventCollector();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(collector.MaxRetainedEvents, Is.EqualTo(DomainEventCollector.DefaultMaxRetainedEvents));
            Assert.That(collector.Count, Is.EqualTo(0));
            Assert.That(collector.NextSequenceNumber, Is.EqualTo(1L));
            Assert.That(collector.LastAssignedSequenceNumber, Is.EqualTo(0L));
            Assert.That(collector.PeekAll(), Is.Empty);
            Assert.That(collector.Drain(), Is.Empty);
        }

        var unsequencedMove = new UnitMovedEvent(
            TurnNumber: 1,
            UnitId: 7,
            UnitKind: UnitKind.Settler,
            OwnerCivId: PlanetTurnSession.PlayerCivilizationId,
            From: HexCoord.FromOffset(1, 1),
            To: HexCoord.FromOffset(2, 1),
            RemainingMovementPoints: 1);

        UnitMovedEvent recordedMove = collector.Record(unsequencedMove);
        RoadBuiltEvent recordedRoad = collector.Record(seq => new RoadBuiltEvent(
            TurnNumber: 1,
            Coordinate: HexCoord.FromOffset(2, 1),
            UnitId: 9,
            OwnerCivId: PlanetTurnSession.PlayerCivilizationId,
            SequenceNumber: seq));
        IDomainEvent recordedCustom = collector.Record(new CustomTestEvent(SequenceNumber: 3L, TurnNumber: 2, Payload: "ok"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(unsequencedMove.SequenceNumber, Is.EqualTo(0L));
            Assert.That(recordedMove.SequenceNumber, Is.EqualTo(1L));
            Assert.That(recordedRoad.SequenceNumber, Is.EqualTo(2L));
            Assert.That(recordedCustom.SequenceNumber, Is.EqualTo(3L));
            Assert.That(collector.Count, Is.EqualTo(3));
            Assert.That(collector.NextSequenceNumber, Is.EqualTo(4L));
            Assert.That(collector.LastAssignedSequenceNumber, Is.EqualTo(3L));
        }

        IReadOnlyList<IDomainEvent> peeked = collector.PeekAll();
        IReadOnlyList<IDomainEvent> drained = collector.Drain();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(peeked.Select(e => e.SequenceNumber), Is.EqualTo(ExpectedSeq123));
            Assert.That(drained.Select(e => e.SequenceNumber), Is.EqualTo(ExpectedSeq123));
            Assert.That(collector.Count, Is.EqualTo(0));
            Assert.That(collector.NextSequenceNumber, Is.EqualTo(4L));
        }

        IDomainEvent fourth = collector.Record((IDomainEvent)new TurnAdvancedEvent(2, 1, ResourceYield.Zero));
        Assert.That(fourth.SequenceNumber, Is.EqualTo(4L));

        collector.Clear();
        Assert.That(collector.Count, Is.EqualTo(0));
        Assert.That(collector.NextSequenceNumber, Is.EqualTo(5L));

        SettlementFoundedEvent fifth = collector.Record(new SettlementFoundedEvent(
            TurnNumber: 2,
            Coordinate: HexCoord.FromOffset(3, 2),
            Stage: SettlementStage.PioneerCamp,
            OwnerCivId: PlanetTurnSession.PlayerCivilizationId));
        Assert.That(fifth.SequenceNumber, Is.EqualTo(5L));
        Assert.That(peeked, Has.Count.EqualTo(3));
    }

    [Test]
    public void CollectorRejectsInvalidInputsAndPreservesCounterOnFailure()
    {
        var collector = new DomainEventCollector();

        Assert.Throws<ArgumentNullException>(() => _ = collector.Record((UnitMovedEvent)null!));
        Assert.Throws<ArgumentNullException>(() => _ = collector.Record((IDomainEvent)null!));
        Assert.Throws<ArgumentNullException>(() => _ = collector.Record((Func<long, UnitMovedEvent>)null!));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _ = collector.Record(new RoadBuiltEvent(TurnNumber: 0, HexCoord.Origin, 1, "civ")));
        Assert.Throws<ArgumentException>(() =>
            _ = collector.Record<CustomTestEvent>(_ => null!));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _ = collector.Record(seq => new CustomTestEvent(seq, TurnNumber: 0, "bad")));
        Assert.Throws<ArgumentException>(() =>
            _ = collector.Record(_ => new CustomTestEvent(SequenceNumber: 99L, TurnNumber: 1, "bad-seq")));
        Assert.Throws<ArgumentException>(() =>
            _ = collector.Record(new CustomTestEvent(SequenceNumber: 0L, TurnNumber: 1, "unsequenced")));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _ = collector.Record(new CustomTestEvent(SequenceNumber: 1L, TurnNumber: 0, "bad-turn")));
        Assert.Throws<InvalidOperationException>(() =>
            _ = collector.Record(seq =>
            {
                _ = collector.Record(new RoadBuiltEvent(1, HexCoord.Origin, 1, "civ"));
                return new CustomTestEvent(seq, 1, "reentrant");
            }));

        Assert.That(collector.NextSequenceNumber, Is.EqualTo(1L));
        Assert.That(collector.Count, Is.EqualTo(0));
    }

    [Test]
    public void CollectorEnforcesBoundedRetentionAndSupportsReplaySafeSnapshots()
    {
        var collector = new DomainEventCollector(maxRetainedEvents: 3);

        for (int turn = 1; turn <= 5; turn++)
        {
            _ = collector.Record(new TurnAdvancedEvent(turn + 1, turn, ResourceYield.For(ResourceKind.Food, turn)));
        }

        IReadOnlyList<IDomainEvent> retained = collector.PeekAll();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(collector.Count, Is.EqualTo(3));
            Assert.That(collector.NextSequenceNumber, Is.EqualTo(6L));
            Assert.That(retained.Select(e => e.SequenceNumber), Is.EqualTo(ExpectedSeq345));
        }

        DomainEventCollectorSnapshot snapshot = collector.CaptureSnapshot();
        _ = collector.Drain();
        _ = collector.Record(new RoadBuiltEvent(6, HexCoord.Origin, 1, "civ"));
        Assert.That(collector.NextSequenceNumber, Is.EqualTo(7L));

        collector.RestoreSnapshot(snapshot);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(collector.Count, Is.EqualTo(3));
            Assert.That(collector.NextSequenceNumber, Is.EqualTo(6L));
            Assert.That(collector.PeekAll().Select(e => e.SequenceNumber), Is.EqualTo(ExpectedSeq345));
        }

        Assert.Throws<ArgumentNullException>(() => collector.RestoreSnapshot(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            collector.RestoreSnapshot(new DomainEventCollectorSnapshot(0L, [])));

        var oversized = new IDomainEvent[]
        {
            new CustomTestEvent(1, 1, "a"),
            new CustomTestEvent(2, 1, "b"),
            new CustomTestEvent(3, 1, "c"),
            new CustomTestEvent(4, 1, "d"),
        };
        Assert.Throws<ArgumentException>(() =>
            collector.RestoreSnapshot(new DomainEventCollectorSnapshot(5L, oversized)));

        Assert.Throws<ArgumentNullException>(() =>
            collector.RestoreSnapshot(new DomainEventCollectorSnapshot(5L, [null!])));

        Assert.Throws<ArgumentException>(() =>
            collector.RestoreSnapshot(new DomainEventCollectorSnapshot(5L, [new CustomTestEvent(3, 1, "a"), new CustomTestEvent(2, 1, "b")])));

        Assert.Throws<ArgumentException>(() =>
            collector.RestoreSnapshot(new DomainEventCollectorSnapshot(3L, [new CustomTestEvent(3, 1, "eq-cursor")])));
    }

    [Test]
    public void AllEightConcreteEventRecordsExposeExpectedMetadataAndValueEquality()
    {
        var moved = new UnitMovedEvent(1, 2, UnitKind.Warrior, "civ", HexCoord.Origin, HexCoord.FromOffset(1, 0), 1, 10L);
        var settled = new SettlementFoundedEvent(2, HexCoord.FromOffset(2, 1), SettlementStage.PioneerCamp, "civ", SpecializedSiteKind.Outpost, "Alpha", 11L);
        var road = new RoadBuiltEvent(3, HexCoord.FromOffset(2, 2), 4, "civ", 12L);
        var improved = new ImprovementBuiltEvent(4, HexCoord.FromOffset(3, 2), TileImprovementKind.Farm, "civ", 13L);
        var tech = new TechUnlockedEvent(5, "tech_agri", "Agriculture", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 12, 14L);
        var colonized = new PlanetColonizedEvent(6, HexCoord.FromOffset(4, 4), "Mars", PlanetBodyKind.DesertWorld, 15L);
        var weather = new WeatherChangedEvent(7, HexCoord.FromOffset(1, 2), WeatherKind.Clear, WeatherKind.StormCloud, 3, 16L);
        var turn = new TurnAdvancedEvent(8, 7, new ResourceYield(food: 3, materials: 2, energy: 1, credits: 4), 17L);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(moved.EventType, Is.EqualTo(UnitMovedEvent.TypeName));
            Assert.That(moved.LocalizationKey, Is.EqualTo(UnitMovedEvent.DefaultLocalizationKey));
            Assert.That(settled.EventType, Is.EqualTo(SettlementFoundedEvent.TypeName));
            Assert.That(settled.LocalizationKey, Is.EqualTo(SettlementFoundedEvent.DefaultLocalizationKey));
            Assert.That(road.EventType, Is.EqualTo(RoadBuiltEvent.TypeName));
            Assert.That(road.LocalizationKey, Is.EqualTo(RoadBuiltEvent.DefaultLocalizationKey));
            Assert.That(improved.EventType, Is.EqualTo(ImprovementBuiltEvent.TypeName));
            Assert.That(improved.LocalizationKey, Is.EqualTo(ImprovementBuiltEvent.DefaultLocalizationKey));
            Assert.That(tech.EventType, Is.EqualTo(TechUnlockedEvent.TypeName));
            Assert.That(tech.LocalizationKey, Is.EqualTo(TechUnlockedEvent.DefaultLocalizationKey));
            Assert.That(colonized.EventType, Is.EqualTo(PlanetColonizedEvent.TypeName));
            Assert.That(colonized.LocalizationKey, Is.EqualTo(PlanetColonizedEvent.DefaultLocalizationKey));
            Assert.That(weather.EventType, Is.EqualTo(WeatherChangedEvent.TypeName));
            Assert.That(weather.LocalizationKey, Is.EqualTo(WeatherChangedEvent.DefaultLocalizationKey));
            Assert.That(turn.EventType, Is.EqualTo(TurnAdvancedEvent.TypeName));
            Assert.That(turn.LocalizationKey, Is.EqualTo(TurnAdvancedEvent.DefaultLocalizationKey));

            Assert.That(moved == moved with { }, Is.True);
            Assert.That(moved == moved with { SequenceNumber = 99L }, Is.False);
        }
    }

    [Test]
    public void PlanetTurnSessionEmitsEventsDeterministicallyAndSkipsFailedActions()
    {
        var dimensions = new HexMapDimensions(10, 8, wrapsEastWest: true);
        var terrain = Enumerable.Repeat(TerrainKind.Grassland, dimensions.TotalTiles).ToArray();
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        deposits[dimensions.ResolveOffsetIndex(4, 3)] = new TileResourceDeposit(ResourceKind.Food, yieldPerTurn: 2, flavor: ResourceDepositFlavor.Wheat);

        var borderGrid = new BorderGrid(dimensions);
        var stockpile = new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 100);
        HexCoord settlerStart = HexCoord.FromOffset(2, 2);

        var session = new PlanetTurnSession(
            dimensions,
            terrain,
            borderGrid,
            settlerStart,
            settlerMaxMovementPoints: 4,
            resourceDeposits: deposits,
            initialStockpile: stockpile,
            progressionGraph: null,
            worldSeed: new WorldSeed(42UL),
            bodyKind: PlanetBodyKind.Terrestrial);
        session.EnableWeather(new WorldSeed(42UL));

        // Failed move and failed unlock must not record events.
        Assert.That(session.TryMoveSettler(HexCoord.FromOffset(8, 7)), Is.False);
        Assert.That(session.TryUnlockProgressionNode("nonexistent_node"), Is.False);
        Assert.That(session.Events.Count, Is.EqualTo(0));

        // 1. Move settler.
        HexCoord moveTarget = HexCoord.FromOffset(3, 2);
        Assert.That(session.TryMoveSettler(moveTarget), Is.True);

        // 2. Recruit road builder, build road, and build improvement via unit action.
        HexCoord builderCoord = HexCoord.FromOffset(4, 3);
        PlanetaryUnitState? roadBuilder = session.RecruitUnit(UnitKind.RoadBuilder, builderCoord);
        Assert.That(roadBuilder, Is.Not.Null);
        Assert.That(session.TryExecuteUnitAction(roadBuilder!.Id, UnitActionKind.BuildRoad), Is.True);
        Assert.That(session.TryExecuteUnitAction(roadBuilder.Id, UnitActionKind.BuildImprovement), Is.True);

        // 3. Direct tile improvement & specialized outpost.
        HexCoord farmCoord = HexCoord.FromOffset(5, 3);
        Assert.That(session.TryBuildTileImprovement(farmCoord, TileImprovementKind.Farm), Is.True);
        HexCoord outpostCoord = HexCoord.FromOffset(6, 3);
        Assert.That(session.TryEstablishSpecializedSite(outpostCoord, SpecializedSiteKind.Outpost, "Forward One"), Is.True);

        // 4. Settle Pioneer Camp.
        Assert.That(session.TrySettle(), Is.True);

        // 5. Unlock root progression tech node.
        ProgressionNode firstTech = session.Progression.Graph.Nodes.First(
            n => n.RequiresNodeIds.Count == 0 && n.CreditCost <= 100);
        Assert.That(session.TryUnlockProgressionNode(firstTech.Id), Is.True);

        // 6. End turn (advances turn & weather).
        session.EndTurn();

        IReadOnlyList<IDomainEvent> events = session.Events.Drain();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(events.Select(e => e.SequenceNumber), Is.EqualTo(Enumerable.Range(1, events.Count).Select(i => (long)i)));
            Assert.That(events[0], Is.TypeOf<UnitMovedEvent>());
            Assert.That(events[1], Is.TypeOf<RoadBuiltEvent>());
            Assert.That(events[2], Is.TypeOf<ImprovementBuiltEvent>());
            Assert.That(events[3], Is.TypeOf<ImprovementBuiltEvent>());
            Assert.That(events[4], Is.TypeOf<SettlementFoundedEvent>());
            Assert.That(((SettlementFoundedEvent)events[4]).SiteKind, Is.EqualTo(SpecializedSiteKind.Outpost));
            Assert.That(events[5], Is.TypeOf<SettlementFoundedEvent>());
            Assert.That(((SettlementFoundedEvent)events[5]).Stage, Is.EqualTo(SettlementStage.PioneerCamp));
            Assert.That(events[6], Is.TypeOf<TechUnlockedEvent>());
            Assert.That(events.OfType<WeatherChangedEvent>().Any(), Is.True);
            Assert.That(events[^1], Is.TypeOf<TurnAdvancedEvent>());
        }
    }

    [Test]
    public void MultiScaleCampaignSessionProducesIdenticalDeterministicEventStreamsAcrossReplays()
    {
        static IReadOnlyList<IDomainEvent> RunScenario()
        {
            var campaign = new MultiScaleCampaignSession(
                new WorldSeed(1337UL),
                planetDimensions: new HexMapDimensions(16, 12, wrapsEastWest: true),
                starSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
                galaxyDimensions: new HexMapDimensions(11, 9, wrapsEastWest: false),
                initialStockpile: new ResourceStockpile(food: 100, materials: 120, energy: 80, credits: 200, fusionFuel: 10),
                rivalCount: 0);

            HexCoord start = campaign.HomePlanetSession.Settler.Position;
            HexCoord neighbor = campaign.HomePlanetSession.GetValidMoveTargets()[0];
            Assert.That(campaign.HomePlanetSession.TryMoveSettler(neighbor), Is.True);
            Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);

            Assert.That(campaign.TryBuildSpaceport(), Is.True);
            SpaceUnitState? colonyShip = campaign.LaunchColonyShip();
            Assert.That(colonyShip, Is.Not.Null);

            HexCoord moonCoord = campaign.HomeStarSystemSession.Map.MoonCoord;
            HexPathResult pathToMoon = campaign.HomeStarSystemSession.FindPathTo(colonyShip!.Id, moonCoord);
            Assert.That(pathToMoon.IsReachable, Is.True);
            Assert.That(campaign.HomeStarSystemSession.TryMoveUnitAlongPath(colonyShip.Id, pathToMoon.Steps), Is.True);
            Assert.That(campaign.TryLandColonyShip(colonyShip.Id, out ColonizedBody? luna), Is.True);
            Assert.That(luna, Is.Not.Null);

            campaign.EndTurn();
            HexCoord moonSettlerTarget = luna!.Session.GetValidMoveTargets()[0];
            Assert.That(luna.Session.TryMoveSettler(moonSettlerTarget), Is.True);
            return campaign.Events.Drain();
        }

        IReadOnlyList<IDomainEvent> firstRun = RunScenario();
        IReadOnlyList<IDomainEvent> secondRun = RunScenario();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstRun, Is.Not.Empty);
            Assert.That(firstRun, Is.EqualTo(secondRun));
            Assert.That(firstRun.OfType<UnitMovedEvent>().Count(), Is.EqualTo(2));
            Assert.That(firstRun.OfType<UnitMovedEvent>().First().PlanetName, Is.EqualTo("Earth"));
            Assert.That(firstRun.OfType<UnitMovedEvent>().Last().TurnNumber, Is.EqualTo(2));
            Assert.That(firstRun.OfType<UnitMovedEvent>().Last().PlanetName, Is.EqualTo("Luna"));
            Assert.That(firstRun.OfType<SettlementFoundedEvent>().Count(), Is.EqualTo(1));
            Assert.That(firstRun.OfType<PlanetColonizedEvent>().Count(), Is.EqualTo(1));
            // Single authoritative TurnAdvancedEvent at campaign cadence (not duplicated per planet).
            Assert.That(firstRun.OfType<TurnAdvancedEvent>().Count(), Is.EqualTo(1));
        }

        // Verify rollback snapshot removes pending events by sequence even after bounded eviction.
        var boundedCollector = new DomainEventCollector(maxRetainedEvents: 2);
        _ = boundedCollector.Record(new RoadBuiltEvent(1, HexCoord.Origin, 1, "civ"));
        _ = boundedCollector.Record(new RoadBuiltEvent(1, HexCoord.FromOffset(1, 0), 1, "civ"));
        long checkpointSeq = boundedCollector.LastAssignedSequenceNumber;
        _ = boundedCollector.Record(new RoadBuiltEvent(1, HexCoord.FromOffset(2, 0), 1, "civ"));
        boundedCollector.RemovePendingAfterSequence(checkpointSeq);
        Assert.That(boundedCollector.PeekAll().Select(static e => e.SequenceNumber), Is.EqualTo(ExpectedSeq2Only));

        // Verify rollback snapshot truncates un-drained events while keeping sequence monotonic.
        var rollbackSession = new PlanetTurnSession(
            new HexMapDimensions(8, 6, wrapsEastWest: true),
            Enumerable.Repeat(TerrainKind.Grassland, 48).ToArray(),
            new BorderGrid(new HexMapDimensions(8, 6, wrapsEastWest: true)),
            HexCoord.FromOffset(2, 2));
        PlanetTurnSessionSnapshot snap = rollbackSession.CaptureUndoSnapshot();
        HexCoord validTarget = rollbackSession.GetValidMoveTargets()[0];
        Assert.That(rollbackSession.TryMoveSettler(validTarget), Is.True);
        Assert.That(rollbackSession.Events.Count, Is.EqualTo(1));
        rollbackSession.RestoreUndoSnapshot(snap, preserveLastUnitActionResult: true);
        Assert.That(rollbackSession.Events.Count, Is.EqualTo(0));
        Assert.That(rollbackSession.Events.NextSequenceNumber, Is.EqualTo(2L));
    }
}
