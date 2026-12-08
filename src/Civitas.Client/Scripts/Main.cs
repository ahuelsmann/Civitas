using Civitas.Core.Generation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Root Godot scene controller assembling the A+B Hybrid 3D hex layers, multi-scale camera rig,
/// ACES lighting, interactive Settler -> Pioneer Camp -> City gameplay, and F1 Command Ledger overlay.
/// </summary>
public partial class Main : Node3D
{
    private WorldMapSceneBuilder _sceneBuilder = null!;
    private MultiScaleCameraRig _cameraRig = null!;
    private CommandLedgerHud _hud = null!;
    private Godot.Environment _worldEnvironment = null!;

    private Node3D _planetLayer = null!;
    private Node3D _starSystemLayer = null!;
    private Node3D _galaxyLayer = null!;

    private WorldSeed _activeSeed = WorldSeed.Default;
    private bool _isGridVisible = true;
    private HexCoord? _selectedCoord;
    private AncientEconomySnapshot _cachedEconomy;

    public override void _Ready()
    {
        SetupLightingAndEnvironment();

        _sceneBuilder = new WorldMapSceneBuilder(_activeSeed);
        BuildAndAttachWorldLayers();
        _cachedEconomy = _sceneBuilder.ComputeAncientEconomy();

        _hud = new CommandLedgerHud { Name = "CommandLedgerHud" };
        _hud.Initialize(new HudCallbacks(
            JumpToScale: scale => _cameraRig.JumpToScale(scale),
            Settle: TrySettleFromAction,
            UpgradeCamp: TryUpgradeFromAction,
            RegenerateSeed: RegenerateNewSeed,
            ToggleGrid: ToggleGridVisibility,
            ToggleViewMode: () => _cameraRig.ToggleViewMode(),
            EndTurn: EndTurnFromAction,
            OpenOrSwitchLedger: tab => HandleLedgerTabAction(tab, toggleIfSame: false),
            CloseLedger: CloseLedgerAndUnlockCamera));
        AddChild(_hud);

        _cameraRig = new MultiScaleCameraRig { Name = "MultiScaleCameraRig" };
        AddChild(_cameraRig);
        _cameraRig.Initialize(_sceneBuilder.GetWorldCenter, OnScaleChanged, _sceneBuilder.GetPlanetFocusCenter);

        GD.Print($"Civitas Godot 4.7.2 client initialized (Seed: {_activeSeed}).");
    }

    public override void _ExitTree()
    {
        _sceneBuilder?.Dispose();
    }

    public override void _Process(double delta)
    {
        _hud.UpdateStatus(
            _activeSeed,
            _cameraRig.ActiveScale,
            _cameraRig.ViewMode,
            _sceneBuilder.Session,
            _sceneBuilder.PlanetBorderGrid,
            _cachedEconomy,
            _isGridVisible,
            _cameraRig.ActiveScale == MapScale.Planet && _sceneBuilder.CanUpgradeAnyCamp(_selectedCoord),
            _selectedCoord);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseButton &&
            mouseButton.Pressed &&
            mouseButton.ButtonIndex == MouseButton.Left &&
            !_hud.IsLedgerOpen &&
            _cameraRig.ActiveScale == MapScale.Planet)
        {
            HandlePlanetLeftClick(mouseButton.Position);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        if (TryMapLedgerTab(keyEvent.Keycode, out LedgerTab hotkeyTab))
        {
            HandleLedgerTabAction(hotkeyTab, toggleIfSame: true);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_hud.IsLedgerOpen)
        {
            if (keyEvent.Keycode == Key.Escape)
            {
                CloseLedgerAndUnlockCamera();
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

            case Key.G:
                ToggleGridVisibility();
                GetViewport().SetInputAsHandled();
                break;

            case Key.B:
                TrySettleFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.U:
                TryUpgradeFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.Space:
                EndTurnFromAction();
                GetViewport().SetInputAsHandled();
                break;

            case Key.N:
                RegenerateNewSeed();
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

    private void HandlePlanetLeftClick(Vector2 screenPosition)
    {
        if (!_sceneBuilder.TryPickPlanetHex(_cameraRig.Camera, screenPosition, out HexCoord clickedCoord))
        {
            return;
        }

        if (_sceneBuilder.Session.CanMoveSettlerTo(clickedCoord) &&
            _sceneBuilder.Session.TryMoveSettler(clickedCoord))
        {
            _selectedCoord = _sceneBuilder.Session.Settler.Position;
        }
        else
        {
            _selectedCoord = clickedCoord;
        }

        RefreshHudAndPlanet();
    }

    private void RegenerateNewSeed()
    {
        _activeSeed = new WorldSeed(WorldSeed.SplitMix64(_activeSeed.Value));
        _sceneBuilder.Regenerate(_activeSeed);

        RemoveChild(_planetLayer);
        _planetLayer.QueueFree();
        RemoveChild(_starSystemLayer);
        _starSystemLayer.QueueFree();
        RemoveChild(_galaxyLayer);
        _galaxyLayer.QueueFree();

        BuildAndAttachWorldLayers();
        _cachedEconomy = _sceneBuilder.ComputeAncientEconomy();

        MapScale activeScale = _cameraRig.ActiveScale;
        _planetLayer.Visible = activeScale == MapScale.Planet;
        _starSystemLayer.Visible = activeScale == MapScale.StarSystem;
        _galaxyLayer.Visible = activeScale == MapScale.Galaxy;
        _cameraRig.JumpToScale(activeScale);

        RefreshOpenLedger(activeScale);
    }

    private void BuildAndAttachWorldLayers()
    {
        _selectedCoord = _sceneBuilder.Session.Settler.Position;

        _planetLayer = _sceneBuilder.BuildPlanetLayer(_selectedCoord);
        _starSystemLayer = _sceneBuilder.BuildStarSystemLayer();
        _galaxyLayer = _sceneBuilder.BuildGalaxyLayer();
        _sceneBuilder.SetGridVisible(_isGridVisible);

        _starSystemLayer.Position = _sceneBuilder.GetLayerOffset(MapScale.StarSystem);
        _starSystemLayer.Scale = Vector3.One * WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.StarSystem);
        _galaxyLayer.Position = _sceneBuilder.GetLayerOffset(MapScale.Galaxy);
        _galaxyLayer.Scale = Vector3.One * WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.Galaxy);

        AddChild(_planetLayer);
        AddChild(_starSystemLayer);
        AddChild(_galaxyLayer);
    }

    private void RefreshHudAndPlanet()
    {
        _cachedEconomy = _sceneBuilder.ComputeAncientEconomy();
        _sceneBuilder.RefreshPlanetDynamicVisuals(_selectedCoord);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void TrySettleFromAction()
    {
        if (_cameraRig.ActiveScale == MapScale.Planet && _sceneBuilder.Session.TrySettle())
        {
            _selectedCoord = _sceneBuilder.Session.Settler.Position;
            RefreshHudAndPlanet();
        }
    }

    private void TryUpgradeFromAction()
    {
        if (_cameraRig.ActiveScale == MapScale.Planet &&
            _sceneBuilder.TryUpgradeSelectedOrActiveCamp(_selectedCoord, out HexCoord upgradedCoord))
        {
            _selectedCoord = upgradedCoord;
            RefreshHudAndPlanet();
        }
    }

    private void EndTurnFromAction()
    {
        _sceneBuilder.AdvanceTurn();
        RefreshHudAndPlanet();
    }

    private void ToggleGridVisibility()
    {
        _isGridVisible = !_isGridVisible;
        _sceneBuilder.SetGridVisible(_isGridVisible);
        RefreshOpenLedger(_cameraRig.ActiveScale);
    }

    private void HandleLedgerTabAction(LedgerTab tab, bool toggleIfSame)
    {
        if (toggleIfSame && _hud.IsLedgerOpen && _hud.ActiveLedgerTab == tab)
        {
            CloseLedgerAndUnlockCamera();
            return;
        }

        MapScale activeScale = _cameraRig.ActiveScale;
        _hud.OpenOrSwitchLedger(
            tab,
            _sceneBuilder.BuildLedgerEntries(tab, activeScale, _isGridVisible, _selectedCoord),
            activeScale);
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
            activeScale);
    }

    private void OnScaleChanged(MapScale activeScale)
    {
        _planetLayer.Visible = activeScale == MapScale.Planet;
        _starSystemLayer.Visible = activeScale == MapScale.StarSystem;
        _galaxyLayer.Visible = activeScale == MapScale.Galaxy;

        if (_worldEnvironment is not null)
        {
            _worldEnvironment.BackgroundColor = activeScale == MapScale.Planet
                ? new Color(0.045f, 0.090f, 0.155f)
                : new Color(0.035f, 0.025f, 0.085f);
        }

        RefreshOpenLedger(activeScale);
    }

    private static bool TryMapLedgerTab(Key keycode, out LedgerTab tab)
    {
        switch (keycode)
        {
            case Key.F1:
                tab = LedgerTab.Overview;
                return true;
            case Key.F2:
                tab = LedgerTab.Economy;
                return true;
            case Key.F3:
                tab = LedgerTab.Sites;
                return true;
            case Key.F4:
                tab = LedgerTab.Borders;
                return true;
            case Key.F5:
                tab = LedgerTab.Diplomacy;
                return true;
            case Key.F6:
                tab = LedgerTab.Trees;
                return true;
            case Key.F7:
                tab = LedgerTab.Rankings;
                return true;
            default:
                tab = default;
                return false;
        }
    }

    private void SetupLightingAndEnvironment()
    {
        var sunLight = new DirectionalLight3D
        {
            Name = "SunLight",
            LightColor = Color.FromHtml("#FFF2DC"),
            LightEnergy = 1.05f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            ShadowBias = 0.03f,
            RotationDegrees = new Vector3(-48.0f, 36.0f, 0.0f),
        };
        AddChild(sunLight);

        var fillLight = new DirectionalLight3D
        {
            Name = "SkyFillLight",
            LightColor = Color.FromHtml("#7BA7D9"),
            LightEnergy = 0.26f,
            ShadowEnabled = false,
            RotationDegrees = new Vector3(-35.0f, -145.0f, 0.0f),
        };
        AddChild(fillLight);

        _worldEnvironment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.045f, 0.090f, 0.155f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.18f, 0.24f, 0.34f),
            AmbientLightEnergy = 0.45f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.90f,
            AdjustmentEnabled = true,
            AdjustmentBrightness = 1.02f,
            AdjustmentContrast = 1.08f,
            AdjustmentSaturation = 1.18f,
            GlowEnabled = true,
            GlowIntensity = 0.50f,
            GlowBloom = 0.08f,
            GlowHdrThreshold = 1.15f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
        };

        var worldEnv = new WorldEnvironment
        {
            Name = "WorldEnvironment",
            Environment = _worldEnvironment,
        };
        AddChild(worldEnv);
    }
}
