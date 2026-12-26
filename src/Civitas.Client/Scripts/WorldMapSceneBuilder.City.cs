using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    public void ClearActiveCitySelection()
    {
        _activeCityPlanetCoord = null;
    }

    public Node3D BuildCityLayer(HexCoord? citySelectedCoord = null)
    {
        bool isPreIndustrial = IsActiveCityPreIndustrial();
        Node3D layer = _cityRenderer.BuildCityLayer(
            ActiveCityMap,
            citySelectedCoord,
            _isGridVisible,
            _isSymbolic2DMode,
            _models,
            _badges2D,
            isPreIndustrial,
            Session.HasFireTechUnlocked);
        _dayNightWeather.AttachCityRoot(layer);
        _dayNightWeather.RefreshCityNightLights(Session, ActiveCityMap, _isSymbolic2DMode);
        return layer;
    }

    public void RefreshCityVisuals(HexCoord? citySelectedCoord = null)
    {
        bool isPreIndustrial = IsActiveCityPreIndustrial();
        _cityRenderer.RefreshCityVisuals(
            ActiveCityMap,
            citySelectedCoord,
            _isGridVisible,
            _isSymbolic2DMode,
            _models,
            _badges2D,
            isPreIndustrial,
            Session.HasFireTechUnlocked);
        _dayNightWeather.RefreshCityNightLights(Session, ActiveCityMap, _isSymbolic2DMode);
    }

    private bool IsActiveCityPreIndustrial()
    {
        if (Session.HasSpaceEraUnlocked())
        {
            return false;
        }

        if (ActiveCityMap is { } cityMap &&
            (cityMap.HasLandmark(CityLandmarkKind.PowerPlant) || cityMap.HasSpaceport))
        {
            return false;
        }

        return true;
    }

    public bool TryPickCityHex(Camera3D camera, Vector2 mousePosition, out HexCoord pickedCoord) =>
        CityMapSceneRenderer.TryPickCityHex(camera, mousePosition, ActiveCityMap, _isSymbolic2DMode, out pickedCoord);

    public Vector3 GetCityFocusCenter() =>
        ActiveCityMap is not null
            ? CityMapSceneRenderer.GetCityCenter(ActiveCityMap)
            : HexGridLayout.GetMapCenter(new HexMapDimensions(CityMap.DefaultWidth, CityMap.DefaultHeight, wrapsEastWest: false), CityMapSceneRenderer.CityHexRadius);

    public bool TrySelectActiveCity(HexCoord? preferredCoord = null)
    {
        if (preferredCoord.HasValue && IsUrbanSettlementTile(preferredCoord.Value))
        {
            _activeCityPlanetCoord = preferredCoord.Value;
            Session.GetOrCreateCityMap(preferredCoord.Value);
            return true;
        }

        if (_activeCityPlanetCoord.HasValue && IsUrbanSettlementTile(_activeCityPlanetCoord.Value))
        {
            Session.GetOrCreateCityMap(_activeCityPlanetCoord.Value);
            return true;
        }

        foreach (int tileIndex in Session.Settlements.Keys)
        {
            HexCoord coord = HexCoord.FromOffset(tileIndex % PlanetDimensions.Width, tileIndex / PlanetDimensions.Width);
            _activeCityPlanetCoord = coord;
            Session.GetOrCreateCityMap(coord);
            return true;
        }

        foreach (SpecializedSiteState site in Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            if (site.Kind is SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity)
            {
                _activeCityPlanetCoord = site.Position;
                Session.GetOrCreateCityMap(site.Position);
                return true;
            }
        }

        _activeCityPlanetCoord = null;
        return false;
    }

    public bool HasSettlementAt(HexCoord coord) =>
        IsUrbanSettlementTile(coord);

    private bool IsUrbanSettlementTile(HexCoord coord)
    {
        if (Session.GetSettlementStage(coord) != SettlementStage.None)
        {
            return true;
        }

        return Session.Sites.TryGetSiteAt(coord, out SpecializedSiteState? site) &&
               string.Equals(site.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal) &&
               site.Kind is SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity;
    }

    public bool TryCreateCityEditCommand(
        CityBuildTool tool,
        HexCoord coord,
        out CityEditCommand? command,
        out string successMessage,
        out string failureMessage)
    {
        command = null;
        successMessage = string.Empty;

        if (!TrySelectActiveCity() || ActiveCityMap is not { } cityMap)
        {
            failureMessage = _localization.Get("hud.city.msg_need_settlement");
            return false;
        }

        if (!cityMap.TryGetTile(coord, out CityTileState existing))
        {
            failureMessage = _localization.Get("hud.city.msg_outside_bounds");
            return false;
        }

        if (tool == CityBuildTool.Inspect)
        {
            failureMessage = FormatCityTileDescription(cityMap, existing, Session.ContentCatalog, _localization);
            return false;
        }

        command = BuildCityEditCommand(tool, cityMap, coord);
        if (command is null)
        {
            failureMessage = _localization.Get("hud.city.msg_unknown_tool");
            return false;
        }

        successMessage = FormatCityToolResultMessage(tool, cityMap, existing, succeeded: true, Session, _localization);
        failureMessage = FormatCityToolResultMessage(tool, cityMap, existing, succeeded: false, Session, _localization);
        return true;
    }

    public bool TryCreateCancelQueuedBuildingCommand(
        int queueIndex,
        CityLandmarkKind expectedLandmark,
        HexCoord expectedTargetCoord,
        out CityEditCommand? command,
        out string successMessage)
    {
        command = null;
        successMessage = string.Empty;
        if (!TrySelectActiveCity() || ActiveCityMap is not { } cityMap ||
            queueIndex < 0 || queueIndex >= cityMap.BuildQueue.Count)
        {
            return false;
        }

        CityBuildQueueItem item = cityMap.BuildQueue[queueIndex];
        if (item.Landmark != expectedLandmark || item.TargetCoord != expectedTargetCoord)
        {
            return false;
        }

        command = CityEditCommand.CancelQueuedBuilding(Session, cityMap.PlanetCoord, queueIndex, item.Landmark, item.TargetCoord);
        successMessage = _localization.Format("hud.city.queue_status_cancelled", _localization.GetCityLandmarkName(item.Landmark));
        return true;
    }

    public bool TryCreateMoveQueuedBuildingCommand(
        int fromIndex,
        int toIndex,
        CityLandmarkKind expectedLandmark,
        HexCoord expectedTargetCoord,
        out CityEditCommand? command,
        out string successMessage)
    {
        command = null;
        successMessage = string.Empty;
        if (!TrySelectActiveCity() || ActiveCityMap is not { } cityMap ||
            fromIndex < 0 || fromIndex >= cityMap.BuildQueue.Count ||
            toIndex < 0 || toIndex >= cityMap.BuildQueue.Count ||
            fromIndex == toIndex)
        {
            return false;
        }

        CityBuildQueueItem item = cityMap.BuildQueue[fromIndex];
        if (item.Landmark != expectedLandmark || item.TargetCoord != expectedTargetCoord)
        {
            return false;
        }

        command = CityEditCommand.MoveQueuedBuilding(Session, cityMap.PlanetCoord, fromIndex, toIndex, item.Landmark, item.TargetCoord);
        successMessage = _localization.Format("hud.city.queue_status_moved", _localization.GetCityLandmarkName(item.Landmark));
        return true;
    }

    public bool TryApplyCityTool(CityBuildTool tool, HexCoord coord, out string statusMessage)
    {
        if (!TrySelectActiveCity() || ActiveCityMap is not { } cityMap)
        {
            statusMessage = _localization.Get("hud.city.msg_need_settlement");
            return false;
        }

        if (!cityMap.TryGetTile(coord, out CityTileState existing))
        {
            statusMessage = _localization.Get("hud.city.msg_outside_bounds");
            return false;
        }

        if (tool == CityBuildTool.Inspect)
        {
            statusMessage = FormatCityTileDescription(cityMap, existing, Session.ContentCatalog, _localization);
            return true;
        }

        CityEditCommand? command = BuildCityEditCommand(tool, cityMap, coord);
        if (command is null)
        {
            statusMessage = _localization.Get("hud.city.msg_unknown_tool");
            return false;
        }

        bool succeeded = command.Execute();
        statusMessage = FormatCityToolResultMessage(tool, cityMap, existing, succeeded, Session, _localization);
        return succeeded;
    }

    private CityEditCommand? BuildCityEditCommand(CityBuildTool tool, CityMap cityMap, HexCoord coord) =>
        tool switch
        {
            CityBuildTool.Road => CityEditCommand.BuildRoad(Session, cityMap.PlanetCoord, coord),
            CityBuildTool.Residential => CityEditCommand.AssignZone(Session, cityMap.PlanetCoord, coord, CityZoneKind.Residential),
            CityBuildTool.Commercial => CityEditCommand.AssignZone(Session, cityMap.PlanetCoord, coord, CityZoneKind.Commercial),
            CityBuildTool.Industrial => CityEditCommand.AssignZone(Session, cityMap.PlanetCoord, coord, CityZoneKind.Industrial),
            CityBuildTool.Granary => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Granary),
            CityBuildTool.Marketplace => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Marketplace),
            CityBuildTool.Workshop => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Workshop),
            CityBuildTool.Library => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Library),
            CityBuildTool.Barracks => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Barracks),
            CityBuildTool.CityWall => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.CityWall),
            CityBuildTool.University => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.University),
            CityBuildTool.PowerPlant => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.PowerPlant),
            CityBuildTool.Spaceport => CityEditCommand.EnqueueBuilding(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Spaceport),
            CityBuildTool.Demolish => CityEditCommand.Demolish(Session, cityMap.PlanetCoord, coord),
            _ => null,
        };

    private static string FormatCityToolResultMessage(
        CityBuildTool tool,
        CityMap cityMap,
        CityTileState existing,
        bool succeeded,
        PlanetTurnSession session,
        ILocalizationService localization)
    {
        switch (tool)
        {
            case CityBuildTool.Road:
                return succeeded
                    ? localization.Get("hud.city.msg_road_built")
                    : (existing.IsEmpty && !cityMap.HasQueuedItemAt(existing.Coord)
                        ? localization.Get("hud.city.msg_road_insufficient")
                        : localization.Get("hud.city.msg_tile_occupied"));

            case CityBuildTool.Residential:
            case CityBuildTool.Commercial:
            case CityBuildTool.Industrial:
                {
                    CityZoneKind zone = tool switch
                    {
                        CityBuildTool.Residential => CityZoneKind.Residential,
                        CityBuildTool.Commercial => CityZoneKind.Commercial,
                        _ => CityZoneKind.Industrial,
                    };
                    string zoneName = localization.GetCityZoneName(zone);
                    return succeeded
                        ? localization.Format("hud.city.msg_zoned", zoneName)
                        : (existing.IsEmpty && !cityMap.HasQueuedItemAt(existing.Coord)
                            ? localization.Format("hud.city.msg_zone_insufficient", zoneName)
                            : localization.Get("hud.city.msg_zone_occupied"));
                }

            case CityBuildTool.Granary:
            case CityBuildTool.Marketplace:
            case CityBuildTool.Workshop:
            case CityBuildTool.Library:
            case CityBuildTool.Barracks:
            case CityBuildTool.CityWall:
            case CityBuildTool.University:
            case CityBuildTool.PowerPlant:
            case CityBuildTool.Spaceport:
                {
                    CityLandmarkKind landmark = tool switch
                    {
                        CityBuildTool.Granary => CityLandmarkKind.Granary,
                        CityBuildTool.Marketplace => CityLandmarkKind.Marketplace,
                        CityBuildTool.Workshop => CityLandmarkKind.Workshop,
                        CityBuildTool.Library => CityLandmarkKind.Library,
                        CityBuildTool.Barracks => CityLandmarkKind.Barracks,
                        CityBuildTool.CityWall => CityLandmarkKind.CityWall,
                        CityBuildTool.University => CityLandmarkKind.University,
                        CityBuildTool.PowerPlant => CityLandmarkKind.PowerPlant,
                        _ => CityLandmarkKind.Spaceport,
                    };
                    string landmarkName = localization.GetCityLandmarkName(landmark);
                    int turns = CityMap.GetLandmarkBuildTurns(landmark, session.ContentCatalog);
                    if (succeeded)
                    {
                        return localization.Format("hud.city.queue_status_queued", landmarkName, turns);
                    }

                    if (!session.IsCityBuildingUnlocked(landmark) &&
                        session.ContentCatalog.TryGetCityBuildingByLandmark(landmark, out Civitas.Core.Catalogs.CityBuildingDefinition? def) &&
                        !string.IsNullOrWhiteSpace(def.UnlockTechId))
                    {
                        return localization.Format(
                            "hud.city.tool_tech_locked",
                            landmarkName,
                            localization.GetTechName(session.ContentCatalog, def.UnlockTechId));
                    }

                    if (cityMap.HasLandmark(landmark))
                    {
                        return localization.Format("hud.city.tool_already_built", landmarkName);
                    }

                    if (cityMap.IsLandmarkQueued(landmark))
                    {
                        return localization.Format("hud.city.tool_already_queued", landmarkName);
                    }

                    if (!existing.IsEmpty || cityMap.HasQueuedItemAt(existing.Coord))
                    {
                        return localization.Get("hud.city.msg_requires_open_hex");
                    }

                    ResourceYield cost = CityMap.GetLandmarkCost(landmark, session.ContentCatalog);
                    return localization.Format(
                        "hud.city.msg_insufficient_cost",
                        CityBuildQueuePresenter.FormatCostVector(cost, localization),
                        landmarkName);
                }

            case CityBuildTool.Demolish:
                return succeeded
                    ? localization.Get("hud.city.msg_cleared")
                    : (existing.Landmark == CityLandmarkKind.TownHall
                        ? localization.Get("hud.city.msg_townhall_immutable")
                        : localization.Get("hud.city.msg_nothing_to_clear"));

            default:
                return localization.Get("hud.city.msg_unknown_tool");
        }
    }

    public static string FormatCityTileDescription(
        CityMap cityMap,
        CityTileState tile,
        Civitas.Core.Catalogs.IGameContentCatalog? contentCatalog,
        ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(cityMap);
        ArgumentNullException.ThrowIfNull(localization);
        bool connected = cityMap.IsConnectedToTownHall(tile.Coord);
        string connLabel = localization.Get(connected ? "hud.city.desc_conn_linked" : "hud.city.desc_conn_unlinked");

        if (tile.Landmark != CityLandmarkKind.None)
        {
            string landmarkName = localization.GetCityLandmarkName(tile.Landmark);
            string effectText = tile.Landmark == CityLandmarkKind.TownHall
                ? localization.Get("hud.city.desc_central_hub")
                : CityBuildQueuePresenter.FormatEffects(
                    CityMap.GetLandmarkBonusYield(tile.Landmark, contentCatalog),
                    CityMap.GetLandmarkDefenseBonus(tile.Landmark, contentCatalog),
                    CityMap.GetLandmarkPopulationBonus(tile.Landmark, contentCatalog),
                    grantsSpaceport: tile.Landmark == CityLandmarkKind.Spaceport,
                    localization);
            return localization.Format("hud.city.desc_landmark", landmarkName, effectText, connLabel);
        }

        if (cityMap.TryGetQueuedItemAt(tile.Coord, out CityBuildQueueItem? queued))
        {
            return localization.Format(
                "hud.city.desc_queued",
                localization.GetCityLandmarkName(queued.Landmark),
                queued.RemainingTurns,
                queued.TotalTurns,
                CityBuildQueuePresenter.FormatCostVector(queued.PaidCost, localization),
                connLabel);
        }

        if (tile.HasRoad)
        {
            return localization.Format("hud.city.desc_road", connLabel);
        }

        if (tile.Zone != CityZoneKind.None)
        {
            return localization.Format(
                "hud.city.desc_zone",
                localization.GetCityZoneName(tile.Zone),
                tile.DevelopmentLevel,
                CityTileState.MaxDevelopmentLevel,
                connLabel);
        }

        return localization.Format("hud.city.desc_open_lot", connLabel);
    }
}
