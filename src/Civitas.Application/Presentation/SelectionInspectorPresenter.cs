using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Engine-free presenter translating <see cref="MultiScaleCampaignSession"/> state across
/// <see cref="MapScale.Planet"/>, <see cref="MapScale.StarSystem"/>, <see cref="MapScale.Galaxy"/>,
/// and <see cref="MapScale.City"/> into structured <see cref="SelectionInspectorSnapshot"/> view models.
/// </summary>
[CLSCompliant(false)]
public sealed partial class SelectionInspectorPresenter : ISelectionInspectorPresenter
{
    private readonly ILocalizationService _localization;

    /// <summary>
    /// Initializes a new presenter defaulting to English (<c>en-US</c>).
    /// </summary>
    public SelectionInspectorPresenter()
        : this(new EmbeddedJsonLocalizationService(CivitasLanguage.English))
    {
    }

    /// <summary>
    /// Initializes a new presenter using the supplied <paramref name="localizationService"/>.
    /// </summary>
    public SelectionInspectorPresenter(ILocalizationService localizationService)
    {
        ArgumentNullException.ThrowIfNull(localizationService);
        _localization = localizationService;
    }

    /// <summary>
    /// Builds a <see cref="SelectionInspectorSnapshot"/> for the specified <paramref name="scale"/>
    /// and coordinate without touching any rendering engine types.
    /// </summary>
    public SelectionInspectorSnapshot Inspect(
        MultiScaleCampaignSession campaign,
        MapScale scale,
        HexCoord? selectedCoord,
        bool isFogEnabled = true,
        int? selectedPlanetUnitId = null,
        bool isSettlerSelected = false,
        int? selectedSpaceUnitId = null,
        CityMap? activeCityMap = null,
        string? activeCityToolName = null,
        string? statusNotice = null)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        if (!Enum.IsDefined(scale))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "MapScale must be a defined enum value.");
        }

        string settlementSummary = BuildSettlementSummary(campaign.ActivePlanetSession, scale, activeCityMap);

        return scale switch
        {
            MapScale.City => InspectCity(
                campaign,
                selectedCoord,
                activeCityMap,
                activeCityToolName,
                settlementSummary,
                statusNotice),
            MapScale.StarSystem => InspectStarSystem(
                campaign,
                selectedCoord,
                isFogEnabled,
                selectedSpaceUnitId,
                settlementSummary,
                statusNotice),
            MapScale.Galaxy => InspectGalaxy(
                campaign,
                selectedCoord,
                isFogEnabled,
                selectedSpaceUnitId,
                settlementSummary,
                statusNotice),
            _ => InspectPlanet(
                campaign,
                selectedCoord,
                isFogEnabled,
                selectedPlanetUnitId,
                isSettlerSelected,
                settlementSummary,
                statusNotice),
        };
    }

    private string BuildSettlementSummary(
        PlanetTurnSession session,
        MapScale scale,
        CityMap? activeCityMap)
    {
        if (scale == MapScale.City && activeCityMap is not null)
        {
            string popText = activeCityMap.Population.ToString("N0", _localization.CurrentLanguage.GetCultureInfo());
            string kindTag = activeCityMap.HasSpaceport
                ? _localization.Get("inspector.summary.spaceport")
                : _localization.Get("inspector.summary.urban");
            return _localization.Format("inspector.summary.city", popText, kindTag);
        }

        int camps = session.CountSettlements(SettlementStage.PioneerCamp) + session.CountSettlements(SettlementStage.Outpost);
        int cities = session.CountSettlements(SettlementStage.City);
        int specializedCount = session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId).Count;

        return specializedCount > 0
            ? _localization.Format("inspector.summary.planet_sites", camps, cities, specializedCount)
            : _localization.Format("inspector.summary.planet", camps, cities);
    }

    private static bool TryResolveCanonicalCoord(
        HexMapDimensions dimensions,
        HexCoord coord,
        out HexCoord canonicalCoord)
    {
        (int rawCol, int row) = coord.ToOffset();
        if (!dimensions.IsRowInBounds(row))
        {
            canonicalCoord = default;
            return false;
        }

        int col = dimensions.WrapsEastWest
            ? dimensions.WrapOffsetColumn(rawCol)
            : rawCol;
        if (!dimensions.IsOffsetInBounds(col, row))
        {
            canonicalCoord = default;
            return false;
        }

        canonicalCoord = HexCoord.FromOffset(col, row);
        return true;
    }

    private static string FormatOffset(int col, int row) =>
        string.Create(CultureInfo.InvariantCulture, $"({col}, {row})");

    private static string FormatStandardYield(
        ResourceYield yield,
        bool includeZero = false,
        string separator = " ")
    {
        if (includeZero)
        {
            string core = string.Create(
                CultureInfo.InvariantCulture,
                $"+{yield.Food}F +{yield.Materials}M +{yield.Energy}E +{yield.Credits}C");
            return AppendSpaceResources(core, yield);
        }

        var parts = new List<string>(7);
        if (yield.Food > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.Food}F"));
        if (yield.Materials > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.Materials}M"));
        if (yield.Energy > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.Energy}E"));
        if (yield.Credits > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.Credits}C"));
        if (yield.SpaceMetals > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.SpaceMetals}SM"));
        if (yield.FusionFuel > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.FusionFuel}FF"));
        if (yield.Exotics > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.Exotics}Ex"));
        return parts.Count > 0 ? string.Join(separator, parts) : "+0";
    }

    private static string AppendSpaceResources(string core, ResourceYield yield)
    {
        var extra = new List<string>(3);
        if (yield.SpaceMetals > 0) extra.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.SpaceMetals}SM"));
        if (yield.FusionFuel > 0) extra.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.FusionFuel}FF"));
        if (yield.Exotics > 0) extra.Add(string.Create(CultureInfo.InvariantCulture, $"+{yield.Exotics}Ex"));
        return extra.Count > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{core} {string.Join(" ", extra)}")
            : core;
    }

    private static string GetResourceShortCode(ResourceKind kind) =>
        kind switch
        {
            ResourceKind.Food => "F",
            ResourceKind.Materials => "M",
            ResourceKind.Energy => "E",
            ResourceKind.Credits => "C",
            ResourceKind.SpaceMetals => "SM",
            ResourceKind.FusionFuel => "FF",
            ResourceKind.Exotics => "Ex",
            _ => string.Empty,
        };

    private string FormatDepositSummary(TileResourceDeposit deposit)
    {
        string secondary = deposit.SecondaryKind is { } secKind && deposit.SecondaryYieldPerTurn > 0
            ? string.Create(CultureInfo.InvariantCulture, $" +{deposit.SecondaryYieldPerTurn}{GetResourceShortCode(secKind)}")
            : string.Empty;
        string spaceportTag = deposit.RequiresSpaceport || deposit.Kind.IsSpace()
            ? _localization.Get("inspector.deposit.spaceport")
            : string.Empty;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{_localization.GetDepositFlavorName(deposit.Flavor)} (+{deposit.YieldPerTurn}{GetResourceShortCode(deposit.Kind)}{secondary}{spaceportTag})");
    }

    private string FormatDepositTooltip(TileResourceDeposit deposit)
    {
        string secondary = deposit.SecondaryKind is { } secKind && deposit.SecondaryYieldPerTurn > 0
            ? string.Create(CultureInfo.InvariantCulture, $" +{deposit.SecondaryYieldPerTurn} {_localization.GetResourceName(secKind)}")
            : string.Empty;
        string spaceportTag = deposit.RequiresSpaceport || deposit.Kind.IsSpace()
            ? _localization.Get("inspector.deposit.spaceport")
            : string.Empty;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{_localization.GetDepositFlavorName(deposit.Flavor)} (+{deposit.YieldPerTurn} {_localization.GetResourceName(deposit.Kind)}{secondary}{spaceportTag})");
    }

    private string PropLabel(string keySuffix) =>
        _localization.Get($"inspector.prop.{keySuffix}");

    private string ResolveActivePlanetName(MultiScaleCampaignSession campaign)
    {
        string rawName = string.IsNullOrWhiteSpace(campaign.ActivePlanetDescriptor.Name)
            ? "Earth"
            : campaign.ActivePlanetDescriptor.Name;
        return _localization.GetCelestialBodyName(rawName);
    }

    private static PlanetBodyKind ResolveActiveBodyKind(MultiScaleCampaignSession campaign) =>
        campaign.Universe.FindPlanetBySeed(campaign.ActivePlanetDescriptor.PlanetSeed)?.BodyKind
        ?? campaign.ActivePlanetSession.BodyKind;
}
