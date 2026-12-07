using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Root Godot scene controller assembling the A+B Hybrid 3D hex layers, multi-scale camera rig,
/// lighting, and F1 Command Ledger overlay.
/// </summary>
public partial class Main : Node3D
{
    private WorldMapSceneBuilder _sceneBuilder = null!;
    private MultiScaleCameraRig _cameraRig = null!;
    private CommandLedgerHud _hud = null!;

    private Node3D _planetLayer = null!;
    private Node3D _starSystemLayer = null!;
    private Node3D _galaxyLayer = null!;

    public override void _Ready()
    {
        SetupLightingAndEnvironment();

        _sceneBuilder = new WorldMapSceneBuilder();
        _planetLayer = _sceneBuilder.BuildPlanetLayer();
        _starSystemLayer = _sceneBuilder.BuildStarSystemLayer();
        _galaxyLayer = _sceneBuilder.BuildGalaxyLayer();

        _starSystemLayer.Position = _sceneBuilder.GetLayerOffset(MapScale.StarSystem);
        _starSystemLayer.Scale = Vector3.One * WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.StarSystem);
        _galaxyLayer.Position = _sceneBuilder.GetLayerOffset(MapScale.Galaxy);
        _galaxyLayer.Scale = Vector3.One * WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.Galaxy);

        AddChild(_planetLayer);
        AddChild(_starSystemLayer);
        AddChild(_galaxyLayer);

        _hud = new CommandLedgerHud { Name = "CommandLedgerHud" };
        AddChild(_hud);

        _cameraRig = new MultiScaleCameraRig { Name = "MultiScaleCameraRig" };
        AddChild(_cameraRig);
        _cameraRig.Initialize(_sceneBuilder.GetWorldCenter, OnScaleChanged);

        GD.Print("Civitas Godot 4.7.2 client initialized.");
    }

    public override void _Process(double delta)
    {
        _hud.UpdateStatus(
            _cameraRig.ActiveScale,
            _cameraRig.ViewMode,
            _cameraRig.YawDegrees,
            _cameraRig.OrthoSize);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        if (_hud.IsLedgerOpen)
        {
            if (keyEvent.Keycode == Key.F1)
            {
                _hud.ToggleLedger(
                    _sceneBuilder.BuildLedgerEntries(_cameraRig.ActiveScale),
                    _cameraRig.ActiveScale);
                _cameraRig.SetNavigationLocked(false);
                GetViewport().SetInputAsHandled();
            }
            else if (keyEvent.Keycode == Key.Escape)
            {
                _hud.CloseLedger();
                _cameraRig.SetNavigationLocked(false);
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        switch (keyEvent.Keycode)
        {
            case Key.Tab:
                _cameraRig.ToggleViewMode();
                GetViewport().SetInputAsHandled();
                break;

            case Key.F1:
                _hud.ToggleLedger(
                    _sceneBuilder.BuildLedgerEntries(_cameraRig.ActiveScale),
                    _cameraRig.ActiveScale);
                _cameraRig.SetNavigationLocked(_hud.IsLedgerOpen);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Key1:
                _cameraRig.JumpToScale(MapScale.Planet);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Key2:
                _cameraRig.JumpToScale(MapScale.StarSystem);
                GetViewport().SetInputAsHandled();
                break;

            case Key.Key3:
                _cameraRig.JumpToScale(MapScale.Galaxy);
                GetViewport().SetInputAsHandled();
                break;

            case Key.R:
                _cameraRig.ResetView();
                GetViewport().SetInputAsHandled();
                break;

            case Key.Escape:
                GetTree().Quit();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void OnScaleChanged(MapScale activeScale)
    {
        _planetLayer.Visible = activeScale == MapScale.Planet;
        _starSystemLayer.Visible = activeScale == MapScale.StarSystem;
        _galaxyLayer.Visible = activeScale == MapScale.Galaxy;

        _hud.RefreshLedgerIfOpen(
            _sceneBuilder.BuildLedgerEntries(activeScale),
            activeScale);
    }

    private void SetupLightingAndEnvironment()
    {
        var sunLight = new DirectionalLight3D
        {
            Name = "SunLight",
            LightColor = new Color(1.0f, 0.96f, 0.88f),
            LightEnergy = 1.25f,
            ShadowEnabled = false,
            RotationDegrees = new Vector3(-52.0f, 34.0f, 0.0f),
        };
        AddChild(sunLight);

        var fillLight = new DirectionalLight3D
        {
            Name = "SkyFillLight",
            LightColor = new Color(0.65f, 0.78f, 0.95f),
            LightEnergy = 0.40f,
            ShadowEnabled = false,
            RotationDegrees = new Vector3(-35.0f, -145.0f, 0.0f),
        };
        AddChild(fillLight);

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.0705882f, 0.0980392f, 0.133333f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.54f, 0.62f, 0.74f),
            AmbientLightEnergy = 0.55f,
        };

        var worldEnv = new WorldEnvironment
        {
            Name = "WorldEnvironment",
            Environment = environment,
        };
        AddChild(worldEnv);
    }
}
