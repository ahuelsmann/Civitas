using Civitas.Client.V2.Audio;
using Civitas.Client.V2.Camera;
using Civitas.Client.V2.Hud;
using Civitas.Client.V2.Rendering;
using Civitas.Client.V2.World;
using Civitas.Core.Improvements;
using Civitas.Core.Units;
using Godot;

namespace Civitas.Client.V2;

public partial class MainV2
{
    private const string QuickSaveUserPath = "user://saves/civitas_v2_quicksave.json";

    private bool IsAnyModalOpen() =>
        (_techOverlay is { IsOpen: true }) ||
        (_ledgerOverlay is { IsOpen: true }) ||
        (_pauseOverlay is { IsOpen: true });

    private void CloseAllModals()
    {
        _techOverlay?.SetOpen(false);
        _ledgerOverlay?.SetOpen(false);
        _pauseOverlay?.SetOpen(false);
    }

    private Vector3? ResolveCursorZoomTarget(Vector2 screenPos)
    {
        if (_activeScale == SceneScaleV2.SolarSystem &&
            _cameraRig.TryGetCameraRay(screenPos, out Vector3 sro, out Vector3 srd) &&
            _solarSystemBuilder.TryPickPlanetWithPosition(sro, srd, out _, out _, out Vector3 pPos))
        {
            return pPos;
        }

        if (_activeScale == SceneScaleV2.Galaxy &&
            _cameraRig.TryGetCameraRay(screenPos, out Vector3 gro, out Vector3 grd) &&
            _galaxyBuilder.TryPickStarSystemWithPosition(gro, grd, out _, out Vector3 stPos))
        {
            return stPos;
        }

        if (_activeScale is SceneScaleV2.Planet or SceneScaleV2.City &&
            _snapshot is not null &&
            _cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 groundXZ))
        {
            float y = _snapshot.SampleHeight(groundXZ.X, groundXZ.Y);
            return new Vector3(groundXZ.X, y + 0.35f, groundXZ.Y);
        }

        return null;
    }

    private void HandleScaleZoomBoundary(int direction, Vector2 mousePos)
    {
        if (_demoValleyMode) return;

        // Focused Scale Drill-Down on zoom IN (direction < 0)
        if (direction < 0)
        {
            if (_activeScale == SceneScaleV2.Galaxy)
            {
                string targetSys = "Sol";
                if (_cameraRig.TryGetCameraRay(mousePos, out Vector3 ro, out Vector3 rd) &&
                    _galaxyBuilder.TryPickStarSystem(ro, rd, out string pickedSys))
                {
                    targetSys = pickedSys;
                }

                TriggerFade();
                _activeScale = SceneScaleV2.SolarSystem;
                _pendingCityBuild = CityBuildingKindV2.None;
                BuildActiveScene(CameraPresetV2.Strategic, ResolveDefaultAtmosphere());
                _gameHud?.ShowToast($"Sternsystem betreten: {targetSys}");
                _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
                return;
            }

            if (_activeScale == SceneScaleV2.SolarSystem)
            {
                WorldThemeV2 targetWorld = _activeTheme;
                string planetLabel = "Erde";
                if (_cameraRig.TryGetCameraRay(mousePos, out Vector3 ro, out Vector3 rd) &&
                    _solarSystemBuilder.TryPickPlanet(ro, rd, out WorldThemeV2 pickedTheme, out string pickedName))
                {
                    targetWorld = pickedTheme;
                    planetLabel = pickedName;
                }

                SwitchWorldTheme(targetWorld, CameraPresetV2.Strategic);
                _gameHud?.ShowToast($"Lande auf {planetLabel}");
                _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
                return;
            }

            if (_activeScale == SceneScaleV2.Planet && _activeTheme == WorldThemeV2.Earth)
            {
                bool overSettlement = false;
                if (_snapshot is not null && !_snapshot.Settlements.IsDefaultOrEmpty)
                {
                    Vector2 checkXZ = _snapshot.TryRaycastOrFallback(_cameraRig, mousePos);
                    foreach (SettlementRenderStateV2 s in _snapshot.Settlements)
                    {
                        if (s.IsPlayerOwned && s.WorldXZ.DistanceTo(checkXZ) <= 8.5f)
                        {
                            overSettlement = true;
                            break;
                        }
                    }
                }

                // Enter 0-Stadt when zooming over a founded settlement or closely into the starting camp
                if (overSettlement || (_worldAdapter?.ActiveSession.Settlements.Count ?? 0) == 0)
                {
                    TriggerFade();
                    _activeScale = SceneScaleV2.City;
                    _pendingCityBuild = CityBuildingKindV2.None;
                    BuildActiveScene(CameraPresetV2.Strategic, ResolveDefaultAtmosphere());
                    _gameHud?.ShowToast(_uiSettings.T("0 Stadt betreten", "Entered 0-City"));
                    _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
                }

                return;
            }
        }
        else
        {
            // Zoom OUT (direction > 0)
            SceneScaleV2 next = _activeScale switch
            {
                SceneScaleV2.City => SceneScaleV2.Planet,
                SceneScaleV2.Planet => SceneScaleV2.SolarSystem,
                SceneScaleV2.SolarSystem => SceneScaleV2.Galaxy,
                _ => _activeScale,
            };

            if (next != _activeScale)
            {
                TriggerFade();
                _activeScale = next;
                _pendingCityBuild = CityBuildingKindV2.None;
                BuildActiveScene(CameraPresetV2.Hero, ResolveDefaultAtmosphere());
                _audioService.PlayUiSfx(UiSfxKindV2.Click);
            }
        }
    }

    private void WireExtendedOverlays()
    {
        if (_worldAdapter is null) return;

        _ledgerOverlay = new CommandLedgerV2Overlay();
        AddChild(_ledgerOverlay);
        _ledgerOverlay.Bind(_worldAdapter, _uiSettings);
        _ledgerOverlay.UnitFocusRequested += (unitId, hex) =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            if (_activeScale != SceneScaleV2.Planet || _activeTheme != WorldThemeV2.Earth)
            {
                SwitchWorldTheme(WorldThemeV2.Earth);
            }

            _selectedUnitId = unitId;
            _selectedHex = hex;
            _tacticalOverlayVisible = true;
            FocusOnHex(hex, desiredDistance: 14.5f);
            RefreshHudAndSelection();
        };
        _ledgerOverlay.SettlementFocusRequested += (hex, enterCity) =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
            if (enterCity)
            {
                SwitchScale(SceneScaleV2.City);
                return;
            }

            if (_activeScale != SceneScaleV2.Planet || _activeTheme != WorldThemeV2.Earth)
            {
                SwitchWorldTheme(WorldThemeV2.Earth);
            }

            _selectedHex = hex;
            FocusOnHex(hex, desiredDistance: 13.5f);
            RefreshHudAndSelection();
        };
        _ledgerOverlay.PlanetFocusRequested += theme =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
            SwitchWorldTheme(theme);
        };
        _ledgerOverlay.Closed += RefreshHudAndSelection;

        _contextCard = new ContextCardV2Hud();
        AddChild(_contextCard);
        _contextCard.ApplySettings(_uiSettings);
        _contextCard.RecruitRequested += HandleRecruitUnit;
        _contextCard.UpgradeSettlementRequested += HandleUpgradeSettlement;
        _contextCard.BuildImprovementRequested += HandleBuildImprovement;
        _contextCard.BuildRoadRequested += HandleBuildRoad;
        _contextCard.BuildSpaceportRequested += HandleBuildSpaceport;
        _contextCard.LaunchProbeRequested += HandleLaunchSpaceProbe;
        _contextCard.LaunchColonyShipRequested += HandleLaunchColonyShip;
        _contextCard.LaunchBuoyRequested += HandleLaunchSensorBuoy;
        _contextCard.LaunchMiningVesselRequested += HandleLaunchMiningVessel;

        _yieldOverlay = new TileYieldOverlayV2();
        AddChild(_yieldOverlay);

        _pauseOverlay = new PauseMenuV2Overlay();
        AddChild(_pauseOverlay);
        _pauseOverlay.Bind(_uiSettings);
        _pauseOverlay.ResumeRequested += () =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            _pauseOverlay.SetOpen(false);
        };
        _pauseOverlay.SaveGameRequested += HandleQuickSave;
        _pauseOverlay.LoadGameRequested += HandleQuickLoad;
        _pauseOverlay.NewGameRequested += HandleNewGame;
        _pauseOverlay.SettingsChanged += ApplyUiAndEnvironmentSettings;
    }

    private void FocusOnHex(HexCoordV2 hex, float? desiredDistance = null)
    {
        if (_snapshot is null) return;
        Vector2 xz = _snapshot.HexToWorldXZ(hex);
        float y = _snapshot.SampleHeight(xz.X, xz.Y);
        _cameraRig.FocusOn(new Vector3(xz.X, y + 0.4f, xz.Y), desiredDistance);
    }

    private void FocusOnHomeOrPrimary()
    {
        if (_snapshot is null)
        {
            _cameraRig.ApplyPreset(CameraPresetV2.Strategic, immediate: false);
            return;
        }

        HexCoordV2 focusHex = _snapshot.SettlementHex;
        if (_worldAdapter is not null && !_snapshot.Settlements.IsDefaultOrEmpty)
        {
            foreach (SettlementRenderStateV2 s in _snapshot.Settlements)
            {
                if (s.IsPlayerOwned)
                {
                    focusHex = s.Hex;
                    break;
                }
            }
        }

        FocusOnHex(focusHex, desiredDistance: 36.0f);
        RefreshHudMode();
    }

    private void HandleUndo()
    {
        if (_worldAdapter is null) return;
        if (_worldAdapter.TryUndo(out string msg))
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Undo);
            ResyncEarthAfterMutation();
        }
        else
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Error);
        }

        _gameHud?.ShowToast(msg);
    }

    private void HandleRedo()
    {
        if (_worldAdapter is null) return;
        if (_worldAdapter.TryRedo(out string msg))
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
            ResyncEarthAfterMutation();
        }
        else
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Error);
        }

        _gameHud?.ShowToast(msg);
    }

    private void HandleRecruitUnit(UnitKind kind)
    {
        if (_worldAdapter is null) return;
        if (_worldAdapter.TryRecruitUnit(kind, _selectedHex, out PlanetaryUnitState? recruited, out string msg))
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
            if (recruited is not null)
            {
                _selectedUnitId = recruited.Id;
                _selectedHex = HexCoordV2.FromCore(recruited.Position);
            }

            ResyncEarthAfterMutation();
        }
        else
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Error);
        }

        _gameHud?.ShowToast(msg);
    }

    private void HandleUpgradeSettlement()
    {
        if (_worldAdapter is null) return;
        HexCoordV2 targetHex = _selectedHex ?? _worldAdapter.StartingHex;
        if (_worldAdapter.TryUpgradeSettlement(targetHex, out string msg))
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Settle);
            ResyncEarthAfterMutation();
        }
        else
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Error);
        }

        _gameHud?.ShowToast(msg);
    }

    private void HandleBuildImprovement(TileImprovementKind kind)
    {
        if (_worldAdapter is null) return;
        HexCoordV2 targetHex = _selectedHex ?? _worldAdapter.StartingHex;
        if (_worldAdapter.TryBuildTileImprovement(targetHex, kind, out string msg))
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
            ResyncEarthAfterMutation();
        }
        else
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Error);
        }

        _gameHud?.ShowToast(msg);
    }

    private void HandleBuildRoad()
    {
        if (_worldAdapter is null || !_selectedUnitId.HasValue)
        {
            _gameHud?.ShowToast("Straßenbauer auswählen, um eine Straße zu bauen.");
            return;
        }

        HexCoordV2 targetHex = _selectedHex ?? _worldAdapter.StartingHex;
        if (_worldAdapter.TryBuildRoad(_selectedUnitId.Value, targetHex, out string msg))
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
            ResyncEarthAfterMutation();
        }
        else
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Error);
        }

        _gameHud?.ShowToast(msg);
    }

    private void HandleBuildSpaceport()
    {
        if (_worldAdapter is null) return;
        bool ok = _worldAdapter.TryBuildSpaceport(out string msg);
        _audioService.PlayUiSfx(ok ? UiSfxKindV2.Research : UiSfxKindV2.Error);
        _gameHud?.ShowToast(msg);
        RefreshHudAndSelection();
    }

    private void HandleLaunchSpaceProbe()
    {
        if (_worldAdapter is null) return;
        bool ok = _worldAdapter.TryLaunchSpaceProbe(out string msg);
        _audioService.PlayUiSfx(ok ? UiSfxKindV2.Confirm : UiSfxKindV2.Error);
        _gameHud?.ShowToast(msg);
        RefreshHudAndSelection();
    }

    private void HandleLaunchColonyShip()
    {
        if (_worldAdapter is null) return;
        bool ok = _worldAdapter.TryLaunchColonyShip(out string msg);
        _audioService.PlayUiSfx(ok ? UiSfxKindV2.Confirm : UiSfxKindV2.Error);
        _gameHud?.ShowToast(msg);
        RefreshHudAndSelection();
    }

    private void HandleLaunchSensorBuoy()
    {
        if (_worldAdapter is null) return;
        bool ok = _worldAdapter.TryLaunchSensorBuoy(out string msg);
        _audioService.PlayUiSfx(ok ? UiSfxKindV2.Confirm : UiSfxKindV2.Error);
        _gameHud?.ShowToast(msg);
        RefreshHudAndSelection();
    }

    private void HandleLaunchMiningVessel()
    {
        if (_worldAdapter is null) return;
        bool ok = _worldAdapter.TryLaunchMiningVessel(out string msg);
        _audioService.PlayUiSfx(ok ? UiSfxKindV2.Confirm : UiSfxKindV2.Error);
        _gameHud?.ShowToast(msg);
        RefreshHudAndSelection();
    }

    private void HandleQuickSave()
    {
        if (_worldAdapter is null) return;
        string path = ProjectSettings.GlobalizePath(QuickSaveUserPath);
        bool ok = _worldAdapter.TrySaveCampaign(path, out string msg);
        _audioService.PlayUiSfx(ok ? UiSfxKindV2.Confirm : UiSfxKindV2.Error);
        _pauseOverlay?.SetStatusMessage(msg);
        _gameHud?.ShowToast(msg);
    }

    private void HandleQuickLoad()
    {
        string path = ProjectSettings.GlobalizePath(QuickSaveUserPath);
        if (CoreWorldAdapterV2.TryLoadCampaign(path, _hardwareBudget, out CoreWorldAdapterV2? loaded, out string msg) && loaded is not null)
        {
            _worldAdapter = loaded;
            _activeTheme = WorldThemeV2.Earth;
            _activeScale = SceneScaleV2.Planet;
            _techOverlay?.BindSession(_worldAdapter.ActiveSession);
            _ledgerOverlay?.Bind(_worldAdapter, _uiSettings);
            _pauseOverlay?.SetOpen(false);
            BuildActiveScene(CameraPresetV2.Mid, ResolveDefaultAtmosphere());
            _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
        }
        else
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Error);
        }

        _pauseOverlay?.SetStatusMessage(msg);
        _gameHud?.ShowToast(msg);
    }

    private void HandleNewGame()
    {
        _worldAdapter = new CoreWorldAdapterV2(theme: WorldThemeV2.Earth, hardwareBudget: _hardwareBudget);
        _activeTheme = WorldThemeV2.Earth;
        _activeScale = SceneScaleV2.Planet;
        _techOverlay?.BindSession(_worldAdapter.ActiveSession);
        _ledgerOverlay?.Bind(_worldAdapter, _uiSettings);
        _pauseOverlay?.SetOpen(false);
        BuildActiveScene(CameraPresetV2.Mid, ResolveDefaultAtmosphere());
        _audioService.PlayUiSfx(UiSfxKindV2.Confirm);
        _gameHud?.ShowToast(_uiSettings.T("Neues Spiel gestartet!", "New game started!"));
    }

    private void ApplyUiAndEnvironmentSettings()
    {
        _gameHud?.ApplySettings(_uiSettings);
        _contextCard?.ApplySettings(_uiSettings);
        _techOverlay?.ApplySettings(_uiSettings);
        _ledgerOverlay?.ApplyThemeAndRebuild();

        if (_activeScale is SceneScaleV2.Planet or SceneScaleV2.City && _activeTheme == WorldThemeV2.Earth)
        {
            _atmosphereRig.SetWeatherMode(_uiSettings.Weather);
            _atmosphereRig.ApplyMode(_uiSettings.DayTimeMode);
        }

        bool suppressWeather = _activeScale is SceneScaleV2.SolarSystem or SceneScaleV2.Galaxy || _activeTheme != WorldThemeV2.Earth;
        _weatherRig.ApplyWeather(_uiSettings.Weather, suppressInSpace: suppressWeather);

        _audioService.SetVolume(_uiSettings.AudioVolume);
        _audioService.SetMuted(_uiSettings.AudioMuted);
        RefreshHudAndSelection();
    }

    private void ResyncEarthAfterMutation()
    {
        if (_worldAdapter is null || _activeScale != SceneScaleV2.Planet || _activeTheme != WorldThemeV2.Earth) return;
        _snapshot = _worldAdapter.ProjectSnapshot(_selectedUnitId);
        _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
        _terrainBuilder.UpdateFogTexture(_worldAdapter.BuildFogImage());
        RefreshHudAndSelection();
    }
}

internal static class SnapshotRaycastExtV2
{
    public static Vector2 TryRaycastOrFallback(this WorldRenderSnapshotV2 snapshot, CameraRigV2 rig, Vector2 mousePos) =>
        rig.TryRaycastGround(mousePos, snapshot, out Vector2 xz)
            ? xz
            : new Vector2(rig.TargetPosition.X, rig.TargetPosition.Z);
}
