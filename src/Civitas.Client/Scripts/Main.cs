using System.Buffers.Binary;
using Civitas.Application.Presentation;
using Civitas.Application.Settings;
#if DEBUG
using Civitas.Application.Services;
#endif
using Civitas.Core.Events;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Root Godot scene controller assembling the A+B Hybrid 3D hex layers, multi-scale camera rig,
/// ACES lighting, interactive Settler -> Pioneer Camp -> City gameplay, and F1 Command Ledger overlay.
/// </summary>
public partial class Main : Node3D
{
    private readonly CivitasClientCompositionRoot _compositionRoot = new();

    private WorldMapSceneBuilder _sceneBuilder = null!;
    private MultiScaleCameraRig _cameraRig = null!;
    private CommandLedgerHud _hud = null!;
    private SpaceOperationsHud _spaceHud = null!;
    private PauseGameMenuOverlay _pauseMenu = null!;
#if DEBUG
    private FigureToolboxOverlay _figureToolbox = null!;
    private DeveloperToolsOverlay _developerTools = null!;
#endif
    private Godot.Environment _worldEnvironment = null!;
    private DirectionalLight3D _sunLight = null!;
    private DirectionalLight3D _fillLight = null!;
    private CancellationTokenSource? _regenerationCts;
    private CancellationTokenSource? _saveLoadCts;

    private Node3D _planetLayersContainer = null!;
    private Node3D _planetLayer = null!;
    private Node3D _starSystemLayer = null!;
    private Node3D _galaxyLayer = null!;
    private Node3D _cityLayer = null!;

    private WorldSeed _activeSeed = CreateRandomStartupSeed();
    private bool _isGridVisible;
    private bool _isSymbolic2DMode;
    private VisualSkin3DId _activeVisualSkin = VisualSkin3DId.OrganicAtlas;
    private HexCoord? _selectedCoord;
    private HexCoord? _starSystemSelectedCoord;
    private HexCoord? _galaxySelectedCoord;
    private bool _isSettlerSelected;
    private int? _selectedPlanetUnitId;
    private int? _pendingAttackUnitId;
    private string? _unitActionStatusMessage;
    private int? _selectedSpaceUnitId;
    private CityBuildTool _activeCityTool = CityBuildTool.Inspect;
    private HexCoord? _citySelectedCoord;
    private string? _cityStatusMessage;
    private bool _isDraggingMovePath;
    private bool _chordPanJustUsed;
    private bool _hasPendingLeftClick;
    private bool _pendingLeftDoubleClick;
    private Vector2 _pendingLeftClickPos;
    private MapScale _pendingLeftClickScale;
    private HexCoord? _dragHoveredCoord;
    private int _dragPreviewMovementPoints = -1;
    private HexCoord _dragPreviewStartCoord;
    private HexPathResult _dragPreviewPath = HexPathResult.Unreachable;
    private readonly List<IDisposable> _eventBusSubscriptions = [];
    private double _elapsedSeconds;
    private CampaignEconomySnapshot _cachedEconomy;
    private string? _capturePreviewPath;
    private int _capturePreviewFrameCountdown;
    private readonly LiveCompanionTelemetry _liveTelemetry = new();
    private bool _isLiveTelemetryInitialized;
    private bool _isShowcaseMode;
    private (HexCoord SystemCoord, HexCoord PlanetCoord) _lastTelemetryPlanetKey;

    public override void _EnterTree()
    {
        SubscribeToLanguageChanges();
    }

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false;
        if (SuperGrafikShowcaseController.TryLaunchIfRequested(this)) { _isShowcaseMode = true; return; }
        InitializeResponsiveUiScale();
        UserSettings startupSettings = LoadStartupUserSettings();
        SubscribeToLanguageChanges();
        SetupLightingAndEnvironment();
        ApplyCliSeedOverrideIfRequested(OS.GetCmdlineUserArgs());
        _sceneBuilder = _compositionRoot.CreateWorldMapSceneBuilder(_activeSeed);
        _sceneBuilder.SetVisualSkin(_activeVisualSkin);
        BuildAndAttachWorldLayers();
        _cachedEconomy = _sceneBuilder.ComputeEconomy();
        _hud = _compositionRoot.CreateCommandLedgerHud();
        _hud.Initialize(new HudCallbacks(
            JumpToScale: JumpToScaleFromAction,
            Settle: TrySettleFromAction,
            UpgradeCamp: TryUpgradeFromAction,
            Undo: TryUndoFromAction,
            Redo: TryRedoFromAction,
            ToggleGrid: ToggleGridVisibility,
            ToggleOrbits: ToggleOrbitsVisibility,
            ToggleViewMode: ToggleViewModeFromAction,
            CycleTimeOfDay: CycleTimeOfDayFromAction,
            EndTurn: EndTurnFromAction,
            OpenOrSwitchLedger: tab => HandleLedgerTabAction(tab, toggleIfSame: false),
            CloseLedger: CloseLedgerAndUnlockCamera,
            UnlockProgressionNode: TryUnlockProgressionNodeFromAction,
            SelectCityTool: SelectCityToolFromAction,
            EstablishSpecializedSite: TryEstablishSpecializedSiteFromAction,
            ExecuteUnitAction: TryExecuteUnitActionFromAction,
            RecruitUnit: TryRecruitUnitFromAction,
            RecruitCatalogUnit: TryRecruitCatalogUnitFromAction,
            CancelCityQueueItem: CancelCityQueueItemFromAction,
            MoveCityQueueItem: MoveCityQueueItemFromAction,
#if DEBUG
            ToggleDeveloperTools: ToggleDeveloperToolsFromAction,
#endif
            OpenPauseMenu: OpenPauseMenuAndLockCamera));
        AddChild(_hud);

#if DEBUG
        _figureToolbox = _compositionRoot.CreateFigureToolboxOverlay();
        _figureToolbox.Initialize(new FigureToolboxCallbacks(
            ResolveEntryTexture: entry => _sceneBuilder.GetToolboxEntryTexture(entry),
            DragStarted: OnToolboxDragStarted,
            DragMoved: OnToolboxDragMoved,
            DragEnded: OnToolboxDragEnded,
            DragCancelled: OnToolboxDragCancelled,
            Closed: () => _sceneBuilder.ClearToolboxDropPreview()));
        AddChild(_figureToolbox);

        _developerTools = _compositionRoot.CreateDeveloperToolsOverlay();
        _developerTools.Initialize(new DeveloperToolsCallbacks(
            RegenerateSeed: RegenerateNewSeed,
            ToggleFog: ToggleFogVisibility,
            ToggleFigureToolbox: ToggleFigureToolboxFromAction));
        AddChild(_developerTools);
#endif

        _pauseMenu = _compositionRoot.CreatePauseGameMenuOverlay();
        _pauseMenu.Initialize(
            new PauseMenuCallbacks(
                Resume: ClosePauseMenuAndUnlockCamera,
                QuickSave: QuickSaveFromPauseMenu,
                QuickLoad: QuickLoadFromPauseMenu,
                LoadSample: LoadSampleFromPauseMenu,
                NewGame: NewGameFromPauseMenu,
                ToggleLanguage: ToggleLanguageFromPauseMenu,
                Quit: QuitFromPauseMenu),
            new PauseSettingsCallbacks(
                GetCurrentSettings: GetCurrentSettingsSnapshot,
                PreviewSettings: PreviewUserSettingsFromPauseMenu,
                UpdateSettings: updater => UpdateUserSettingsFromPauseMenu(updater, showSavedStatus: true),
                ResetSettings: ResetUserSettingsFromPauseMenu));
        AddChild(_pauseMenu);

        _spaceHud = _compositionRoot.CreateSpaceOperationsHud();
        InitializeSpaceHudCallbacks();
        AddChild(_spaceHud);

        _cameraRig = CivitasClientCompositionRoot.CreateCameraRig();
        AddChild(_cameraRig);
        _cameraRig.Initialize(
            _sceneBuilder.GetWorldCenter,
            OnScaleChanged,
            _sceneBuilder.GetPlanetFocusCenter,
            ShouldSuppressRightOrbit,
            _sceneBuilder.GetCityFocusCenter,
            () => _sceneBuilder.HasAnySettlement,
            () => _sceneBuilder.PlanetWrapPeriodX,
            _sceneBuilder.GetStarSystemFocusCenter,
            CanDrillDownAt,
            TryExecuteDrillDownAt,
            _sceneBuilder.GetGalaxyFocusCenter,
            _sceneBuilder.GetPanBounds,
            _sceneBuilder.GetParentScaleFocusCenter,
            IsExternalCameraDragActive,
            IsPendingScaleTransition, _sceneBuilder.GetPlanetWrapMaxOrthoSize);

        ApplyStartupSceneAndCameraSettings(startupSettings);
        InitializeYieldOverlay();

        string[] userArgs = OS.GetCmdlineUserArgs();
#if DEBUG
        ApplyProfileTransitionsCliFlagsIfRequested(userArgs);
#endif

        ApplyPlanetMarsCliFlagIfRequested(userArgs);

        if (TryResolveCliViewMode(userArgs, out CameraViewMode requestedViewMode))
        {
            _cameraRig.SetViewMode(requestedViewMode, immediate: true);
        }

        if (Array.Exists(userArgs, static arg => string.Equals(arg, "--grid-on", StringComparison.OrdinalIgnoreCase) || string.Equals(arg, "--grid=on", StringComparison.OrdinalIgnoreCase)))
        {
            _isGridVisible = true;
            _sceneBuilder.SetGridVisible(true);
        }

        _isSymbolic2DMode = ShouldUseSymbolic2DMode();
        _sceneBuilder.SetSymbolic2DMode(_isSymbolic2DMode, _selectedCoord, _isSettlerSelected, _selectedSpaceUnitId, _citySelectedCoord, _selectedPlanetUnitId, _starSystemSelectedCoord, _galaxySelectedCoord);

#if DEBUG
        if (_compositionRoot.DeveloperToolsPolicy.IsActionAllowed(DeveloperToolAction.ToggleFog) &&
            Array.Exists(userArgs, static arg => string.Equals(arg, "--fog-off", StringComparison.OrdinalIgnoreCase)))
        {
            _sceneBuilder.SetFogEnabled(false, _selectedCoord, _isSettlerSelected, _selectedSpaceUnitId, _selectedPlanetUnitId, _starSystemSelectedCoord, _galaxySelectedCoord);
        }
#endif

        ConfigureUndoRedoService();
        SubscribeToDomainEvents();

        if (TryResolveCliScale(userArgs, out MapScale requestedScale) &&
            (requestedScale != MapScale.City || _sceneBuilder.HasAnySettlement))
        {
            _cameraRig.JumpToScale(requestedScale);
        }

        _hud.UpdateZoomProgress(_cameraRig.GlobalZoomProgress, _cameraRig.ActiveScale);
        ApplyRevealGalaxyCliFlagIfRequested(userArgs);
        ApplyCaptureCameraCliFlagsIfRequested(userArgs);
        if (TryResolveCliCapturePath(userArgs, out string? capturePath))
        {
            _capturePreviewPath = capturePath;
            _capturePreviewFrameCountdown = 8;
        }
        else
        {
            ScheduleNeighborPlanetPrewarm(_sceneBuilder.Campaign.ActivePlanetCoord);
        }

        if (!string.IsNullOrWhiteSpace(_compositionRoot.CatalogLoadErrorMessage))
        {
            _unitActionStatusMessage = _compositionRoot.CatalogLoadErrorMessage;
        }

        InitializeAudio(userArgs);
        InitializeLiveTelemetry();
        GD.Print($"Civitas Godot 4.7.2 client initialized (Seed: {_activeSeed}).");
    }

    public override void _Notification(int what)
    {
        if ((long)what == NotificationWMCloseRequest)
        {
            QuitFromPauseMenu();
        }
    }

    public override void _ExitTree()
    {
        if (!_isShowcaseMode) TeardownResponsiveUiScale();
        UnsubscribeFromLanguageChanges();
        UnsubscribeFromDomainEvents();
        TeardownAudio();
        CancelPendingBackgroundTasks();
        bool settingsFlushed = WaitForPendingSettingsSaveBeforeDispose();
        (_compositionRoot.CampaignEventLog as IDisposable)?.Dispose();
        if (settingsFlushed)
        {
            (_compositionRoot.UserSettingsService as IDisposable)?.Dispose();
        }

        _sceneBuilder?.Dispose();
        PbrTerrainTextureFactory.DisposeAll();
        CelestialBodyPbrTextureFactory.DisposeAll();
        PropLodController.DisposeStaticCaches();
        UnitPbrMaterialLibrary.DisposeAll();
    }
    private void SubscribeToDomainEvents()
    {
        UnsubscribeFromDomainEvents();
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<TurnAdvancedEvent>(
            evt => _unitActionStatusMessage = _compositionRoot.CampaignEventLog.FormatEvent(evt)));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<PlanetColonizedEvent>(
            evt => _unitActionStatusMessage = _compositionRoot.CampaignEventLog.FormatEvent(evt)));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<TechUnlockedEvent>(
            evt => _unitActionStatusMessage = _compositionRoot.CampaignEventLog.FormatEvent(evt)));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<SettlementFoundedEvent>(
            evt => _unitActionStatusMessage = _compositionRoot.CampaignEventLog.FormatEvent(evt)));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<CityBuildingQueuedEvent>(
            evt => _cityStatusMessage = _compositionRoot.CampaignEventLog.FormatEvent(evt)));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<CityBuildingCompletedEvent>(
            evt => _cityStatusMessage = _compositionRoot.CampaignEventLog.FormatEvent(evt)));
        SubscribeTelemetryDomainEvents();
    }

    private void UnsubscribeFromDomainEvents()
    {
        foreach (IDisposable subscription in _eventBusSubscriptions)
        {
            subscription.Dispose();
        }

        _eventBusSubscriptions.Clear();
    }

    public override void _Process(double delta)
    {
        SyncResponsiveUiScaleIfChanged();
        _elapsedSeconds += delta;
        MapScale activeScale = _cameraRig.ActiveScale;
        var selectedPlanetUnit = ResolveSelectedPlanetUnit();
        bool settlerSelectedAlive = _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive;
        bool hasSelectedPlanetUnit = selectedPlanetUnit is not null;
        bool hasSelectedSpaceUnit = activeScale != MapScale.Planet && ResolveSelectedSpaceUnit(activeScale) is not null;
        bool anyUnitSelected = activeScale == MapScale.Planet ? (hasSelectedPlanetUnit || settlerSelectedAlive) : hasSelectedSpaceUnit;

        bool symbolic2D = ShouldUseSymbolic2DMode();
        if (symbolic2D != _isSymbolic2DMode)
        {
            _isSymbolic2DMode = symbolic2D;
            _sceneBuilder.SetSymbolic2DMode(_isSymbolic2DMode, _selectedCoord, settlerSelectedAlive, _selectedSpaceUnitId, _citySelectedCoord, _selectedPlanetUnitId, _starSystemSelectedCoord, _galaxySelectedCoord);
            if (_isDraggingMovePath)
            {
                UpdateMovePathDragPreview(GetViewport().GetMousePosition(), forceRecompute: true);
            }
        }

        _sceneBuilder.UpdateSelectionVisualPulse(_elapsedSeconds, anyUnitSelected);
        _sceneBuilder.UpdateSpaceVisuals(delta, _elapsedSeconds, activeScale, _cameraRig.OrthoSize, _cameraRig.WrappedRenderTargetPosition);
        TrackActiveZoomForPrewarm(_cameraRig.OrthoSize);
        _sceneBuilder.UpdateDayNightAndWeather(delta, activeScale, _sunLight, _fillLight, _worldEnvironment, _cameraRig.OrthoSize);

        MouseButtonMask heldButtons = Input.GetMouseButtonMask();
        if ((heldButtons & (MouseButtonMask.Left | MouseButtonMask.Right)) == 0)
        {
            _chordPanJustUsed = false;
            _hasPendingLeftClick = false;
            _pendingLeftDoubleClick = false;
        }

        if (_isDraggingMovePath)
        {
            MouseButtonMask buttons = heldButtons;
            if ((buttons & MouseButtonMask.Right) == 0 ||
                (buttons & MouseButtonMask.Left) != 0 ||
                _hud.IsLedgerOpen ||
                _pauseMenu.IsOpen ||
                !anyUnitSelected)
            {
                if ((buttons & MouseButtonMask.Left) != 0)
                {
                    _chordPanJustUsed = true;
                }

                CancelMovePathDrag();
            }
            else
            {
                UpdateMovePathDragPreview(GetViewport().GetMousePosition());
            }
        }

#if DEBUG
        bool devEnabled = _compositionRoot.DeveloperToolsPolicy.IsEnabled;
        _figureToolbox.SetAvailable(devEnabled && activeScale != MapScale.City && !_hud.IsLedgerOpen && !_pauseMenu.IsOpen, activeScale);
        _developerTools.SetAvailable(devEnabled && !_hud.IsLedgerOpen && !_pauseMenu.IsOpen);
        _developerTools.UpdateDiagnostics(
            _activeSeed,
            _sceneBuilder.IsFogEnabled,
            _figureToolbox.IsOpen,
            activeScale,
            _sceneBuilder.Campaign.ActivePlanetDescriptor.Name,
            Engine.GetFramesPerSecond());
        _hud.SetDeveloperToolsOpen(_developerTools.IsOpen);
#endif
        ShowcaseFigureKind? selectedShowcaseFigure =
            activeScale == MapScale.Planet &&
            _selectedCoord.HasValue &&
            !_selectedPlanetUnitId.HasValue &&
            _sceneBuilder.TryGetShowcaseFigureAt(_selectedCoord.Value, out ShowcaseFigureKind showcaseKind)
                ? showcaseKind
                : null;

        _hud.UpdateStatus(
            activeScale,
            _cameraRig.ViewMode,
            _sceneBuilder.Campaign,
            _cachedEconomy,
            _isGridVisible,
            activeScale == MapScale.Planet && _sceneBuilder.CanUpgradeAnyCamp(_selectedCoord),
            _selectedCoord,
            settlerSelectedAlive,
            _selectedPlanetUnitId,
            _unitActionStatusMessage,
            _sceneBuilder.ActiveCityMap,
            _activeCityTool,
            _citySelectedCoord,
            _cityStatusMessage,
            _sceneBuilder.IsFogEnabled,
            _sceneBuilder.DayNightWeather.Mode,
            _starSystemSelectedCoord,
            _galaxySelectedCoord,
            _selectedSpaceUnitId,
            _sceneBuilder.IsOrbitsVisible,
            selectedShowcaseFigure);

        _spaceHud.UpdateState(
            _sceneBuilder.Campaign,
            activeScale,
            _selectedSpaceUnitId,
            _hud.IsLedgerOpen || _pauseMenu.IsOpen);

        SyncOverlayDockLayouts();
        UpdateYieldOverlayState(activeScale, settlerSelectedAlive);

        SyncCameraHudState(activeScale);
        ProcessAudio(delta);

        if (_capturePreviewPath is not null && --_capturePreviewFrameCountdown <= 0)
        {
            string targetPath = _capturePreviewPath;
            _capturePreviewPath = null;
            CaptureViewportPreview(targetPath);
        }
    }

    private void BuildAndAttachWorldLayers()
    {
        _selectedCoord = _sceneBuilder.Session.Settler.Position;
        _selectedPlanetUnitId = _sceneBuilder.Session.Units.Count > 0 ? _sceneBuilder.Session.Units[0].Id : null;
        _isSettlerSelected = _selectedPlanetUnitId.HasValue && _sceneBuilder.Session.Settler.IsAlive;
        _starSystemSelectedCoord = _sceneBuilder.StarSystemMap.EarthCoord;
        _galaxySelectedCoord = _sceneBuilder.GalaxyMap.HomeSystemCoord;

        RebuildWorldLayerNodes();
    }

    private void RebuildWorldLayerNodes()
    {
        EnsurePlanetLayersContainer();
        _cityLayer = _sceneBuilder.BuildCityLayer(_citySelectedCoord);
        _planetLayer = _sceneBuilder.AcquirePlanetLayer(_selectedCoord, _isSettlerSelected, _selectedPlanetUnitId);
        _renderedPlanetMap = _sceneBuilder.PlanetMap;
        _starSystemLayer = _sceneBuilder.BuildStarSystemLayer(_starSystemSelectedCoord, _selectedSpaceUnitId);
        _galaxyLayer = _sceneBuilder.BuildGalaxyLayer(_galaxySelectedCoord, _selectedSpaceUnitId);
        _sceneBuilder.SetGridVisible(_isGridVisible);

        _starSystemLayer.Position = _sceneBuilder.GetLayerOffset(MapScale.StarSystem);
        _starSystemLayer.Scale = Vector3.One * WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.StarSystem);
        _galaxyLayer.Position = _sceneBuilder.GetLayerOffset(MapScale.Galaxy);
        _galaxyLayer.Scale = Vector3.One * WorldMapSceneBuilder.GetLayerScaleFactor(MapScale.Galaxy);

        AddChild(_cityLayer);
        AttachPlanetLayerToContainer(_planetLayer);
        AddChild(_starSystemLayer);
        AddChild(_galaxyLayer);
        SyncScaleLayerVisibility(_cameraRig?.ActiveScale ?? MapScale.Planet);
        MarkYieldOverlayDirty();
    }

    private void RebuildActivePlanetLayer(
        WorldMapSceneBuilder.PreparedPlanetSceneData? prepared = null,
        bool trustCachedStaticEntry = false)
    {
        EnsurePlanetLayersContainer();
        Node3D nextLayer = _sceneBuilder.AcquirePlanetLayer(
            _selectedCoord,
            _isSettlerSelected,
            _selectedPlanetUnitId,
            prepared,
            trustCachedStaticEntry);
        _renderedPlanetMap = _sceneBuilder.PlanetMap;
        _planetVisualsDirtyWhileOffPlanet = false;
        _planetLayer = nextLayer;
        AttachPlanetLayerToContainer(_planetLayer);
        SyncPlanetLayerContainerState(_cameraRig.ActiveScale);
        _sceneBuilder.SetGridVisible(_isGridVisible);
        MarkYieldOverlayDirty();
    }

    private static bool TryResolveCliScale(string[] userArgs, out MapScale scale)
    {
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--scale=", StringComparison.OrdinalIgnoreCase))
            {
                string value = arg["--scale=".Length..].Trim();
                if (string.Equals(value, "starsystem", StringComparison.OrdinalIgnoreCase))
                {
                    scale = MapScale.StarSystem;
                    return true;
                }

                if (string.Equals(value, "galaxy", StringComparison.OrdinalIgnoreCase))
                {
                    scale = MapScale.Galaxy;
                    return true;
                }

                if (string.Equals(value, "planet", StringComparison.OrdinalIgnoreCase))
                {
                    scale = MapScale.Planet;
                    return true;
                }

                if (string.Equals(value, "city", StringComparison.OrdinalIgnoreCase))
                {
                    scale = MapScale.City;
                    return true;
                }
            }
        }

        scale = MapScale.Planet;
        return false;
    }

    private static bool TryResolveCliViewMode(string[] userArgs, out CameraViewMode viewMode)
    {
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--view=", StringComparison.OrdinalIgnoreCase))
            {
                string value = arg["--view=".Length..].Trim();
                if (string.Equals(value, "2d", StringComparison.OrdinalIgnoreCase))
                {
                    viewMode = CameraViewMode.TopDown2D;
                    return true;
                }

                if (string.Equals(value, "3d", StringComparison.OrdinalIgnoreCase))
                {
                    viewMode = CameraViewMode.Isometric25D;
                    return true;
                }
            }
        }

        viewMode = CameraViewMode.Isometric25D;
        return false;
    }

    private static bool TryResolveCliCapturePath(string[] userArgs, out string? capturePath)
    {
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--capture-preview=", StringComparison.OrdinalIgnoreCase))
            {
                string value = arg["--capture-preview=".Length..].Trim().Trim('"');
                if (!string.IsNullOrWhiteSpace(value))
                {
                    capturePath = value;
                    return true;
                }
            }
        }

        capturePath = null;
        return false;
    }

    private void CaptureViewportPreview(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using Image? image = GetViewport().GetTexture().GetImage();
        if (image is not null)
        {
            Error err = image.SavePng(path);
            GD.Print($"Captured preview PNG ({err}) -> {path}");
        }

        GetTree().Quit(0);
    }

    private static WorldSeed CreateRandomStartupSeed()
    {
        Span<byte> bytes = stackalloc byte[8];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        ulong value = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
        return new WorldSeed(value == 0UL ? WorldSeed.Default.Value : value);
    }

    private void SetupLightingAndEnvironment()
    {
        VisualSkin3DProfile skin = CivitasVisualSkinCatalog.GetProfile(_activeVisualSkin);

        _sunLight = new DirectionalLight3D
        {
            Name = "SunLight",
            LightColor = skin.SunLightColor,
            LightEnergy = skin.SunLightEnergy,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 180.0f,
            ShadowBias = 0.015f,
            ShadowOpacity = 0.88f,
            ShadowBlur = 1.15f,
            RotationDegrees = skin.SunRotationDegrees,
        };
        AddChild(_sunLight);

        _fillLight = new DirectionalLight3D
        {
            Name = "SkyFillLight",
            LightColor = skin.FillLightColor,
            LightEnergy = skin.FillLightEnergy,
            ShadowEnabled = false,
            RotationDegrees = new Vector3(-35.0f, -145.0f, 0.0f),
        };
        AddChild(_fillLight);

        _worldEnvironment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = skin.PlanetBackgroundColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = skin.AmbientColorPlanet,
            AmbientLightEnergy = skin.AmbientEnergyPlanet,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = skin.TonemapExposure,
            TonemapWhite = skin.TonemapWhite,
            TonemapAgxWhite = skin.TonemapWhite,
            TonemapAgxContrast = skin.TonemapAgxContrast,
            SsaoEnabled = true,
            SsaoRadius = 1.10f,
            SsaoIntensity = 2.35f,
            SsaoPower = 1.85f,
            SsaoDetail = 0.65f,
            SsaoHorizon = 0.08f,
            SsaoSharpness = 0.92f,
            SsaoLightAffect = 0.55f,
            AdjustmentEnabled = true,
            AdjustmentBrightness = skin.AdjustmentBrightness,
            AdjustmentContrast = skin.AdjustmentContrast,
            AdjustmentSaturation = skin.AdjustmentSaturation,
            GlowEnabled = true,
            GlowIntensity = skin.GlowIntensity,
            GlowBloom = skin.GlowBloom,
            GlowHdrThreshold = skin.GlowHdrThreshold,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
        };

        var worldEnv = new WorldEnvironment
        {
            Name = "WorldEnvironment",
            Environment = _worldEnvironment,
        };
        AddChild(worldEnv);
    }

    private void ApplySkinEnvironmentAndLighting(MapScale activeScale)
    {
        VisualSkin3DProfile skin = CivitasVisualSkinCatalog.GetProfile(_activeVisualSkin);

        if (_sunLight is not null)
        {
            _sunLight.LightColor = skin.SunLightColor;
            _sunLight.LightEnergy = skin.SunLightEnergy;
            _sunLight.RotationDegrees = skin.SunRotationDegrees;
        }

        if (_fillLight is not null)
        {
            _fillLight.LightColor = skin.FillLightColor;
            _fillLight.LightEnergy = skin.FillLightEnergy;
        }

        if (_worldEnvironment is not null)
        {
            bool isSpace = activeScale is MapScale.StarSystem or MapScale.Galaxy;
            _worldEnvironment.BackgroundColor = isSpace ? skin.SpaceBackgroundColor : skin.PlanetBackgroundColor;
            _worldEnvironment.AmbientLightColor = isSpace ? skin.AmbientColorSpace : skin.AmbientColorPlanet;
            _worldEnvironment.AmbientLightEnergy = isSpace ? skin.AmbientEnergySpace : skin.AmbientEnergyPlanet;
            _worldEnvironment.TonemapMode = Godot.Environment.ToneMapper.Agx;
            _worldEnvironment.TonemapExposure = skin.TonemapExposure;
            _worldEnvironment.TonemapWhite = skin.TonemapWhite;
            _worldEnvironment.TonemapAgxWhite = skin.TonemapWhite;
            _worldEnvironment.TonemapAgxContrast = skin.TonemapAgxContrast;
            _worldEnvironment.SsaoEnabled = !isSpace;
            _worldEnvironment.FogEnabled = false;
            _worldEnvironment.FogDensity = 0.0f;
            _worldEnvironment.AdjustmentBrightness = skin.AdjustmentBrightness;
            _worldEnvironment.AdjustmentContrast = skin.AdjustmentContrast;
            _worldEnvironment.AdjustmentSaturation = skin.AdjustmentSaturation;
            _worldEnvironment.GlowIntensity = skin.GlowIntensity;
            _worldEnvironment.GlowBloom = skin.GlowBloom;
            _worldEnvironment.GlowHdrThreshold = skin.GlowHdrThreshold;
        }

        _sceneBuilder?.UpdateDayNightAndWeather(0.0, activeScale, _sunLight, _fillLight, _worldEnvironment, _cameraRig?.OrthoSize ?? AlienPlanetFogCalculator.DefaultPlanetOrthoSize);
    }
}
