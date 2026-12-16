using Civitas.Application.Localization;
using Civitas.Core.Events;
using Civitas.Core.Simulation;
using Civitas.Core.Space;

namespace Civitas.Application.Events;

/// <summary>
/// Thread-safe default <see cref="ICampaignEventLogService"/> managing a bounded, localized Campaign Chronicle,
/// live DE/EN re-formatting on language changes, and synchronous <see cref="IDomainEventBus"/> dispatch.
/// </summary>
[CLSCompliant(false)]
public sealed class CampaignEventLogService : ICampaignEventLogService, IDisposable
{
    /// <summary>Default maximum number of chronicle entries kept in memory.</summary>
    public const int DefaultMaxEntries = 200;

    private readonly ILocalizationService _localization;
    private readonly object _syncRoot = new();
    private readonly List<CampaignEventLogEntry> _entries = [];
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new <see cref="CampaignEventLogService"/> backed by <paramref name="localizationService"/>
    /// and optional <paramref name="eventBus"/>.
    /// </summary>
    public CampaignEventLogService(
        ILocalizationService localizationService,
        IDomainEventBus? eventBus = null,
        int maxEntries = DefaultMaxEntries)
    {
        ArgumentNullException.ThrowIfNull(localizationService);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);

        _localization = localizationService;
        EventBus = eventBus ?? new DomainEventBus();
        MaxEntries = maxEntries;
        _localization.LanguageChanged += OnLanguageChanged;
    }

    /// <inheritdoc />
    public IDomainEventBus EventBus { get; }

    /// <inheritdoc />
    public int MaxEntries { get; }

    /// <inheritdoc />
    public int Count
    {
        get
        {
            lock (_syncRoot)
            {
                return _entries.Count;
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<CampaignEventLogEntry> Entries
    {
        get
        {
            lock (_syncRoot)
            {
                return _entries.Count == 0
                    ? Array.AsReadOnly(Array.Empty<CampaignEventLogEntry>())
                    : Array.AsReadOnly(_entries.ToArray());
            }
        }
    }

    /// <inheritdoc />
    public event EventHandler? ChronicleChanged;

    /// <inheritdoc />
    public IReadOnlyList<CampaignEventLogEntry> GetNewestFirst(int? maxCount = null)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (maxCount.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxCount.Value);
            if (maxCount.Value == 0)
            {
                return Array.AsReadOnly(Array.Empty<CampaignEventLogEntry>());
            }
        }

        lock (_syncRoot)
        {
            if (_entries.Count == 0)
            {
                return Array.AsReadOnly(Array.Empty<CampaignEventLogEntry>());
            }

            int take = maxCount.HasValue ? Math.Min(maxCount.Value, _entries.Count) : _entries.Count;
            var result = new CampaignEventLogEntry[take];
            for (int i = 0; i < take; i++)
            {
                result[i] = _entries[_entries.Count - 1 - i];
            }

            return Array.AsReadOnly(result);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<CampaignEventLogEntry> GetByTurn(int turnNumber, bool newestFirst = false)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        lock (_syncRoot)
        {
            if (_entries.Count == 0)
            {
                return Array.AsReadOnly(Array.Empty<CampaignEventLogEntry>());
            }

            var filtered = new List<CampaignEventLogEntry>();
            if (newestFirst)
            {
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (_entries[i].TurnNumber == turnNumber)
                    {
                        filtered.Add(_entries[i]);
                    }
                }
            }
            else
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (_entries[i].TurnNumber == turnNumber)
                    {
                        filtered.Add(_entries[i]);
                    }
                }
            }

            return filtered.Count == 0
                ? Array.AsReadOnly(Array.Empty<CampaignEventLogEntry>())
                : Array.AsReadOnly(filtered.ToArray());
        }
    }

    /// <inheritdoc />
    public string FormatEvent(IDomainEvent domainEvent)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentNullException.ThrowIfNull(domainEvent);

        return FormatEventCore(domainEvent);
    }

    /// <inheritdoc />
    public CampaignEventLogEntry RecordAndPublish(IDomainEvent domainEvent)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentNullException.ThrowIfNull(domainEvent);
        ArgumentOutOfRangeException.ThrowIfLessThan(domainEvent.TurnNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(domainEvent.SequenceNumber, 1L);

        CampaignEventLogEntry entry;
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            entry = new CampaignEventLogEntry(
                domainEvent.SequenceNumber,
                domainEvent.TurnNumber,
                domainEvent.EventType,
                domainEvent.LocalizationKey,
                FormatEventCore(domainEvent),
                domainEvent);

            while (_entries.Count >= MaxEntries)
            {
                _entries.RemoveAt(0);
            }

            _entries.Add(entry);
        }

        EventBus.Publish(domainEvent);
        ChronicleChanged?.Invoke(this, EventArgs.Empty);
        return entry;
    }

    /// <inheritdoc />
    public IReadOnlyList<CampaignEventLogEntry> DrainAndPublish(DomainEventCollector collector)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentNullException.ThrowIfNull(collector);

        IReadOnlyList<IDomainEvent> drained;
        CampaignEventLogEntry[] logged;
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            drained = collector.Drain();
            if (drained.Count == 0)
            {
                return Array.AsReadOnly(Array.Empty<CampaignEventLogEntry>());
            }

            logged = new CampaignEventLogEntry[drained.Count];
            for (int i = 0; i < drained.Count; i++)
            {
                IDomainEvent domainEvent = drained[i];
                var entry = new CampaignEventLogEntry(
                    domainEvent.SequenceNumber,
                    domainEvent.TurnNumber,
                    domainEvent.EventType,
                    domainEvent.LocalizationKey,
                    FormatEventCore(domainEvent),
                    domainEvent);
                while (_entries.Count >= MaxEntries)
                {
                    _entries.RemoveAt(0);
                }

                _entries.Add(entry);
                logged[i] = entry;
            }
        }

        EventBus.PublishRange(drained);
        ChronicleChanged?.Invoke(this, EventArgs.Empty);
        return Array.AsReadOnly(logged);
    }

    /// <inheritdoc />
    public IReadOnlyList<CampaignEventLogEntry> DrainAndPublish(PlanetTurnSession session)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentNullException.ThrowIfNull(session);
        return DrainAndPublish(session.Events);
    }

    /// <inheritdoc />
    public IReadOnlyList<CampaignEventLogEntry> DrainAndPublish(MultiScaleCampaignSession campaign)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentNullException.ThrowIfNull(campaign);
        return DrainAndPublish(campaign.Events);
    }

    /// <inheritdoc />
    public int RemoveEntriesBySequence(IEnumerable<long> sequenceNumbers)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentNullException.ThrowIfNull(sequenceNumbers);

        var toRemove = new HashSet<long>(sequenceNumbers);
        if (toRemove.Count == 0)
        {
            return 0;
        }

        int removedCount;
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            removedCount = _entries.RemoveAll(entry => toRemove.Contains(entry.SequenceNumber));
        }

        if (removedCount > 0)
        {
            ChronicleChanged?.Invoke(this, EventArgs.Empty);
        }

        return removedCount;
    }

    /// <inheritdoc />
    public void Clear()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        bool cleared;
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (_entries.Count == 0)
            {
                return;
            }

            _entries.Clear();
            cleared = true;
        }

        if (cleared)
        {
            ChronicleChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_syncRoot)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
        }

        _localization.LanguageChanged -= OnLanguageChanged;
    }

    private string FormatEventCore(IDomainEvent domainEvent)
    {
        switch (domainEvent)
        {
            case UnitMovedEvent moved:
                {
                    (int fromCol, int fromRow) = moved.From.ToOffset();
                    (int toCol, int toRow) = moved.To.ToOffset();
                    return _localization.Format(
                        moved.LocalizationKey,
                        _localization.GetUnitName(moved.UnitKind),
                        fromCol,
                        fromRow,
                        toCol,
                        toRow);
                }

            case SettlementFoundedEvent founded:
                {
                    (int col, int row) = founded.Coordinate.ToOffset();
                    string settlementLabel = founded.SiteKind is { } siteKind
                        ? (!string.IsNullOrWhiteSpace(founded.SiteName)
                            ? founded.SiteName
                            : _localization.GetSiteName(siteKind))
                        : _localization.Get(founded.Stage == SettlementStage.City
                            ? "scale.City"
                            : "inspector.planet.pioneer_camp");
                    return _localization.Format(founded.LocalizationKey, settlementLabel, col, row);
                }

            case RoadBuiltEvent roadBuilt:
                {
                    (int col, int row) = roadBuilt.Coordinate.ToOffset();
                    return _localization.Format(roadBuilt.LocalizationKey, col, row);
                }

            case ImprovementBuiltEvent improvementBuilt:
                {
                    (int col, int row) = improvementBuilt.Coordinate.ToOffset();
                    return _localization.Format(
                        improvementBuilt.LocalizationKey,
                        _localization.GetImprovementName(improvementBuilt.ImprovementKind),
                        col,
                        row);
                }

            case TechUnlockedEvent techUnlocked:
                {
                    string techDisplayName = _localization.TryGet(techUnlocked.NodeName, out string localizedTech)
                        ? localizedTech
                        : techUnlocked.NodeName;
                    return _localization.Format(
                        techUnlocked.LocalizationKey,
                        techDisplayName,
                        techUnlocked.CreditCost);
                }

            case PlanetColonizedEvent planetColonized:
                return _localization.Format(
                    planetColonized.LocalizationKey,
                    _localization.GetCelestialBodyName(planetColonized.PlanetName),
                    _localization.GetPlanetBodyKindName(planetColonized.BodyKind));

            case WeatherChangedEvent weatherChanged:
                {
                    (int col, int row) = weatherChanged.Coordinate.ToOffset();
                    return _localization.Format(
                        weatherChanged.LocalizationKey,
                        _localization.GetWeatherName(weatherChanged.PreviousWeather),
                        _localization.GetWeatherName(weatherChanged.NewWeather),
                        col,
                        row);
                }

            case TurnAdvancedEvent turnAdvanced:
                return _localization.Format(
                    turnAdvanced.LocalizationKey,
                    turnAdvanced.TurnNumber,
                    turnAdvanced.NetYieldDelta.Food,
                    turnAdvanced.NetYieldDelta.Materials,
                    turnAdvanced.NetYieldDelta.Energy,
                    turnAdvanced.NetYieldDelta.Credits);

            case CityBuildingQueuedEvent queued:
                {
                    (int pCol, int pRow) = queued.PlanetCoord.ToOffset();
                    (int cCol, int cRow) = queued.CityTileCoord.ToOffset();
                    string planetName = string.IsNullOrWhiteSpace(queued.PlanetName)
                        ? _localization.Get("chronicle.planet_fallback")
                        : _localization.GetCelestialBodyName(queued.PlanetName);
                    return _localization.Format(
                        queued.LocalizationKey,
                        _localization.GetCityLandmarkName(queued.LandmarkKind),
                        pCol,
                        pRow,
                        cCol,
                        cRow,
                        planetName,
                        queued.BuildTurns);
                }

            case CityBuildingCompletedEvent completed:
                {
                    (int pCol, int pRow) = completed.PlanetCoord.ToOffset();
                    (int cCol, int cRow) = completed.CityTileCoord.ToOffset();
                    string planetName = string.IsNullOrWhiteSpace(completed.PlanetName)
                        ? _localization.Get("chronicle.planet_fallback")
                        : _localization.GetCelestialBodyName(completed.PlanetName);
                    return _localization.Format(
                        completed.LocalizationKey,
                        _localization.GetCityLandmarkName(completed.LandmarkKind),
                        pCol,
                        pRow,
                        cCol,
                        cRow,
                        planetName);
                }

            default:
                return _localization.TryGet(domainEvent.LocalizationKey, out string resolved)
                    ? resolved
                    : domainEvent.EventType;
        }
    }

    private void OnLanguageChanged(object? sender, CivitasLanguage language)
    {
        bool updated = false;
        lock (_syncRoot)
        {
            if (_isDisposed || _entries.Count == 0)
            {
                return;
            }

            for (int i = 0; i < _entries.Count; i++)
            {
                CampaignEventLogEntry current = _entries[i];
                _entries[i] = current with { Message = FormatEventCore(current.DomainEvent) };
            }

            updated = true;
        }

        if (updated)
        {
            ChronicleChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
