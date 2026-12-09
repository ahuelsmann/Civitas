using Civitas.Application.Presentation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;

namespace Civitas.Client;

public partial class Main
{
    private void RefreshHudAndWorld()
    {
        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _sceneBuilder.RefreshPlanetDynamicVisuals(_selectedCoord, _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive, _selectedPlanetUnitId);
        _sceneBuilder.RefreshStarSystemDynamicVisuals(_selectedCoord, _cameraRig.ActiveScale == MapScale.StarSystem ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshGalaxyDynamicVisuals(_selectedCoord, _cameraRig.ActiveScale == MapScale.Galaxy ? _selectedSpaceUnitId : null);
        _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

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
        _cameraRig.ViewMode == CameraViewMode.TopDown2D ||
        (_cameraRig.ActiveScale == MapScale.Planet && _cameraRig.OrthoSize >= Strategic2DAltitudeThreshold);

    private void ToggleGridVisibility()
    {
        _isGridVisible = !_isGridVisible;
        _sceneBuilder.SetGridVisible(_isGridVisible);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void ToggleFogVisibility()
    {
        bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
        _sceneBuilder.SetFogEnabled(
            !_sceneBuilder.IsFogEnabled,
            _selectedCoord,
            settlerSelectedAlive,
            _selectedSpaceUnitId,
            _selectedPlanetUnitId);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void Toggle2DSkin()
    {
        VisualSkin2DId nextSkin = _sceneBuilder.Active2DSkin == VisualSkin2DId.IllustratedFigures
            ? VisualSkin2DId.SymbolicBadges
            : VisualSkin2DId.IllustratedFigures;
        bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
        _sceneBuilder.Set2DSkin(
            nextSkin,
            _selectedCoord,
            settlerSelectedAlive,
            _selectedSpaceUnitId,
            _citySelectedCoord,
            _selectedPlanetUnitId);
    }

    private void CycleTimeOfDayFromAction()
    {
        _sceneBuilder.CycleTimeOfDay();
        _sceneBuilder.UpdateDayNightAndWeather(0.0, _cameraRig.ActiveScale, _sunLight, _fillLight, _worldEnvironment);
    }

    private void ToggleVisualSkin()
    {
        _activeVisualSkin = CivitasVisualSkinCatalog.Toggle(_activeVisualSkin);
        _sceneBuilder.SetVisualSkin(_activeVisualSkin);

        RemoveChild(_cityLayer);
        _cityLayer.QueueFree();
        RemoveChild(_planetLayer);
        _planetLayer.QueueFree();
        RemoveChild(_starSystemLayer);
        _starSystemLayer.QueueFree();
        RemoveChild(_galaxyLayer);
        _galaxyLayer.QueueFree();

        RebuildWorldLayerNodes();
        bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
        _sceneBuilder.SetSymbolic2DMode(_isSymbolic2DMode, _selectedCoord, settlerSelectedAlive, _selectedSpaceUnitId, _citySelectedCoord, _selectedPlanetUnitId);
        ApplySkinEnvironmentAndLighting(_cameraRig.ActiveScale);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void HandleLedgerTabAction(LedgerTabKind tab, bool toggleIfSame)
    {
        CancelMovePathDrag();

        if (toggleIfSame && _hud.IsLedgerOpen && _hud.ActiveLedgerTab == tab)
        {
            CloseLedgerAndUnlockCamera();
            return;
        }

        MapScale activeScale = _cameraRig.ActiveScale;
        _hud.OpenOrSwitchLedger(
            tab,
            _sceneBuilder.BuildLedgerEntries(tab, activeScale, _isGridVisible, _selectedCoord),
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
            _sceneBuilder.BuildLedgerEntries(_hud.ActiveLedgerTab, activeScale, _isGridVisible, _selectedCoord),
            activeScale,
            _sceneBuilder.Session.Progression);
    }

    private void OnScaleChanged(MapScale activeScale)
    {
        CancelMovePathDrag();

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
            _sceneBuilder.RefreshStarSystemDynamicVisuals(_selectedCoord, _selectedSpaceUnitId);
        }
        else if (activeScale == MapScale.Galaxy)
        {
            _sceneBuilder.RefreshGalaxyDynamicVisuals(_selectedCoord, _selectedSpaceUnitId);
        }

        RefreshOpenLedger(activeScale);
    }
}
