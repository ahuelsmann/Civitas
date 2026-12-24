using System.Globalization;
using Civitas.Application.Audio;
using Civitas.Application.Localization;
using Civitas.Application.UndoRedo;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private void JumpToScaleFromAction(MapScale scale)
    {
        if (scale == MapScale.City)
        {
            if (!_sceneBuilder.TrySelectActiveCity(_selectedCoord))
            {
                return;
            }

            _cityStatusMessage = null;
            SyncCityBatchToolMode();
        }
        else if (scale == MapScale.Planet && _cameraRig.ActiveScale == MapScale.City)
        {
            CancelCityBatchPreview();
            if (_sceneBuilder.ActiveCityMap is { } activeCity)
            {
                _selectedCoord = activeCity.PlanetCoord;
            }
        }

        _cameraRig.JumpToScale(scale);
    }

    private void SelectCityToolFromAction(CityBuildTool tool)
    {
        ILocalizationService loc = _compositionRoot.LocalizationService;
        if (TryGetLandmarkForTool(tool, out CityLandmarkKind landmark))
        {
            if (!_sceneBuilder.Session.IsCityBuildingUnlocked(landmark) &&
                _sceneBuilder.Session.ContentCatalog.TryGetCityBuildingByLandmark(landmark, out CityBuildingDefinition? def) &&
                !string.IsNullOrWhiteSpace(def.UnlockTechId))
            {
                _cityStatusMessage = loc.Format(
                    "hud.city.tool_tech_locked",
                    loc.GetCityLandmarkName(landmark),
                    loc.GetTechName(_sceneBuilder.Session.ContentCatalog, def.UnlockTechId));
                return;
            }

            if (_sceneBuilder.ActiveCityMap is { } cityMap)
            {
                if (cityMap.HasLandmark(landmark))
                {
                    _cityStatusMessage = loc.Format("hud.city.tool_already_built", loc.GetCityLandmarkName(landmark));
                    return;
                }

                if (cityMap.IsLandmarkQueued(landmark))
                {
                    _cityStatusMessage = loc.Format("hud.city.tool_already_queued", loc.GetCityLandmarkName(landmark));
                    return;
                }
            }
        }

        _activeCityTool = tool;
        SyncCityBatchToolMode();
        _cityStatusMessage = tool switch
        {
            CityBuildTool.Inspect => loc.Get("hud.city.tool_inspect_selected"),
            CityBuildTool.Demolish => loc.Get("hud.city.tool_clear_selected"),
            _ when IsCityBatchTool(tool) => loc.Format("hud.city.tool_drag_selected", ResolveCityToolDisplayName(tool, loc)),
            _ => loc.Format("hud.city.tool_build_selected", ResolveCityToolDisplayName(tool, loc)),
        };
    }

    private void CancelCityQueueItemFromAction(int queueIndex, CityLandmarkKind expectedLandmark, HexCoord expectedTargetCoord)
    {
        if (_cameraRig.ActiveScale != MapScale.City ||
            !_sceneBuilder.TryCreateCancelQueuedBuildingCommand(
                queueIndex,
                expectedLandmark,
                expectedTargetCoord,
                out CityEditCommand? command,
                out string successMessage) ||
            command is null)
        {
            return;
        }

        CancelCityBatchPreview();
        if (ExecuteUndoableCommand(command, () => _cityStatusMessage = successMessage))
        {
            RefreshHudAndWorld();
        }
    }

    private void MoveCityQueueItemFromAction(int fromIndex, int toIndex, CityLandmarkKind expectedLandmark, HexCoord expectedTargetCoord)
    {
        if (_cameraRig.ActiveScale != MapScale.City ||
            !_sceneBuilder.TryCreateMoveQueuedBuildingCommand(
                fromIndex,
                toIndex,
                expectedLandmark,
                expectedTargetCoord,
                out CityEditCommand? command,
                out string successMessage) ||
            command is null)
        {
            return;
        }

        CancelCityBatchPreview();
        if (ExecuteUndoableCommand(command, () => _cityStatusMessage = successMessage))
        {
            RefreshHudAndWorld();
        }
    }

    private static string ResolveCityToolDisplayName(CityBuildTool tool, ILocalizationService loc) =>
        TryGetLandmarkForTool(tool, out CityLandmarkKind landmark)
            ? loc.GetCityLandmarkName(landmark)
            : tool switch
            {
                CityBuildTool.Road => loc.Get("hud.city.road"),
                CityBuildTool.Residential => loc.Get("hud.city.residential"),
                CityBuildTool.Commercial => loc.Get("hud.city.commercial"),
                CityBuildTool.Industrial => loc.Get("hud.city.industrial"),
                _ => tool.ToString(),
            };

    private void HandleCityLeftClick(Vector2 screenPosition)
    {
        if (IsCityBatchTool(_activeCityTool))
        {
            return;
        }

        if (!_sceneBuilder.TryPickCityHex(_cameraRig.Camera, screenPosition, out HexCoord clickedCoord))
        {
            return;
        }

        _citySelectedCoord = clickedCoord;
        if (_activeCityTool == CityBuildTool.Inspect)
        {
            _ = _sceneBuilder.TryApplyCityTool(CityBuildTool.Inspect, clickedCoord, out _cityStatusMessage);
        }
        else if (_sceneBuilder.TryCreateCityEditCommand(
                     _activeCityTool,
                     clickedCoord,
                     out CityEditCommand? cityCommand,
                     out string successMessage,
                     out string failureMessage) &&
                 cityCommand is not null)
        {
            bool wasUniqueLandmark = IsUniqueLandmarkTool(_activeCityTool);
            bool wasDemolish = _activeCityTool == CityBuildTool.Demolish;
            bool applied = ExecuteUndoableCommand(cityCommand, () =>
            {
                _cityStatusMessage = successMessage;
                if (wasUniqueLandmark)
                {
                    _activeCityTool = CityBuildTool.Inspect;
                }
            });
            if (applied)
            {
                if (!wasUniqueLandmark && !wasDemolish && _audioInitialized)
                {
                    _compositionRoot.AudioService.PlayCue(AudioCue.Build);
                }
            }
            else
            {
                _cityStatusMessage = failureMessage;
            }
        }
        else
        {
            _ = _sceneBuilder.TryApplyCityTool(_activeCityTool, clickedCoord, out _cityStatusMessage);
        }

        _sceneBuilder.Campaign.RefreshSpaceportStatus();
        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private static bool IsUniqueLandmarkTool(CityBuildTool tool) =>
        TryGetLandmarkForTool(tool, out _);

    private static bool TryGetLandmarkForTool(CityBuildTool tool, out CityLandmarkKind landmark)
    {
        switch (tool)
        {
            case CityBuildTool.Granary:
                landmark = CityLandmarkKind.Granary;
                return true;
            case CityBuildTool.Marketplace:
                landmark = CityLandmarkKind.Marketplace;
                return true;
            case CityBuildTool.Workshop:
                landmark = CityLandmarkKind.Workshop;
                return true;
            case CityBuildTool.Library:
                landmark = CityLandmarkKind.Library;
                return true;
            case CityBuildTool.Barracks:
                landmark = CityLandmarkKind.Barracks;
                return true;
            case CityBuildTool.CityWall:
                landmark = CityLandmarkKind.CityWall;
                return true;
            case CityBuildTool.University:
                landmark = CityLandmarkKind.University;
                return true;
            case CityBuildTool.PowerPlant:
                landmark = CityLandmarkKind.PowerPlant;
                return true;
            case CityBuildTool.Spaceport:
                landmark = CityLandmarkKind.Spaceport;
                return true;
            default:
                landmark = CityLandmarkKind.None;
                return false;
        }
    }

    private static bool TryMapCityBuildToolKey(Key keyEventCode, out CityBuildTool tool)
    {
        CityBuildTool? mapped = keyEventCode switch
        {
            Key.V => CityBuildTool.Inspect,
            Key.Key4 => CityBuildTool.Road,
            Key.Key5 => CityBuildTool.Residential,
            Key.Key6 => CityBuildTool.Commercial,
            Key.Key7 => CityBuildTool.Industrial,
            Key.Key8 => CityBuildTool.Granary,
            Key.M => CityBuildTool.Marketplace,
            Key.F => CityBuildTool.Workshop,
            Key.L => CityBuildTool.Library,
            Key.K => CityBuildTool.Barracks,
            Key.C => CityBuildTool.CityWall,
            Key.Y => CityBuildTool.University,
            Key.Key9 => CityBuildTool.PowerPlant,
            Key.P => CityBuildTool.Spaceport,
            Key.X => CityBuildTool.Demolish,
            _ => null,
        };
        tool = mapped ?? default;
        return mapped.HasValue;
    }
}
