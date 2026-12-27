using System.Collections.Immutable;
using Civitas.Client.V2.Camera;
using Civitas.Client.V2.Rendering;
using Civitas.Client.V2.World;
using Civitas.Core.Units;
using Godot;

namespace Civitas.Client.V2;

public partial class MainV2
{
    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsAnyModalOpen() || _worldAdapter is null)
        {
            return;
        }

        if (_activeScale == SceneScaleV2.SolarSystem)
        {
            if (@event is InputEventMouseButton smb && smb.ButtonIndex == MouseButton.Left && smb.Pressed &&
                _cameraRig.TryGetCameraRay(smb.Position, out Vector3 ro, out Vector3 rd) &&
                _solarSystemBuilder.TryPickPlanet(ro, rd, out WorldThemeV2 pickedTheme, out _))
            {
                TriggerFade();
                SwitchWorldTheme(pickedTheme);
            }

            return;
        }

        if (_activeScale == SceneScaleV2.Galaxy)
        {
            if (@event is InputEventMouseButton gmb && gmb.ButtonIndex == MouseButton.Left && gmb.Pressed &&
                _cameraRig.TryGetCameraRay(gmb.Position, out Vector3 ro, out Vector3 rd) &&
                _galaxyBuilder.TryPickStarSystem(ro, rd, out _))
            {
                TriggerFade();
                SwitchScale(SceneScaleV2.SolarSystem);
            }

            return;
        }

        if (_activeScale == SceneScaleV2.City)
        {
            if (@event is InputEventMouseButton cmb && cmb.ButtonIndex == MouseButton.Left && cmb.Pressed)
            {
                HandleCityLeftClick(cmb.Position);
            }

            return;
        }

        if (_activeTheme != WorldThemeV2.Earth)
        {
            return;
        }

        if (@event is InputEventMouseMotion mm)
        {
            HandleEarthHover(mm.Position);
        }
        else if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                HandleEarthLeftClick(mb.Position);
            }
            else if (mb.ButtonIndex == MouseButton.Right && !mb.Pressed && !_cameraRig.WasRightClickDrag)
            {
                HandleEarthRightClick(mb.Position);
            }
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        if (key.Keycode == Key.F1 && _ledgerOverlay is not null)
        {
            bool next = !_ledgerOverlay.IsOpen;
            CloseAllModals();
            _ledgerOverlay.SetOpen(next);
            return;
        }

        if (key.Keycode == Key.F6 && _techOverlay is not null)
        {
            bool next = !_techOverlay.IsOpen;
            CloseAllModals();
            _techOverlay.SetOpen(next);
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            if (IsAnyModalOpen())
            {
                CloseAllModals();
                RefreshHudAndSelection();
                return;
            }

            if (_pendingCityBuild != CityBuildingKindV2.None)
            {
                _pendingCityBuild = CityBuildingKindV2.None;
                RefreshHudAndSelection();
                return;
            }

            _pauseOverlay?.SetOpen(true);
            return;
        }

        if (IsAnyModalOpen())
        {
            return;
        }

        if (key.CtrlPressed)
        {
            if (key.Keycode == Key.Z)
            {
                HandleUndo();
                return;
            }

            if (key.Keycode == Key.Y)
            {
                HandleRedo();
                return;
            }
        }

        switch (key.Keycode)
        {
            case Key.Key0:
                SwitchScale(SceneScaleV2.City);
                break;

            case Key.Key1:
                SwitchScale(SceneScaleV2.Planet);
                break;

            case Key.Key2:
                SwitchScale(SceneScaleV2.SolarSystem);
                break;

            case Key.Key3:
                SwitchScale(SceneScaleV2.Galaxy);
                break;

            case Key.Home:
                FocusOnHomeOrPrimary();
                break;

            case Key.Pageup:
                _cameraRig.ApplyPreset(CameraPresetV2.Mid, immediate: false);
                RefreshHudMode();
                break;

            case Key.End:
                _cameraRig.ApplyPreset(CameraPresetV2.Hero, immediate: false);
                RefreshHudMode();
                break;

            case Key.Tab:
                CycleWorldTheme();
                break;

            case Key.Y:
                _yieldOverlay?.Toggle();
                _gameHud?.SetYieldsActive(_yieldOverlay is { IsEnabled: true });
                break;

            case Key.K:
                HandleBuildSpaceport();
                break;

            case Key.P:
                HandleLaunchSpaceProbe();
                break;

            case Key.C:
                HandleLaunchColonyShip();
                break;

            case Key.F8:
                _atmosphereRig.ToggleMode();
                _uiSettings.DayTimeMode = _atmosphereRig.CurrentMode;
                RefreshHudMode();
                break;

            case Key.G:
                ToggleHexGrid();
                break;

            case Key.T:
                _tacticalOverlayVisible = !_tacticalOverlayVisible;
                if (_tacticalOverlay is not null) _tacticalOverlay.Visible = _tacticalOverlayVisible;
                RefreshHudMode();
                break;

            case Key.B:
                if (_activeScale == SceneScaleV2.Planet && _activeTheme == WorldThemeV2.Earth)
                {
                    HandleFoundSettlement();
                }

                break;

            case Key.Enter:
            case Key.KpEnter:
                HandleEndTurn();
                break;
        }
    }

    private void HandleCityLeftClick(Vector2 screenPos)
    {
        if (_snapshot is null || !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ)) return;

        if (_pendingCityBuild != CityBuildingKindV2.None)
        {
            if (_cityBuilder.TryPlaceBuilding(_pendingCityBuild, worldXZ, out string msg))
            {
                _cityStatusText = msg;
                _pendingCityBuild = CityBuildingKindV2.None;
            }
            else
            {
                _cityStatusText = msg;
            }
        }
        else if (_cityBuilder.TryInspectAt(worldXZ, out string info))
        {
            _cityStatusText = info;
        }
        else
        {
            _cityStatusText = "Gridless 0-Stadt: Gebäude anklicken zum Inspizieren oder unten frei platzieren.";
        }

        RefreshHudAndSelection();
    }

    private void HandleEarthLeftClick(Vector2 screenPos)
    {
        if (_worldAdapter is null || _snapshot is null ||
            !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ) ||
            !_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 clickedHex))
        {
            return;
        }

        PlanetaryUnitState? unit = _worldAdapter.FindPlayerUnitAt(clickedHex);
        _selectedHex = clickedHex;
        _selectedUnitId = unit?.Id;
        _hoveredHex = null;
        _tacticalOverlayVisible = unit is not null;
        RefreshHudAndSelection();
    }

    private void HandleEarthHover(Vector2 screenPos)
    {
        if (_worldAdapter is null || _snapshot is null ||
            !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ) ||
            !_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 hex))
        {
            _gameHud?.SetHoverResourceTooltip(null);
            return;
        }

        if (_hoveredHex == hex) return;
        _hoveredHex = hex;

        _gameHud?.SetHoverResourceTooltip(_worldAdapter.TryGetResourceTooltip(hex, out string tooltip) ? tooltip : null);

        if (_selectedUnitId.HasValue && _tacticalOverlay is not null)
        {
            if (_reachableSet.Contains(hex))
            {
                ImmutableArray<HexCoordV2> path = _worldAdapter.ComputePlannedPath(_selectedUnitId.Value, hex, out int mpCost);
                TacticalOverlayV2.UpdateOverlay(_tacticalOverlay, _snapshot, _reachableHexes, path, mpCost);
            }
            else
            {
                TacticalOverlayV2.UpdateOverlay(_tacticalOverlay, _snapshot, _reachableHexes, [], 0);
            }
        }
    }

    private void HandleEarthRightClick(Vector2 screenPos)
    {
        if (_worldAdapter is null || _snapshot is null || !_selectedUnitId.HasValue ||
            !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ) ||
            !_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 targetHex) ||
            !_reachableSet.Contains(targetHex))
        {
            return;
        }

        int unitId = _selectedUnitId.Value;
        if (!_worldAdapter.TryMoveUnit(unitId, targetHex, out ImmutableArray<HexCoordV2> traversed)) return;

        _snapshot = _worldAdapter.ProjectSnapshot(_selectedUnitId);
        _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
        _sceneryBuilder.StartUnitGlide(unitId, traversed, _snapshot);
        _terrainBuilder.UpdateFogTexture(_worldAdapter.BuildFogImage());

        Vector2 destXZ = _snapshot.HexToWorldXZ(targetHex);
        _cameraRig.SetFocusAnchor(destXZ, _snapshot.SampleHeight(destXZ.X, destXZ.Y));
        _hoveredHex = null;
        RefreshHudAndSelection();
    }
}
