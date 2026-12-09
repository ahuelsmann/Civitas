using Civitas.Application.Presentation;
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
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
    Action RegenerateSeed,
    Action ToggleGrid,
    Action ToggleFog,
    Action ToggleViewMode,
    Action Toggle2DSkin,
    Action ToggleVisualSkin,
    Action CycleTimeOfDay,
    Action EndTurn,
    Action<LedgerTabKind> OpenOrSwitchLedger,
    Action CloseLedger,
    Action<string> UnlockProgressionNode,
    Action<CityBuildTool> SelectCityTool,
    Action<SpecializedSiteKind> EstablishSpecializedSite,
    Action<UnitActionKind> ExecuteUnitAction,
    Action<UnitKind> RecruitUnit);

/// <summary>
/// Artistic Obsidian-Slate, Warm-Brass, and Cyan runtime HUD and F1-F7 Command Ledger overlay.
/// </summary>
public partial class CommandLedgerHud : CanvasLayer
{
    private static readonly (LedgerTabKind Tab, string KeyText, string ShortName, string FullTitle)[] LedgerTabDefinitions =
    [
        (LedgerTabKind.Overview, "F1", "Units", "F1 — UNITS & OVERVIEW LEDGER (UNITS, WORLD, SETTLEMENTS & BORDERS)"),
        (LedgerTabKind.Economy, "F2", "Economy", "F2 — ECONOMY LEDGER (PLANETARY & SPACE RESOURCES, YIELDS & DEPOSITS)"),
        (LedgerTabKind.Sites, "F3", "Sites", "F3 — SITES LEDGER (UNITS, SETTLEMENTS & CELESTIAL NODES)"),
        (LedgerTabKind.Borders, "F4", "Borders", "F4 — BORDERS LEDGER (TILE-OWNED FRONTIERS & CROSSINGS)"),
        (LedgerTabKind.Diplomacy, "F5", "Diplomacy", "F5 — DIPLOMACY LEDGER (POLITIES, REGIMES & PACTS)"),
        (LedgerTabKind.Trees, "F6", "Trees", "F6 — TREES LEDGER (TECHNOLOGY, CULTURE & LAWS PROGRESSION)"),
        (LedgerTabKind.Rankings, "F7", "Rankings", "F7 — DISCIPLINE LEDGER (TERRITORIAL, CIVIC & EXPLORATION)"),
    ];

    private const float CompactHudWidthThreshold = 1180.0f;

    private HudCallbacks? _callbacks;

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
    private Label _seedLabel = null!;

    private readonly Dictionary<MapScale, Button> _scaleButtons = [];

    private PanelContainer _cityToolbarPanel = null!;
    private readonly Dictionary<CityBuildTool, Button> _cityToolButtons = [];

    private PanelContainer _planetSiteToolbarPanel = null!;
    private readonly Dictionary<SpecializedSiteKind, Button> _planetSiteButtons = [];
    private bool _isSitePaletteOpen;

    private PanelContainer _contextCardPanel = null!;
    private Label _contextTitleLabel = null!;
    private Label _contextCoordLabel = null!;
    private Label _contextDetailLabel = null!;
    private HBoxContainer _mpPipsContainer = null!;
    private readonly List<Panel> _mpPipPanels = [];
    private Label _mpValueLabel = null!;
    private Label _apValueLabel = null!;
    private Label _unitHealthLabel = null!;
    private Label _settlementSummaryLabel = null!;
    private Label _controlsHintLabel = null!;
    private Button _settleButton = null!;
    private Button _upgradeButton = null!;
    private Button _buildSiteToggleButton = null!;
    private Button _newSeedButton = null!;
    private HBoxContainer _unitActionRow = null!;
    private Button _primaryUnitActionButton = null!;
    private Button _fortifyUnitButton = null!;
    private HFlowContainer _engineerActionRow = null!;
    private Button _improveTileButton = null!;
    private Button _terraformTileButton = null!;
    private HFlowContainer _recruitUnitRow = null!;
    private readonly Dictionary<UnitKind, Button> _recruitButtons = [];

    private HBoxContainer _dockRow = null!;
    private Button _gridToggleButton = null!;
    private Button _fogToggleButton = null!;
    private Button _viewModeToggleButton = null!;
    private Button _skin2DToggleButton = null!;
    private Button _skinToggleButton = null!;
    private Button _timeCycleToggleButton = null!;
    private Button _endTurnButton = null!;
    private readonly Dictionary<LedgerTabKind, Button> _dockTabButtons = [];

    private Control _ledgerOverlayRoot = null!;
    private PanelContainer _ledgerPanel = null!;
    private Label _ledgerTitleLabel = null!;
    private Label _ledgerSubtitleLabel = null!;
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
        WorldSeed Seed,
        MapScale Scale,
        CameraViewMode ViewMode,
        VisualSkin2DId Skin2D,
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
        VisualSkin3DId VisualSkin,
        TimeOfDayMode TimeMode,
        bool IsSpaceEra,
        WeatherKind SelectedWeather,
        bool CanUpgradeCamp,
        HexCoord? SelectedCoord,
        bool IsSettlerSelected,
        int? SelectedPlanetUnitId,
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
        int CityRoadAndZoneHash);

    private bool _hasRenderedSnapshot;
    private HudSnapshot _lastSnapshot;
    private bool _isCompactViewport;
    private MapScale? _renderedScale;
    private bool? _renderedGridVisible;
    private bool? _renderedFogEnabled;
    private CameraViewMode? _renderedViewMode;
    private VisualSkin2DId? _renderedSkin2D;
    private VisualSkin3DId? _renderedVisualSkin;
    private TimeOfDayMode? _renderedTimeMode;
    private bool _isSpaceEra;
    private int _renderedMaxMp = -1;
    private int _renderedCurrentMp = -1;
    private int _renderedMaxAp = -1;
    private int _renderedCurrentAp = -1;
    private int _renderedHealth = -1;
    private bool? _renderedSettlerAlive;
    private bool? _renderedCanSettle;
    private bool? _renderedCanUpgrade;
    private UnitActionKind _activePrimaryUnitAction = UnitActionKind.FoundSettlement;

    public bool IsLedgerOpen => _ledgerOverlayRoot is not null && _ledgerOverlayRoot.Visible;

    public bool IsSitePaletteOpen => _isSitePaletteOpen;

    internal LedgerTabKind ActiveLedgerTab => _activeLedgerTab;

    public void ToggleSitePalette()
    {
        _isSitePaletteOpen = !_isSitePaletteOpen;
        _hasRenderedSnapshot = false;
    }

    internal void Initialize(HudCallbacks callbacks)
    {
        _callbacks = callbacks;
    }

    public override void _Ready()
    {
        _pipFilledStyle = CivitasUiTheme.CreateMovementPipStyle(filled: true);
        _pipEmptyStyle = CivitasUiTheme.CreateMovementPipStyle(filled: false);

        _hudRoot = new Control
        {
            Name = "HudRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _hudRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _hudRoot.Resized += OnHudViewportResized;
        AddChild(_hudRoot);

        BuildTopFloatingBar(_hudRoot);
        BuildCityBuildToolbar(_hudRoot);
        BuildPlanetSiteToolbar(_hudRoot);
        BuildBottomLeftContextCard(_hudRoot);
        BuildBottomRightCommandHub(_hudRoot);
        BuildLedgerOverlay(_hudRoot);

        SyncScaleButtons(MapScale.Planet);
        SyncCameraToggleButtons(isGridVisible: true, isFogEnabled: true, CameraViewMode.Isometric25D, VisualSkin2DId.IllustratedFigures, VisualSkin3DId.OrganicAtlas, TimeOfDayMode.AutoCycle);
        SyncLedgerTabButtons(isOpen: false, _activeLedgerTab);
        OnHudViewportResized();
    }

    internal void UpdateStatus(
        WorldSeed activeSeed,
        MapScale scale,
        CameraViewMode viewMode,
        PlanetTurnSession session,
        BorderGrid borderGrid,
        CampaignEconomySnapshot economy,
        bool isGridVisible,
        VisualSkin3DId visualSkin,
        bool canUpgradeCamp,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedPlanetUnitId = null,
        string? unitStatusMessage = null,
        CityMap? activeCityMap = null,
        CityBuildTool activeCityTool = CityBuildTool.Inspect,
        HexCoord? citySelectedCoord = null,
        string? cityStatusMessage = null,
        VisualSkin2DId skin2D = VisualSkin2DId.IllustratedFigures,
        bool isFogEnabled = true,
        TimeOfDayMode timeMode = TimeOfDayMode.AutoCycle,
        PlanetMap? activePlanetMap = null,
        PlanetBodyKind activeBodyKind = PlanetBodyKind.Terrestrial,
        string? activePlanetName = null,
        string? activeStarSystemName = null)
    {
        if (_turnLabel is null)
        {
            return;
        }

        PlanetaryUnitState? selectedUnit = ResolveDisplayUnit(session, selectedPlanetUnitId, selectedCoord);
        HexCoord contextCoord = selectedCoord ?? selectedUnit?.Position ?? session.Settler.Position;
        (int ctxCol, int ctxRow) = contextCoord.ToOffset();
        TerrainKind contextTerrain = session.Dimensions.IsOffsetInBounds(ctxCol, ctxRow)
            ? session.GetTerrain(ctxCol, ctxRow)
            : TerrainKind.Ocean;
        TerrainVariant contextVariant = activePlanetMap is not null && session.Dimensions.IsOffsetInBounds(ctxCol, ctxRow)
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
        var current = new HudSnapshot(
            activeSeed,
            scale,
            viewMode,
            skin2D,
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
            visualSkin,
            timeMode,
            isSpaceEra,
            selectedWeather,
            canUpgradeCamp,
            selectedCoord,
            isSettlerSelected,
            selectedPlanetUnitId,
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
            string.IsNullOrWhiteSpace(activeStarSystemName) ? "Sol" : activeStarSystemName,
            contextImprovement,
            unitStatusMessage,
            activeCityTool,
            citySelectedCoord,
            cityStatusMessage,
            activeCityMap?.Population ?? 0,
            cityFingerprint);

        if (_hasRenderedSnapshot && current == _lastSnapshot)
        {
            return;
        }

        _hasRenderedSnapshot = true;
        _lastSnapshot = current;

        bool hasAnyUrbanSettlement = session.Settlements.Count > 0 || HasAnyPlayerSpecializedCity(session);
        _isSpaceEra = isSpaceEra;
        UpdateTopBar(activeSeed, scale, session.TurnNumber, economy, hasAnyUrbanSettlement, isSpaceEra, current.ActivePlanetName);
        UpdateCityToolbar(scale, activeCityMap, activeCityTool);
        UpdatePlanetSiteToolbar(scale, session, selectedCoord);
        UpdateContextCard(scale, session, borderGrid, canUpgradeCamp, selectedCoord, isSettlerSelected, selectedPlanetUnitId, selectedUnit, unitStatusMessage, activeCityMap, activeCityTool, citySelectedCoord, cityStatusMessage, isFogEnabled, contextVariant, activeBodyKind, current.ActivePlanetName, current.ActiveStarSystemName);
        SyncCameraToggleButtons(isGridVisible, isFogEnabled, viewMode, skin2D, visualSkin, timeMode);
    }

    private static PlanetaryUnitState? ResolveDisplayUnit(
        PlanetTurnSession session,
        int? selectedPlanetUnitId,
        HexCoord? selectedCoord)
    {
        if (selectedPlanetUnitId.HasValue &&
            session.TryGetUnit(selectedPlanetUnitId.Value, out PlanetaryUnitState? explicitUnit) &&
            explicitUnit.IsAlive &&
            string.Equals(explicitUnit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
        {
            return explicitUnit;
        }

        if (selectedCoord.HasValue)
        {
            foreach (PlanetaryUnitState unit in session.Units)
            {
                if (unit.IsAlive &&
                    unit.Position == selectedCoord.Value &&
                    string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
                {
                    return unit;
                }
            }
        }

        return null;
    }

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
        _isCompactViewport = compact;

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

        if (_cityToolbarPanel is not null)
        {
            _cityToolbarPanel.OffsetTop = compact ? 126.0f : 70.0f;
        }

        if (_planetSiteToolbarPanel is not null)
        {
            _planetSiteToolbarPanel.OffsetTop = compact ? 126.0f : 70.0f;
        }

        if (_foodNameLabel is not null)
        {
            _foodNameLabel.Text = compact ? "Fd" : "Food";
            _materialsNameLabel.Text = compact ? "Mat" : "Materials";
            _energyNameLabel.Text = compact ? "Eng" : "Energy";
            _creditsNameLabel.Text = compact ? "Cr" : "Credits";
            _eraLabel.Text = _isSpaceEra
                ? (compact ? "SPACE" : "SPACE ERA")
                : (compact ? "ANCIENT" : "ANCIENT ERA");
        }

        if (_contextCardPanel is not null)
        {
            float cardWidth = compact ? MathF.Max(280.0f, MathF.Min(360.0f, width - 24.0f)) : 424.0f;
            _contextCardPanel.CustomMinimumSize = new Vector2(cardWidth, 0.0f);
            _contextCardPanel.OffsetRight = 14.0f + cardWidth;

            float bottomOffset = width > 0.0f && width < 560.0f
                ? -168.0f
                : (width > 0.0f && width < 960.0f ? -120.0f : -14.0f);
            _contextCardPanel.OffsetBottom = bottomOffset;
        }

        foreach (var (tab, _, shortName, _) in LedgerTabDefinitions)
        {
            if (_dockTabButtons.TryGetValue(tab, out Button? dockButton))
            {
                HudKeycapFactory.SetButtonLabel(dockButton, compact ? string.Empty : shortName);
            }
        }

        _hasRenderedSnapshot = false;
    }
}
