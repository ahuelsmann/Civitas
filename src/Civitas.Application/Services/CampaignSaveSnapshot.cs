using Civitas.Application.Presentation;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Services;

/// <summary>
/// Serializable stockpile balances stored inside <see cref="CampaignSaveSnapshot"/>.
/// </summary>
public sealed record StockpileSnapshot(
    int Food,
    int Materials,
    int Energy,
    int Credits,
    int SpaceMetals,
    int FusionFuel,
    int Exotics)
{
    /// <summary>Creates a <see cref="StockpileSnapshot"/> from a live <see cref="ResourceStockpile"/>.</summary>
    public static StockpileSnapshot FromStockpile(ResourceStockpile stockpile)
    {
        ArgumentNullException.ThrowIfNull(stockpile);
        return new StockpileSnapshot(
            stockpile.Get(ResourceKind.Food),
            stockpile.Get(ResourceKind.Materials),
            stockpile.Get(ResourceKind.Energy),
            stockpile.Get(ResourceKind.Credits),
            stockpile.Get(ResourceKind.SpaceMetals),
            stockpile.Get(ResourceKind.FusionFuel),
            stockpile.Get(ResourceKind.Exotics));
    }

    /// <summary>Materializes a live <see cref="ResourceStockpile"/> from this snapshot.</summary>
    public ResourceStockpile ToStockpile() =>
        new(Food, Materials, Energy, Credits, SpaceMetals, FusionFuel, Exotics);
}

/// <summary>Serializable settlement entry captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record SettlementSaveEntry(int Q, int R, SettlementStage Stage);

/// <summary>Serializable specialized site entry captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record SpecializedSiteSaveEntry(
    int Id,
    SpecializedSiteKind Kind,
    string OwnerCivId,
    int Q,
    int R,
    string Name,
    int FoundedTurn,
    bool IsConcealed,
    bool IsRevealedToRivals);

/// <summary>Serializable planetary unit entry captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record PlanetaryUnitSaveEntry(
    int Id,
    UnitKind Kind,
    string OwnerCivId,
    int Q,
    int R,
    int MovementPoints,
    int MaxMovementPoints,
    int ActionPoints,
    int MaxActionPoints,
    int Health,
    bool IsFortified,
    bool IsStealthed,
    int? VisionRadius = null,
    int? MaxHealth = null,
    string? CatalogUnitId = null);

/// <summary>Serializable tile improvement entry captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record TileImprovementSaveEntry(int Q, int R, TileImprovementKind Kind);

/// <summary>Serializable axial hex coordinate entry captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record HexCoordSaveEntry(int Q, int R);

/// <summary>Serializable active weather cell captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record WeatherCellSaveEntry(int Q, int R, WeatherKind Kind, int RemainingTurns);

/// <summary>Serializable terraformed terrain override captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record TerraformedTileSaveEntry(int Q, int R, TerrainKind Terrain);

/// <summary>Serializable modern showcase miniature placement captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record ShowcaseFigureSaveEntry(int Q, int R, ShowcaseFigureKind Kind);

/// <summary>Serializable space unit entry captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record SpaceUnitSaveEntry(
    int Id,
    SpaceUnitKind Kind,
    string OwnerCivId,
    int Q,
    int R,
    int MovementPoints,
    int MaxMovementPoints,
    int VisionRadius,
    MapScale Scale,
    bool AutoExplore,
    bool IsDeployed = false);

/// <summary>Serializable bilateral rival diplomatic relation entry captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record RivalDiplomacySaveEntry(
    string RivalCivilizationId,
    string TargetCivilizationId,
    int RelationScore,
    Civitas.Core.AI.DiplomaticStance Stance,
    int LastUpdatedTurn);

/// <summary>Serializable space unit roster entry for a visited non-home star system.</summary>
public sealed record VisitedStarSystemSpaceUnitsSaveEntry(
    int SystemQ,
    int SystemR,
    IReadOnlyList<SpaceUnitSaveEntry> Units);

/// <summary>Serializable planetary unit roster entry for a non-active planet or colony.</summary>
public sealed record ColonizedPlanetUnitsSaveEntry(
    int SystemQ,
    int SystemR,
    int PlanetQ,
    int PlanetR,
    IReadOnlyList<PlanetaryUnitSaveEntry> Units,
    bool IsColonized = false);

/// <summary>Serializable hex map dimensions captured in <see cref="CampaignSaveSnapshot"/>.</summary>
public sealed record MapDimensionsSaveEntry(int Width, int Height, bool WrapsEastWest)
{
    /// <summary>Converts a <see cref="HexMapDimensions"/> instance to a serializable entry.</summary>
    public static MapDimensionsSaveEntry FromDimensions(HexMapDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        return new MapDimensionsSaveEntry(dimensions.Width, dimensions.Height, dimensions.WrapsEastWest);
    }

    /// <summary>Materializes a <see cref="HexMapDimensions"/> instance from this entry.</summary>
    public HexMapDimensions ToDimensions() => new(Width, Height, WrapsEastWest);
}

/// <summary>Serializable non-empty tile inside a persisted <see cref="CityMap"/>.</summary>
public sealed record CityTileSaveEntry(
    int Q,
    int R,
    bool HasRoad,
    CityZoneKind Zone,
    CityLandmarkKind Landmark,
    int DevelopmentLevel);

/// <summary>Serializable build-queue item inside a persisted <see cref="CityMap"/>.</summary>
public sealed record CityBuildQueueSaveEntry(
    CityLandmarkKind Landmark,
    int TargetQ,
    int TargetR,
    int TotalTurns,
    int RemainingTurns,
    StockpileSnapshot PaidCost);

/// <summary>Serializable <see cref="CityMap"/> interior layout and build queue.</summary>
public sealed record CityMapSaveEntry(
    int PlanetQ,
    int PlanetR,
    int Population,
    bool HasSpaceport,
    IReadOnlyList<CityTileSaveEntry> Tiles,
    IReadOnlyList<CityBuildQueueSaveEntry> BuildQueue);

/// <summary>
/// Versioned, JSON-serializable snapshot of a multi-scale campaign state covering seed, turn, active scale,
/// resource stockpile, settlements, specialized sites, units, progression unlocks, tile improvements, roads, and weather.
/// </summary>
[CLSCompliant(false)]
public sealed partial record CampaignSaveSnapshot(
    int FormatVersion,
    ulong SeedValue,
    int TurnNumber,
    MapScale ActiveScale,
    StockpileSnapshot Stockpile,
    IReadOnlyList<SettlementSaveEntry> Settlements,
    IReadOnlyList<SpecializedSiteSaveEntry> SpecializedSites,
    IReadOnlyList<PlanetaryUnitSaveEntry> Units,
    IReadOnlyList<string> UnlockedProgressionNodeIds,
    IReadOnlyList<TileImprovementSaveEntry> Improvements,
    IReadOnlyList<HexCoordSaveEntry> RoadTiles,
    IReadOnlyList<WeatherCellSaveEntry> ActiveWeather)
{
    /// <summary>Current save schema version written by <see cref="JsonCampaignSaveService"/>.</summary>
    public const int CurrentFormatVersion = 2;

    /// <summary>Optional galactic coordinate of the active star system.</summary>
    public HexCoordSaveEntry? ActiveStarSystemCoord { get; init; }

    /// <summary>Optional star-system coordinate of the active planet or moon.</summary>
    public HexCoordSaveEntry? ActivePlanetCoord { get; init; }

    /// <summary>Whether the active planet was colonized in its star system.</summary>
    public bool IsActivePlanetColonized { get; init; }

    /// <summary>Whether the active planetary session has an operational spaceport.</summary>
    public bool HasSpaceport { get; init; }

    /// <summary>Whether the homeworld has an operational spaceport.</summary>
    public bool HomeHasSpaceport { get; init; }

    /// <summary>Optional active-planet Fire research turn progress (0..5).</summary>
    public int? FireResearchProgressTurns { get; init; }

    /// <summary>Optional unlocked progression node IDs on the homeworld when saving while viewing an off-world colony.</summary>
    public IReadOnlyList<string>? HomeUnlockedProgressionNodeIds { get; init; }

    /// <summary>Optional active planet stockpile when viewing a non-homeworld body.</summary>
    public StockpileSnapshot? ActivePlanetStockpile { get; init; }

    /// <summary>Optional terraformed terrain overrides relative to deterministic generation.</summary>
    public IReadOnlyList<TerraformedTileSaveEntry>? TerraformedTiles { get; init; }

    /// <summary>Optional planetary map dimensions used for this campaign.</summary>
    public MapDimensionsSaveEntry? PlanetDimensions { get; init; }

    /// <summary>Optional outer-system planetary map dimensions used for this campaign.</summary>
    public MapDimensionsSaveEntry? OuterPlanetDimensions { get; init; }

    /// <summary>Optional star-system map dimensions used for this campaign.</summary>
    public MapDimensionsSaveEntry? StarSystemDimensions { get; init; }

    /// <summary>Optional galactic map dimensions used for this campaign.</summary>
    public MapDimensionsSaveEntry? GalaxyDimensions { get; init; }

    /// <summary>Optional rival nation count configured for the homeworld.</summary>
    public int? RivalCount { get; init; }

    /// <summary>Optional active-planet showcase miniature placements captured by the client.</summary>
    public IReadOnlyList<ShowcaseFigureSaveEntry>? ShowcaseFigures { get; init; }

    /// <summary>Optional catalog archetype identifier of the active planetary body.</summary>
    public string? ActivePlanetArchetypeId { get; init; }

    /// <summary>Optional procedural <see cref="PlanetKind"/> of the active planetary body.</summary>
    public PlanetKind? ActivePlanetKind { get; init; }

    /// <summary>Optional <see cref="PlanetBodyKind"/> of the active planetary body.</summary>
    public PlanetBodyKind? ActivePlanetBodyKind { get; init; }

    /// <summary>Optional deterministic FNV-1a hash of the un-terraformed base planetary map.</summary>
    [CLSCompliant(false)]
    public ulong? ActivePlanetBaseTerrainHash { get; init; }

    /// <summary>Optional active-system spacecraft captured for the home star system.</summary>
    public IReadOnlyList<SpaceUnitSaveEntry>? HomeStarSystemUnits { get; init; }

    /// <summary>Optional active-system spacecraft captured for the galactic sector.</summary>
    public IReadOnlyList<SpaceUnitSaveEntry>? GalaxyUnits { get; init; }

    /// <summary>Optional homeworld planetary units captured when saving while viewing an off-world body.</summary>
    public IReadOnlyList<PlanetaryUnitSaveEntry>? HomePlanetUnits { get; init; }

    /// <summary>Optional bilateral rival diplomatic relations captured for the homeworld.</summary>
    public IReadOnlyList<RivalDiplomacySaveEntry>? HomeRivalDiplomacy { get; init; }

    /// <summary>Optional space unit rosters captured for visited outer star systems.</summary>
    public IReadOnlyList<VisitedStarSystemSpaceUnitsSaveEntry>? OuterStarSystemUnits { get; init; }

    /// <summary>Optional planetary unit rosters captured for colonized or materialized off-world bodies.</summary>
    public IReadOnlyList<ColonizedPlanetUnitsSaveEntry>? OtherPlanetUnits { get; init; }

    /// <summary>Optional persisted city interior maps and build queues for the active planet.</summary>
    public IReadOnlyList<CityMapSaveEntry>? CityMaps { get; init; }

    /// <summary>Optional persisted city interior maps and build queues for the homeworld when saving off-world.</summary>
    public IReadOnlyList<CityMapSaveEntry>? HomeCityMaps { get; init; }

    /// <summary>
    /// Captures a deterministic <see cref="CampaignSaveSnapshot"/> from a live <see cref="MultiScaleCampaignSession"/>.
    /// </summary>
    public static CampaignSaveSnapshot FromCampaign(MultiScaleCampaignSession campaign)
    {
        ArgumentNullException.ThrowIfNull(campaign);

        PlanetTurnSession session = campaign.ActivePlanetSession;
        IReadOnlyList<SettlementSaveEntry> settlements = CaptureSettlements(session);
        IReadOnlyList<SpecializedSiteSaveEntry> sites = CaptureSpecializedSites(session);
        List<PlanetaryUnitSaveEntry> units = CapturePlanetaryUnits(session.Units);
        IReadOnlyList<TileImprovementSaveEntry> improvements = CaptureImprovements(session);
        IReadOnlyList<TerraformedTileSaveEntry> terraformed = CaptureTerraformedTiles(session, campaign.ActivePlanetMap);
        IReadOnlyList<HexCoordSaveEntry> roads = CaptureRoads(session);
        IReadOnlyList<WeatherCellSaveEntry> weather = CaptureWeather(session);

        return new CampaignSaveSnapshot(
            CurrentFormatVersion,
            campaign.WorldSeed.Value,
            campaign.TurnNumber,
            campaign.ActiveScale,
            StockpileSnapshot.FromStockpile(campaign.EmpireStockpile),
            settlements,
            sites,
            units.AsReadOnly(),
            Array.AsReadOnly([.. session.Progression.UnlockedNodeIds]),
            improvements,
            roads,
            weather)
        {
            ActiveStarSystemCoord = new HexCoordSaveEntry(campaign.ActiveStarSystemCoord.Q, campaign.ActiveStarSystemCoord.R),
            ActivePlanetCoord = new HexCoordSaveEntry(campaign.ActivePlanetCoord.Q, campaign.ActivePlanetCoord.R),
            IsActivePlanetColonized = campaign.ActiveStarSystemSession.ColonizedPlanets.ContainsKey(campaign.ActivePlanetCoord),
            HasSpaceport = session.HasManualSpaceport,
            HomeHasSpaceport = campaign.HomePlanetSession.HasManualSpaceport,
            FireResearchProgressTurns = session.FireResearchProgressTurns > 0 ? session.FireResearchProgressTurns : null,
            HomeUnlockedProgressionNodeIds = campaign.IsOnHomePlanet ? null : Array.AsReadOnly([.. campaign.HomePlanetSession.Progression.UnlockedNodeIds]),
            ActivePlanetStockpile = campaign.IsOnHomePlanet ? null : StockpileSnapshot.FromStockpile(session.Stockpile),
            TerraformedTiles = terraformed,
            PlanetDimensions = MapDimensionsSaveEntry.FromDimensions(campaign.PlanetDimensions),
            OuterPlanetDimensions = MapDimensionsSaveEntry.FromDimensions(campaign.OuterPlanetDimensions),
            StarSystemDimensions = MapDimensionsSaveEntry.FromDimensions(campaign.StarSystemDimensions),
            GalaxyDimensions = MapDimensionsSaveEntry.FromDimensions(campaign.GalaxyDimensions),
            RivalCount = campaign.HomePlanetSession.RivalNations.Count,
            ActivePlanetArchetypeId = campaign.ActivePlanetMap.PlanetArchetypeId,
            ActivePlanetKind = campaign.ActivePlanetDescriptor.Kind,
            ActivePlanetBodyKind = campaign.ActivePlanetSession.BodyKind,
            ActivePlanetBaseTerrainHash = ComputePlanetMapSignature(campaign.ActivePlanetMap),
            HomeStarSystemUnits = CaptureSpaceUnits(campaign.HomeStarSystemSession.Units).AsReadOnly(),
            GalaxyUnits = CaptureSpaceUnits(campaign.GalaxySession.Units).AsReadOnly(),
            HomePlanetUnits = campaign.IsOnHomePlanet ? null : CapturePlanetaryUnits(campaign.HomePlanetSession.Units).AsReadOnly(),
            HomeRivalDiplomacy = CaptureRivalDiplomacy(campaign.HomePlanetSession.RivalNations).AsReadOnly(),
            OuterStarSystemUnits = CaptureOuterStarSystemUnits(campaign).AsReadOnly(),
            OtherPlanetUnits = CaptureOtherPlanetUnits(campaign).AsReadOnly(),
            CityMaps = CaptureCityMaps(session),
            HomeCityMaps = campaign.IsOnHomePlanet ? null : CaptureCityMaps(campaign.HomePlanetSession),
            NonActivePlanetSurfaces = CaptureNonActivePlanetSurfaces(campaign),
        };
    }

    private static List<PlanetaryUnitSaveEntry> CapturePlanetaryUnits(IReadOnlyList<PlanetaryUnitState> sourceUnits)
    {
        var entries = new List<PlanetaryUnitSaveEntry>(sourceUnits.Count);
        foreach (PlanetaryUnitState unit in sourceUnits)
        {
            entries.Add(new PlanetaryUnitSaveEntry(
                unit.Id,
                unit.Kind,
                unit.OwnerCivId,
                unit.Position.Q,
                unit.Position.R,
                unit.MovementPoints,
                unit.MaxMovementPoints,
                unit.ActionPoints,
                unit.MaxActionPoints,
                unit.Health,
                unit.IsFortified,
                unit.IsStealthed,
                unit.VisionRadius,
                unit.MaxUnitHealth,
                unit.CatalogUnitId));
        }

        return entries;
    }

    private static List<RivalDiplomacySaveEntry> CaptureRivalDiplomacy(IReadOnlyList<Civitas.Core.AI.RivalNationState> rivals)
    {
        var entries = new List<RivalDiplomacySaveEntry>();
        foreach (Civitas.Core.AI.RivalNationState rival in rivals)
        {
            foreach (Civitas.Core.AI.DiplomaticRelation rel in rival.Diplomacy.Values)
            {
                entries.Add(new RivalDiplomacySaveEntry(
                    rival.CivilizationId,
                    rel.TargetCivilizationId,
                    rel.RelationScore,
                    rel.Stance,
                    rel.LastUpdatedTurn));
            }
        }

        return entries;
    }

    private static List<VisitedStarSystemSpaceUnitsSaveEntry> CaptureOuterStarSystemUnits(MultiScaleCampaignSession campaign)
    {
        var entries = new List<VisitedStarSystemSpaceUnitsSaveEntry>();
        foreach ((HexCoord systemCoord, StarSystemTurnSession system) in campaign.GalaxySession.VisitedStarSystems)
        {
            if (systemCoord == campaign.GalaxySession.Map.HomeSystemCoord || system.Units.Count == 0)
            {
                continue;
            }

            entries.Add(new VisitedStarSystemSpaceUnitsSaveEntry(
                systemCoord.Q,
                systemCoord.R,
                CaptureSpaceUnits(system.Units)));
        }

        return entries;
    }

    private static List<ColonizedPlanetUnitsSaveEntry> CaptureOtherPlanetUnits(MultiScaleCampaignSession campaign)
    {
        var entries = new List<ColonizedPlanetUnitsSaveEntry>();
        foreach ((HexCoord systemCoord, StarSystemTurnSession system) in campaign.GalaxySession.VisitedStarSystems)
        {
            foreach (ColonizedBody body in system.EnumerateMaterializedPlanetSurfaces())
            {
                if (ReferenceEquals(body.Session, campaign.ActivePlanetSession) ||
                    ReferenceEquals(body.Session, campaign.HomePlanetSession) ||
                    body.Session.Units.Count == 0)
                {
                    continue;
                }

                entries.Add(new ColonizedPlanetUnitsSaveEntry(
                    systemCoord.Q,
                    systemCoord.R,
                    body.Descriptor.SystemCoord.Q,
                    body.Descriptor.SystemCoord.R,
                    CapturePlanetaryUnits(body.Session.Units),
                    system.ColonizedPlanets.ContainsKey(body.Descriptor.SystemCoord)));
            }
        }

        return entries;
    }

    private static List<SpaceUnitSaveEntry> CaptureSpaceUnits(IReadOnlyList<SpaceUnitState> units)
    {
        var entries = new List<SpaceUnitSaveEntry>(units.Count);
        foreach (SpaceUnitState unit in units)
        {
            entries.Add(new SpaceUnitSaveEntry(
                unit.Id,
                unit.Kind,
                unit.OwnerCivId,
                unit.Position.Q,
                unit.Position.R,
                unit.MovementPoints,
                unit.MaxMovementPoints,
                unit.VisionRadius,
                unit.Scale,
                unit.AutoExplore,
                unit.IsDeployed));
        }

        return entries;
    }

    internal static ulong ComputePlanetMapSignature(PlanetMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        ulong hash = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;

        void MixUInt(uint value)
        {
            hash ^= value;
            hash *= prime;
        }

        MixUInt(unchecked((uint)map.Dimensions.Width));
        MixUInt(unchecked((uint)map.Dimensions.Height));
        MixUInt(map.Dimensions.WrapsEastWest ? 1U : 0U);
        MixUInt(unchecked((uint)map.Kind));
        if (!string.IsNullOrEmpty(map.PlanetArchetypeId))
        {
            foreach (char ch in map.PlanetArchetypeId)
            {
                MixUInt(ch);
            }
        }

        foreach (TerrainKind tile in map.TerrainTiles)
        {
            MixUInt(unchecked((uint)tile));
        }

        return hash;
    }
}
