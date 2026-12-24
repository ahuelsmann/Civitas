using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal readonly record struct HudCallbacks(
    Action<MapScale> JumpToScale,
    Action Settle,
    Action UpgradeCamp,
    Action Undo,
    Action Redo,
    Action ToggleGrid,
    Action ToggleOrbits,
    Action ToggleViewMode,
    Action CycleTimeOfDay,
    Action EndTurn,
    Action<LedgerTabKind> OpenOrSwitchLedger,
    Action CloseLedger,
    Action<string> UnlockProgressionNode,
    Action<CityBuildTool> SelectCityTool,
    Action<SpecializedSiteKind> EstablishSpecializedSite,
    Action<UnitActionKind> ExecuteUnitAction,
    Action<UnitKind> RecruitUnit,
    Action<string> RecruitCatalogUnit,
    Action<int, CityLandmarkKind, HexCoord> CancelCityQueueItem,
    Action<int, int, CityLandmarkKind, HexCoord> MoveCityQueueItem,
    Action ConfirmCityBatchPreview,
    Action CancelCityBatchPreview,
#if DEBUG
    Action ToggleDeveloperTools,
#endif
    Action OpenPauseMenu);

/// <summary>
/// Artistic Obsidian-Slate, Warm-Brass, and Cyan runtime HUD and F1-F7 Command Ledger overlay.
/// </summary>
public partial class CommandLedgerHud : CanvasLayer
{
    private static readonly (LedgerTabKind Tab, string KeyText, string LocalizationSlug)[] LedgerTabDefinitions =
    [
        (LedgerTabKind.Overview, "F1", "overview"),
        (LedgerTabKind.Economy, "F2", "economy"),
        (LedgerTabKind.Sites, "F3", "sites"),
        (LedgerTabKind.Borders, "F4", "borders"),
        (LedgerTabKind.Diplomacy, "F5", "diplomacy"),
        (LedgerTabKind.Trees, "F6", "trees"),
        (LedgerTabKind.Rankings, "F7", "rankings"),
    ];

    private const float CompactHudWidthThreshold = 1180.0f;
    private const float CompactDockWidthThreshold = 1360.0f;
    private const int MaxInspectorPropertyChips = 14;

    private sealed record InspectorPropertyChip(
        PanelContainer Panel,
        Label KeyLabel,
        Label ValueLabel)
    {
        public InspectorPropertyTone? RenderedTone { get; set; }
    }

    private HudCallbacks? _callbacks;
    private ISelectionInspectorPresenter? _inspectorPresenter;
    private ILocalizationService? _localization;
    private ILocalizationService? _subscribedLocalization;
    private IUndoRedoService? _undoRedoService;
    private IUndoRedoService? _subscribedUndoRedo;
    private bool _undoRedoDirty = true;

    private ILocalizationService Loc => _localization ??= new EmbeddedJsonLocalizationService(CivitasLanguage.English);

    private Control _hudRoot = null!;
    private HFlowContainer _topBarFlow = null!;
    private Control _topLeftSpacer = null!;
    private Control _topRightSpacer = null!;
    private Label _foodNameLabel = null!;
    private Label _foodValueLabel = null!;
    private Label _foodRateLabel = null!;
    private Control _foodBox = null!;
    private Label _materialsNameLabel = null!;
    private Label _materialsValueLabel = null!;
    private Label _materialsRateLabel = null!;
    private Control _materialsBox = null!;
    private Label _energyNameLabel = null!;
    private Label _energyValueLabel = null!;
    private Label _energyRateLabel = null!;
    private Control _energyBox = null!;
    private Label _creditsNameLabel = null!;
    private Label _creditsValueLabel = null!;
    private Label _creditsRateLabel = null!;
    private Control _creditsBox = null!;

    private PanelContainer _eraPanel = null!;
    private Label _eraLabel = null!;
    private Label _turnLabel = null!;

    private readonly Dictionary<MapScale, Button> _scaleButtons = [];
    private Button _menuButton = null!;
#if DEBUG
    private Button _devToolsButton = null!;
    private bool? _renderedDevToolsOpen;
#endif
    private Panel _zoomProgressTrack = null!;
    private Panel _zoomProgressFill = null!;
    private Panel _zoomProgressMarker = null!;
    private readonly Panel[] _zoomSegmentHighlights = new Panel[ZoomProgressCalculator.ScaleCount];

    private PanelContainer _cityToolbarPanel = null!;
    private readonly Dictionary<CityBuildTool, Button> _cityToolButtons = [];
    private Button _cityBackToPlanetButton = null!;

    private PanelContainer _planetSiteToolbarPanel = null!;
    private readonly Dictionary<SpecializedSiteKind, Button> _planetSiteButtons = [];
    private Button _planetSiteCloseButton = null!;
    private bool _isSitePaletteOpen;

    private PanelContainer _contextCardPanel = null!;
    private HBoxContainer _contextHeaderRow = null!;
    private VBoxContainer _contextTitleCol = null!;
    private PanelContainer _contextCoordBadge = null!;
    private Button _contextHelpButton = null!;
    private bool _showControlsInCard;
    private bool? _renderedShowControlsInCard;
    private Label _contextTitleLabel = null!;
    private Label _contextSubtitleLabel = null!;
    private Label _contextCoordLabel = null!;
    private Label _contextDetailLabel = null!;
    private GridContainer _inspectorPropertiesGrid = null!;
    private readonly List<InspectorPropertyChip> _propertyChips = [];
    private HBoxContainer _unitStatsGroup = null!;
    private PanelContainer _apPillPanel = null!;
    private HBoxContainer _mpPipsContainer = null!;
    private readonly List<Panel> _mpPipPanels = [];
    private Label _mpValueLabel = null!;
    private Label _apValueLabel = null!;
    private Label _unitHealthLabel = null!;
    private Label _unitStatsLineLabel = null!;
    private Label _settlementSummaryLabel = null!;
    private HBoxContainer _actionsRow = null!;
    private Button _settleButton = null!;
    private Button _upgradeButton = null!;
    private Button _buildSiteToggleButton = null!;
    private HBoxContainer _unitActionRow = null!;
    private Button _primaryUnitActionButton = null!;
    private Button _fortifyUnitButton = null!;
    private HFlowContainer _engineerActionRow = null!;
    private Button _improveTileButton = null!;
    private Button _terraformTileButton = null!;
    private HFlowContainer _recruitUnitRow = null!;
    private readonly Dictionary<UnitKind, Button> _recruitButtons = [];
    private readonly Dictionary<string, Button> _catalogRecruitButtons = new(StringComparer.Ordinal);

    private HBoxContainer _dockRow = null!;
    private Button _undoButton = null!;
    private Button _redoButton = null!;
    private Button _gridToggleButton = null!;
    private Button _orbitToggleButton = null!;
    private Control _orbitToggleDivider = null!;
    private Button _viewModeToggleButton = null!;
    private Button _timeCycleToggleButton = null!;
    private Button _endTurnButton = null!;
    private readonly Dictionary<LedgerTabKind, Button> _dockTabButtons = [];

    private Control _ledgerOverlayRoot = null!;
    private PanelContainer _ledgerPanel = null!;
    private Label _ledgerTitleLabel = null!;
    private Label _ledgerSubtitleLabel = null!;
    private Button _ledgerCloseButton = null!;
    private HBoxContainer _ledgerHintSort = null!;
    private HBoxContainer _ledgerHintFlip = null!;
    private HBoxContainer _ledgerHintSwitch = null!;
    private HBoxContainer _ledgerHintClose = null!;
    private Tree _ledgerTree = null!;
    private PanelContainer _progressionPreviewPanel = null!;
    private Label _progressionPreviewTitleLabel = null!;
    private Label _progressionPreviewBadgeLabel = null!;
    private Label _progressionPreviewImpactLabel = null!;
    private Button _progressionUnlockButton = null!;
    private readonly Dictionary<LedgerTabKind, Button> _overlayTabButtons = [];
    private readonly Dictionary<TreeItem, string> _treeRowNodeIds = [];

    private StyleBoxFlat _pipFilledStyle = null!;
    private StyleBoxFlat _pipEmptyStyle = null!;

    private List<LedgerRowViewModel> _currentEntries = [];
    private MapScale _currentScale = MapScale.Planet;
    private LedgerTabKind _activeLedgerTab = LedgerTabKind.Overview;
    private ProgressionState? _progressionState;
    private string? _selectedProgressionNodeId;
    private int _sortColumn;
    private bool _sortAscending = true;
    private bool _hasExplicitSort;

    private readonly record struct HudSnapshot(
        MapScale Scale,
        CameraViewMode ViewMode,
        int TurnNumber,
        SettlerUnit Settler,
        int Camps,
        int Cities,
        int SpecializedSitesCount,
        bool IsSitePaletteOpen,
        CampaignEconomySnapshot Economy,
        int UnlockedProgressionCount,
        bool GridVisible,
        bool FogEnabled,
        bool OrbitsVisible,
        TimeOfDayMode TimeMode,
        bool IsSpaceEra,
        WeatherKind SelectedWeather,
        bool CanUpgradeCamp,
        HexCoord? SelectedCoord,
        HexCoord? StarSystemSelectedCoord,
        HexCoord? GalaxySelectedCoord,
        bool IsSettlerSelected,
        int? SelectedPlanetUnitId,
        int? SelectedSpaceUnitId,
        int SelectedSpaceUnitMp,
        bool SelectedSpaceUnitAutoExplore,
        int SpaceUnitCount,
        HexCoord ActiveStarSystemCoord,
        HexCoord ActivePlanetCoord,
        int VisitedStarSystemsCount,
        int ColonizedPlanetsCount,
        bool HasSpaceport,
        int ActiveUnitCount,
        int SelectedUnitMp,
        int SelectedUnitAp,
        int SelectedUnitHealth,
        bool SelectedUnitFortified,
        bool SelectedUnitStealthed,
        int RoadTileCount,
        int TileImprovementCount,
        TerrainKind ContextTileTerrain,
        TerrainVariant ContextTileVariant,
        PlanetBodyKind ContextBodyKind,
        string ActivePlanetName,
        string ActiveStarSystemName,
        TileImprovementKind ContextTileImprovement,
        string? UnitStatusMessage,
        CityBuildTool ActiveCityTool,
        HexCoord? CitySelectedCoord,
        string? CityStatusMessage,
        int CityPopulation,
        int CityRoadAndZoneHash,
        ShowcaseFigureKind? SelectedShowcaseFigure);

    private bool _hasRenderedSnapshot;
    private HudSnapshot _lastSnapshot;
    private bool _isCompactViewport;
    private bool _isCompactDock;
    private bool _isNarrowViewport;
    private MapScale? _renderedScale;
    private bool? _renderedGridVisible;
    private bool? _renderedOrbitsVisible;
    private CameraViewMode? _renderedViewMode;
    private TimeOfDayMode? _renderedTimeMode;
    private float _renderedZoomProgress = -1.0f;
    private MapScale? _renderedZoomProgressScale;
    private bool _isSpaceEra;
    private int _renderedMaxMp = -1;
    private int _renderedCurrentMp = -1;
    private int _renderedMaxAp = -1;
    private int _renderedCurrentAp = -1;
    private int _renderedHealth = -1;
    private bool? _renderedCanSettle;
    private bool? _renderedCanUpgrade;
    private bool _hasRenderedUnitStats;
    private bool _renderedUnitHasStats;
    private bool? _renderedUnitHasAp;
    private bool? _renderedUnitHasHealth;
    private string? _renderedUnitStatsLine;
    private UnitActionKind _activePrimaryUnitAction = UnitActionKind.FoundSettlement;

    public bool IsLedgerOpen => _ledgerOverlayRoot is not null && _ledgerOverlayRoot.Visible;

    public bool IsSitePaletteOpen => _isSitePaletteOpen;

    internal LedgerTabKind ActiveLedgerTab => _activeLedgerTab;

    public void ToggleSitePalette()
    {
        _isSitePaletteOpen = !_isSitePaletteOpen;
        _hasRenderedSnapshot = false;
    }

    public void ToggleInspectorHelp()
    {
        _showControlsInCard = !_showControlsInCard;
        _hasRenderedSnapshot = false;
    }

    internal void SetLocalizationService(ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (ReferenceEquals(_localization, localization) && _subscribedLocalization is not null)
        {
            return;
        }

        UnsubscribeFromLocalization();
        _localization = localization;
        if (IsInsideTree())
        {
            SubscribeToLocalization();
            ApplyLocalization();
        }
    }

    internal void SetSelectionInspectorPresenter(ISelectionInspectorPresenter presenter)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        _inspectorPresenter = presenter;
        _hasRenderedSnapshot = false;
    }

    internal void Initialize(HudCallbacks callbacks)
    {
        _callbacks = callbacks;
    }

    public override void _EnterTree()
    {
        SubscribeToLocalization();
        SubscribeToUndoRedo();
        SubscribeToThemeChanges();
        ApplyLocalization();
    }

    public override void _ExitTree()
    {
        UnsubscribeFromLocalization();
        UnsubscribeFromUndoRedo();
        UnsubscribeFromThemeChanges();
    }

    private void SubscribeToLocalization()
    {
        ILocalizationService target = Loc;
        if (ReferenceEquals(_subscribedLocalization, target))
        {
            return;
        }

        UnsubscribeFromLocalization();
        _subscribedLocalization = target;
        _subscribedLocalization.LanguageChanged += OnLanguageChanged;
    }

    private void UnsubscribeFromLocalization()
    {
        if (_subscribedLocalization is not null)
        {
            _subscribedLocalization.LanguageChanged -= OnLanguageChanged;
            _subscribedLocalization = null;
        }
    }

    public override void _Ready()
    {
        _pipFilledStyle = CivitasUiTheme.CreateMovementPipStyle(filled: true);
        _pipEmptyStyle = CivitasUiTheme.CreateMovementPipStyle(filled: false);

        _hudRoot = new Control
        {
            Name = "HudRoot",
            Theme = CivitasUiTheme.SharedHudTheme,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _hudRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _hudRoot.Resized += OnHudViewportResized;
        AddChild(_hudRoot);

        BuildTopFloatingBar(_hudRoot);
        BuildCityBuildToolbar(_hudRoot);
        BuildCityPreviewBar(_hudRoot);
        BuildCityBuildQueuePanel(_hudRoot);
        BuildPlanetSiteToolbar(_hudRoot);
        BuildBottomLeftContextCard(_hudRoot);
        BuildBottomRightCommandHub(_hudRoot);
        BuildLedgerOverlay(_hudRoot);

        SyncScaleButtons(MapScale.Planet);
        SyncUndoRedoButtons();
        SyncCameraToggleButtons(isGridVisible: true, isOrbitsVisible: true, MapScale.Planet, CameraViewMode.Isometric25D, TimeOfDayMode.AutoCycle);
        SyncLedgerTabButtons(isOpen: false, _activeLedgerTab);
        OnHudViewportResized();
    }

    internal void UpdateStatus(
        MapScale scale,
        CameraViewMode viewMode,
        MultiScaleCampaignSession campaign,
        CampaignEconomySnapshot economy,
        bool isGridVisible,
        bool canUpgradeCamp,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedPlanetUnitId = null,
        string? unitStatusMessage = null,
        CityMap? activeCityMap = null,
        CityBuildTool activeCityTool = CityBuildTool.Inspect,
        HexCoord? citySelectedCoord = null,
        string? cityStatusMessage = null,
        bool isFogEnabled = true,
        TimeOfDayMode timeMode = TimeOfDayMode.AutoCycle,
        HexCoord? starSystemSelectedCoord = null,
        HexCoord? galaxySelectedCoord = null,
        int? selectedSpaceUnitId = null,
        bool isOrbitsVisible = true,
        ShowcaseFigureKind? selectedShowcaseFigure = null)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        if (_turnLabel is null)
        {
            return;
        }

        PlanetTurnSession session = campaign.ActivePlanetSession;
        PlanetMap activePlanetMap = campaign.ActivePlanetMap;
        PlanetBodyKind activeBodyKind = campaign.Universe
            .FindPlanetBySeed(campaign.ActivePlanetDescriptor.PlanetSeed)?.BodyKind
            ?? session.BodyKind;
        string activePlanetName = campaign.ActivePlanetDescriptor.Name;

        PlanetaryUnitState? selectedUnit = ResolveDisplayUnit(session, selectedPlanetUnitId, selectedCoord);
        SpaceUnitState? selectedSpaceUnit = ResolveDisplaySpaceUnit(campaign, scale, selectedSpaceUnitId);
        HexCoord contextCoord = selectedCoord ?? selectedUnit?.Position ?? session.Settler.Position;
        (int ctxCol, int ctxRow) = contextCoord.ToOffset();
        TerrainKind contextTerrain = session.Dimensions.IsOffsetInBounds(ctxCol, ctxRow)
            ? session.GetTerrain(ctxCol, ctxRow)
            : TerrainKind.Ocean;
        TerrainVariant contextVariant = session.Dimensions.IsOffsetInBounds(ctxCol, ctxRow)
            ? activePlanetMap.GetTerrainVariant(ctxCol, ctxRow)
            : TerrainVariant.Standard;
        TileImprovementKind contextImprovement = session.Dimensions.IsOffsetInBounds(ctxCol, ctxRow)
            ? session.GetTileImprovement(ctxCol, ctxRow)
            : TileImprovementKind.None;
        int tileImprovementCount = CountBuiltTileImprovements(session);
        int cityFingerprint = ComputeCityFingerprint(activeCityMap);
        bool isSpaceEra = session.HasSpaceEraUnlocked();
        HexCoord weatherProbeCoord = selectedCoord ?? selectedUnit?.Position ?? session.Settler.Position;
        WeatherKind selectedWeather = session.Weather.TryGetWeatherAt(weatherProbeCoord, out WeatherKind wKind)
            ? wKind
            : WeatherKind.Clear;
        int spaceUnitCount = scale == MapScale.Galaxy
            ? campaign.GalaxySession.Units.Count
            : campaign.ActiveStarSystemSession.Units.Count;
        var current = new HudSnapshot(
            scale,
            viewMode,
            session.TurnNumber,
            session.Settler,
            session.CountSettlements(SettlementStage.PioneerCamp),
            session.CountSettlements(SettlementStage.City),
            session.Sites.Count,
            _isSitePaletteOpen,
            economy,
            session.Progression.UnlockedCount,
            isGridVisible,
            isFogEnabled,
            isOrbitsVisible,
            timeMode,
            isSpaceEra,
            selectedWeather,
            canUpgradeCamp,
            selectedCoord,
            starSystemSelectedCoord,
            galaxySelectedCoord,
            isSettlerSelected,
            selectedPlanetUnitId,
            selectedSpaceUnitId,
            selectedSpaceUnit?.MovementPoints ?? 0,
            selectedSpaceUnit?.AutoExplore ?? false,
            spaceUnitCount,
            campaign.ActiveStarSystemCoord,
            campaign.ActivePlanetCoord,
            campaign.GalaxySession.VisitedStarSystems.Count,
            campaign.ActiveStarSystemSession.ColonizedPlanets.Count,
            session.HasSpaceport || campaign.ActiveStarSystemSession.HasSpaceport,
            session.Units.Count,
            selectedUnit?.MovementPoints ?? 0,
            selectedUnit?.ActionPoints ?? 0,
            selectedUnit?.Health ?? 0,
            selectedUnit?.IsFortified ?? false,
            selectedUnit?.IsStealthed ?? false,
            session.RoadTiles.Count,
            tileImprovementCount,
            contextTerrain,
            contextVariant,
            activeBodyKind,
            string.IsNullOrWhiteSpace(activePlanetName) ? "Earth" : activePlanetName,
            campaign.Universe.FindStarSystem(campaign.ActiveStarSystemCoord)?.Name ?? "Sol",
            contextImprovement,
            unitStatusMessage,
            activeCityTool,
            citySelectedCoord,
            cityStatusMessage,
            activeCityMap?.Population ?? 0,
            cityFingerprint,
            selectedShowcaseFigure);

        if (_undoRedoDirty)
        {
            SyncUndoRedoButtons();
        }

        if (_hasRenderedSnapshot && current == _lastSnapshot)
        {
            return;
        }

        _hasRenderedSnapshot = true;
        _lastSnapshot = current;

        bool hasAnyUrbanSettlement = session.Settlements.Count > 0 || HasAnyPlayerSpecializedCity(session);
        _isSpaceEra = isSpaceEra;
        HexCoord? activeInspectCoord = scale switch
        {
            MapScale.City => citySelectedCoord,
            MapScale.StarSystem => starSystemSelectedCoord,
            MapScale.Galaxy => galaxySelectedCoord,
            _ => selectedCoord,
        };
        string? statusNotice = scale == MapScale.City ? cityStatusMessage : unitStatusMessage;
        ISelectionInspectorPresenter presenter = _inspectorPresenter ??= new SelectionInspectorPresenter(Loc);
        SelectionInspectorSnapshot inspectorSnapshot = presenter.Inspect(
            campaign,
            scale,
            activeInspectCoord,
            isFogEnabled,
            selectedPlanetUnitId,
            isSettlerSelected,
            selectedSpaceUnitId,
            activeCityMap,
            FormatCityBuildToolName(activeCityTool),
            statusNotice);

        UpdateTopBar(scale, session.TurnNumber, economy, hasAnyUrbanSettlement, isSpaceEra, current.ActivePlanetName);
        UpdateCityToolbar(scale, activeCityMap, activeCityTool, session);
        UpdateCityBuildQueuePanel(scale, activeCityMap, session.ContentCatalog);
        UpdatePlanetSiteToolbar(scale, session, selectedCoord);
        UpdateContextCard(inspectorSnapshot, scale, session, canUpgradeCamp, selectedUnit, selectedShowcaseFigure, current.ActivePlanetName, selectedCoord);
        SyncCameraToggleButtons(isGridVisible, isOrbitsVisible, scale, viewMode, timeMode);
    }

    private string FormatCityBuildToolName(CityBuildTool tool) =>
        Loc.Get(GetCityToolLabelKey(tool));

    public override void _Input(InputEvent @event)
    {
        if (!IsLedgerOpen || @event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        if (HandleLedgerSortKey(keyEvent.Keycode))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    private void OnHudViewportResized()
    {
        if (_hudRoot is null)
        {
            return;
        }

        float width = _hudRoot.Size.X;
        if (width <= 0.0f)
        {
            width = GetViewport().GetVisibleRect().Size.X;
        }

        bool compact = width > 0.0f && width < CompactHudWidthThreshold;
        bool compactDock = width > 0.0f && width < CompactDockWidthThreshold;
        bool narrow = width > 0.0f && width < 640.0f;
        bool narrowChanged = _isNarrowViewport != narrow;
        _isCompactViewport = compact;
        _isCompactDock = compactDock;
        _isNarrowViewport = narrow;
        if (narrowChanged)
        {
            bool? prevYield = _renderedYieldOverlayActive;
            MapScale? prevScale = _renderedYieldOverlayScale;
            _undoRedoDirty = true;
            _renderedGridVisible = null;
            _renderedOrbitsVisible = null;
            _renderedViewMode = null;
            _renderedTimeMode = null;
            _renderedYieldOverlayActive = null;
            _renderedYieldOverlayScale = null;
            SyncUndoRedoButtons();
            if (_hasRenderedSnapshot)
            {
                SyncCameraToggleButtons(_lastSnapshot.GridVisible, _lastSnapshot.OrbitsVisible, _lastSnapshot.Scale, _lastSnapshot.ViewMode, _lastSnapshot.TimeMode);
            }

            if (prevYield.HasValue && prevScale.HasValue)
            {
                UpdateYieldOverlayButton(prevYield.Value, prevScale.Value);
            }
        }

        bool hideSpacers = compact;
        if (_topLeftSpacer is not null)
        {
            _topLeftSpacer.Visible = !hideSpacers;
        }

        if (_topRightSpacer is not null)
        {
            _topRightSpacer.Visible = !hideSpacers;
        }

        if (_topBarFlow is not null)
        {
            _topBarFlow.Alignment = compact ? FlowContainer.AlignmentMode.Center : FlowContainer.AlignmentMode.Begin;
        }

        float toolbarTop = MathF.Max(compact ? 104.0f : 60.0f, GetTopBarBottomEdge() > 0.0f ? GetTopBarBottomEdge() + 6.0f : 0.0f);
        if (_cityToolbarPanel is not null)
        {
            _cityToolbarPanel.OffsetTop = toolbarTop;
        }

        if (_planetSiteToolbarPanel is not null)
        {
            _planetSiteToolbarPanel.OffsetTop = toolbarTop;
        }

        if (_foodNameLabel is not null)
        {
            _foodNameLabel.Text = Loc.Get(compact ? "hud.top.food_short" : "hud.top.food");
            _materialsNameLabel.Text = Loc.Get(compact ? "hud.top.materials_short" : "hud.top.materials");
            _energyNameLabel.Text = Loc.Get(compact ? "hud.top.energy_short" : "hud.top.energy");
            _creditsNameLabel.Text = Loc.Get(compact ? "hud.top.credits_short" : "hud.top.credits");
            _eraLabel.Text = _isSpaceEra
                ? Loc.Get(compact ? "hud.top.era_space_short" : "hud.top.era_space")
                : Loc.Get(compact ? "hud.top.era_ancient_short" : "hud.top.era_ancient");
        }

        if (_contextCardPanel is not null)
        {
            float cardWidth = compact ? MathF.Max(260.0f, MathF.Min(310.0f, width - 20.0f)) : 350.0f;
            _contextCardPanel.CustomMinimumSize = new Vector2(cardWidth, 0.0f);
            _contextCardPanel.OffsetRight = 10.0f + cardWidth;

            float bottomOffset = width > 0.0f && width < 640.0f
                ? -172.0f
                : (width > 0.0f && width < 1180.0f ? -116.0f : -10.0f);
            _contextCardPanel.OffsetBottom = bottomOffset;

            if (_inspectorPropertiesGrid is not null)
            {
                _inspectorPropertiesGrid.Columns = width > 0.0f && width < 400.0f ? 1 : 2;
            }
        }

        foreach (var (tab, _, slug) in LedgerTabDefinitions)
        {
            if (_dockTabButtons.TryGetValue(tab, out Button? dockButton))
            {
                HudKeycapFactory.SetButtonLabel(dockButton, compactDock ? string.Empty : Loc.Get($"hud.tabs.{slug}_short"));
            }
        }

        if (_menuButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_menuButton, compact ? string.Empty : Loc.Get("hud.top.menu"));
        }

#if DEBUG
        if (_devToolsButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_devToolsButton, compact ? string.Empty : Loc.Get("devtools.pill_label"));
        }
#endif

        _hasRenderedSnapshot = false;
    }
}
