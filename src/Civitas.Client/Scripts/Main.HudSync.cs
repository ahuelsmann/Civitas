using Civitas.Application.Presentation;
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
    private void RefreshHudAndWorld()
    {
        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _sceneBuilder.RefreshPlanetDynamicVisuals(_selectedCoord, _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive, _selectedPlanetUnitId);
        _sceneBuilder.RefreshStarSystemDynamicVisuals(_starSystemSelectedCoord, _cameraRig.ActiveScale == MapScale.StarSystem ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshGalaxyDynamicVisuals(_galaxySelectedCoord, _cameraRig.ActiveScale == MapScale.Galaxy ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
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
        CancelMovePathDrag();
#if DEBUG
        _figureToolbox?.SetAvailable(
            _compositionRoot.DeveloperToolsPolicy.IsEnabled &&
            activeScale == MapScale.Planet &&
            !_hud.IsLedgerOpen &&
            !_pauseMenu.IsOpen);
#endif

        if (activeScale == MapScale.City && _sceneBuilder.TrySelectActiveCity(_selectedCoord))
        {
            _citySelectedCoord ??= _sceneBuilder.ActiveCityMap?.TownHallCoord;
            _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        }

        _cityLayer.Visible = activeScale == MapScale.City;
        _planetLayer.Visible = activeScale == MapScale.Planet;
        _starSystemLayer.Visible = activeScale == MapScale.StarSystem;
        _galaxyLayer.Visible = activeScale == MapScale.Galaxy;

        ApplySkinEnvironmentAndLighting(activeScale);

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
}
