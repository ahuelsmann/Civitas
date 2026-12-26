using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private SelectionInspectorSnapshot InspectCity(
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
                Title: _localization.Get("inspector.city.title"),
                Subtitle: activePlanetName,
                CoordBadge: "--",
                SummaryLine: _localization.Format("inspector.city.no_settlement", activePlanetName),
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: _localization.Format("inspector.city.empty_hint", activePlanetName),
                StatusNotice: statusNotice);
        }

        PlanetTurnSession session = campaign.ActivePlanetSession;
        SettlementStage stage = session.GetSettlementStage(activeCityMap.PlanetCoord);
        string stageName = stage switch
        {
            SettlementStage.City => _localization.Get("inspector.planet.ancient_city"),
            SettlementStage.Outpost => _localization.Get("inspector.planet.tent_outpost"),
            SettlementStage.PioneerCamp => _localization.Get("inspector.planet.pioneer_camp"),
            _ => session.Sites.TryGetSiteAt(activeCityMap.PlanetCoord, out SpecializedSiteState? urbanSite)
                ? string.Create(CultureInfo.InvariantCulture, $"{urbanSite.Name} ({_localization.GetSiteName(session.ContentCatalog, urbanSite.Kind)})")
                : _localization.Get("inspector.city.urban_settlement"),
        };
        (int pCol, int pRow) = activeCityMap.PlanetCoord.ToOffset();
        ResourceYield cityYield = activeCityMap.CalculateTurnYield(session.ContentCatalog);

        HexCoord targetCoord = selectedCoord ?? activeCityMap.TownHallCoord;
        if (!activeCityMap.TryGetTile(targetCoord, out CityTileState tile))
        {
            targetCoord = activeCityMap.TownHallCoord;
            tile = activeCityMap.GetTile(targetCoord);
        }

        (int cCol, int cRow) = tile.Coord.ToOffset();
        string coordBadge = FormatOffset(cCol, cRow);
        bool connected = activeCityMap.IsConnectedToTownHall(tile.Coord);
        string toolLabel = string.IsNullOrWhiteSpace(activeCityToolName)
            ? _localization.Get("hud.city.inspect")
            : activeCityToolName;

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
            ResourceYield landmarkBonus = CityMap.GetLandmarkBonusYield(tile.Landmark, session.ContentCatalog);
            title = _localization.GetCityLandmarkName(tile.Landmark);
            zoneLabel = _localization.Get("inspector.city.civic_landmark");
            zoneTone = InspectorPropertyTone.AccentBrass;
            buildingLabel = tile.Landmark == CityLandmarkKind.TownHall
                ? _localization.Get("inspector.city.central_hub")
                : title;
            roadStatusLabel = tile.HasRoad
                ? _localization.Get("inspector.city.paved_hub")
                : connected
                    ? _localization.Get("inspector.city.connected")
                    : _localization.Get("inspector.city.no_road");
            popJobsLabel = ResolveLandmarkPopJobsText(tile.Landmark, session.ContentCatalog);
            parcelYieldLabel = tile.Landmark == CityLandmarkKind.TownHall
                ? _localization.Get("inspector.city.townhall_yield")
                : FormatStandardYield(landmarkBonus);
            landValueLabel = tile.Landmark == CityLandmarkKind.TownHall
                ? _localization.Get("inspector.city.lv_prime_core")
                : connected
                    ? _localization.Get("inspector.city.lv_high_landmark")
                    : _localization.Get("inspector.city.lv_unlinked_landmark");
            yieldTone = InspectorPropertyTone.Positive;
        }
        else if (tile.HasRoad)
        {
            title = _localization.Get("inspector.city.asphalt_road");
            zoneLabel = _localization.Get("inspector.city.infrastructure");
            zoneTone = InspectorPropertyTone.AccentCyan;
            buildingLabel = _localization.Get("inspector.city.paved_corridor");
            roadStatusLabel = connected
                ? _localization.Get("inspector.city.linked_hall")
                : _localization.Get("inspector.city.isolated_road");
            popJobsLabel = _localization.Get("inspector.city.transit_network");
            parcelYieldLabel = _localization.Get("inspector.city.connects_rci");
            landValueLabel = connected
                ? _localization.Get("inspector.city.active_transit")
                : _localization.Get("inspector.city.isolated_corridor");
            yieldTone = InspectorPropertyTone.AccentCyan;
        }
        else if (tile.Zone != CityZoneKind.None)
        {
            title = _localization.Format("inspector.city.zone_title", _localization.GetCityZoneName(tile.Zone));
            zoneLabel = tile.Zone switch
            {
                CityZoneKind.Residential => _localization.Get("inspector.city.zone_res"),
                CityZoneKind.Commercial => _localization.Get("inspector.city.zone_com"),
                CityZoneKind.Industrial => _localization.Get("inspector.city.zone_ind"),
                _ => _localization.GetCityZoneName(tile.Zone),
            };
            zoneTone = InspectorPropertyTone.Positive;
            buildingLabel = _localization.Format("inspector.city.level_format", tile.DevelopmentLevel, CityTileState.MaxDevelopmentLevel);
            roadStatusLabel = connected
                ? _localization.Get("inspector.city.connected")
                : _localization.Get("inspector.city.no_road_stalled");
            popJobsLabel = ResolveZonePopJobsText(activeCityMap, tile.Zone, tile.DevelopmentLevel, connected);
            ResourceYield zoneYield = CalculateZoneParcelYield(activeCityMap, tile.Zone, tile.DevelopmentLevel, connected);
            parcelYieldLabel = connected && tile.DevelopmentLevel > 0
                ? FormatStandardYield(zoneYield)
                : (connected ? _localization.Get("inspector.city.growing_next_turn") : _localization.Get("inspector.city.requires_road"));
            landValueLabel = !connected
                ? _localization.Get("inspector.city.lv_low")
                : tile.DevelopmentLevel switch
                {
                    >= 3 => _localization.Get("inspector.city.lv_prime"),
                    2 => _localization.Get("inspector.city.lv_high"),
                    1 => _localization.Get("inspector.city.lv_medium"),
                    _ => _localization.Get("inspector.city.lv_developing"),
                };
            yieldTone = connected && tile.DevelopmentLevel > 0 ? InspectorPropertyTone.Positive : InspectorPropertyTone.Muted;
        }
        else if (activeCityMap.TryGetQueuedItemAt(tile.Coord, out CityBuildQueueItem? queuedItem))
        {
            IReadOnlyList<CityBuildQueueEntryPresentation> queueEntries =
                CityBuildQueuePresenter.BuildEntries(activeCityMap, session.ContentCatalog, _localization);
            CityBuildQueueEntryPresentation? matched = null;
            foreach (CityBuildQueueEntryPresentation entry in queueEntries)
            {
                if (entry.TargetCoord == tile.Coord && entry.Landmark == queuedItem.Landmark)
                {
                    matched = entry;
                    break;
                }
            }

            string paidCostText = matched?.CostText ?? CityBuildQueuePresenter.FormatCostVector(queuedItem.PaidCost, _localization);
            string effectsText = matched?.EffectsText ?? FormatStandardYield(CityMap.GetLandmarkBonusYield(queuedItem.Landmark, session.ContentCatalog));
            title = _localization.GetCityLandmarkName(queuedItem.Landmark);
            zoneLabel = _localization.Get("inspector.city.queued_site");
            zoneTone = InspectorPropertyTone.AccentBrass;
            buildingLabel = _localization.Format(
                "inspector.city.queued_detail_turns",
                queuedItem.CompletedTurns,
                queuedItem.TotalTurns,
                queuedItem.RemainingTurns,
                paidCostText);
            roadStatusLabel = connected
                ? _localization.Get("inspector.city.connected")
                : _localization.Get("inspector.city.no_road");
            popJobsLabel = ResolveLandmarkPopJobsText(queuedItem.Landmark, session.ContentCatalog);
            parcelYieldLabel = effectsText;
            landValueLabel = _localization.Get("inspector.city.lv_construction");
            yieldTone = InspectorPropertyTone.AccentBrass;
        }
        else
        {
            title = _localization.Get("inspector.city.unzoned_title");
            zoneLabel = _localization.Get("inspector.city.unzoned_zone");
            zoneTone = InspectorPropertyTone.Muted;
            buildingLabel = _localization.Get("inspector.city.open_lot");
            roadStatusLabel = connected
                ? _localization.Get("inspector.city.adjacent_road")
                : _localization.Get("inspector.city.no_road");
            popJobsLabel = _localization.Get("inspector.city.pop_zero");
            parcelYieldLabel = _localization.Get("inspector.city.ready_for_zone");
            landValueLabel = connected
                ? _localization.Get("inspector.city.serviced_lot")
                : _localization.Get("inspector.city.unserviced_lot");
            yieldTone = InspectorPropertyTone.Muted;
        }

        string subtitle = _localization.Format("inspector.city.subtitle", stageName, pCol, pRow, toolLabel);

        string summary = string.IsNullOrWhiteSpace(statusNotice)
            ? _localization.Format("inspector.city.summary", zoneLabel, roadStatusLabel, FormatStandardYield(cityYield, includeZero: true))
            : statusNotice;

        string cityTotalStatus = activeCityMap.HasSpaceport
            ? _localization.Get("inspector.summary.spaceport")
            : _localization.Get("inspector.summary.urban");

        IReadOnlyList<CityBuildQueueEntryPresentation> presentedQueue =
            CityBuildQueuePresenter.BuildEntries(activeCityMap, session.ContentCatalog, _localization);

        string queueLabel = presentedQueue.Count > 0
            ? string.Join(
                " | ",
                presentedQueue.Select(static e => string.Create(
                    CultureInfo.InvariantCulture,
                    $"#{e.Index + 1} {e.DisplayName} ({e.RemainingTurns}/{e.TotalTurns}t · {e.CostText} -> {e.EffectsText})")))
            : _localization.Get("inspector.city.queue_idle");

        var properties = new List<InspectorPropertyEntry>(9)
        {
            new(PropLabel("Zone"), zoneLabel, zoneTone),
            new(PropLabel("Structure"), buildingLabel, InspectorPropertyTone.AccentBrass),
            new(PropLabel("Road"), roadStatusLabel, connected ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Warning),
            new(PropLabel("PopJobs"), popJobsLabel, InspectorPropertyTone.Neutral),
            new(PropLabel("ParcelYield"), parcelYieldLabel, yieldTone),
            new(PropLabel("LandValue"), landValueLabel, connected ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted),
            new(PropLabel("CityTotal"), _localization.Format("inspector.city.total_format", FormatStandardYield(cityYield, includeZero: true), cityTotalStatus), InspectorPropertyTone.AccentBrass),
            new(PropLabel("BuildQueue"), queueLabel, activeCityMap.BuildQueue.Count > 0 ? InspectorPropertyTone.AccentBrass : InspectorPropertyTone.Muted),
        };

        if (activeCityMap.TryGetQueuedItemAt(tile.Coord, out CityBuildQueueItem? selectedQueued))
        {
            properties.Insert(
                5,
                new(
                    PropLabel("PaidCost"),
                    CityBuildQueuePresenter.FormatCostVector(selectedQueued.PaidCost, _localization),
                    InspectorPropertyTone.AccentBrass));
        }

        string queueTooltip = presentedQueue.Count > 0
            ? string.Join("\n", presentedQueue.Select(static e => string.Create(
                CultureInfo.InvariantCulture,
                $"#{e.Index + 1} {e.DisplayName} ({e.RemainingTurns}/{e.TotalTurns}t · {e.CostText} -> {e.EffectsText})")))
            : queueLabel;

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
            ControlsHint: _localization.Format("inspector.city.hint", activePlanetName),
            StatusNotice: statusNotice,
            HeaderTooltip: string.Create(CultureInfo.InvariantCulture, $"{subtitle}\n{summary}\n{queueTooltip}"));
    }

    private string ResolveLandmarkPopJobsText(
        CityLandmarkKind landmark,
        Civitas.Core.Catalogs.IGameContentCatalog? contentCatalog)
    {
        if (landmark == CityLandmarkKind.TownHall)
        {
            return _localization.Get("inspector.city.lm_townhall");
        }

        string role = landmark switch
        {
            CityLandmarkKind.Granary => _localization.Get("inspector.city.lm_granary"),
            CityLandmarkKind.Marketplace => _localization.Get("inspector.city.lm_market"),
            CityLandmarkKind.Barracks => _localization.Get("inspector.city.lm_barracks"),
            CityLandmarkKind.University => _localization.Get("inspector.city.lm_university"),
            CityLandmarkKind.PowerPlant => _localization.Get("inspector.city.lm_powerplant"),
            CityLandmarkKind.Spaceport => _localization.Get("inspector.city.lm_spaceport"),
            CityLandmarkKind.Library => _localization.Get("inspector.city.lm_library"),
            CityLandmarkKind.Workshop => _localization.Get("inspector.city.lm_workshop"),
            CityLandmarkKind.CityWall => _localization.Get("inspector.city.lm_city_wall"),
            _ => _localization.Get("inspector.city.lm_staff"),
        };

        string effects = CityBuildQueuePresenter.FormatEffects(
            CityMap.GetLandmarkBonusYield(landmark, contentCatalog),
            CityMap.GetLandmarkDefenseBonus(landmark, contentCatalog),
            CityMap.GetLandmarkPopulationBonus(landmark, contentCatalog),
            grantsSpaceport: landmark == CityLandmarkKind.Spaceport,
            _localization);
        return string.Create(CultureInfo.InvariantCulture, $"{role} ({effects})");
    }

    private string ResolveZonePopJobsText(
        CityMap cityMap,
        CityZoneKind zone,
        int level,
        bool connected)
    {
        if (!connected)
        {
            return _localization.Get("inspector.city.needs_road");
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

                    return _localization.Format("inspector.city.residents", pop.ToString("N0", _localization.CurrentLanguage.GetCultureInfo()));
                }

            case CityZoneKind.Commercial:
                return level == 0
                    ? _localization.Get("inspector.city.developing_com")
                    : _localization.Format("inspector.city.com_jobs", level * 40);

            case CityZoneKind.Industrial:
                return level == 0
                    ? _localization.Get("inspector.city.developing_ind")
                    : _localization.Format("inspector.city.ind_jobs", level * 45);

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
            CityZoneKind.Commercial => new ResourceYield(credits: level + (cityMap.HasLandmark(CityLandmarkKind.Marketplace) ? 1 : 0) + (cityMap.HasLandmark(CityLandmarkKind.Library) ? 1 : 0)),
            CityZoneKind.Industrial => new ResourceYield(materials: level + (cityMap.HasLandmark(CityLandmarkKind.PowerPlant) ? 1 : 0) + (cityMap.HasLandmark(CityLandmarkKind.Workshop) ? 1 : 0)),
            _ => ResourceYield.Zero,
        };
    }
}
