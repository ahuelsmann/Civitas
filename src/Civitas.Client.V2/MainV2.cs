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

    private CoreWorldAdapterV2? _earthAdapter;
    private WorldRenderSnapshotV2 _snapshot = null!;
    private AtmosphereRigV2 _atmosphereRig = null!;
    private TerrainV2Builder _terrainBuilder = null!;
    private SceneryV2Builder _sceneryBuilder = null!;
    private Node3D _tacticalOverlay = null!;
    private CameraRigV2 _cameraRig = null!;
    private PerfHudV2 _perfHud = null!;
    private GameHudV2? _gameHud;

    private int? _selectedUnitId;
    private HexCoordV2? _hoveredHex;
    private ImmutableArray<HexCoordV2> _reachableHexes = [];
    private HashSet<HexCoordV2> _reachableSet = [];

    private bool _hexGridVisible;
    private bool _tacticalOverlayVisible;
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
            out bool demoValley,
            out bool autoSettle);

        Image? initialFog = null;
        Vector2 initialFocusXZ;

        if (demoValley)
        {
            _snapshot = NordicValleyGeneratorV2.CreateNordicValleySlice();
            initialFocusXZ = _snapshot.SettlementCenterXZ;
        }
        else
        {
            _earthAdapter = new CoreWorldAdapterV2();
            if (autoSettle)
            {
                _ = _earthAdapter.TryFoundSettlement(out _);
            }

            PlanetaryUnitState? primarySettler = _earthAdapter.GetPrimaryPlayerSettler();
            _selectedUnitId = primarySettler?.Id;
            _snapshot = _earthAdapter.ProjectSnapshot(_selectedUnitId);
            initialFog = _earthAdapter.BuildFogImage();
            initialFocusXZ = _earthAdapter.StartingWorldXZ;
            _tacticalOverlayVisible = _selectedUnitId.HasValue;
        }

        _atmosphereRig = new AtmosphereRigV2(this);
        _atmosphereRig.ConfigureForWorld(_snapshot.IsRealEarth);
        _atmosphereRig.ApplyMode(initialAtmo);

        _terrainBuilder = new TerrainV2Builder();
        AddChild(_terrainBuilder.BuildTerrainAndWater(_snapshot, initialFog));

        _sceneryBuilder = new SceneryV2Builder();
        AddChild(_sceneryBuilder.BuildScenery(_snapshot));

        _tacticalOverlay = TacticalOverlayV2.BuildOverlay(_snapshot);
        _tacticalOverlay.Visible = _tacticalOverlayVisible;
        AddChild(_tacticalOverlay);

        _cameraRig = new CameraRigV2();
        AddChild(_cameraRig);
        _cameraRig.Initialize(initialCam, _snapshot, initialFocusXZ);

        _perfHud = new PerfHudV2();
        AddChild(_perfHud);
        _perfHud.SetTitle(_snapshot.IsRealEarth
            ? "CIVITAS V2 — STYLE B2 (REAL CIVITAS.CORE EARTH)"
            : "CIVITAS V2 — STYLE B2 (NORDIC VALLEY DEMO)");

        if (_earthAdapter is not null)
        {
            _gameHud = new GameHudV2();
            AddChild(_gameHud);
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

            RefreshEarthSelectionState();
        }

        RefreshHudMode();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_earthAdapter is null)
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

        switch (key.Keycode)
        {
            case Key.Key1:
                _cameraRig.ApplyPreset(CameraPresetV2.Strategic, immediate: false);
                RefreshHudMode();
                break;

            case Key.Key2:
                _cameraRig.ApplyPreset(CameraPresetV2.Mid, immediate: false);
                RefreshHudMode();
                break;

            case Key.Key3:
                _cameraRig.ApplyPreset(CameraPresetV2.Hero, immediate: false);
                RefreshHudMode();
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
                _tacticalOverlay.Visible = _tacticalOverlayVisible;
                RefreshHudMode();
                break;

            case Key.B:
                HandleFoundSettlement();
                break;

            case Key.Enter:
            case Key.KpEnter:
                HandleEndTurn();
                break;
        }
    }

    public override void _Process(double delta)
    {
        _sceneryBuilder.UpdateAnimation(delta);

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

    private void ToggleHexGrid()
    {
        _hexGridVisible = !_hexGridVisible;
        _terrainBuilder.SetHexGridVisible(_hexGridVisible);
        RefreshHudMode();
    }

    private void HandleEarthLeftClick(Vector2 screenPos)
    {
        if (_earthAdapter is null || !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ))
        {
            return;
        }

        if (!_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 clickedHex))
        {
            return;
        }

        PlanetaryUnitState? unit = _earthAdapter.FindPlayerUnitAt(clickedHex);
        if (unit is not null)
        {
            _selectedUnitId = unit.Id;
            _tacticalOverlayVisible = true;
            _hoveredHex = null;
            RefreshEarthSelectionState();
        }
        else
        {
            _selectedUnitId = null;
            _hoveredHex = null;
            _tacticalOverlayVisible = false;
            RefreshEarthSelectionState();
        }
    }

    private void HandleEarthHover(Vector2 screenPos)
    {
        if (_earthAdapter is null || !_selectedUnitId.HasValue ||
            !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ) ||
            !_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 hex))
        {
            return;
        }

        if (_hoveredHex == hex)
        {
            return;
        }

        _hoveredHex = hex;
        if (_reachableSet.Contains(hex))
        {
            ImmutableArray<HexCoordV2> path = _earthAdapter.ComputePlannedPath(_selectedUnitId.Value, hex, out int mpCost);
            TacticalOverlayV2.UpdateOverlay(_tacticalOverlay, _snapshot, _reachableHexes, path, mpCost);
        }
        else
        {
            TacticalOverlayV2.UpdateOverlay(_tacticalOverlay, _snapshot, _reachableHexes, [], 0);
        }
    }

    private void HandleEarthRightClick(Vector2 screenPos)
    {
        if (_earthAdapter is null || !_selectedUnitId.HasValue ||
            !_cameraRig.TryRaycastGround(screenPos, _snapshot, out Vector2 worldXZ) ||
            !_snapshot.TryWorldXZToHex(worldXZ, out HexCoordV2 targetHex))
        {
            return;
        }

        if (!_reachableSet.Contains(targetHex))
        {
            return;
        }

        int unitId = _selectedUnitId.Value;
        if (!_earthAdapter.TryMoveUnit(unitId, targetHex, out ImmutableArray<HexCoordV2> traversed))
        {
            return;
        }

        _snapshot = _earthAdapter.ProjectSnapshot(_selectedUnitId);
        _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
        _sceneryBuilder.StartUnitGlide(unitId, traversed, _snapshot);
        _terrainBuilder.UpdateFogTexture(_earthAdapter.BuildFogImage());

        Vector2 destXZ = _snapshot.HexToWorldXZ(targetHex);
        _cameraRig.SetFocusAnchor(destXZ, _snapshot.SampleHeight(destXZ.X, destXZ.Y));
        _hoveredHex = null;
        RefreshEarthSelectionState();
    }

    private void HandleFoundSettlement()
    {
        if (_earthAdapter is null || !_earthAdapter.TryFoundSettlement(out HexCoordV2 foundedHex))
        {
            return;
        }

        _selectedUnitId = null;
        _hoveredHex = null;
        _tacticalOverlayVisible = false;

        _snapshot = _earthAdapter.ProjectSnapshot(selectedUnitId: null);
        _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
        _terrainBuilder.UpdateFogTexture(_earthAdapter.BuildFogImage());

        Vector2 settledXZ = _snapshot.HexToWorldXZ(foundedHex);
        _cameraRig.PanTo(settledXZ, _snapshot.SampleHeight(settledXZ.X, settledXZ.Y));
        RefreshEarthSelectionState();
    }

    private void HandleEndTurn()
    {
        if (_earthAdapter is null)
        {
            return;
        }

        _earthAdapter.EndTurn();
        PlanetaryUnitState? primarySettler = _earthAdapter.GetPrimaryPlayerSettler();
        if (primarySettler is not null && !_selectedUnitId.HasValue)
        {
            _selectedUnitId = primarySettler.Id;
            _tacticalOverlayVisible = true;
        }

        _hoveredHex = null;
        _snapshot = _earthAdapter.ProjectSnapshot(_selectedUnitId);
        _sceneryBuilder.SyncEarthUnitsAndSettlements(_snapshot);
        _terrainBuilder.UpdateFogTexture(_earthAdapter.BuildFogImage());
        RefreshEarthSelectionState();
    }

    private void RefreshEarthSelectionState()
    {
        if (_earthAdapter is null)
        {
            return;
        }

        _reachableHexes = _selectedUnitId.HasValue
            ? _earthAdapter.ComputeReachableHexes(_selectedUnitId.Value)
            : [];
        _reachableSet = [.. _reachableHexes];

        TacticalOverlayV2.UpdateOverlay(_tacticalOverlay, _snapshot, _reachableHexes, [], 0);
        _tacticalOverlay.Visible = _tacticalOverlayVisible && _reachableHexes.Length > 0;

        PlanetTurnSession session = _earthAdapter.ActiveSession;
        PlanetaryUnitState? settler = _earthAdapter.GetPrimaryPlayerSettler();
        string selText = settler is not null
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"Siedler-Familie aktiv ({settler.MovementPoints}/{settler.MaxMovementPoints} MP) — Rechtsklick zum Bewegen, [B] Siedlung gründen")
            : "Ur-Siedlung gegründet! [Enter] Runde beenden, [1/2/3] Kamera";

        _gameHud?.UpdateTurnAndWorld(
            _earthAdapter.PlanetName,
            session.Dimensions.Width,
            session.Dimensions.Height,
            _earthAdapter.TurnNumber,
            session.Stockpile.Get(ResourceKind.Food),
            session.Stockpile.Get(ResourceKind.Materials),
            session.Stockpile.Get(ResourceKind.Energy),
            session.Stockpile.Get(ResourceKind.Credits),
            session.Settlements.Count,
            selText,
            _earthAdapter.CanFoundSettlement());
        RefreshHudMode();
    }

    private void CaptureAndQuit(double avgDeltaSeconds)
    {
        double avgMs = avgDeltaSeconds * 1000.0;
        double avgFps = avgDeltaSeconds > 0.0001 ? 1.0 / avgDeltaSeconds : _perfHud.LastFps;

        Image img = GetViewport().GetTexture().GetImage();
        string? dir = System.IO.Path.GetDirectoryName(_captureOutputPath);
        if (!string.IsNullOrEmpty(dir))
        {
            _ = System.IO.Directory.CreateDirectory(dir);
        }

        Error saveErr = img.SavePng(_captureOutputPath!);
        string metricsLine = string.Create(
            CultureInfo.InvariantCulture,
            $"GATE0_METRICS camera={_cameraRig.ActivePreset} atmo={_atmosphereRig.CurrentMode} fps={avgFps:F1} avg_frame_ms={avgMs:F2} draw_calls={_perfHud.LastDrawCalls} visible_tris={_perfHud.LastPrimitives} vram_mb={_perfHud.LastVramMb:F1} save_err={saveErr} path={_captureOutputPath}");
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
        out bool autoSettle)
    {
        cameraPreset = CameraPresetV2.Mid;
        atmosphereMode = AtmosphereModeV2.NordicDay;
        capturePath = null;
        demoValley = false;
        autoSettle = false;

        string[] allArgs = [.. OS.GetCmdlineArgs(), .. OS.GetCmdlineUserArgs()];
        foreach (string arg in allArgs)
        {
            if (arg.StartsWith("--camera=", StringComparison.OrdinalIgnoreCase))
            {
                string val = arg["--camera=".Length..].Trim();
                cameraPreset = val.ToUpperInvariant() switch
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
        }
    }
}
