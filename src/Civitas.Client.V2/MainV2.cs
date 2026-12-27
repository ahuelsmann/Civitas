using System.Collections.Immutable;
using System.Globalization;
using Civitas.Client.V2.Camera;
using Civitas.Client.V2.Hud;
using Civitas.Client.V2.Rendering;
using Civitas.Client.V2.World;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Godot;

namespace Civitas.Client.V2;

public partial class MainV2 : Node3D
{
    private const int CaptureWarmupFrames = 48;
    private const int CaptureMeasureFrames = 20;

    private CoreWorldAdapterV2? _worldAdapter;
    private WorldRenderSnapshotV2 _snapshot = null!;
    private AtmosphereRigV2 _atmosphereRig = null!;
    private TerrainV2Builder _terrainBuilder = null!;
    private SceneryV2Builder _sceneryBuilder = null!;
    private CityScaleV2Builder _cityBuilder = null!;
    private Node3D _worldRoot = null!;
    private Node3D? _tacticalOverlay;
    private CameraRigV2 _cameraRig = null!;
    private PerfHudV2 _perfHud = null!;
    private GameHudV2? _gameHud;
    private TechTreeOverlayV2? _techOverlay;

    private SceneScaleV2 _activeScale = SceneScaleV2.Planet;
    private WorldThemeV2 _activeTheme = WorldThemeV2.Earth;
    private CityBuildingKindV2 _pendingCityBuild = CityBuildingKindV2.None;
    private string _cityStatusText = "Gridless 0-Stadt: Gebäude anklicken zum Inspizieren oder unten frei platzieren.";

    private int? _selectedUnitId;
    private HexCoordV2? _hoveredHex;
    private ImmutableArray<HexCoordV2> _reachableHexes = [];
    private HashSet<HexCoordV2> _reachableSet = [];

    private bool _hexGridVisible;
    private bool _tacticalOverlayVisible;
    private bool _demoValleyMode;
    private string? _captureOutputPath;
    private int _frameCounter;
    private double _measuredDeltaSum;
    private int _measuredFrames;
    private bool _captureCompleted;

    public override void _Ready()
    {
        ParseCommandLine(
            out CameraPresetV2 initialCam,
            out AtmosphereModeV2 initialAtmo,
            out _captureOutputPath,
            out _demoValleyMode,
            out bool autoSettle,
            out SceneScaleV2 initialScale,
            out WorldThemeV2 initialTheme,
            out bool openF6);

        _activeScale = initialScale;
        _activeTheme = initialTheme;

        _atmosphereRig = new AtmosphereRigV2(this);
        _worldRoot = new Node3D { Name = "ActiveWorldRootV2" };
        AddChild(_worldRoot);

        _cameraRig = new CameraRigV2();
        AddChild(_cameraRig);

        _perfHud = new PerfHudV2();
        AddChild(_perfHud);

        if (!_demoValleyMode)
        {
            _worldAdapter = new CoreWorldAdapterV2(theme: _activeTheme);
            if (autoSettle && _activeTheme == WorldThemeV2.Earth)
            {
                _ = _worldAdapter.TryFoundSettlement(out _);
            }

            _gameHud = new GameHudV2();
            AddChild(_gameHud);
            WireHudEvents();

            _techOverlay = new TechTreeOverlayV2();
            AddChild(_techOverlay);
            _techOverlay.BindSession(_worldAdapter.ActiveSession);
            _techOverlay.TechUnlocked += RefreshHudAndSelection;
            _techOverlay.Closed += RefreshHudAndSelection;
        }

        BuildActiveScene(initialCam, initialAtmo);

        if (openF6 && _techOverlay is not null)
        {
            _techOverlay.SetOpen(true);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_techOverlay is { IsOpen: true } || _worldAdapter is null)
        {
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

        if (@event is InputEventMouseMotion mm && _selectedUnitId.HasValue)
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

        if (key.Keycode == Key.F6 && _techOverlay is not null)
        {
            _techOverlay.Toggle();
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            if (_techOverlay is { IsOpen: true })
            {
                _techOverlay.SetOpen(false);
                return;
            }

            _pendingCityBuild = CityBuildingKindV2.None;
            RefreshHudAndSelection();
            return;
        }

        if (_techOverlay is { IsOpen: true })
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Key0:
                SwitchScale(SceneScaleV2.City);
                break;

            case Key.Key1:
                if (_activeScale == SceneScaleV2.City)
                {
                    SwitchScale(SceneScaleV2.Planet);
                }
                else
                {
                    _cameraRig.ApplyPreset(CameraPresetV2.Strategic, immediate: false);
                    RefreshHudMode();
                }

                break;

            case Key.Key2:
                _cameraRig.ApplyPreset(CameraPresetV2.Mid, immediate: false);
                RefreshHudMode();
                break;

            case Key.Key3:
                _cameraRig.ApplyPreset(CameraPresetV2.Hero, immediate: false);
                RefreshHudMode();
                break;

            case Key.W:
                CycleWorldTheme();
                break;

            case Key.F8:
                _atmosphereRig.ToggleMode();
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

    public override void _Process(double delta)
    {
        if (_activeScale == SceneScaleV2.City)
        {
            _cityBuilder?.UpdateAnimation(delta);
        }
        else
        {
            _sceneryBuilder?.UpdateAnimation(delta);
        }

        if (string.IsNullOrEmpty(_captureOutputPath) || _captureCompleted)
        {
            return;
        }

        _frameCounter++;
        if (_frameCounter > CaptureWarmupFrames && _frameCounter <= CaptureWarmupFrames + CaptureMeasureFrames)
        {
            _measuredDeltaSum += delta;
            _measuredFrames++;
        }

        if (_frameCounter >= CaptureWarmupFrames + CaptureMeasureFrames)
        {
            _captureCompleted = true;
            double avgDelta = _measuredDeltaSum / Math.Max(_measuredFrames, 1);
            _perfHud.SampleNow(avgDelta);
            CaptureAndQuit(avgDelta);
        }
    }

    private void WireHudEvents()
    {
        if (_gameHud is null) return;

        _gameHud.FoundSettlementRequested += HandleFoundSettlement;
        _gameHud.EndTurnRequested += HandleEndTurn;
        _gameHud.CameraPresetRequested += preset =>
        {
            _cameraRig.ApplyPreset(preset, immediate: false);
            RefreshHudMode();
        };
        _gameHud.AtmosphereToggleRequested += () =>
        {
            _atmosphereRig.ToggleMode();
            RefreshHudMode();
        };
        _gameHud.HexGridToggleRequested += ToggleHexGrid;
        _gameHud.ScaleRequested += SwitchScale;
        _gameHud.WorldThemeRequested += theme =>
        {
            if ((int)theme < 0)
            {
                CycleWorldTheme();
            }
            else
            {
                SwitchWorldTheme(theme);
            }
        };
        _gameHud.TechTreeToggleRequested += () => _techOverlay?.Toggle();
        _gameHud.CityBuildKindRequested += kind =>
        {
            _pendingCityBuild = kind;
            _cityStatusText = kind == CityBuildingKindV2.None
                ? "Inspektionsmodus: Gebäude anklicken für Details."
                : $"Bau-Modus aktiv ({kind}): Linksklick in die Lichtung zum freien Platzieren.";
            RefreshHudAndSelection();
        };
    }

    private void SwitchScale(SceneScaleV2 scale)
    {
        if (_demoValleyMode || _activeScale == scale) return;
        _activeScale = scale;
        _pendingCityBuild = CityBuildingKindV2.None;
        BuildActiveScene(CameraPresetV2.Mid, ResolveDefaultAtmosphere());
    }

    private void CycleWorldTheme()
    {
        WorldThemeV2 next = (WorldThemeV2)(((int)_activeTheme + 1) % 4);
        SwitchWorldTheme(next);
    }

    private void SwitchWorldTheme(WorldThemeV2 theme)
    {
        if (_demoValleyMode) return;
        if (_activeTheme == theme && _activeScale == SceneScaleV2.Planet) return;

        _activeTheme = theme;
        _activeScale = SceneScaleV2.Planet;
        _worldAdapter = new CoreWorldAdapterV2(theme: _activeTheme);
        _techOverlay?.BindSession(_worldAdapter.ActiveSession);
        BuildActiveScene(CameraPresetV2.Mid, ResolveDefaultAtmosphere());
    }

    private void BuildActiveScene(CameraPresetV2 camPreset, AtmosphereModeV2 atmoMode)
    {
        foreach (Node child in _worldRoot.GetChildren())
        {
            child.QueueFree();
        }

        _tacticalOverlay = null;
        _terrainBuilder = new TerrainV2Builder();
        _sceneryBuilder = new SceneryV2Builder();
        _cityBuilder = new CityScaleV2Builder();

        Vector2 focusXZ;
        Image? initialFog = null;

        if (_demoValleyMode)
        {
            _snapshot = NordicValleyGeneratorV2.CreateNordicValleySlice();
            focusXZ = _snapshot.SettlementCenterXZ;
            _atmosphereRig.ConfigureForWorld(isLargePlanet: false);
            _atmosphereRig.ApplyMode(atmoMode);
            _worldRoot.AddChild(_terrainBuilder.BuildTerrainAndWater(_snapshot));
            _worldRoot.AddChild(_sceneryBuilder.BuildScenery(_snapshot));
            _tacticalOverlay = TacticalOverlayV2.BuildOverlay(_snapshot);
            _tacticalOverlay.Visible = _tacticalOverlayVisible;
            _worldRoot.AddChild(_tacticalOverlay);
            _perfHud.SetTitle("CIVITAS V2 — STYLE B2 (NORDIC VALLEY DEMO)");
        }
        else if (_activeScale == SceneScaleV2.City)
        {
            _snapshot = _cityBuilder.BuildCitySnapshot();
            focusXZ = Vector2.Zero;
            _atmosphereRig.ConfigureForWorld(isLargePlanet: false);
            _atmosphereRig.ApplyMode(AtmosphereModeV2.NordicDay);
            _worldRoot.AddChild(_terrainBuilder.BuildTerrainAndWater(_snapshot));
            _worldRoot.AddChild(_cityBuilder.BuildCityScene(_snapshot));
            _perfHud.SetTitle("CIVITAS V2 — STYLE B2 (0 STADT — GRIDLESS UR-SIEDLUNG)");
        }
        else
        {
            PlanetaryUnitState? primarySettler = _worldAdapter!.GetPrimaryPlayerSettler();
            _selectedUnitId = _activeTheme == WorldThemeV2.Earth ? primarySettler?.Id : null;
            _snapshot = _worldAdapter.ProjectSnapshot(_selectedUnitId);
            initialFog = _activeTheme == WorldThemeV2.Earth ? _worldAdapter.BuildFogImage() : null;
            focusXZ = _worldAdapter.StartingWorldXZ;
            _tacticalOverlayVisible = _selectedUnitId.HasValue;

            _atmosphereRig.ConfigureForWorld(isLargePlanet: true);
            _atmosphereRig.ApplyMode(ResolveDefaultAtmosphere(atmoMode));
            _worldRoot.AddChild(_terrainBuilder.BuildTerrainAndWater(_snapshot, initialFog));
            _worldRoot.AddChild(_sceneryBuilder.BuildScenery(_snapshot));

            _tacticalOverlay = TacticalOverlayV2.BuildOverlay(_snapshot);
            _tacticalOverlay.Visible = _tacticalOverlayVisible;
            _worldRoot.AddChild(_tacticalOverlay);

            string titleSuffix = _activeTheme switch
            {
                WorldThemeV2.Mars => "MARS COLONY (STYLE B2)",
                WorldThemeV2.Moon => "LUNAR OUTPOST (STYLE B2)",
                WorldThemeV2.Exoplanet => "BIOLUMINESCENT EXOPLANET (STYLE B2)",
                _ => "REAL CIVITAS.CORE EARTH",
            };
            _perfHud.SetTitle($"CIVITAS V2 — STYLE B2 ({titleSuffix})");
        }

        _cameraRig.Initialize(camPreset, _snapshot, focusXZ, isCityScene: _activeScale == SceneScaleV2.City);
        RefreshHudAndSelection();
    }

    private AtmosphereModeV2 ResolveDefaultAtmosphere(AtmosphereModeV2 fallback = AtmosphereModeV2.NordicDay)
    {
        if (_activeScale == SceneScaleV2.City) return AtmosphereModeV2.NordicDay;
        return _activeTheme switch
        {
            WorldThemeV2.Mars => AtmosphereModeV2.MarsSunlit,
            WorldThemeV2.Moon => AtmosphereModeV2.LunarCosmic,
            WorldThemeV2.Exoplanet => AtmosphereModeV2.ExoplanetBiolum,
            _ => fallback,
        };
    }

    private void ToggleHexGrid()
    {
        _hexGridVisible = !_hexGridVisible;
        _terrainBuilder.SetHexGridVisible(_hexGridVisible);
        RefreshHudMode();
    }

    private void HandleCityLeftClick(Vector2 screenPos)
    {
        if (!_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ)) return;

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
        if (_worldAdapter is null || !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ) ||
            !_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 clickedHex))
        {
            return;
        }

        PlanetaryUnitState? unit = _worldAdapter.FindPlayerUnitAt(clickedHex);
        _selectedUnitId = unit?.Id;
        _hoveredHex = null;
        _tacticalOverlayVisible = unit is not null;
        RefreshHudAndSelection();
    }

    private void HandleEarthHover(Vector2 screenPos)
    {
        if (_worldAdapter is null || !_selectedUnitId.HasValue || _tacticalOverlay is null ||
            !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ) ||
            !_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 hex) ||
            _hoveredHex == hex)
        {
            return;
        }

        _hoveredHex = hex;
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

    private void HandleEarthRightClick(Vector2 screenPos)
    {
        if (_worldAdapter is null || !_selectedUnitId.HasValue ||
            !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ) ||
            !_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 targetHex) ||
            !_reachableSet.Contains(targetHex))
        {
            return;
        }

        int unitId = _selectedUnitId.Value;
        if (!_worldAdapter.TryMoveUnit(unitId, targetHex, out ImmutableArray<HexCoordV2> traversed))
        {
            return;
        }

        _snapshot = _worldAdapter.ProjectSnapshot(_selectedUnitId);
        _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
        _sceneryBuilder.StartUnitGlide(unitId, traversed, _snapshot);
        _terrainBuilder.UpdateFogTexture(_worldAdapter.BuildFogImage());

        Vector2 destXZ = _snapshot.HexToWorldXZ(targetHex);
        _cameraRig.SetFocusAnchor(destXZ, _snapshot.SampleHeight(destXZ.X, destXZ.Y));
        _hoveredHex = null;
        RefreshHudAndSelection();
    }

    private void HandleFoundSettlement()
    {
        if (_worldAdapter is null || !_worldAdapter.TryFoundSettlement(out HexCoordV2 foundedHex)) return;

        _selectedUnitId = null;
        _hoveredHex = null;
        _tacticalOverlayVisible = false;

        _snapshot = _worldAdapter.ProjectSnapshot(selectedUnitId: null);
        _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
        _terrainBuilder.UpdateFogTexture(_worldAdapter.BuildFogImage());

        Vector2 settledXZ = _snapshot.HexToWorldXZ(foundedHex);
        _cameraRig.PanTo(settledXZ, _snapshot.SampleHeight(settledXZ.X, settledXZ.Y));
        RefreshHudAndSelection();
    }

    private void HandleEndTurn()
    {
        if (_worldAdapter is null) return;

        _worldAdapter.EndTurn();
        if (_activeScale == SceneScaleV2.Planet && _activeTheme == WorldThemeV2.Earth)
        {
            PlanetaryUnitState? primarySettler = _worldAdapter.GetPrimaryPlayerSettler();
            if (primarySettler is not null && !_selectedUnitId.HasValue)
            {
                _selectedUnitId = primarySettler.Id;
                _tacticalOverlayVisible = true;
            }

            _hoveredHex = null;
            _snapshot = _worldAdapter.ProjectSnapshot(_selectedUnitId);
            _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
            _terrainBuilder.UpdateFogTexture(_worldAdapter.BuildFogImage());
        }

        RefreshHudAndSelection();
    }

    private void RefreshHudAndSelection()
    {
        if (_worldAdapter is null)
        {
            RefreshHudMode();
            return;
        }

        if (_activeScale == SceneScaleV2.Planet && _activeTheme == WorldThemeV2.Earth && _tacticalOverlay is not null)
        {
            _reachableHexes = _selectedUnitId.HasValue
                ? _worldAdapter.ComputeReachableHexes(_selectedUnitId.Value)
                : [];
            _reachableSet = [.. _reachableHexes];
            TacticalOverlayV2.UpdateOverlay(_tacticalOverlay, _snapshot, _reachableHexes, [], 0);
            _tacticalOverlay.Visible = _tacticalOverlayVisible && _reachableHexes.Length > 0;
        }

        PlanetTurnSession session = _worldAdapter.ActiveSession;
        PlanetaryUnitState? settler = _worldAdapter.GetPrimaryPlayerSettler();
        string selText = _activeScale == SceneScaleV2.City
            ? _cityStatusText
            : (_activeTheme != WorldThemeV2.Earth
                ? $"{_worldAdapter.PlanetName} Kolonie-Außenposten — [W] Welt wechseln · [0] Stadt · [F6] Forschung"
                : (settler is not null
                    ? string.Create(CultureInfo.InvariantCulture, $"Siedler-Familie ({settler.MovementPoints}/{settler.MaxMovementPoints} MP) — Rechtsklick Bewegen · [B] Siedlung gründen · [0] Stadt · [F6] Forschung")
                    : "Ur-Siedlung gegründet! [0] Stadt öffnen · [F6] Forschung · [W] Mars/Mond/Exoplanet"));

        _gameHud?.UpdateTurnAndWorld(
            _worldAdapter.PlanetName,
            session.Dimensions.Width,
            session.Dimensions.Height,
            _worldAdapter.TurnNumber,
            session.Stockpile.Get(ResourceKind.Food),
            session.Stockpile.Get(ResourceKind.Materials),
            session.Stockpile.Get(ResourceKind.Energy),
            session.Stockpile.Get(ResourceKind.Credits),
            session.Settlements.Count,
            selText,
            _activeTheme == WorldThemeV2.Earth && _worldAdapter.CanFoundSettlement(),
            _activeScale);
        RefreshHudMode();
    }

    private void CaptureAndQuit(double avgDeltaSeconds)
    {
        double avgMs = avgDeltaSeconds * 1000.0;
        double avgFps = avgDeltaSeconds > 0.0001 ? 1.0 / avgDeltaSeconds : _perfHud.LastFps;

        Image img = GetViewport().GetTexture().GetImage();
        string? dir = System.IO.Path.GetDirectoryName(_captureOutputPath);
        if (!string.IsNullOrEmpty(dir)) _ = System.IO.Directory.CreateDirectory(dir);

        Error saveErr = img.SavePng(_captureOutputPath!);
        string metricsLine = string.Create(
            CultureInfo.InvariantCulture,
            $"GATE0_METRICS scale={_activeScale} world={_activeTheme} camera={_cameraRig.ActivePreset} atmo={_atmosphereRig.CurrentMode} fps={avgFps:F1} avg_frame_ms={avgMs:F2} draw_calls={_perfHud.LastDrawCalls} visible_tris={_perfHud.LastPrimitives} vram_mb={_perfHud.LastVramMb:F1} save_err={saveErr} path={_captureOutputPath}");
        GD.Print(metricsLine);
        GetTree().Quit(saveErr == Error.Ok ? 0 : 1);
    }

    private void RefreshHudMode()
    {
        _perfHud.UpdateModeStatus(
            _cameraRig.ActivePreset.ToString(),
            _atmosphereRig.CurrentPresetName,
            _hexGridVisible,
            _tacticalOverlayVisible);
    }

    private static void ParseCommandLine(
        out CameraPresetV2 cameraPreset,
        out AtmosphereModeV2 atmosphereMode,
        out string? capturePath,
        out bool demoValley,
        out bool autoSettle,
        out SceneScaleV2 scale,
        out WorldThemeV2 theme,
        out bool openF6)
    {
        cameraPreset = CameraPresetV2.Mid;
        atmosphereMode = AtmosphereModeV2.NordicDay;
        capturePath = null;
        demoValley = false;
        autoSettle = false;
        scale = SceneScaleV2.Planet;
        theme = WorldThemeV2.Earth;
        openF6 = false;

        string[] allArgs = [.. OS.GetCmdlineArgs(), .. OS.GetCmdlineUserArgs()];
        foreach (string arg in allArgs)
        {
            if (arg.StartsWith("--camera=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--camera=".Length..].Trim().ToUpperInvariant();
                cameraPreset = val switch
                {
                    "STRATEGIC" => CameraPresetV2.Strategic,
                    "HERO" => CameraPresetV2.Hero,
                    _ => CameraPresetV2.Mid,
                };
            }
            else if (arg.StartsWith("--atmosphere=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--atmosphere=".Length..].Trim();
                atmosphereMode = string.Equals(val, "dusk", StringComparison.OrdinalIgnoreCase)
                    ? AtmosphereModeV2.NordicDusk
                    : AtmosphereModeV2.NordicDay;
            }
            else if (arg.StartsWith("--scene=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--scene=".Length..].Trim();
                scale = string.Equals(val, "city", StringComparison.OrdinalIgnoreCase)
                    ? SceneScaleV2.City
                    : SceneScaleV2.Planet;
            }
            else if (arg.StartsWith("--world=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--world=".Length..].Trim().ToUpperInvariant();
                theme = val switch
                {
                    "MARS" => WorldThemeV2.Mars,
                    "MOON" or "LUNA" or "MOND" => WorldThemeV2.Moon,
                    "EXOPLANET" or "EXO" => WorldThemeV2.Exoplanet,
                    _ => WorldThemeV2.Earth,
                };
            }
            else if (arg.StartsWith("--capture-preview=", StringComparison.OrdinalIgnoreCase))
            {
                capturePath = arg["--capture-preview=".Length..].Trim();
            }
            else if (string.Equals(arg, "--demo-valley", StringComparison.OrdinalIgnoreCase))
            {
                demoValley = true;
            }
            else if (string.Equals(arg, "--auto-settle", StringComparison.OrdinalIgnoreCase))
            {
                autoSettle = true;
            }
            else if (string.Equals(arg, "--open-f6", StringComparison.OrdinalIgnoreCase))
            {
                openF6 = true;
            }
        }
    }
}
