using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private bool CanDrillDownAt(MapScale currentScale, Vector2? screenPosition, Vector3? worldPosition) =>
        _sceneBuilder.TryResolveDrillDownTarget(currentScale, _cameraRig.Camera, screenPosition, worldPosition, out _);

    private bool TryExecuteDrillDownAt(MapScale currentScale, Vector2? screenPosition, Vector3? worldPosition)
    {
        if (!_sceneBuilder.TryResolveDrillDownTarget(currentScale, _cameraRig.Camera, screenPosition, worldPosition, out HexCoord targetCoord))
        {
            return false;
        }

        return ExecuteResolvedDrillDown(currentScale, targetCoord);
    }

    private bool HandleLeftDoubleClick(MapScale activeScale, Vector2 screenPosition)
    {
        if (activeScale is not (MapScale.Galaxy or MapScale.StarSystem or MapScale.Planet))
        {
            return false;
        }

        if (!_sceneBuilder.TryResolveDrillDownTarget(activeScale, _cameraRig.Camera, screenPosition, worldPosition: null, out HexCoord targetCoord))
        {
            return false;
        }

        switch (activeScale)
        {
            case MapScale.Galaxy:
                if (!TrySelectStarSystemCore(targetCoord))
                {
                    return false;
                }

                _cameraRig.JumpToScale(MapScale.StarSystem);
                RefreshHudAndWorld();
                return true;

            case MapScale.StarSystem:
                _ = SwitchToPlanetAsync(targetCoord, jumpToPlanetScale: true);
                return true;

            case MapScale.Planet:
                if (!ExecuteResolvedDrillDown(activeScale, targetCoord))
                {
                    return false;
                }

                _cameraRig.JumpToScale(MapScale.City);
                RefreshHudAndWorld();
                return true;

            default:
                return false;
        }
    }

    private bool ExecuteResolvedDrillDown(MapScale currentScale, HexCoord targetCoord)
    {
        switch (currentScale)
        {
            case MapScale.Galaxy:
                return TrySelectStarSystemCore(targetCoord);

            case MapScale.StarSystem:
                _ = SwitchToPlanetAsync(targetCoord, jumpToPlanetScale: true);
                return true;

            case MapScale.Planet:
                if (!_sceneBuilder.TrySelectActiveCity(targetCoord))
                {
                    return false;
                }

                CancelMovePathDrag();
                _selectedCoord = targetCoord;
                _citySelectedCoord = _sceneBuilder.ActiveCityMap?.TownHallCoord;
                _cityStatusMessage = null;
                return true;

            default:
                return false;
        }
    }

    private bool TryPrepareSwitchToPlanet(HexCoord systemPlanetCoord)
    {
        var profiler = new ScaleTransitionProfiler("SwitchToPlanet " + systemPlanetCoord.ToString());
        var previousSession = _sceneBuilder.Session;
        bool allowUnexplored = !_sceneBuilder.IsFogEnabled;
        if (!_sceneBuilder.Campaign.TrySelectPlanet(systemPlanetCoord, allowUnexplored))
        {
            return false;
        }

        if (!ReferenceEquals(previousSession, _sceneBuilder.Session))
        {
            _compositionRoot.UndoRedoService.Clear("switch_planet");
        }

        profiler.Mark("selectOrGeneratePlanet");
        CancelMovePathDrag();
        _sceneBuilder.ClearActiveCitySelection();
        _citySelectedCoord = null;
        _cityStatusMessage = null;
        _selectedSpaceUnitId = null;
        SyncActivePlanetSelection();
        RebuildActivePlanetLayer();
        UpdateAmbienceFromCamera(force: true);
        profiler.Mark("planetLayer");
        profiler.Report();
        NotifyLiveTelemetryPlanetSwitched();
        return true;
    }

#if DEBUG
    private void RunTransitionProfileSequence()
    {
        var map = _sceneBuilder.Campaign.HomeStarSystemSession.Map;
        HexCoord earth = map.EarthCoord;
        HexCoord[] sequence = map.MarsCoord is { } mars
            ? [mars, earth, map.MoonCoord, earth, mars, earth]
            : [map.MoonCoord, earth, map.MoonCoord, earth];
        foreach (HexCoord coord in sequence)
        {
            _ = TryPrepareSwitchToPlanet(coord);
        }
    }
#endif

    private void SyncActivePlanetSelection()
    {
        _pendingAttackUnitId = null;
        _unitActionStatusMessage = null;
        _selectedPlanetUnitId = _sceneBuilder.Session.Units.Count > 0 ? _sceneBuilder.Session.Units[0].Id : null;
        if (_selectedPlanetUnitId.HasValue &&
            _sceneBuilder.Session.TryGetUnit(_selectedPlanetUnitId.Value, out var firstUnit))
        {
            _isSettlerSelected = firstUnit.Kind == Civitas.Core.Units.UnitKind.Settler && firstUnit.IsAlive;
            _selectedCoord = firstUnit.Position;
        }
        else
        {
            _isSettlerSelected = false;
            _selectedCoord = _sceneBuilder.Session.Settler.IsAlive ? _sceneBuilder.Session.Settler.Position : null;
        }
    }
}
