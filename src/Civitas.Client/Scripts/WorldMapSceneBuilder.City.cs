using System.Globalization;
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
        Node3D layer = _cityRenderer.BuildCityLayer(ActiveCityMap, citySelectedCoord, _isGridVisible, _isSymbolic2DMode, _models, _badges2D);
        _dayNightWeather.AttachCityRoot(layer);
        _dayNightWeather.RefreshCityNightLights(Session, ActiveCityMap, _isSymbolic2DMode);
        return layer;
    }

    public void RefreshCityVisuals(HexCoord? citySelectedCoord = null)
    {
        _cityRenderer.RefreshCityVisuals(ActiveCityMap, citySelectedCoord, _isGridVisible, _isSymbolic2DMode, _models, _badges2D);
        _dayNightWeather.RefreshCityNightLights(Session, ActiveCityMap, _isSymbolic2DMode);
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
            failureMessage = "Found a settlement first to build inside the City Map.";
            return false;
        }

        if (!cityMap.TryGetTile(coord, out CityTileState existing))
        {
            failureMessage = "Target hex is outside city boundaries.";
            return false;
        }

        if (tool == CityBuildTool.Inspect)
        {
            failureMessage = FormatCityTileDescription(cityMap, existing);
            return false;
        }

        command = BuildCityEditCommand(tool, cityMap, coord);
        if (command is null)
        {
            failureMessage = "Unknown build tool.";
            return false;
        }

        successMessage = FormatCityToolResultMessage(tool, cityMap, existing, succeeded: true);
        failureMessage = FormatCityToolResultMessage(tool, cityMap, existing, succeeded: false);
        return true;
    }

    public bool TryApplyCityTool(CityBuildTool tool, HexCoord coord, out string statusMessage)
    {
        if (!TrySelectActiveCity() || ActiveCityMap is not { } cityMap)
        {
            statusMessage = "Found a settlement first to build inside the City Map.";
            return false;
        }

        if (!cityMap.TryGetTile(coord, out CityTileState existing))
        {
            statusMessage = "Target hex is outside city boundaries.";
            return false;
        }

        if (tool == CityBuildTool.Inspect)
        {
            statusMessage = FormatCityTileDescription(cityMap, existing);
            return true;
        }

        CityEditCommand? command = BuildCityEditCommand(tool, cityMap, coord);
        if (command is null)
        {
            statusMessage = "Unknown build tool.";
            return false;
        }

        bool succeeded = command.Execute();
        statusMessage = FormatCityToolResultMessage(tool, cityMap, existing, succeeded);
        return succeeded;
    }

    private CityEditCommand? BuildCityEditCommand(CityBuildTool tool, CityMap cityMap, HexCoord coord) =>
        tool switch
        {
            CityBuildTool.Road => CityEditCommand.BuildRoad(Session, cityMap.PlanetCoord, coord),
            CityBuildTool.Residential => CityEditCommand.AssignZone(Session, cityMap.PlanetCoord, coord, CityZoneKind.Residential),
            CityBuildTool.Commercial => CityEditCommand.AssignZone(Session, cityMap.PlanetCoord, coord, CityZoneKind.Commercial),
            CityBuildTool.Industrial => CityEditCommand.AssignZone(Session, cityMap.PlanetCoord, coord, CityZoneKind.Industrial),
            CityBuildTool.Granary => CityEditCommand.BuildLandmark(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Granary),
            CityBuildTool.Marketplace => CityEditCommand.BuildLandmark(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Marketplace),
            CityBuildTool.Barracks => CityEditCommand.BuildLandmark(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Barracks),
            CityBuildTool.University => CityEditCommand.BuildLandmark(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.University),
            CityBuildTool.PowerPlant => CityEditCommand.BuildLandmark(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.PowerPlant),
            CityBuildTool.Spaceport => CityEditCommand.BuildLandmark(Session, cityMap.PlanetCoord, coord, CityLandmarkKind.Spaceport),
            CityBuildTool.Demolish => CityEditCommand.Demolish(Session, cityMap.PlanetCoord, coord),
            _ => null,
        };

    private static string FormatCityToolResultMessage(
        CityBuildTool tool,
        CityMap cityMap,
        CityTileState existing,
        bool succeeded)
    {
        switch (tool)
        {
            case CityBuildTool.Road:
                return succeeded
                    ? "Paved Road (-1 Mat, -2 Cr)."
                    : (existing.IsEmpty
                        ? "Insufficient resources for Road (need 1 Mat, 2 Cr)."
                        : "Tile is already occupied.");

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
                    return succeeded
                        ? string.Create(CultureInfo.InvariantCulture, $"Zoned {zone.GetDisplayName()} (-4 Cr).")
                        : (existing.IsEmpty
                            ? string.Create(CultureInfo.InvariantCulture, $"Insufficient Credits for {zone.GetDisplayName()} zone (need 4 Cr).")
                            : "Clear road/landmark/zone before zoning.");
                }

            case CityBuildTool.Granary:
            case CityBuildTool.Marketplace:
            case CityBuildTool.Barracks:
            case CityBuildTool.University:
            case CityBuildTool.PowerPlant:
            case CityBuildTool.Spaceport:
                {
                    CityLandmarkKind landmark = tool switch
                    {
                        CityBuildTool.Granary => CityLandmarkKind.Granary,
                        CityBuildTool.Marketplace => CityLandmarkKind.Marketplace,
                        CityBuildTool.Barracks => CityLandmarkKind.Barracks,
                        CityBuildTool.University => CityLandmarkKind.University,
                        CityBuildTool.PowerPlant => CityLandmarkKind.PowerPlant,
                        _ => CityLandmarkKind.Spaceport,
                    };
                    if (succeeded)
                    {
                        return landmark == CityLandmarkKind.Spaceport
                            ? "Built Spaceport! Orbital & space extraction unlocked."
                            : string.Create(CultureInfo.InvariantCulture, $"Constructed {landmark.GetDisplayName()}.");
                    }

                    if (cityMap.HasLandmark(landmark))
                    {
                        return string.Create(CultureInfo.InvariantCulture, $"{landmark.GetDisplayName()} already built in this city.");
                    }

                    if (!existing.IsEmpty)
                    {
                        return "Landmark requires an open empty hex.";
                    }

                    ResourceYield cost = CityMap.GetLandmarkCost(landmark);
                    return string.Create(
                        CultureInfo.InvariantCulture,
                        $"Need {cost.Materials} Mat, {cost.Energy} Eng, {cost.Credits} Cr for {landmark.GetDisplayName()}.");
                }

            case CityBuildTool.Demolish:
                return succeeded
                    ? "Cleared city tile."
                    : (existing.Landmark == CityLandmarkKind.TownHall
                        ? "Town Hall is immutable."
                        : "Nothing to clear on this tile.");

            default:
                return "Unknown build tool.";
        }
    }

    public static string FormatCityTileDescription(CityMap cityMap, CityTileState tile)
    {
        ArgumentNullException.ThrowIfNull(cityMap);
        bool connected = cityMap.IsConnectedToTownHall(tile.Coord);
        string connLabel = connected ? "Connected" : "No Road Link";

        if (tile.Landmark != CityLandmarkKind.None)
        {
            ResourceYield bonus = CityMap.GetLandmarkBonusYield(tile.Landmark);
            string bonusText = tile.Landmark == CityLandmarkKind.TownHall
                ? "Central Hub"
                : string.Create(CultureInfo.InvariantCulture, $"+{bonus.Food}F +{bonus.Materials}M +{bonus.Energy}E +{bonus.Credits}C");
            return string.Create(CultureInfo.InvariantCulture, $"{tile.Landmark.GetDisplayName()} · {bonusText} · {connLabel}");
        }

        if (tile.HasRoad)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Asphalt Road · {connLabel} to Town Hall");
        }

        if (tile.Zone != CityZoneKind.None)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{tile.Zone.GetDisplayName()} Zone (Lv {tile.DevelopmentLevel}/{CityTileState.MaxDevelopmentLevel}) · {connLabel}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"Open Urban Lot · {connLabel}");
    }
}
