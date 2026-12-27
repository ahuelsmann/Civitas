using System.Collections.Immutable;
using System.Globalization;
using Civitas.Client.V2.Audio;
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

    private HardwareBudgetV2 _hardwareBudget = null!;
    private CoreWorldAdapterV2? _worldAdapter;
    private WorldRenderSnapshotV2? _snapshot;
    private AtmosphereRigV2 _atmosphereRig = null!;
    private TerrainV2Builder _terrainBuilder = null!;
    private SceneryV2Builder _sceneryBuilder = null!;
    private CityScaleV2Builder _cityBuilder = null!;
    private SolarSystemV2Builder _solarSystemBuilder = null!;
    private GalaxyV2Builder _galaxyBuilder = null!;
    private Node3D _worldRoot = null!;
    private Node3D? _tacticalOverlay;
    private CameraRigV2 _cameraRig = null!;
    private WeatherRigV2 _weatherRig = null!;
    private AudioV2Service _audioService = null!;
    private PerfHudV2 _perfHud = null!;
    private GameHudV2? _gameHud;
    private TechTreeOverlayV2? _techOverlay;
    private CommandLedgerV2Overlay? _ledgerOverlay;
    private ContextCardV2Hud? _contextCard;
    private TileYieldOverlayV2? _yieldOverlay;
    private PauseMenuV2Overlay? _pauseOverlay;
    private readonly UiSettingsStateV2 _uiSettings = new();
    private ColorRect? _fadeRect;
    private float _fadeAlpha;

    private SceneScaleV2 _activeScale = SceneScaleV2.Planet;
    private WorldThemeV2 _activeTheme = WorldThemeV2.Earth;
    private CityBuildingKindV2 _pendingCityBuild = CityBuildingKindV2.None;
    private string _cityStatusText = "Gridless 0-Stadt: Gebäude anklicken zum Inspizieren oder unten frei platzieren.";

    private int? _selectedUnitId;
    private HexCoordV2? _selectedHex;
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
        LaunchOptionsV2 opts = LaunchOptionsV2.Parse();
        _demoValleyMode = opts.DemoValley;
        _captureOutputPath = opts.CapturePath;
        _activeScale = opts.Scale;
        _activeTheme = opts.Theme;

        _hardwareBudget = HardwareBudgetV2.Detect();

        _atmosphereRig = new AtmosphereRigV2(this);
        _worldRoot = new Node3D { Name = "ActiveWorldRootV2" };
        AddChild(_worldRoot);

        _cameraRig = new CameraRigV2();
        AddChild(_cameraRig);
        _cameraRig.ScaleBoundaryCrossed += HandleScaleZoomBoundary;
        _cameraRig.ZoomTargetResolver = ResolveCursorZoomTarget;

        _weatherRig = new WeatherRigV2();
        AddChild(_weatherRig);

        _audioService = new AudioV2Service();
        AddChild(_audioService);

        _perfHud = new PerfHudV2();
        AddChild(_perfHud);
        _perfHud.SetHardwareBudgetSummary(_hardwareBudget.SummaryLine);

        BuildTransitionFadeOverlay();

        if (!_demoValleyMode)
        {
            _worldAdapter = new CoreWorldAdapterV2(theme: _activeTheme, hardwareBudget: _hardwareBudget);
            if (opts.AutoSettle && _activeTheme == WorldThemeV2.Earth)
            {
                _ = _worldAdapter.TryFoundSettlement(out _);
            }

            _gameHud = new GameHudV2();
            AddChild(_gameHud);
            WireHudEvents();

            _techOverlay = new TechTreeOverlayV2();
            AddChild(_techOverlay);
            _techOverlay.BindSession(_worldAdapter.ActiveSession);
            _techOverlay.TechUnlocked += () =>
            {
                _audioService.PlayUiSfx(UiSfxKindV2.Research);
                RefreshHudAndSelection();
            };
            _techOverlay.Closed += RefreshHudAndSelection;

            WireExtendedOverlays();
        }

        BuildActiveScene(opts.CameraPreset, opts.AtmosphereMode);

        if (opts.ShowYields && _yieldOverlay is not null)
        {
            _yieldOverlay.SetEnabled(true);
            _gameHud?.SetYieldsActive(true);
        }

        if (opts.OpenF6 && _techOverlay is not null)
        {
            _techOverlay.SetOpen(true);
        }
        else if (opts.OpenF1 && _ledgerOverlay is not null)
        {
            _ledgerOverlay.SetOpen(true);
        }
        else if (opts.OpenPause && _pauseOverlay is not null)
        {
            _pauseOverlay.SetOpen(true);
        }
    }

    public override void _Process(double delta)
    {
        _cameraRig.InputBlocked = IsAnyModalOpen();
        _weatherRig.FollowTarget(_cameraRig.TargetPosition);
        _yieldOverlay?.UpdateBadges(_worldAdapter, _snapshot, _cameraRig, _activeScale, _uiSettings);

        if (_fadeAlpha > 0f && _fadeRect is not null)
        {
            _fadeAlpha = MathF.Max(0f, _fadeAlpha - ((float)delta * 4.2f));
            _fadeRect.Color = new Color(0.02f, 0.04f, 0.08f, _fadeAlpha);
            _fadeRect.Visible = _fadeAlpha > 0.005f;
        }

        switch (_activeScale)
        {
            case SceneScaleV2.City:
                _cityBuilder?.UpdateAnimation(delta);
                break;
            case SceneScaleV2.SolarSystem:
                _solarSystemBuilder?.UpdateAnimation(delta);
                break;
            case SceneScaleV2.Galaxy:
                _galaxyBuilder?.UpdateAnimation(delta);
                break;
            default:
                _sceneryBuilder?.UpdateAnimation(delta);
                break;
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
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            if (preset == CameraPresetV2.Strategic)
            {
                FocusOnHomeOrPrimary();
            }
            else
            {
                _cameraRig.ApplyPreset(preset, immediate: false);
                RefreshHudMode();
            }
        };
        _gameHud.AtmosphereToggleRequested += () =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            _atmosphereRig.ToggleMode();
            _uiSettings.DayTimeMode = _atmosphereRig.CurrentMode;
            RefreshHudMode();
        };
        _gameHud.HexGridToggleRequested += () =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            ToggleHexGrid();
        };
        _gameHud.YieldsToggleRequested += () =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            _yieldOverlay?.Toggle();
            _gameHud.SetYieldsActive(_yieldOverlay is { IsEnabled: true });
        };
        _gameHud.CompassResetRequested += () =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            _cameraRig.ResetNorth();
            _gameHud.ShowToast(_uiSettings.T("Kompass nach Norden ausgerichtet", "Compass aligned North"));
        };
        _gameHud.LedgerToggleRequested += () =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            bool next = !(_ledgerOverlay?.IsOpen ?? false);
            CloseAllModals();
            _ledgerOverlay?.SetOpen(next);
        };
        _gameHud.PauseMenuToggleRequested += () =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            bool next = !(_pauseOverlay?.IsOpen ?? false);
            CloseAllModals();
            _pauseOverlay?.SetOpen(next);
        };
        _gameHud.ScaleRequested += scale =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            SwitchScale(scale);
        };
        _gameHud.WorldThemeRequested += theme =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            if ((int)theme < 0) CycleWorldTheme();
            else SwitchWorldTheme(theme);
        };
        _gameHud.TechTreeToggleRequested += () =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
            bool next = !(_techOverlay?.IsOpen ?? false);
            CloseAllModals();
            _techOverlay?.SetOpen(next);
        };
        _gameHud.CityBuildKindRequested += kind =>
        {
            _audioService.PlayUiSfx(UiSfxKindV2.Click);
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
        TriggerFade();
        _activeScale = scale;
        _pendingCityBuild = CityBuildingKindV2.None;
        BuildActiveScene(CameraPresetV2.Mid, ResolveDefaultAtmosphere());
    }

    private void CycleWorldTheme()
    {
        WorldThemeV2 next = (WorldThemeV2)(((int)_activeTheme + 1) % 4);
        SwitchWorldTheme(next);
    }

    private void SwitchWorldTheme(WorldThemeV2 theme, CameraPresetV2 camPreset = CameraPresetV2.Mid)
    {
        if (_demoValleyMode) return;
        if (_activeTheme == theme && _activeScale == SceneScaleV2.Planet) return;

        TriggerFade();
        _activeTheme = theme;
        _activeScale = SceneScaleV2.Planet;
        _worldAdapter = new CoreWorldAdapterV2(theme: _activeTheme, hardwareBudget: _hardwareBudget);
        _techOverlay?.BindSession(_worldAdapter.ActiveSession);
        _ledgerOverlay?.Bind(_worldAdapter, _uiSettings);
        BuildActiveScene(camPreset, ResolveDefaultAtmosphere());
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
        _solarSystemBuilder = new SolarSystemV2Builder();
        _galaxyBuilder = new GalaxyV2Builder();
        _gameHud?.SetHoverResourceTooltip(null);

        Vector2 focusXZ = Vector2.Zero;

        if (_demoValleyMode)
        {
            _snapshot = NordicValleyGeneratorV2.CreateNordicValleySlice();
            focusXZ = _snapshot.SettlementCenterXZ;
            _atmosphereRig.ConfigureForWorld(isLargePlanet: false);
            _atmosphereRig.ApplyMode(atmoMode);
            _worldRoot.AddChild(_terrainBuilder.BuildTerrainAndWater(_snapshot));
            _worldRoot.AddChild(_sceneryBuilder.BuildScenery(_snapshot, _hardwareBudget.CritterDensity));
            _tacticalOverlay = TacticalOverlayV2.BuildOverlay(_snapshot);
            _tacticalOverlay.Visible = _tacticalOverlayVisible;
            _worldRoot.AddChild(_tacticalOverlay);
            _perfHud.SetTitle("CIVITAS V2 — STYLE B2 (NORDIC VALLEY DEMO)");
        }
        else if (_activeScale == SceneScaleV2.SolarSystem)
        {
            _snapshot = null;
            _atmosphereRig.ConfigureForWorld(isLargePlanet: true);
            _atmosphereRig.ApplyMode(AtmosphereModeV2.DeepSpace);
            _worldRoot.AddChild(_solarSystemBuilder.BuildSolarSystem(_worldAdapter!.Campaign));
            _perfHud.SetTitle("CIVITAS V2 — STYLE B2 (2 STERNSYSTEM — SOL)");
        }
        else if (_activeScale == SceneScaleV2.Galaxy)
        {
            _snapshot = null;
            _atmosphereRig.ConfigureForWorld(isLargePlanet: true);
            _atmosphereRig.ApplyMode(AtmosphereModeV2.DeepSpace);
            _worldRoot.AddChild(_galaxyBuilder.BuildGalaxy(_worldAdapter!.Campaign));
            _perfHud.SetTitle("CIVITAS V2 — STYLE B2 (3 GALAXIE — MILCHSTRASSE)");
        }
        else if (_activeScale == SceneScaleV2.City)
        {
            _snapshot = _cityBuilder.BuildCitySnapshot();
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
            Image? initialFog = _activeTheme == WorldThemeV2.Earth ? _worldAdapter.BuildFogImage() : null;
            focusXZ = _worldAdapter.StartingWorldXZ;
            _tacticalOverlayVisible = _selectedUnitId.HasValue;

            _atmosphereRig.ConfigureForWorld(isLargePlanet: true);
            _atmosphereRig.ApplyMode(ResolveDefaultAtmosphere(atmoMode));
            _worldRoot.AddChild(_terrainBuilder.BuildTerrainAndWater(_snapshot, initialFog));
            _worldRoot.AddChild(_sceneryBuilder.BuildScenery(_snapshot, _hardwareBudget.CritterDensity));

            _tacticalOverlay = TacticalOverlayV2.BuildOverlay(_snapshot);
            _tacticalOverlay.Visible = _tacticalOverlayVisible;
            _worldRoot.AddChild(_tacticalOverlay);

            string titleSuffix = _activeTheme switch
            {
                WorldThemeV2.Mars => "MARS COLONY (STYLE B2)",
                WorldThemeV2.Moon => "LUNAR OUTPOST (STYLE B2)",
                WorldThemeV2.Exoplanet => "EXOPLANET KEPLER-B2 (STYLE B2)",
                _ => $"REAL CIVITAS.CORE EARTH ({_snapshot.GridWidth}×{_snapshot.GridHeight})",
            };
            _perfHud.SetTitle($"CIVITAS V2 — STYLE B2 ({titleSuffix})");
        }

        _cameraRig.Initialize(camPreset, _snapshot, focusXZ, _activeScale);
        _audioService.SetAmbienceForScale(_activeScale);
        bool suppressWeather = _activeScale is SceneScaleV2.SolarSystem or SceneScaleV2.Galaxy || _activeTheme != WorldThemeV2.Earth;
        _weatherRig.ApplyWeather(_uiSettings.Weather, suppressInSpace: suppressWeather);
        RefreshHudAndSelection();
    }

    private AtmosphereModeV2 ResolveDefaultAtmosphere(AtmosphereModeV2 fallback = AtmosphereModeV2.NordicDay)
    {
        if (_activeScale is SceneScaleV2.SolarSystem or SceneScaleV2.Galaxy) return AtmosphereModeV2.DeepSpace;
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

    private void HandleFoundSettlement()
    {
        if (_worldAdapter is null || !_worldAdapter.TryFoundSettlement(out HexCoordV2 foundedHex)) return;

        _audioService.PlayUiSfx(UiSfxKindV2.Settle);
        _selectedUnitId = null;
        _selectedHex = foundedHex;
        _hoveredHex = null;
        _tacticalOverlayVisible = false;

        _snapshot = _worldAdapter.ProjectSnapshot(selectedUnitId: null);
        _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
        _terrainBuilder.UpdateFogTexture(_worldAdapter.BuildFogImage());

        Vector2 settledXZ = _snapshot.HexToWorldXZ(foundedHex);
        _cameraRig.PanTo(settledXZ, _snapshot.SampleHeight(settledXZ.X, settledXZ.Y));
        _gameHud?.ShowToast(_uiSettings.T("Ur-Siedlung gegründet!", "Settlement founded!"));
        RefreshHudAndSelection();
    }

    private void HandleEndTurn()
    {
        if (_worldAdapter is null) return;

        _audioService.PlayUiSfx(UiSfxKindV2.EndTurn);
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

        if (_activeScale == SceneScaleV2.Planet && _activeTheme == WorldThemeV2.Earth && _tacticalOverlay is not null && _snapshot is not null)
        {
            _reachableHexes = _selectedUnitId.HasValue ? _worldAdapter.ComputeReachableHexes(_selectedUnitId.Value) : [];
            _reachableSet = [.. _reachableHexes];
            TacticalOverlayV2.UpdateOverlay(_tacticalOverlay, _snapshot, _reachableHexes, [], 0);
            _tacticalOverlay.Visible = _tacticalOverlayVisible && _reachableHexes.Length > 0;
        }

        PlanetTurnSession session = _worldAdapter.ActiveSession;
        PlanetaryUnitState? settler = _worldAdapter.GetPrimaryPlayerSettler();
        string selText = _activeScale switch
        {
            SceneScaleV2.City => _cityStatusText,
            SceneScaleV2.SolarSystem => "Sol-Sternsystem — Planet anklicken zum Landen · Mausrad Rein/Raus für 4-Skalen-Zoom",
            SceneScaleV2.Galaxy => "Milchstraße — Sternsystem anklicken zum Betreten · Mausrad Rein für Sternsystem",
            _ => _activeTheme != WorldThemeV2.Earth
                ? $"{_worldAdapter.PlanetName} Kolonie-Außenposten — Mausrad Raus: Sternsystem · [0] Stadt · [F6] Forschung"
                : (settler is not null
                    ? string.Create(CultureInfo.InvariantCulture, $"Siedler-Familie ({settler.MovementPoints}/{settler.MaxMovementPoints} MP) — Rechtsklick Bewegen · [B] Siedlung · Mausrad 4-Skalen-Zoom")
                    : "Ur-Siedlung gegründet! [0] Stadt · [2] System · [3] Galaxie · [F6] Forschung"),
        };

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
            _activeScale == SceneScaleV2.Planet && _activeTheme == WorldThemeV2.Earth && _worldAdapter.CanFoundSettlement(),
            _activeScale);
        _contextCard?.UpdateContext(_worldAdapter, _activeScale, _selectedHex, _selectedUnitId);
        RefreshHudMode();
    }

    private void BuildTransitionFadeOverlay()
    {
        var layer = new CanvasLayer { Name = "ScaleFadeOverlayV2", Layer = 25 };
        _fadeRect = new ColorRect
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            Color = new Color(0.02f, 0.04f, 0.08f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        layer.AddChild(_fadeRect);
        AddChild(layer);
    }

    private void TriggerFade()
    {
        _fadeAlpha = 0.65f;
        if (_fadeRect is not null) _fadeRect.Visible = true;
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
            $"GATE0_METRICS scale={_activeScale} world={_activeTheme} camera={_cameraRig.ActivePreset} atmo={_atmosphereRig.CurrentMode} fps={avgFps:F1} avg_frame_ms={avgMs:F2} draw_calls={_perfHud.LastDrawCalls} visible_tris={_perfHud.LastPrimitives} vram_mb={_perfHud.LastVramMb:F1} hw={_hardwareBudget.Tier} save_err={saveErr} path={_captureOutputPath}");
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
}
