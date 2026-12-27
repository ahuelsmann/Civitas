using System.Globalization;
using Civitas.Client.V2.Camera;
using Civitas.Client.V2.Hud;
using Civitas.Client.V2.Rendering;
using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2;

public partial class MainV2 : Node3D
{
    private const int CaptureWarmupFrames = 48;
    private const int CaptureMeasureFrames = 20;

    private AtmosphereRigV2 _atmosphereRig = null!;
    private TerrainV2Builder _terrainBuilder = null!;
    private SceneryV2Builder _sceneryBuilder = null!;
    private Node3D _tacticalOverlay = null!;
    private CameraRigV2 _cameraRig = null!;
    private PerfHudV2 _perfHud = null!;

    private bool _hexGridVisible;
    private bool _tacticalOverlayVisible;
    private string? _captureOutputPath;
    private int _frameCounter;
    private double _measuredDeltaSum;
    private int _measuredFrames;
    private bool _captureCompleted;

    public override void _Ready()
    {
        ParseCommandLine(out CameraPresetV2 initialCam, out AtmosphereModeV2 initialAtmo, out _captureOutputPath);

        WorldRenderSnapshotV2 snapshot = NordicValleyGeneratorV2.CreateNordicValleySlice();

        _atmosphereRig = new AtmosphereRigV2(this);
        _atmosphereRig.ApplyMode(initialAtmo);

        _terrainBuilder = new TerrainV2Builder();
        AddChild(_terrainBuilder.BuildTerrainAndWater(snapshot));

        _sceneryBuilder = new SceneryV2Builder();
        AddChild(_sceneryBuilder.BuildScenery(snapshot));

        _tacticalOverlay = TacticalOverlayV2.BuildOverlay(snapshot);
        _tacticalOverlay.Visible = _tacticalOverlayVisible;
        AddChild(_tacticalOverlay);

        _cameraRig = new CameraRigV2();
        AddChild(_cameraRig);
        _cameraRig.Initialize(initialCam);

        _perfHud = new PerfHudV2();
        AddChild(_perfHud);
        RefreshHudMode();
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
                _hexGridVisible = !_hexGridVisible;
                _terrainBuilder.SetHexGridVisible(_hexGridVisible);
                RefreshHudMode();
                break;

            case Key.T:
                _tacticalOverlayVisible = !_tacticalOverlayVisible;
                _tacticalOverlay.Visible = _tacticalOverlayVisible;
                RefreshHudMode();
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
        out string? capturePath)
    {
        cameraPreset = CameraPresetV2.Mid;
        atmosphereMode = AtmosphereModeV2.NordicDay;
        capturePath = null;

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
        }
    }
}
