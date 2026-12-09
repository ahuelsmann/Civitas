using System.Globalization;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private static SelectionInspectorSnapshot InspectCity(
        MultiScaleCampaignSession campaign,
        HexCoord? selectedCoord,
        CityMap? activeCityMap,
        string? activeCityToolName,
        string settlementSummary,
        string? statusNotice)
    {
        string activePlanetName = ResolveActivePlanetName(campaign);

        if (activeCityMap is null)
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.City,
                Title: "City Map",
                Subtitle: activePlanetName,
                CoordBadge: "--",
                SummaryLine: string.Create(CultureInfo.InvariantCulture, $"No active settlement selected. Return to {activePlanetName} [1] and press [B] to settle."),
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: string.Create(CultureInfo.InvariantCulture, $"1 Back to {activePlanetName} · B Settle"),
                StatusNotice: statusNotice);
        }

        PlanetTurnSession session = campaign.ActivePlanetSession;
        SettlementStage stage = session.GetSettlementStage(activeCityMap.PlanetCoord);
        string stageName = stage switch
        {
            SettlementStage.City => "Ancient City",
            SettlementStage.PioneerCamp => "Pioneer Camp",
            _ => session.Sites.TryGetSiteAt(activeCityMap.PlanetCoord, out SpecializedSiteState? urbanSite)
                ? string.Create(CultureInfo.InvariantCulture, $"{urbanSite.Name} ({SpecializedSiteCatalog.GetSpec(urbanSite.Kind).DisplayName})")
                : "Urban Settlement",
        };
        (int pCol, int pRow) = activeCityMap.PlanetCoord.ToOffset();
        ResourceYield cityYield = activeCityMap.CalculateTurnYield();

        HexCoord targetCoord = selectedCoord ?? activeCityMap.TownHallCoord;
        if (!activeCityMap.TryGetTile(targetCoord, out CityTileState tile))
        {
            targetCoord = activeCityMap.TownHallCoord;
            tile = activeCityMap.GetTile(targetCoord);
        }

        (int cCol, int cRow) = tile.Coord.ToOffset();
        string coordBadge = FormatOffset(cCol, cRow);
        bool connected = activeCityMap.IsConnectedToTownHall(tile.Coord);
        string toolLabel = string.IsNullOrWhiteSpace(activeCityToolName) ? "Inspect" : activeCityToolName;

        string title;
        string zoneLabel;
        string buildingLabel;
        string roadStatusLabel;
        string popJobsLabel;
        string parcelYieldLabel;
        string landValueLabel;
        InspectorPropertyTone zoneTone;
        InspectorPropertyTone yieldTone;

        if (tile.Landmark != CityLandmarkKind.None)
        {
            ResourceYield landmarkBonus = CityMap.GetLandmarkBonusYield(tile.Landmark);
            title = tile.Landmark.GetDisplayName();
            zoneLabel = "Civic Landmark";
            zoneTone = InspectorPropertyTone.AccentBrass;
            buildingLabel = tile.Landmark == CityLandmarkKind.TownHall
                ? "Central Hub (Immutable)"
                : tile.Landmark.GetDisplayName();
            roadStatusLabel = tile.HasRoad
                ? "Paved Hub · Origin"
                : connected
                    ? "Connected to Town Hall"
                    : "No Road Link";
            popJobsLabel = ResolveLandmarkPopJobsText(tile.Landmark);
            parcelYieldLabel = tile.Landmark == CityLandmarkKind.TownHall
                ? "+100 Base Pop · Hub"
                : FormatStandardYield(landmarkBonus);
            landValueLabel = tile.Landmark == CityLandmarkKind.TownHall
                ? "Prime Civic Core (100%)"
                : connected
                    ? "High · Active Landmark"
                    : "Unlinked Landmark";
            yieldTone = InspectorPropertyTone.Positive;
        }
        else if (tile.HasRoad)
        {
            title = "Asphalt Road";
            zoneLabel = "Infrastructure";
            zoneTone = InspectorPropertyTone.AccentCyan;
            buildingLabel = "Paved Corridor";
            roadStatusLabel = connected ? "Linked to Town Hall" : "Isolated Road Segment";
            popJobsLabel = "Transit Network";
            parcelYieldLabel = "Connects R/C/I Growth";
            landValueLabel = connected ? "Active Transit (Utility)" : "Isolated Corridor";
            yieldTone = InspectorPropertyTone.AccentCyan;
        }
        else if (tile.Zone != CityZoneKind.None)
        {
            title = string.Create(CultureInfo.InvariantCulture, $"{tile.Zone.GetDisplayName()} Zone");
            zoneLabel = tile.Zone switch
            {
                CityZoneKind.Residential => "Residential (R)",
                CityZoneKind.Commercial => "Commercial (C)",
                CityZoneKind.Industrial => "Industrial (I)",
                _ => tile.Zone.GetDisplayName(),
            };
            zoneTone = InspectorPropertyTone.Positive;
            buildingLabel = string.Create(CultureInfo.InvariantCulture, $"Level {tile.DevelopmentLevel}/{CityTileState.MaxDevelopmentLevel}");
            roadStatusLabel = connected ? "Connected to Town Hall" : "No Road Link (Stalled)";
            popJobsLabel = ResolveZonePopJobsText(activeCityMap, tile.Zone, tile.DevelopmentLevel, connected);
            ResourceYield zoneYield = CalculateZoneParcelYield(activeCityMap, tile.Zone, tile.DevelopmentLevel, connected);
            parcelYieldLabel = connected && tile.DevelopmentLevel > 0
                ? FormatStandardYield(zoneYield)
                : (connected ? "Growing next turn" : "Requires road link");
            landValueLabel = !connected
                ? "Low (Unlinked)"
                : tile.DevelopmentLevel switch
                {
                    >= 3 => "Prime (100% Density)",
                    2 => "High (67% Density)",
                    1 => "Medium (33% Density)",
                    _ => "Developing (0%)",
                };
            yieldTone = connected && tile.DevelopmentLevel > 0 ? InspectorPropertyTone.Positive : InspectorPropertyTone.Muted;
        }
        else
        {
            title = "Unzoned Parcel";
            zoneLabel = "Unzoned";
            zoneTone = InspectorPropertyTone.Muted;
            buildingLabel = "Open Urban Lot";
            roadStatusLabel = connected ? "Adjacent to Road Network" : "No Road Link";
            popJobsLabel = "0 Pop / 0 Jobs";
            parcelYieldLabel = "Ready for Road / Zone";
            landValueLabel = connected ? "Serviced Lot (0% Used)" : "Unserviced Lot (0% Used)";
            yieldTone = InspectorPropertyTone.Muted;
        }

        string subtitle = string.Create(
            CultureInfo.InvariantCulture,
            $"{stageName} ({pCol}, {pRow}) · Tool: {toolLabel}");

        string summary = string.IsNullOrWhiteSpace(statusNotice)
            ? string.Create(CultureInfo.InvariantCulture, $"{zoneLabel} · {roadStatusLabel} · City Yield {FormatStandardYield(cityYield, includeZero: true)}")
            : statusNotice;

        var properties = new List<InspectorPropertyEntry>(7)
        {
            new("Zone", zoneLabel, zoneTone),
            new("Structure", buildingLabel, InspectorPropertyTone.AccentBrass),
            new("Road", roadStatusLabel, connected ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Warning),
            new("Pop / Jobs", popJobsLabel, InspectorPropertyTone.Neutral),
            new("Parcel Yield", parcelYieldLabel, yieldTone),
            new("Land Value", landValueLabel, connected ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted),
            new("City Total", string.Create(CultureInfo.InvariantCulture, $"{FormatStandardYield(cityYield, includeZero: true)} · {(activeCityMap.HasSpaceport ? "Spaceport" : "Urban")}"), InspectorPropertyTone.AccentBrass),
        };

        return new SelectionInspectorSnapshot(
            Scale: MapScale.City,
            Title: title,
            Subtitle: subtitle,
            CoordBadge: coordBadge,
            SummaryLine: summary,
            IsUnexplored: false,
            SettlementSummary: settlementSummary,
            Properties: properties,
            UnitStats: null,
            ControlsHint: string.Create(CultureInfo.InvariantCulture, $"LMB Build/Inspect · RMB Orbit · V Inspect · 4 Road · 5-7 R/C/I · 8/9/P Landmarks · 1 {activePlanetName}"),
            StatusNotice: statusNotice);
    }

    private static string ResolveLandmarkPopJobsText(CityLandmarkKind landmark) =>
        landmark switch
        {
            CityLandmarkKind.TownHall => "+100 Base Pop · Civic Hub",
            CityLandmarkKind.Granary => "+100 Pop · +50/Res",
            CityLandmarkKind.Marketplace => "Commerce Hub (+1C/Com)",
            CityLandmarkKind.Barracks => "Garrison & Unit Training",
            CityLandmarkKind.University => "Academic Research (+5C)",
            CityLandmarkKind.PowerPlant => "Grid Power (+1M/Ind)",
            CityLandmarkKind.Spaceport => "Orbital Launchpad",
            _ => "Civic Staff",
        };

    private static string ResolveZonePopJobsText(
        CityMap cityMap,
        CityZoneKind zone,
        int level,
        bool connected)
    {
        if (!connected)
        {
            return "0 (Needs Road Link)";
        }

        switch (zone)
        {
            case CityZoneKind.Residential:
                {
                    int pop = level switch
                    {
                        0 => 25,
                        1 => 150,
                        2 => 400,
                        3 => 900,
                        _ => 0,
                    };
                    if (level > 0 && cityMap.HasLandmark(CityLandmarkKind.Granary))
                    {
                        pop += 50;
                    }

                    return string.Create(CultureInfo.InvariantCulture, $"{pop:N0} Residents");
                }

            case CityZoneKind.Commercial:
                return level == 0
                    ? "Developing Commerce"
                    : string.Create(CultureInfo.InvariantCulture, $"{level * 40} Commercial Jobs");

            case CityZoneKind.Industrial:
                return level == 0
                    ? "Developing Industry"
                    : string.Create(CultureInfo.InvariantCulture, $"{level * 45} Industrial Jobs");

            default:
                return "0";
        }
    }

    private static ResourceYield CalculateZoneParcelYield(
        CityMap cityMap,
        CityZoneKind zone,
        int level,
        bool connected)
    {
        if (!connected || level <= 0)
        {
            return ResourceYield.Zero;
        }

        return zone switch
        {
            CityZoneKind.Residential => new ResourceYield(food: level + (cityMap.HasLandmark(CityLandmarkKind.Granary) ? 1 : 0)),
            CityZoneKind.Commercial => new ResourceYield(credits: level + (cityMap.HasLandmark(CityLandmarkKind.Marketplace) ? 1 : 0)),
            CityZoneKind.Industrial => new ResourceYield(materials: level + (cityMap.HasLandmark(CityLandmarkKind.PowerPlant) ? 1 : 0)),
            _ => ResourceYield.Zero,
        };
    }
}
