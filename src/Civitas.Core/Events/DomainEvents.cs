using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Core.Events;

/// <summary>
/// Emitted when a planetary unit completes movement along a validated hex path.
/// </summary>
public sealed record UnitMovedEvent(
    int TurnNumber,
    int UnitId,
    UnitKind UnitKind,
    string OwnerCivId,
    HexCoord From,
    HexCoord To,
    int RemainingMovementPoints,
    long SequenceNumber = 0,
    string? PlanetName = null) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "unit.moved";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.unit_moved";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when a settlement or specialized civic outpost/city is founded on a planetary hex.
/// </summary>
public sealed record SettlementFoundedEvent(
    int TurnNumber,
    HexCoord Coordinate,
    SettlementStage Stage,
    string OwnerCivId,
    SpecializedSiteKind? SiteKind = null,
    string? SiteName = null,
    long SequenceNumber = 0,
    string? PlanetName = null) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "settlement.founded";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.settlement_founded";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when a planetary road is constructed on a hex tile.
/// </summary>
public sealed record RoadBuiltEvent(
    int TurnNumber,
    HexCoord Coordinate,
    int UnitId,
    string OwnerCivId,
    long SequenceNumber = 0,
    string? PlanetName = null) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "road.built";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.road_built";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when a planetary tile improvement is constructed.
/// </summary>
public sealed record ImprovementBuiltEvent(
    int TurnNumber,
    HexCoord Coordinate,
    TileImprovementKind ImprovementKind,
    string OwnerCivId,
    long SequenceNumber = 0,
    string? PlanetName = null) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "improvement.built";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.improvement_built";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when a Technology, Culture, or Law progression node is unlocked.
/// </summary>
public sealed record TechUnlockedEvent(
    int TurnNumber,
    string NodeId,
    string NodeName,
    ProgressionTreeKind Tree,
    ProgressionEra Era,
    int CreditCost,
    long SequenceNumber = 0) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "tech.unlocked";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.tech_unlocked";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when a Colony Ship lands and colonizes a planet or moon in a star system.
/// </summary>
public sealed record PlanetColonizedEvent(
    int TurnNumber,
    HexCoord SystemCoord,
    string PlanetName,
    PlanetBodyKind BodyKind,
    long SequenceNumber = 0) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "planet.colonized";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.planet_colonized";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when deterministic weather simulation changes the active weather state on a planetary tile.
/// </summary>
public sealed record WeatherChangedEvent(
    int TurnNumber,
    HexCoord Coordinate,
    WeatherKind PreviousWeather,
    WeatherKind NewWeather,
    int RemainingTurns,
    long SequenceNumber = 0,
    string? PlanetName = null) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "weather.changed";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.weather_changed";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when the simulation advances to the next turn, capturing the net empire yield delta.
/// </summary>
public sealed record TurnAdvancedEvent(
    int TurnNumber,
    int PreviousTurnNumber,
    ResourceYield NetYieldDelta,
    long SequenceNumber = 0) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "turn.advanced";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.turn_advanced";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when a city building project is added to a city's build queue.
/// </summary>
public sealed record CityBuildingQueuedEvent(
    int TurnNumber,
    HexCoord PlanetCoord,
    HexCoord CityTileCoord,
    CityLandmarkKind LandmarkKind,
    int BuildTurns,
    long SequenceNumber = 0,
    string? PlanetName = null) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "city.building_queued";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.city_building_queued";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}

/// <summary>
/// Emitted when a queued city building project finishes construction at the end of a turn.
/// </summary>
public sealed record CityBuildingCompletedEvent(
    int TurnNumber,
    HexCoord PlanetCoord,
    HexCoord CityTileCoord,
    CityLandmarkKind LandmarkKind,
    long SequenceNumber = 0,
    string? PlanetName = null) : DomainEventBase(SequenceNumber, TurnNumber)
{
    /// <summary>Stable event type identifier.</summary>
    public const string TypeName = "city.building_completed";

    /// <summary>Default localization template key.</summary>
    public const string DefaultLocalizationKey = "chronicle.event.city_building_completed";

    /// <inheritdoc />
    public override string EventType => TypeName;

    /// <inheritdoc />
    public override string LocalizationKey => DefaultLocalizationKey;
}
