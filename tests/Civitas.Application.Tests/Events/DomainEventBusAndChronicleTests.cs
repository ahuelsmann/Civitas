using Civitas.Application.Events;
using Civitas.Application.Localization;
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

namespace Civitas.Application.Tests.Events;

[TestFixture]
internal sealed class DomainEventBusAndChronicleTests
{
    private static readonly string[] ExpectedInitialOrder =
    [
        "all:unit.moved:1",
        "move:5",
        "all:road.built:2",
        "road:8",
    ];
    private static readonly string[] ExpectedAfterUnsubscribe = ["all:unit.moved:1"];
    private static readonly string[] ExpectedReentrantOrder = ["first:1", "late:2"];
    private static readonly string[] ExpectedLateOrder = ["late:3"];
    private static readonly string[] ExpectedFifoReentrantOrder = ["a:1", "b:1", "a:2", "b:2"];
    private static readonly string[] ExpectedRangeFifoOrder = ["r:1", "r:2", "r:3"];
    private static readonly long[] ExpectedSeq234 = [2L, 3L, 4L];
    private static readonly long[] ExpectedSeq43 = [4L, 3L];
    private static readonly long[] ExpectedSeq23 = [2L, 3L];
    private static readonly long[] ExpectedSeq32 = [3L, 2L];
    private static readonly long[] Sequence10Only = [10L];

    private sealed record UnknownCustomEvent(
        long SequenceNumber,
        int TurnNumber,
        string CustomKey) : IDomainEvent
    {
        public string EventType => "custom.test";

        public string LocalizationKey => CustomKey;
    }

    [Test]
    public void DomainEventBusDeliversTypeSafelyInRegistrationOrderAndHandlesUnsubscribeSafely()
    {
        var bus = new DomainEventBus();
        Assert.Throws<ArgumentNullException>(() => bus.Subscribe<IDomainEvent>(null!));
        Assert.Throws<ArgumentNullException>(() => bus.Publish(null!));
        Assert.Throws<ArgumentNullException>(() => bus.PublishRange(null!));
        Assert.Throws<ArgumentNullException>(() => bus.PublishRange([new RoadBuiltEvent(1, HexCoord.Origin, 1, "civ", 1L), null!]));

        var order = new List<string>();
        using IDisposable subAll = bus.Subscribe<IDomainEvent>(e => order.Add($"all:{e.EventType}:{e.SequenceNumber}"));
        IDisposable subMove = bus.Subscribe<UnitMovedEvent>(e => order.Add($"move:{e.UnitId}"));
        using IDisposable subRoad = bus.Subscribe<RoadBuiltEvent>(e => order.Add($"road:{e.UnitId}"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bus.SubscriberCount, Is.EqualTo(3));
            Assert.That(bus.CountSubscribers<IDomainEvent>(), Is.EqualTo(1));
            Assert.That(bus.CountSubscribers<UnitMovedEvent>(), Is.EqualTo(1));
        }

        var moveEvt = new UnitMovedEvent(1, 5, UnitKind.Settler, "civ", HexCoord.Origin, HexCoord.FromOffset(1, 0), 1, 1L);
        var roadEvt = new RoadBuiltEvent(1, HexCoord.FromOffset(1, 0), 8, "civ", 2L);

        bus.PublishRange([moveEvt, roadEvt]);

        Assert.That(order, Is.EqualTo(ExpectedInitialOrder));

        // Disposing is idempotent.
        subMove.Dispose();
        subMove.Dispose();
        Assert.That(bus.SubscriberCount, Is.EqualTo(2));

        order.Clear();
        bus.Publish(moveEvt);
        Assert.That(order, Is.EqualTo(ExpectedAfterUnsubscribe));
    }

    [Test]
    public void DomainEventBusIsReentrancyAndUnsubscribeDuringDispatchSafe()
    {
        var bus = new DomainEventBus();
        var log = new List<string>();

        IDisposable? firstToken = null;
        IDisposable? secondToken = null;
        IDisposable? lateToken = null;

        firstToken = bus.Subscribe<RoadBuiltEvent>(evt =>
        {
            log.Add($"first:{evt.SequenceNumber}");
            // Unsubscribe self AND second subscriber mid-dispatch; subscribe a third mid-dispatch.
            firstToken?.Dispose();
            secondToken?.Dispose();
            lateToken ??= bus.Subscribe<RoadBuiltEvent>(later => log.Add($"late:{later.SequenceNumber}"));

            // Re-entrant publish inside handler.
            if (evt.SequenceNumber == 1L)
            {
                bus.Publish(evt with { SequenceNumber = 2L });
            }
        });

        secondToken = bus.Subscribe<RoadBuiltEvent>(evt => log.Add($"second:{evt.SequenceNumber}"));

        bus.Publish(new RoadBuiltEvent(1, HexCoord.Origin, 1, "civ", 1L));
        Assert.That(log, Is.EqualTo(ExpectedReentrantOrder));

        log.Clear();
        bus.Publish(new RoadBuiltEvent(1, HexCoord.Origin, 1, "civ", 3L));
        Assert.That(log, Is.EqualTo(ExpectedLateOrder));
        lateToken?.Dispose();
    }

    [Test]
    public void DomainEventBusQueuesReentrantPublishesInStrictFifoOrder()
    {
        var bus = new DomainEventBus();
        var delivered = new List<string>();

        using IDisposable subA = bus.Subscribe<RoadBuiltEvent>(evt =>
        {
            delivered.Add($"a:{evt.SequenceNumber}");
            if (evt.SequenceNumber == 1L)
            {
                bus.Publish(evt with { SequenceNumber = 2L });
            }
        });
        using IDisposable subB = bus.Subscribe<RoadBuiltEvent>(evt =>
            delivered.Add($"b:{evt.SequenceNumber}"));

        bus.Publish(new RoadBuiltEvent(1, HexCoord.Origin, 1, "civ", 1L));
        Assert.That(delivered, Is.EqualTo(ExpectedFifoReentrantOrder));

        var rangeDelivered = new List<string>();
        var rangeBus = new DomainEventBus();
        using IDisposable rangeSub = rangeBus.Subscribe<RoadBuiltEvent>(evt =>
        {
            rangeDelivered.Add($"r:{evt.SequenceNumber}");
            if (evt.SequenceNumber == 1L)
            {
                rangeBus.Publish(evt with { SequenceNumber = 3L });
            }
        });
        rangeBus.PublishRange(
        [
            new RoadBuiltEvent(1, HexCoord.Origin, 1, "civ", 1L),
            new RoadBuiltEvent(1, HexCoord.Origin, 1, "civ", 2L),
        ]);
        rangeBus.PublishRange(Array.Empty<IDomainEvent>());
        Assert.That(rangeDelivered, Is.EqualTo(ExpectedRangeFifoOrder));
    }

    [Test]
    public void ChronicleServiceFormatsAllEightEventTypesInEnglishAndGermanAndSwitchesLive()
    {
        var localization = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        using var chronicle = new CampaignEventLogService(localization);
        var busReceived = new List<IDomainEvent>();
        using IDisposable sub = chronicle.EventBus.Subscribe<IDomainEvent>(evt =>
        {
            // Chronicle entry must already be stored when subscribers observe the published event.
            Assert.That(chronicle.Entries[^1].DomainEvent, Is.EqualTo(evt));
            busReceived.Add(evt);
        });

        int changeNotifications = 0;
        chronicle.ChronicleChanged += (_, _) => changeNotifications++;

        IDomainEvent[] events =
        [
            new UnitMovedEvent(1, 1, UnitKind.Settler, "civ", HexCoord.FromOffset(1, 2), HexCoord.FromOffset(2, 2), 1, 1L),
            new SettlementFoundedEvent(1, HexCoord.FromOffset(2, 2), SettlementStage.PioneerCamp, "civ", null, null, 2L),
            new RoadBuiltEvent(2, HexCoord.FromOffset(3, 2), 2, "civ", 3L),
            new ImprovementBuiltEvent(2, HexCoord.FromOffset(4, 2), TileImprovementKind.Mine, "civ", 4L),
            new TechUnlockedEvent(2, "tech_agri", "Agriculture", ProgressionTreeKind.Technology, ProgressionEra.Ancient, 15, 5L),
            new PlanetColonizedEvent(3, HexCoord.FromOffset(5, 3), "Mars", PlanetBodyKind.DesertWorld, 6L),
            new WeatherChangedEvent(3, HexCoord.FromOffset(1, 1), WeatherKind.Clear, WeatherKind.StormCloud, 3, 7L),
            new TurnAdvancedEvent(4, 3, new ResourceYield(food: 5, materials: 3, energy: 2, credits: 7), 8L),
        ];

        foreach (IDomainEvent evt in events)
        {
            _ = chronicle.RecordAndPublish(evt);
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(chronicle.Count, Is.EqualTo(8));
            Assert.That(busReceived, Has.Count.EqualTo(8));
            Assert.That(changeNotifications, Is.EqualTo(8));
            Assert.That(chronicle.Entries[0].Message, Is.EqualTo("Settler Family moved from (1, 2) to (2, 2)."));
            Assert.That(chronicle.Entries[1].Message, Is.EqualTo("Pioneer Camp founded at (2, 2)."));
            Assert.That(chronicle.Entries[2].Message, Is.EqualTo("Road built at (3, 2)."));
            Assert.That(chronicle.Entries[3].Message, Is.EqualTo("Mine built at (4, 2)."));
            Assert.That(chronicle.Entries[4].Message, Is.EqualTo("Unlocked Agriculture (15 Credits)."));
            Assert.That(chronicle.Entries[5].Message, Is.EqualTo("Mars (Desert World) colonized."));
            Assert.That(chronicle.Entries[6].Message, Is.EqualTo("Weather shifted from Clear Skies to Storm Cloud at (1, 1)."));
            Assert.That(chronicle.Entries[7].Message, Is.EqualTo("Turn 4 began (Food +5, Materials +3, Energy +2, Credits +7)."));
        }

        // Toggle language to German and verify existing entries re-localize live.
        localization.SetLanguage(CivitasLanguage.German);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changeNotifications, Is.EqualTo(9));
            Assert.That(chronicle.Entries[0].Message, Is.EqualTo("Siedler-Familie zog von (1, 2) nach (2, 2)."));
            Assert.That(chronicle.Entries[1].Message, Is.EqualTo("Pionierlager gegründet bei (2, 2)."));
            Assert.That(chronicle.Entries[2].Message, Is.EqualTo("Straße errichtet bei (3, 2)."));
            Assert.That(chronicle.Entries[3].Message, Is.EqualTo("Mine errichtet bei (4, 2)."));
            Assert.That(chronicle.Entries[4].Message, Is.EqualTo("Agriculture freigeschaltet (15 Credits)."));
            Assert.That(chronicle.Entries[5].Message, Is.EqualTo("Mars (Wüstenwelt) kolonisiert."));
            Assert.That(chronicle.Entries[6].Message, Is.EqualTo("Wetter wechselte bei (1, 1) von Klarer Himmel auf Sturmwolke."));
            Assert.That(chronicle.Entries[7].Message, Is.EqualTo("Zug 4 begonnen (Nahrung +5, Material +3, Energie +2, Credits +7)."));
        }
    }

    [Test]
    public void ChronicleServiceSupportsFilteringBoundedEvictionClearAndCustomFallback()
    {
        var localization = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        Assert.Throws<ArgumentNullException>(() => _ = new CampaignEventLogService(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new CampaignEventLogService(localization, maxEntries: 0));

        using var chronicle = new CampaignEventLogService(localization, maxEntries: 3);

        // Empty queries.
        using (Assert.EnterMultipleScope())
        {
            Assert.That(chronicle.Entries, Is.Empty);
            Assert.That(chronicle.GetNewestFirst(), Is.Empty);
            Assert.That(chronicle.GetNewestFirst(0), Is.Empty);
            Assert.That(chronicle.GetByTurn(1), Is.Empty);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => _ = chronicle.GetNewestFirst(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = chronicle.GetByTurn(0));
        Assert.Throws<ArgumentNullException>(() => _ = chronicle.FormatEvent(null!));
        Assert.Throws<ArgumentNullException>(() => _ = chronicle.RecordAndPublish(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _ = chronicle.RecordAndPublish(new UnknownCustomEvent(1L, 0, "missing.key")));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _ = chronicle.RecordAndPublish(new UnknownCustomEvent(0L, 1, "missing.key")));

        _ = chronicle.RecordAndPublish(new RoadBuiltEvent(1, HexCoord.FromOffset(0, 0), 1, "civ", 1L));
        _ = chronicle.RecordAndPublish(new RoadBuiltEvent(2, HexCoord.FromOffset(1, 0), 1, "civ", 2L));
        _ = chronicle.RecordAndPublish(new SettlementFoundedEvent(2, HexCoord.FromOffset(2, 0), SettlementStage.City, "civ", null, null, 3L));
        _ = chronicle.RecordAndPublish(new UnknownCustomEvent(4L, 3, "missing.custom.key"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(chronicle.Count, Is.EqualTo(3));
            Assert.That(chronicle.Entries.Select(e => e.SequenceNumber), Is.EqualTo(ExpectedSeq234));
            Assert.That(chronicle.GetNewestFirst(2).Select(e => e.SequenceNumber), Is.EqualTo(ExpectedSeq43));
            Assert.That(chronicle.GetByTurn(2).Select(e => e.SequenceNumber), Is.EqualTo(ExpectedSeq23));
            Assert.That(chronicle.GetByTurn(2, newestFirst: true).Select(e => e.SequenceNumber), Is.EqualTo(ExpectedSeq32));
            Assert.That(chronicle.Entries[1].Message, Is.EqualTo("City founded at (2, 0)."));
            Assert.That(chronicle.Entries[2].Message, Is.EqualTo("custom.test"));
            Assert.That(chronicle.FormatEvent(new UnknownCustomEvent(5L, 3, "pause.resume")), Is.EqualTo("Resume"));
            Assert.That(chronicle.FormatEvent(new SettlementFoundedEvent(1, HexCoord.Origin, SettlementStage.PioneerCamp, "civ", SpecializedSiteKind.Outpost, "Alpha Base", 6L)),
                Is.EqualTo("Alpha Base founded at (0, 0)."));
            Assert.That(chronicle.FormatEvent(new SettlementFoundedEvent(1, HexCoord.Origin, SettlementStage.PioneerCamp, "civ", SpecializedSiteKind.Outpost, null, 7L)),
                Is.EqualTo("Outpost founded at (0, 0)."));
        }

        chronicle.Clear();
        Assert.That(chronicle.Count, Is.EqualTo(0));
        // Second Clear on empty is a safe no-op.
        chronicle.Clear();

        _ = chronicle.RecordAndPublish(new RoadBuiltEvent(1, HexCoord.FromOffset(0, 0), 1, "civ", 10L));
        _ = chronicle.RecordAndPublish(new RoadBuiltEvent(1, HexCoord.FromOffset(1, 0), 1, "civ", 11L));
        Assert.That(chronicle.RemoveEntriesBySequence(Sequence10Only), Is.EqualTo(1));
        Assert.That(chronicle.RemoveEntriesBySequence(Array.Empty<long>()), Is.EqualTo(0));
        Assert.That(chronicle.Count, Is.EqualTo(1));
        Assert.That(chronicle.Entries[0].SequenceNumber, Is.EqualTo(11L));

        chronicle.Dispose();
        chronicle.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = chronicle.GetNewestFirst());
        localization.SetLanguage(CivitasLanguage.German);
    }

    [Test]
    public void ChronicleServiceDrainsCampaignAndPlanetSessionsIntoOrderedChronicle()
    {
        var localization = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        using var chronicle = new CampaignEventLogService(localization);

        var campaign = new MultiScaleCampaignSession(
            new WorldSeed(99UL),
            planetDimensions: new HexMapDimensions(14, 10, wrapsEastWest: true),
            starSystemDimensions: new HexMapDimensions(15, 11, wrapsEastWest: false),
            galaxyDimensions: new HexMapDimensions(11, 9, wrapsEastWest: false),
            rivalCount: 0);

        HexCoord target = campaign.HomePlanetSession.GetValidMoveTargets()[0];
        Assert.That(campaign.HomePlanetSession.TryMoveSettler(target), Is.True);
        Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);
        campaign.EndTurn();

        IReadOnlyList<CampaignEventLogEntry> drained = chronicle.DrainAndPublish(campaign);
        IReadOnlyList<CampaignEventLogEntry> emptySecondDrain = chronicle.DrainAndPublish(campaign.HomePlanetSession);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(drained, Is.Not.Empty);
            Assert.That(drained[0].EventType, Is.EqualTo(UnitMovedEvent.TypeName));
            Assert.That(drained[1].EventType, Is.EqualTo(SettlementFoundedEvent.TypeName));
            Assert.That(drained[^1].EventType, Is.EqualTo(TurnAdvancedEvent.TypeName));
            Assert.That(emptySecondDrain, Is.Empty);
        }
    }
}
