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
    private float _lastObservedOrthoSize = float.NaN;
    private bool _planetVisualsDirtyWhileOffPlanet;

    private static bool IsZoomSettled(float previousOrthoSize, float currentOrthoSize, float tolerance = 1e-3f) =>
        float.IsNaN(previousOrthoSize) || MathF.Abs(currentOrthoSize - previousOrthoSize) <= tolerance;

    private void TrackActiveZoomForPrewarm(float currentOrthoSize)
    {
        if (float.IsNaN(_lastObservedOrthoSize))
        {
            _lastObservedOrthoSize = currentOrthoSize;
            return;
        }

        if (!IsZoomSettled(_lastObservedOrthoSize, currentOrthoSize))
        {
            _lastObservedOrthoSize = currentOrthoSize;
            DeferOrRestartNeighborPrewarm(_cameraRig.ActiveScale);
        }
    }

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

    private void RefreshHudAndWorld(bool refreshPlanetVisuals = true)
    {
        _sceneBuilder.Campaign.RefreshSpaceportStatus();
        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        if (refreshPlanetVisuals)
        {
            if (_cameraRig.ActiveScale is MapScale.Planet or MapScale.City)
            {
                _sceneBuilder.RefreshPlanetDynamicVisuals(_selectedCoord, _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive, _selectedPlanetUnitId);
                _planetVisualsDirtyWhileOffPlanet = false;
            }
            else
            {
                _planetVisualsDirtyWhileOffPlanet = true;
            }
        }

        _sceneBuilder.RefreshStarSystemDynamicVisuals(_starSystemSelectedCoord, _cameraRig.ActiveScale == MapScale.StarSystem ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshGalaxyDynamicVisuals(_galaxySelectedCoord, _cameraRig.ActiveScale == MapScale.Galaxy ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        RefreshOpenLedger(_cameraRig.ActiveScale);
        MarkYieldOverlayDirty();
        WriteLiveTelemetryState();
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

    private PlanetaryUnitState? ResolveActivePlanetUnit() =>
        ResolveSelectedPlanetUnit() ?? ResolveFallbackPlayerUnitAtSelectedCoord();

    private PlanetaryUnitState? ResolveFallbackPlayerUnitAtSelectedCoord() =>
        _selectedCoord is { } coord ? FindFirstPlayerUnitAt(coord) : null;

    private PlanetaryUnitState? FindFirstPlayerUnitAt(HexCoord coord)
    {
        foreach (PlanetaryUnitState unit in _sceneBuilder.Session.Units)
        {
            if (unit.IsAlive &&
                unit.Position == coord &&
                string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                return unit;
            }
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
        _sceneBuilder.UpdateDayNightAndWeather(0.0, _cameraRig.ActiveScale, _sunLight, _fillLight, _worldEnvironment, _cameraRig.OrthoSize);
    }

    private void HandleLedgerTabAction(LedgerTabKind tab, bool toggleIfSame)
    {
        CancelMovePathDrag();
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
        RecordScaleTransitionTimestamp();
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

            CancelActiveNeighborPrewarm();
        }

        CancelMovePathDrag();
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
            bool rebuilt = EnsureActivePlanetLayerSynchronized();
            if (!rebuilt && !_suppressNextPlanetRefreshInOnScaleChanged && _planetVisualsDirtyWhileOffPlanet)
            {
                _sceneBuilder.RefreshPlanetDynamicVisuals(
                    _selectedCoord,
                    _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive,
                    _selectedPlanetUnitId);
                _planetVisualsDirtyWhileOffPlanet = false;
            }
        }
        else if (activeScale == MapScale.StarSystem &&
                 !ReferenceEquals(_renderedPlanetMap, _sceneBuilder.PlanetMap) &&
                 !HasPendingForegroundTransition())
        {
            EnsureActivePlanetLayerSynchronizedIfCached();
        }
        else if (activeScale == MapScale.City && _sceneBuilder.TrySelectActiveCity(_selectedCoord))
        {
            _citySelectedCoord ??= _sceneBuilder.ActiveCityMap?.TownHallCoord;
            _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        }

        SyncScaleLayerVisibility(activeScale);

        ApplySkinEnvironmentAndLighting(activeScale);
        _sceneBuilder.UpdateSpaceVisuals(0.0, _elapsedSeconds, activeScale, _cameraRig.OrthoSize, _cameraRig.WrappedRenderTargetPosition);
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
        if (activeScale != MapScale.Galaxy)
        {
            ScheduleDeferredNeighborPrewarmIfReady(activeScale);
        }

        if (_isLiveTelemetryInitialized)
        {
            LogLiveTelemetryEvent("scale_changed", activeScale.ToString());
            WriteLiveTelemetryState();
        }
    }

    private bool EnsureActivePlanetLayerSynchronized()
    {
        if (!ReferenceEquals(_renderedPlanetMap, _sceneBuilder.PlanetMap) ||
            _sceneBuilder.NeedsStaticLayerRebuildForActivePlanet())
        {
            RebuildActivePlanetLayer();
            return true;
        }

        return false;
    }

    private bool EnsureActivePlanetLayerSynchronizedIfCached()
    {
        if (ReferenceEquals(_renderedPlanetMap, _sceneBuilder.PlanetMap))
        {
            return true;
        }

        if (_sceneBuilder.TryAcquireCachedPlanetLayer(
                out Node3D? cachedLayer,
                _selectedCoord,
                _isSettlerSelected,
                _selectedPlanetUnitId) &&
            cachedLayer is not null)
        {
            EnsurePlanetLayersContainer();
            _renderedPlanetMap = _sceneBuilder.PlanetMap;
            _planetVisualsDirtyWhileOffPlanet = false;
            _planetLayer = cachedLayer;
            AttachPlanetLayerToContainer(_planetLayer);
            SyncPlanetLayerContainerState(_cameraRig.ActiveScale);
            _sceneBuilder.SetGridVisible(_isGridVisible);
            MarkYieldOverlayDirty();
            return true;
        }

        return false;
    }

    private void EnsurePlanetLayersContainer()
    {
        if (GodotObject.IsInstanceValid(_planetLayersContainer))
        {
            return;
        }

        _planetLayersContainer = new Node3D { Name = "PlanetLayers" };
        AddChild(_planetLayersContainer);
    }

    private void AttachPlanetLayerToContainer(Node3D layer)
    {
        EnsurePlanetLayersContainer();
        Node? currentParent = layer.GetParent();
        if (currentParent is null)
        {
            _planetLayersContainer.AddChild(layer);
        }
        else if (!ReferenceEquals(currentParent, _planetLayersContainer))
        {
            currentParent.RemoveChild(layer);
            _planetLayersContainer.AddChild(layer);
        }
    }

    private void SyncScaleLayerVisibility(MapScale activeScale)
    {
        SetScaleLayerActive(_cityLayer, activeScale == MapScale.City);
        SyncPlanetLayerContainerState(activeScale);
        SetScaleLayerActive(_starSystemLayer, activeScale == MapScale.StarSystem);
        SetScaleLayerActive(_galaxyLayer, activeScale == MapScale.Galaxy);
    }

    private void SyncPlanetLayerContainerState(MapScale activeScale)
    {
        bool isPlanetScale = activeScale == MapScale.Planet;
        if (GodotObject.IsInstanceValid(_planetLayersContainer))
        {
            foreach (Node child in _planetLayersContainer.GetChildren())
            {
                if (child is Node3D layerNode)
                {
                    bool isActiveLayer = ReferenceEquals(layerNode, _planetLayer);
                    SetScaleLayerActive(layerNode, isPlanetScale && isActiveLayer);
                }
            }
        }
        else
        {
            SetScaleLayerActive(_planetLayer, isPlanetScale);
        }
    }

    private static void SetScaleLayerActive(Node3D? layer, bool isActive)
    {
        if (layer is null || !GodotObject.IsInstanceValid(layer))
        {
            return;
        }

        ProcessModeEnum targetMode = isActive ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        if (layer.Visible != isActive)
        {
            layer.Visible = isActive;
        }

        if (layer.ProcessMode != targetMode)
        {
            layer.ProcessMode = targetMode;
        }
    }

    private void RemoveAndFreeWorldLayers()
    {
        RemoveAndFreeLayer(_cityLayer);
        RemoveAndFreeLayer(_planetLayer);
        if (GodotObject.IsInstanceValid(_planetLayersContainer))
        {
            for (int i = _planetLayersContainer.GetChildCount() - 1; i >= 0; i--)
            {
                if (_planetLayersContainer.GetChild(i) is Node3D childLayer)
                {
                    RemoveAndFreeLayer(childLayer);
                }
            }
        }

        RemoveAndFreeLayer(_starSystemLayer);
        RemoveAndFreeLayer(_galaxyLayer);
    }

    private static void RemoveAndFreeLayer(Node3D? layer)
    {
        if (layer is null || !GodotObject.IsInstanceValid(layer))
        {
            return;
        }

        layer.Visible = false;
        layer.ProcessMode = ProcessModeEnum.Disabled;
        layer.GetParent()?.RemoveChild(layer);
        if (!layer.IsQueuedForDeletion())
        {
            layer.QueueFree();
        }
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
    }

    private void ToggleViewModeFromAction()
    {
        if (!IsExternalCameraDragActive())
        {
            _cameraRig.ToggleViewMode();
        }
    }

    private void AlignToNorthFromAction()
    {
        if (!IsExternalCameraDragActive())
        {
            _cameraRig.AlignToNorth();
        }
    }

    private static bool TryMapLedgerTab(Key keycode, out LedgerTabKind tab)
    {
        LedgerTabKind? mapped = keycode switch
        {
            Key.F1 => LedgerTabKind.Overview,
            Key.F2 => LedgerTabKind.Economy,
            Key.F3 => LedgerTabKind.Sites,
            Key.F4 => LedgerTabKind.Borders,
            Key.F5 => LedgerTabKind.Diplomacy,
            Key.F6 => LedgerTabKind.Trees,
            Key.F7 => LedgerTabKind.Rankings,
            _ => null,
        };
        tab = mapped ?? default;
        return mapped.HasValue;
    }
}
