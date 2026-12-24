using Civitas.Application.Audio;
using Civitas.Application.City;
using Civitas.Application.Localization;
using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private readonly CityBatchPlacementSession _cityBatchSession = new();
    private bool _isDraggingCityBatch;
    private Vector2 _cityBatchPressPos;
    private HexCoord? _reclickConfirmCandidate;
    private HexCoord? _citySelectionBeforeBatch;
    private Vector2? _pendingCityRightCancelPos;

    private static bool IsCityBatchTool(CityBuildTool tool) =>
        tool is CityBuildTool.Road
            or CityBuildTool.Residential
            or CityBuildTool.Commercial
            or CityBuildTool.Industrial;

    private static CityBatchToolMode MapToolToBatchMode(CityBuildTool tool) =>
        tool switch
        {
            CityBuildTool.Road => CityBatchToolMode.Road,
            CityBuildTool.Residential => CityBatchToolMode.Residential,
            CityBuildTool.Commercial => CityBatchToolMode.Commercial,
            CityBuildTool.Industrial => CityBatchToolMode.Industrial,
            _ => CityBatchToolMode.None,
        };

    private void SyncCityBatchToolMode()
    {
        CancelCityBatchPreview();
        _cityBatchSession.SetMode(MapToolToBatchMode(_activeCityTool));
        RefreshCityBatchVisualsAndHud();
    }

    private bool TryHandleCityBatchMouseButton(InputEventMouseButton mouseButton)
    {
        if (_cameraRig.ActiveScale != MapScale.City)
        {
            return false;
        }

        if (mouseButton.ButtonIndex == MouseButton.Right)
        {
            if (mouseButton.Pressed)
            {
                if (_cityBatchSession.IsStaged &&
                    !mouseButton.AltPressed &&
                    !Input.IsKeyPressed(Key.Alt))
                {
                    _pendingCityRightCancelPos = mouseButton.Position;
                }
                else
                {
                    _pendingCityRightCancelPos = null;
                }
            }
            else if (_pendingCityRightCancelPos.HasValue)
            {
                Vector2 pressPos = _pendingCityRightCancelPos.Value;
                _pendingCityRightCancelPos = null;
                if (!mouseButton.AltPressed &&
                    !Input.IsKeyPressed(Key.Alt) &&
                    !_chordPanJustUsed &&
                    pressPos.DistanceTo(mouseButton.Position) <= 8.0f)
                {
                    CancelCityBatchPreview(showStatusNotice: true);
                }
            }

            return false;
        }

        if (mouseButton.ButtonIndex != MouseButton.Left || !IsCityBatchTool(_activeCityTool))
        {
            return false;
        }

        if (mouseButton.Pressed)
        {
            GetViewport().GuiReleaseFocus();
            if (!_sceneBuilder.TryPickCityHex(_cameraRig.Camera, mouseButton.Position, out HexCoord anchorCoord) ||
                _sceneBuilder.ActiveCityMap is not { } cityMap)
            {
                CancelCityBatchPreview();
                GetViewport().SetInputAsHandled();
                return true;
            }

            _reclickConfirmCandidate =
                _cityBatchSession.IsStaged &&
                _cityBatchSession.CanConfirm &&
                _cityBatchSession.AnchorCoord == anchorCoord &&
                _cityBatchSession.CursorCoord == anchorCoord
                    ? anchorCoord
                    : null;

            if (!_cityBatchSession.IsStaged && !_isDraggingCityBatch)
            {
                _citySelectionBeforeBatch = _citySelectedCoord;
            }

            _isDraggingCityBatch = true;
            _cityBatchPressPos = mouseButton.Position;
            _cityBatchSession.BeginDrag(cityMap, anchorCoord, _sceneBuilder.Session.Stockpile);
            RefreshCityBatchVisualsAndHud();
            GetViewport().SetInputAsHandled();
            return true;
        }

        if (!_isDraggingCityBatch)
        {
            GetViewport().SetInputAsHandled();
            return true;
        }

        _isDraggingCityBatch = false;
        bool overHud = IsPointOverAnyBlockingUi(mouseButton.Position);
        if (_reclickConfirmCandidate.HasValue &&
            !overHud &&
            _cityBatchPressPos.DistanceTo(mouseButton.Position) <= 8.0f &&
            _sceneBuilder.TryPickCityHex(_cameraRig.Camera, mouseButton.Position, out HexCoord releaseCoord) &&
            releaseCoord == _reclickConfirmCandidate.Value &&
            _sceneBuilder.ActiveCityMap is { } reclickCity)
        {
            _reclickConfirmCandidate = null;
            _cityBatchSession.EndDrag(reclickCity, releaseCoord, _sceneBuilder.Session.Stockpile);
            ConfirmCityBatchPreview();
            GetViewport().SetInputAsHandled();
            return true;
        }

        _reclickConfirmCandidate = null;
        if (_sceneBuilder.ActiveCityMap is { } activeCity)
        {
            HexCoord? candidateEnd =
                !overHud && _sceneBuilder.TryPickCityHex(_cameraRig.Camera, mouseButton.Position, out HexCoord endCoord)
                    ? endCoord
                    : _cityBatchSession.CursorCoord;

            if (candidateEnd is { } finalCoord &&
                _cityBatchSession.EndDrag(activeCity, finalCoord, _sceneBuilder.Session.Stockpile))
            {
                _citySelectedCoord = finalCoord;
            }
            else
            {
                _citySelectedCoord = _citySelectionBeforeBatch;
                _citySelectionBeforeBatch = null;
                _cityBatchSession.Cancel();
            }

            _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        }
        else
        {
            _citySelectedCoord = _citySelectionBeforeBatch;
            _citySelectionBeforeBatch = null;
            _cityBatchSession.Cancel();
        }

        RefreshCityBatchVisualsAndHud();
        GetViewport().SetInputAsHandled();
        return true;
    }

    private bool TryHandleCityBatchMouseMotion(InputEventMouseMotion mouseMotion)
    {
        if (_cameraRig.ActiveScale != MapScale.City)
        {
            return false;
        }

        if (_pendingCityRightCancelPos.HasValue &&
            _pendingCityRightCancelPos.Value.DistanceTo(mouseMotion.Position) > 8.0f)
        {
            _pendingCityRightCancelPos = null;
        }

        if (_pendingCityRightCancelPos.HasValue &&
            (Input.GetMouseButtonMask() & MouseButtonMask.Right) == 0)
        {
            _pendingCityRightCancelPos = null;
        }

        if (_isDraggingCityBatch)
        {
            if ((mouseMotion.ButtonMask & MouseButtonMask.Right) != 0)
            {
                _chordPanJustUsed = true;
                CancelCityBatchPreview();
                return true;
            }

            if ((mouseMotion.ButtonMask & MouseButtonMask.Left) == 0 ||
                _hud.IsLedgerOpen ||
                _pauseMenu.IsOpen ||
                !IsCityBatchTool(_activeCityTool) ||
                _sceneBuilder.ActiveCityMap is not { } cityMap)
            {
                CancelCityBatchPreview();
                return true;
            }

            if (_cityBatchPressPos.DistanceTo(mouseMotion.Position) > 8.0f)
            {
                _reclickConfirmCandidate = null;
            }

            if (!IsPointOverAnyBlockingUi(mouseMotion.Position) &&
                _sceneBuilder.TryPickCityHex(_cameraRig.Camera, mouseMotion.Position, out HexCoord hoveredCoord))
            {
                if (_reclickConfirmCandidate.HasValue && hoveredCoord != _reclickConfirmCandidate.Value)
                {
                    _reclickConfirmCandidate = null;
                }

                _cityBatchSession.UpdateDrag(cityMap, hoveredCoord, _sceneBuilder.Session.Stockpile);
                RefreshCityBatchVisualsAndHud();
            }

            return true;
        }

        if (IsCityBatchTool(_activeCityTool) &&
            !_cityBatchSession.IsStaged &&
            !_hud.IsLedgerOpen &&
            !_pauseMenu.IsOpen &&
            _sceneBuilder.ActiveCityMap is { } activeCity)
        {
            if (!IsPointOverAnyBlockingUi(mouseMotion.Position) &&
                _sceneBuilder.TryPickCityHex(_cameraRig.Camera, mouseMotion.Position, out HexCoord hoverCoord))
            {
                _cityBatchSession.UpdateHover(activeCity, hoverCoord, _sceneBuilder.Session.Stockpile);
            }
            else
            {
                _cityBatchSession.ClearHover();
            }

            RefreshCityBatchVisualsAndHud();
        }

        return false;
    }

    private bool TryHandleCityBatchKey(InputEventKey keyEvent)
    {
        if (_cameraRig.ActiveScale != MapScale.City)
        {
            return false;
        }

        if (_pendingCityRightCancelPos.HasValue &&
            (Input.GetMouseButtonMask() & MouseButtonMask.Right) == 0)
        {
            _pendingCityRightCancelPos = null;
        }

        if (_isDraggingCityBatch)
        {
            if (keyEvent.Keycode == Key.Escape)
            {
                CancelCityBatchPreview(showStatusNotice: true);
                return true;
            }

            if (!_hud.IsLedgerOpen && !_pauseMenu.IsOpen && keyEvent.Keycode is Key.Enter or Key.KpEnter)
            {
                return true;
            }

            return false;
        }

        if (_cityBatchSession.IsStaged)
        {
            if (keyEvent.Keycode == Key.Escape)
            {
                CancelCityBatchPreview(showStatusNotice: true);
                return true;
            }

            if (!_hud.IsLedgerOpen &&
                !_pauseMenu.IsOpen &&
                keyEvent.Keycode is Key.Enter or Key.KpEnter)
            {
                ConfirmCityBatchPreview();
                return true;
            }
        }

        return false;
    }

    private void ConfirmCityBatchPreview()
    {
        if (_cameraRig.ActiveScale != MapScale.City || _sceneBuilder.ActiveCityMap is not { } cityMap)
        {
            return;
        }

        if (!_cityBatchSession.TryBuildConfirmCommand(_sceneBuilder.Session, cityMap.PlanetCoord, out CityEditCommand? cmd) ||
            cmd is null)
        {
            _cityStatusMessage = _compositionRoot.LocalizationService.Get("hud.city.msg_preview_invalid");
            RefreshCityBatchVisualsAndHud();
            return;
        }

        ILocalizationService loc = _compositionRoot.LocalizationService;
        int count = _cityBatchSession.PlannedHexCount;
        ResourceYield cost = _cityBatchSession.PreviewCost;
        string successMessage = _cityBatchSession.ActiveMode == CityBatchToolMode.Road
            ? loc.Format("hud.city.msg_road_segment_built", count, cost.Materials, cost.Credits)
            : loc.Format(
                "hud.city.msg_zone_parcel_built",
                loc.GetCityZoneName(_cityBatchSession.ZonePreview!.Zone),
                count,
                cost.Credits);

        bool applied = ExecuteUndoableCommand(cmd, () =>
        {
            _cityStatusMessage = successMessage;
            _citySelectionBeforeBatch = null;
            _cityBatchSession.Cancel();
        });

        if (applied)
        {
            if (_audioInitialized)
            {
                _compositionRoot.AudioService.PlayCue(AudioCue.Build);
            }
        }
        else
        {
            _cityStatusMessage = loc.Get("hud.city.msg_preview_invalid");
        }

        _sceneBuilder.Campaign.RefreshSpaceportStatus();
        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        RefreshCityBatchVisualsAndHud();
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void CancelCityBatchPreview(bool showStatusNotice = false)
    {
        bool hadStaged = _cityBatchSession.IsStaged;
        bool hadActiveSelection = hadStaged || _isDraggingCityBatch;
        _isDraggingCityBatch = false;
        _reclickConfirmCandidate = null;
        _pendingCityRightCancelPos = null;
        _cityBatchSession.Cancel();

        if (hadActiveSelection)
        {
            _citySelectedCoord = _citySelectionBeforeBatch;
            _citySelectionBeforeBatch = null;
            if (_cameraRig is not null && _cameraRig.ActiveScale == MapScale.City && _sceneBuilder is not null)
            {
                _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
            }
        }

        if (showStatusNotice && hadStaged && _cameraRig is not null && _cameraRig.ActiveScale == MapScale.City)
        {
            _cityStatusMessage = _compositionRoot.LocalizationService.Get("hud.city.msg_preview_cancelled");
        }

        RefreshCityBatchVisualsAndHud();
    }

    private bool IsPointOverAnyBlockingUi(Vector2 screenPosition) =>
        _hud.IsPointOverBlockingHud(screenPosition)
#if DEBUG
        || _developerTools.ContainsPoint(screenPosition)
        || _figureToolbox.GetVisiblePanelRect() is { } tbRect && tbRect.HasPoint(screenPosition)
#endif
        ;

    private void RefreshCityBatchVisualsAndHud()
    {
        if (_cameraRig is null || _sceneBuilder is null || _hud is null)
        {
            return;
        }

        if (_cameraRig.ActiveScale != MapScale.City || _sceneBuilder.ActiveCityMap is null)
        {
            _sceneBuilder.RefreshCityBatchPreview(null, null);
            _hud.UpdateCityPreviewBar(_cameraRig.ActiveScale, _cityBatchSession);
            return;
        }

        if (_pendingCityRightCancelPos.HasValue &&
            (Input.GetMouseButtonMask() & MouseButtonMask.Right) == 0)
        {
            _pendingCityRightCancelPos = null;
        }

        if (_isDraggingCityBatch)
        {
            MouseButtonMask buttons = Input.GetMouseButtonMask();
            if ((buttons & MouseButtonMask.Right) != 0 ||
                (buttons & MouseButtonMask.Left) == 0 ||
                _hud.IsLedgerOpen ||
                _pauseMenu.IsOpen ||
                !IsCityBatchTool(_activeCityTool))
            {
                if ((buttons & MouseButtonMask.Right) != 0)
                {
                    _chordPanJustUsed = true;
                }

                CancelCityBatchPreview();
                return;
            }
        }

        if (!_isDraggingCityBatch &&
            !_cityBatchSession.IsStaged &&
            _cityBatchSession.HasPreview &&
            (_hud.IsLedgerOpen || _pauseMenu.IsOpen || IsPointOverAnyBlockingUi(GetViewport().GetMousePosition())))
        {
            _cityBatchSession.ClearHover();
        }

        _sceneBuilder.RefreshCityBatchPreview(_cityBatchSession.RoadPreview, _cityBatchSession.ZonePreview);
        _hud.UpdateCityPreviewBar(_cameraRig.ActiveScale, _cityBatchSession);
    }
}
