using System.Globalization;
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

    private static string BuildSettlementSummary(
        PlanetTurnSession session,
        MapScale scale,
        CityMap? activeCityMap)
    {
        if (scale == MapScale.City && activeCityMap is not null)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"Pop {activeCityMap.Population:N0} · {(activeCityMap.HasSpaceport ? "Spaceport" : "Urban")}");
        }

        int camps = session.CountSettlements(SettlementStage.PioneerCamp);
        int cities = session.CountSettlements(SettlementStage.City);
        int specializedCount = session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId).Count;

        return specializedCount > 0
            ? string.Create(CultureInfo.InvariantCulture, $"Camps {camps} · Cities {cities} · Sites {specializedCount}")
            : string.Create(CultureInfo.InvariantCulture, $"Camps {camps} · Cities {cities}");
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

    private static string FormatStandardYield(ResourceYield yield, bool includeZero = false)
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
        return parts.Count > 0 ? string.Join(" ", parts) : "+0";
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

    private static string FormatDepositSummary(TileResourceDeposit deposit)
    {
        string secondary = deposit.SecondaryKind is { } secKind && deposit.SecondaryYieldPerTurn > 0
            ? string.Create(CultureInfo.InvariantCulture, $" +{deposit.SecondaryYieldPerTurn} {secKind.GetDisplayName()}")
            : string.Empty;
        string spaceportTag = deposit.RequiresSpaceport || deposit.Kind.IsSpace()
            ? " · Spaceport"
            : string.Empty;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{deposit.Flavor.GetDisplayName()} (+{deposit.YieldPerTurn} {deposit.Kind.GetDisplayName()}{secondary}{spaceportTag})");
    }

    private static string ResolveActivePlanetName(MultiScaleCampaignSession campaign) =>
        string.IsNullOrWhiteSpace(campaign.ActivePlanetDescriptor.Name)
            ? "Earth"
            : campaign.ActivePlanetDescriptor.Name;

    private static PlanetBodyKind ResolveActiveBodyKind(MultiScaleCampaignSession campaign) =>
        campaign.Universe.FindPlanetBySeed(campaign.ActivePlanetDescriptor.PlanetSeed)?.BodyKind
        ?? campaign.ActivePlanetSession.BodyKind;
}
