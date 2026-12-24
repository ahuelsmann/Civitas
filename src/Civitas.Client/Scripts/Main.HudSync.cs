using Civitas.Application.Presentation;
using Civitas.Application.Settings;
#if DEBUG
using Civitas.Application.Services;
#endif
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private int _lastUiScaleScreen = -1;
    private Vector2I _lastUiScaleWindowSize;
    private int _lastAppliedUiScalePercent = UserSettings.DefaultUiScalePercent;

    private void InitializeResponsiveUiScale()
    {
        if (GetTree()?.Root is not Window root)
        {
            return;
        }

        root.Theme = CivitasUiTheme.SharedHudTheme;
        root.SizeChanged += ApplyResponsiveUiScale;
        ApplyResponsiveUiScale();
    }

    private void TeardownResponsiveUiScale()
    {
        if (GetTree()?.Root is Window root)
        {
            root.SizeChanged -= ApplyResponsiveUiScale;
        }
    }

    private void SyncResponsiveUiScaleIfChanged()
    {
        if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        int screen = DisplayServer.WindowGetCurrentScreen();
        Vector2I windowSize = DisplayServer.WindowGetSize();
        int uiScalePercent = GetEffectiveUiScalePercent();
        if (screen != _lastUiScaleScreen || windowSize != _lastUiScaleWindowSize || uiScalePercent != _lastAppliedUiScalePercent)
        {
            ApplyResponsiveUiScale(uiScalePercent);
        }
    }

    private int GetEffectiveUiScalePercent()
    {
        UserSettings baseline = GetCurrentSettingsSnapshot();
        UserSettings effective = _pauseMenu is not null
            ? _pauseMenu.ApplyActiveSliderValue(baseline)
            : baseline;
        return effective.UiScalePercent;
    }

    private void ApplyResponsiveUiScale() =>
        ApplyResponsiveUiScale(GetEffectiveUiScalePercent());

    private void ApplyResponsiveUiScale(int uiScalePercent)
    {
        if (!IsInsideTree() || GetTree()?.Root is not Window root)
        {
            return;
        }

        if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            if (MathF.Abs(root.ContentScaleFactor - UiScaleCalculator.DefaultScale) > 0.01f)
            {
                root.ContentScaleFactor = UiScaleCalculator.DefaultScale;
            }

            return;
        }

        int screen = DisplayServer.WindowGetCurrentScreen();
        float screenScale = DisplayServer.ScreenGetScale(screen);
        int screenDpi = DisplayServer.ScreenGetDpi(screen);
        Vector2I windowSize = DisplayServer.WindowGetSize();
        int normalizedPercent = UserSettings.NormalizeUiScalePercent(uiScalePercent);
        _lastUiScaleScreen = screen;
        _lastUiScaleWindowSize = windowSize;
        _lastAppliedUiScalePercent = normalizedPercent;
        float targetScale = UiScaleCalculator.CalculateContentScaleFactor(
            screenScale,
            screenDpi,
            windowSize.X,
            windowSize.Y,
            normalizedPercent);

        if (MathF.Abs(root.ContentScaleFactor - targetScale) > 0.01f)
        {
            root.ContentScaleFactor = targetScale;
        }
    }

    private void RefreshHudAndWorld()
    {
        _sceneBuilder.Campaign.RefreshSpaceportStatus();
        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _sceneBuilder.RefreshPlanetDynamicVisuals(_selectedCoord, _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive, _selectedPlanetUnitId);
        _sceneBuilder.RefreshStarSystemDynamicVisuals(_starSystemSelectedCoord, _cameraRig.ActiveScale == MapScale.StarSystem ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshGalaxyDynamicVisuals(_galaxySelectedCoord, _cameraRig.ActiveScale == MapScale.Galaxy ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        RefreshCityBatchVisualsAndHud();
        RefreshOpenLedger(_cameraRig.ActiveScale);
        MarkYieldOverlayDirty();
    }

    private HexCoord? ResolveSelectedCoordForScale(MapScale scale) => scale switch
    {
        MapScale.City => _citySelectedCoord,
        MapScale.StarSystem => _starSystemSelectedCoord,
        MapScale.Galaxy => _galaxySelectedCoord,
        _ => _selectedCoord,
    };

    private PlanetaryUnitState? ResolveSelectedPlanetUnit()
    {
        if (!_selectedPlanetUnitId.HasValue)
        {
            return null;
        }

        if (_sceneBuilder.Session.TryGetUnit(_selectedPlanetUnitId.Value, out PlanetaryUnitState? unit) &&
            unit.IsAlive &&
            string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
        {
            return unit;
        }

        return null;
    }

    private SpaceUnitState? ResolveSelectedSpaceUnit(MapScale activeScale)
    {
        if (!_selectedSpaceUnitId.HasValue)
        {
            return null;
        }

        return activeScale switch
        {
            MapScale.StarSystem => _sceneBuilder.StarSystemSession.TryGetUnit(_selectedSpaceUnitId.Value, out SpaceUnitState? su) ? su : null,
            MapScale.Galaxy => _sceneBuilder.GalaxySession.TryGetUnit(_selectedSpaceUnitId.Value, out SpaceUnitState? gu) ? gu : null,
            _ => null,
        };
    }

    private bool ShouldUseSymbolic2DMode() =>
        _cameraRig.ViewMode == CameraViewMode.TopDown2D;

    private void ToggleGridVisibility()
    {
        _isGridVisible = !_isGridVisible;
        _sceneBuilder.SetGridVisible(_isGridVisible);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

#if DEBUG
    private void ToggleDeveloperToolsFromAction()
    {
        _compositionRoot.DeveloperToolsPolicy.TryExecute(
            DeveloperToolAction.ToggleOverlay,
            () =>
            {
                if (_hud.IsLedgerOpen || _pauseMenu.IsOpen)
                {
                    return;
                }

                SyncOverlayDockLayouts();
                _developerTools.Toggle();
                _hud.SetDeveloperToolsOpen(_developerTools.IsOpen);
                SyncOverlayDockLayouts();
            });
    }

    private void ToggleFogVisibility()
    {
        _compositionRoot.DeveloperToolsPolicy.TryExecute(
            DeveloperToolAction.ToggleFog,
            () =>
            {
                bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
                _sceneBuilder.SetFogEnabled(
                    !_sceneBuilder.IsFogEnabled,
                    _selectedCoord,
                    settlerSelectedAlive,
                    _selectedSpaceUnitId,
                    _selectedPlanetUnitId,
                    _starSystemSelectedCoord,
                    _galaxySelectedCoord);
                _compositionRoot.UndoRedoService.ClearOnFogReveal = _sceneBuilder.IsFogEnabled;
                MarkYieldOverlayDirty();
                RefreshOpenLedger(_cameraRig.ActiveScale);
            });
    }
#endif

    private void ToggleOrbitsVisibility()
    {
        _sceneBuilder.SetOrbitsVisible(!_sceneBuilder.IsOrbitsVisible);
    }

    private void CycleTimeOfDayFromAction()
    {
        _sceneBuilder.CycleTimeOfDay();
        _sceneBuilder.UpdateDayNightAndWeather(0.0, _cameraRig.ActiveScale, _sunLight, _fillLight, _worldEnvironment);
    }

    private void HandleLedgerTabAction(LedgerTabKind tab, bool toggleIfSame)
    {
        CancelMovePathDrag();
        CancelCityBatchPreview();
#if DEBUG
        _figureToolbox?.CancelDrag();
#endif

        if (toggleIfSame && _hud.IsLedgerOpen && _hud.ActiveLedgerTab == tab)
        {
            CloseLedgerAndUnlockCamera();
            return;
        }

        MapScale activeScale = _cameraRig.ActiveScale;
        _hud.OpenOrSwitchLedger(
            tab,
            _sceneBuilder.BuildLedgerEntries(tab, activeScale, _isGridVisible, ResolveSelectedCoordForScale(activeScale)),
            activeScale,
            _sceneBuilder.Session.Progression);
        _cameraRig.SetNavigationLocked(true);
    }

    private void CloseLedgerAndUnlockCamera()
    {
        _hud.CloseLedger();
        _cameraRig.SetNavigationLocked(false);
    }

    private void RefreshOpenLedger(MapScale activeScale)
    {
        if (!_hud.IsLedgerOpen)
        {
            return;
        }

        _hud.RefreshLedgerIfOpen(
            _sceneBuilder.BuildLedgerEntries(_hud.ActiveLedgerTab, activeScale, _isGridVisible, ResolveSelectedCoordForScale(activeScale)),
            activeScale,
            _sceneBuilder.Session.Progression);
    }

    private void OnScaleChanged(MapScale activeScale)
    {
        if (activeScale == MapScale.Galaxy)
        {
            CancelPlanetAndPrewarmTasks();
        }
        else
        {
            lock (_asyncNavLock)
            {
                _navigationVersion++;
            }
        }

        CancelMovePathDrag();
        CancelCityBatchPreview();
#if DEBUG
        _figureToolbox?.SetAvailable(
            _compositionRoot.DeveloperToolsPolicy.IsEnabled &&
            activeScale != MapScale.City &&
            !_hud.IsLedgerOpen &&
            !_pauseMenu.IsOpen,
            activeScale);
#endif

        if (activeScale == MapScale.Planet)
        {
            EnsureActivePlanetLayerSynchronized();
        }
        else if (activeScale == MapScale.City && _sceneBuilder.TrySelectActiveCity(_selectedCoord))
        {
            _citySelectedCoord ??= _sceneBuilder.ActiveCityMap?.TownHallCoord;
            _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
            SyncCityBatchToolMode();
        }

        _cityLayer.Visible = activeScale == MapScale.City;
        _planetLayer.Visible = activeScale == MapScale.Planet;
        _starSystemLayer.Visible = activeScale == MapScale.StarSystem;
        _galaxyLayer.Visible = activeScale == MapScale.Galaxy;

        ApplySkinEnvironmentAndLighting(activeScale);
        PlayScaleTransitionCue();
        UpdateAmbienceFromCamera(force: true);

        if (activeScale == MapScale.StarSystem)
        {
            _starSystemSelectedCoord ??= _sceneBuilder.StarSystemMap.EarthCoord;
            _sceneBuilder.RefreshStarSystemDynamicVisuals(_starSystemSelectedCoord, _selectedSpaceUnitId);
        }
        else if (activeScale == MapScale.Galaxy)
        {
            _galaxySelectedCoord ??= _sceneBuilder.GalaxyMap.HomeSystemCoord;
            _sceneBuilder.RefreshGalaxyDynamicVisuals(_galaxySelectedCoord, _selectedSpaceUnitId);
        }

        RefreshOpenLedger(activeScale);
    }

    private void SyncOverlayDockLayouts()
    {
        float viewportWidth = GetViewport().GetVisibleRect().Size.X;
        float topBarBottom = _hud.GetTopBarBottomEdge();

        float spaceTopOffset = HudOverlayDockLayoutCalculator.ComputeBelowTopBarOffset(viewportWidth, topBarBottom);
        _spaceHud.SetTopOffset(spaceTopOffset);

#if DEBUG
        Rect2? spaceRect = _spaceHud.GetVisiblePanelRect();
        float toolboxTopObstacle = spaceRect is { } sr
            ? MathF.Max(topBarBottom, sr.End.Y)
            : topBarBottom;
        float bottomHudTop = _hud.GetBottomRightHudTopEdge(FigureToolboxOverlay.PanelWidth);
        _figureToolbox.SetDockBounds(toolboxTopObstacle, bottomHudTop);

        float rightObstacleLeft = 0.0f;
        float rightObstacleBottom = 0.0f;
        if (spaceRect is { } sRect)
        {
            rightObstacleLeft = sRect.Position.X;
            rightObstacleBottom = sRect.End.Y;
        }

        if (_figureToolbox.GetVisiblePanelRect() is { } tbRect)
        {
            rightObstacleLeft = rightObstacleBottom > 0.0f
                ? MathF.Min(rightObstacleLeft, tbRect.Position.X)
                : tbRect.Position.X;
            rightObstacleBottom = MathF.Max(rightObstacleBottom, tbRect.End.Y);
        }

        _developerTools.SetDockBounds(topBarBottom, rightObstacleLeft, rightObstacleBottom);
#endif
    }

    private void SyncCameraHudState(MapScale activeScale)
    {
        _hud.UpdateZoomProgress(_cameraRig.GlobalZoomProgress, activeScale);
        _hud.UpdateCameraOrientation(_cameraRig.YawDegrees, _cameraRig.PitchDegrees, _cameraRig.ViewMode);
        RefreshCityBatchVisualsAndHud();
    }
}
