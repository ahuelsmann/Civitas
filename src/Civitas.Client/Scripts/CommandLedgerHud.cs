using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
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
    Action<LedgerTab> OpenOrSwitchLedger,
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
    private static readonly (LedgerTab Tab, string KeyText, string ShortName, string FullTitle)[] LedgerTabDefinitions =
    [
        (LedgerTab.Overview, "F1", "Units", "F1 — UNITS & OVERVIEW LEDGER (UNITS, WORLD, SETTLEMENTS & BORDERS)"),
        (LedgerTab.Economy, "F2", "Economy", "F2 — ECONOMY LEDGER (PLANETARY & SPACE RESOURCES, YIELDS & DEPOSITS)"),
        (LedgerTab.Sites, "F3", "Sites", "F3 — SITES LEDGER (UNITS, SETTLEMENTS & CELESTIAL NODES)"),
        (LedgerTab.Borders, "F4", "Borders", "F4 — BORDERS LEDGER (TILE-OWNED FRONTIERS & CROSSINGS)"),
        (LedgerTab.Diplomacy, "F5", "Diplomacy", "F5 — DIPLOMACY LEDGER (POLITIES, REGIMES & PACTS)"),
        (LedgerTab.Trees, "F6", "Trees", "F6 — TREES LEDGER (TECHNOLOGY, CULTURE & LAWS PROGRESSION)"),
        (LedgerTab.Rankings, "F7", "Rankings", "F7 — DISCIPLINE LEDGER (TERRITORIAL, CIVIC & EXPLORATION)"),
    ];

    private const float CompactHudWidthThreshold = 1180.0f;

    private HudCallbacks? _callbacks;

    // Top Floating Bar controls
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

    // City Map Build Toolbar controls
    private PanelContainer _cityToolbarPanel = null!;
    private readonly Dictionary<CityBuildTool, Button> _cityToolButtons = [];

    // Planet Specialized Site Build Toolbar controls
    private PanelContainer _planetSiteToolbarPanel = null!;
    private readonly Dictionary<SpecializedSiteKind, Button> _planetSiteButtons = [];
    private bool _isSitePaletteOpen;

    // Bottom-Left Context Card controls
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

    // Bottom-Right Command Hub controls
    private HBoxContainer _dockRow = null!;
    private Button _gridToggleButton = null!;
    private Button _fogToggleButton = null!;
    private Button _viewModeToggleButton = null!;
    private Button _skin2DToggleButton = null!;
    private Button _skinToggleButton = null!;
    private Button _timeCycleToggleButton = null!;
    private Button _endTurnButton = null!;
    private readonly Dictionary<LedgerTab, Button> _dockTabButtons = [];

    // Ledger Overlay controls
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
    private readonly Dictionary<LedgerTab, Button> _overlayTabButtons = [];
    private readonly Dictionary<TreeItem, string> _treeRowNodeIds = [];

    // Cached styles for zero-allocation frame updates
    private StyleBoxFlat _pipFilledStyle = null!;
    private StyleBoxFlat _pipEmptyStyle = null!;

    private List<LedgerEntry> _currentEntries = [];
    private MapScale _currentScale = MapScale.Planet;
    private LedgerTab _activeLedgerTab = LedgerTab.Overview;
    private ProgressionState? _progressionState;
    private string? _selectedProgressionNodeId;
    private int _sortColumn;
    private bool _sortAscending = true;
    private bool _hasExplicitSort;

    // Last-rendered state tracking to avoid redundant style reassignments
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
        EconomySnapshot Economy,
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

    internal LedgerTab ActiveLedgerTab => _activeLedgerTab;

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
        EconomySnapshot economy,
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
        TimeOfDayMode timeMode = TimeOfDayMode.AutoCycle)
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
        UpdateTopBar(activeSeed, scale, session.TurnNumber, economy, hasAnyUrbanSettlement, isSpaceEra);
        UpdateCityToolbar(scale, activeCityMap, activeCityTool);
        UpdatePlanetSiteToolbar(scale, session, selectedCoord);
        UpdateContextCard(scale, session, borderGrid, canUpgradeCamp, selectedCoord, isSettlerSelected, selectedPlanetUnitId, selectedUnit, unitStatusMessage, activeCityMap, activeCityTool, citySelectedCoord, cityStatusMessage, isFogEnabled);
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

    internal void OpenOrSwitchLedger(
        LedgerTab tab,
        IReadOnlyList<LedgerEntry> entries,
        MapScale activeScale,
        ProgressionState? progressionState = null)
    {
        if (_ledgerOverlayRoot is null)
        {
            return;
        }

        if (_activeLedgerTab != tab)
        {
            _hasExplicitSort = false;
        }

        _activeLedgerTab = tab;
        _progressionState = progressionState;
        _ledgerOverlayRoot.Visible = true;
        if (_cityToolbarPanel is not null)
        {
            _cityToolbarPanel.Visible = false;
        }

        if (_planetSiteToolbarPanel is not null)
        {
            _planetSiteToolbarPanel.Visible = false;
        }

        PopulateLedger(entries, activeScale);
        SyncLedgerTabButtons(isOpen: true, tab);
        _ledgerTree.GrabFocus();
    }

    internal void RefreshLedgerIfOpen(
        IReadOnlyList<LedgerEntry> entries,
        MapScale activeScale,
        ProgressionState? progressionState = null)
    {
        if (IsLedgerOpen)
        {
            _progressionState = progressionState;
            PopulateLedger(entries, activeScale);
        }
    }

    public void CloseLedger()
    {
        if (_ledgerOverlayRoot is not null)
        {
            _ledgerOverlayRoot.Visible = false;
        }

        _hasRenderedSnapshot = false;
        _ledgerTree?.ReleaseFocus();
        SyncLedgerTabButtons(isOpen: false, _activeLedgerTab);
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

            // Stack bottom-left card cleanly above bottom-right hub if viewport is narrow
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

    private void UpdateTopBar(WorldSeed activeSeed, MapScale scale, int turnNumber, EconomySnapshot eco, bool hasAnySettlement, bool isSpaceEra)
    {
        _eraLabel.Text = isSpaceEra
            ? (_isCompactViewport ? "SPACE" : "SPACE ERA")
            : (_isCompactViewport ? "ANCIENT" : "ANCIENT ERA");
        ResourceYield stock = eco.Stockpile;
        ResourceYield yield = eco.YieldPerTurn;

        _foodValueLabel.Text = stock.Food.ToString(CultureInfo.InvariantCulture);
        _foodRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Food}");
        _foodBox.TooltipText = string.Create(CultureInfo.InvariantCulture, $"Food: {stock.Food} (+{yield.Food} / turn)");

        _materialsValueLabel.Text = stock.Materials.ToString(CultureInfo.InvariantCulture);
        _materialsRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Materials}");
        _materialsBox.TooltipText = string.Create(CultureInfo.InvariantCulture, $"Materials: {stock.Materials} (+{yield.Materials} / turn)");

        _energyValueLabel.Text = stock.Energy.ToString(CultureInfo.InvariantCulture);
        _energyRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Energy}");
        _energyBox.TooltipText = string.Create(CultureInfo.InvariantCulture, $"Energy: {stock.Energy} (+{yield.Energy} / turn)");

        _creditsValueLabel.Text = stock.Credits.ToString(CultureInfo.InvariantCulture);
        _creditsRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Credits}");
        _creditsBox.TooltipText = string.Create(CultureInfo.InvariantCulture, $"Credits: {stock.Credits} (+{yield.Credits} / turn)");

        _turnLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Turn {turnNumber}");
        string seedText = activeSeed.ToString();
        _seedLabel.Text = _isCompactViewport && seedText.Length > 8
            ? string.Create(CultureInfo.InvariantCulture, $"Seed {seedText[..8]}…")
            : string.Create(CultureInfo.InvariantCulture, $"Seed {seedText}");
        string seedTooltip = string.Create(CultureInfo.InvariantCulture, $"Active World Seed: {seedText}");
        _seedLabel.TooltipText = seedTooltip;
        _eraPanel.TooltipText = seedTooltip;

        if (_scaleButtons.TryGetValue(MapScale.City, out Button? cityButton))
        {
            HudKeycapFactory.SetButtonDisabled(cityButton, !hasAnySettlement);
            cityButton.TooltipText = hasAnySettlement
                ? "Enter City Map [0]"
                : "Found a Pioneer Camp [B] or Ancient City first";
        }

        SyncScaleButtons(scale);
    }

    private void UpdateContextCard(
        MapScale scale,
        PlanetTurnSession session,
        BorderGrid borderGrid,
        bool canUpgradeCamp,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedPlanetUnitId,
        PlanetaryUnitState? selectedUnit,
        string? unitStatusMessage,
        CityMap? activeCityMap,
        CityBuildTool activeCityTool,
        HexCoord? citySelectedCoord,
        string? cityStatusMessage,
        bool isFogEnabled)
    {
        int camps = session.CountSettlements(SettlementStage.PioneerCamp);
        int cities = session.CountSettlements(SettlementStage.City);
        int specializedCount = session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId).Count;
        _settlementSummaryLabel.Text = scale == MapScale.City && activeCityMap is not null
            ? string.Create(CultureInfo.InvariantCulture, $"Pop {activeCityMap.Population:N0} · {(activeCityMap.HasSpaceport ? "Spaceport" : "Urban")}")
            : specializedCount > 0
                ? string.Create(CultureInfo.InvariantCulture, $"Camps {camps} · Cities {cities} · Sites {specializedCount}")
                : string.Create(CultureInfo.InvariantCulture, $"Camps {camps} · Cities {cities}");

        if (scale == MapScale.City)
        {
            UpdateCityContextText(session, activeCityMap, activeCityTool, citySelectedCoord, cityStatusMessage);
        }
        else if (scale != MapScale.Planet)
        {
            _contextTitleLabel.Text = scale == MapScale.StarSystem ? "Sol Star System" : "Home Galactic Sector";
            _contextCoordLabel.Text = scale == MapScale.StarSystem ? "Orbital View" : "Sector View";
            _contextDetailLabel.Text = scale == MapScale.StarSystem
                ? "Sol, Earth & Luna surveyed. Switch to Earth [1] for planetary commands."
                : "Home beacon active. Switch to Earth [1] or Star System [2] to inspect planets.";
            _controlsHintLabel.Text = "1 Earth · 2 Star System · 3 Galaxy · Tab 2D/3D · G Grid · O Fog · Space End Turn";
        }
        else
        {
            UpdatePlanetContextText(session, borderGrid, selectedCoord, isSettlerSelected, selectedPlanetUnitId, selectedUnit, unitStatusMessage, isFogEnabled);
            _controlsHintLabel.Text = selectedUnit is { Kind: UnitKind.RoadBuilder, IsAlive: true }
                ? "LMB Select · RMB Drag Move · E Road · I Improve · M Terraform · Space Turn"
                : "LMB Select · RMB Drag Move · E Action · F Fortify · B Settle · Z Site · Space Turn";
        }

        UpdateUnitMovementAndActionPips(session, selectedUnit);
        UpdatePlanetUnitActionAndRecruitControls(scale, session, selectedUnit);

        bool canSettle = scale == MapScale.Planet &&
            ((selectedUnit is { Kind: UnitKind.Settler, IsAlive: true } && selectedUnit.ActionPoints > 0) ||
             session.Settler.IsAlive);
        bool canUpgrade = scale == MapScale.Planet && canUpgradeCamp;
        HudKeycapFactory.SetButtonDisabled(_buildSiteToggleButton, scale != MapScale.Planet);
        CivitasUiTheme.ApplyPillButtonTheme(
            _buildSiteToggleButton,
            isActive: scale == MapScale.Planet && _isSitePaletteOpen,
            brassAccent: true,
            padH: 8,
            padV: 5,
            fontSize: 13);

        if (_renderedCanSettle != canSettle)
        {
            HudKeycapFactory.SetButtonDisabled(_settleButton, !canSettle);
            _renderedCanSettle = canSettle;
        }

        if (_renderedCanUpgrade != canUpgrade)
        {
            HudKeycapFactory.SetButtonDisabled(_upgradeButton, !canUpgrade);
            _renderedCanUpgrade = canUpgrade;
        }
    }

    private void UpdateCityContextText(
        PlanetTurnSession session,
        CityMap? cityMap,
        CityBuildTool activeTool,
        HexCoord? citySelectedCoord,
        string? cityStatusMessage)
    {
        if (cityMap is null)
        {
            _contextTitleLabel.Text = "City Map";
            _contextCoordLabel.Text = "--";
            _contextDetailLabel.Text = "No active settlement selected. Return to Earth [1] and press [B] to settle.";
            _controlsHintLabel.Text = "1 Back to Earth · B Settle";
            return;
        }

        SettlementStage stage = session.GetSettlementStage(cityMap.PlanetCoord);
        string stageName = stage == SettlementStage.City ? "Ancient City" : "Pioneer Camp";
        (int pCol, int pRow) = cityMap.PlanetCoord.ToOffset();
        ResourceYield cityYield = cityMap.CalculateTurnYield();
        _contextTitleLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{stageName} ({pCol}, {pRow})");

        if (citySelectedCoord.HasValue && cityMap.TryGetTile(citySelectedCoord.Value, out CityTileState tile))
        {
            (int cCol, int cRow) = citySelectedCoord.Value.ToOffset();
            _contextCoordLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Hex ({cCol}, {cRow})");
            string tileDesc = WorldMapSceneBuilder.FormatCityTileDescription(cityMap, tile);
            _contextDetailLabel.Text = string.IsNullOrWhiteSpace(cityStatusMessage)
                ? string.Create(CultureInfo.InvariantCulture, $"{tileDesc} · City Yield: +{cityYield.Food}F +{cityYield.Materials}M +{cityYield.Energy}E +{cityYield.Credits}C")
                : string.Create(CultureInfo.InvariantCulture, $"{cityStatusMessage} · {tileDesc}");
        }
        else
        {
            _contextCoordLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Tool: {activeTool}");
            _contextDetailLabel.Text = string.IsNullOrWhiteSpace(cityStatusMessage)
                ? string.Create(CultureInfo.InvariantCulture, $"City Yield: +{cityYield.Food}F +{cityYield.Materials}M +{cityYield.Energy}E +{cityYield.Credits}C · Click hex to build or inspect.")
                : cityStatusMessage;
        }

        _controlsHintLabel.Text = "LMB Build/Inspect · RMB Orbit · V Inspect · 4 Road · 5-7 R/C/I · 8/9/P Landmarks · 1 Earth";
    }

    private void UpdatePlanetContextText(
        PlanetTurnSession session,
        BorderGrid borderGrid,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedPlanetUnitId,
        PlanetaryUnitState? selectedUnit,
        string? unitStatusMessage,
        bool isFogEnabled)
    {
        HexCoord targetCoord = selectedCoord ?? selectedUnit?.Position ?? session.Settler.Position;
        (int col, int row) = targetCoord.ToOffset();
        if (!session.Dimensions.IsOffsetInBounds(col, row))
        {
            _contextTitleLabel.Text = "Planetary Survey";
            _contextCoordLabel.Text = "--";
            _contextDetailLabel.Text = "LMB Select Unit · Hold RMB Drag Move Arrow · Click any hex to inspect.";
            return;
        }

        _contextCoordLabel.Text = string.Create(CultureInfo.InvariantCulture, $"({col}, {row})");

        if (isFogEnabled && session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
        {
            _contextTitleLabel.Text = "Unexplored Frontier";
            _contextDetailLabel.Text = "Shrouded in Cloud Fog. Drag unit path near frontier to reveal.";
            return;
        }

        TerrainKind terrain = session.GetTerrain(col, row);
        string terrainLabel = terrain.GetDisplayName();
        string passText = terrain.IsPassableByLandUnit()
            ? string.Create(CultureInfo.InvariantCulture, $"Passable ({terrain.GetMovementCost()} MP)")
            : "Impassable";
        TileBorderState borderState = borderGrid.GetTile(col, row);
        SettlementStage stage = session.GetSettlementStage(targetCoord);
        string roadSuffix = session.RoadTiles.Contains(targetCoord) ? " · Paved Road" : string.Empty;
        TileResourceDeposit? deposit = session.GetResourceDeposit(col, row);
        TileImprovementKind improvement = session.GetTileImprovement(col, row);
        string improvementSuffix = improvement != TileImprovementKind.None
            ? FormatImprovementContextSuffix(improvement, terrain, deposit)
            : string.Empty;
        string depositSuffix = deposit is { } activeDeposit
            ? FormatDepositContextSuffix(activeDeposit)
            : string.Empty;
        string weatherSuffix = string.Empty;
        if (!isFogEnabled || session.Fog.GetVisibility(col, row) == VisibilityState.Visible)
        {
            WeatherCell weatherCell = session.GetWeatherCellAt(targetCoord);
            if (weatherCell.IsActive)
            {
                string effectSummary = weatherCell.Kind == WeatherKind.RainCloud && !terrain.IsPassableByLandUnit()
                    ? (terrain.IsWaterTerrain() ? "No irrigation on water" : "No irrigation on impassable terrain")
                    : weatherCell.Kind.GetEffectSummary(session.HasSpaceEraUnlocked());
                weatherSuffix = string.Create(
                    CultureInfo.InvariantCulture,
                    $" · {weatherCell.Kind.GetDisplayName()} ({effectSummary}, {weatherCell.RemainingTurns}t)");
            }
        }

        string statusNote = !string.IsNullOrWhiteSpace(unitStatusMessage)
            ? string.Create(CultureInfo.InvariantCulture, $" · {unitStatusMessage}")
            : string.Empty;

        if (selectedUnit is not null && selectedUnit.Position == targetCoord)
        {
            bool explicitSel = (selectedPlanetUnitId.HasValue && selectedUnit.Id == selectedPlanetUnitId.Value) ||
                (selectedUnit.Kind == UnitKind.Settler && isSettlerSelected);
            var statusTags = new List<string>(3);
            if (selectedUnit.IsFortified)
            {
                statusTags.Add("Fortified");
            }

            if (selectedUnit.IsStealthed)
            {
                statusTags.Add("Stealthed");
            }

            if (selectedUnit.BorderDefenseBonus > 0)
            {
                statusTags.Add(string.Create(CultureInfo.InvariantCulture, $"Patrol +{selectedUnit.BorderDefenseBonus}"));
            }

            string tagLabel = statusTags.Count > 0
                ? string.Create(CultureInfo.InvariantCulture, $" [{string.Join(", ", statusTags)}]")
                : string.Empty;
            _contextTitleLabel.Text = explicitSel
                ? string.Create(CultureInfo.InvariantCulture, $"{selectedUnit.Spec.DisplayName} (Selected){tagLabel}")
                : string.Create(CultureInfo.InvariantCulture, $"{selectedUnit.Spec.DisplayName}{tagLabel}");
            _contextDetailLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{depositSuffix}{weatherSuffix} · {selectedUnit.Spec.PrimaryActionKind.GetDisplayName()} [E]{statusNote}");
        }
        else if (session.Settler.IsAlive && targetCoord == session.Settler.Position)
        {
            _contextTitleLabel.Text = isSettlerSelected ? "Settler Wagon (Selected)" : "Settler Wagon";
            _contextDetailLabel.Text = isSettlerSelected
                ? string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{depositSuffix}{weatherSuffix} · Hold RMB Drag Move Arrow · Settle [B]{statusNote}")
                : string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{depositSuffix}{weatherSuffix} · LMB Select Unit · Settle [B]{statusNote}");
        }
        else if (TryGetVisibleSpecializedSiteAt(session, targetCoord, isFogEnabled, out SpecializedSiteState? specializedSite))
        {
            SpecializedSiteSpec siteSpec = SpecializedSiteCatalog.GetSpec(specializedSite.Kind);
            ResourceYield siteYield = session.CalculateSpecializedSiteYield(targetCoord);
            string badge = specializedSite.IsConcealed ? " [Classified / Area 51]" : string.Empty;
            string upgradeHint = siteSpec.UpgradeTarget is { } nextKind
                ? string.Create(CultureInfo.InvariantCulture, $" · Upgrade [U] -> {nextKind.GetDisplayName()}")
                : string.Empty;
            string tariffHint = siteSpec.BorderTariffBonus > 0
                ? string.Create(CultureInfo.InvariantCulture, $" · Tariff +{siteSpec.BorderTariffBonus}C")
                : string.Empty;
            string upkeepHint = siteSpec.GarrisonUpkeepCredits > 0
                ? string.Create(CultureInfo.InvariantCulture, $" · Upkeep -{siteSpec.GarrisonUpkeepCredits}C")
                : string.Empty;
            _contextTitleLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{specializedSite.Name}{badge}");
            _contextDetailLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"{siteSpec.DisplayName} · +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C{(siteYield.Exotics > 0 ? $" +{siteYield.Exotics} Ex" : string.Empty)} · Def +{siteSpec.DefenseBonus} · Vis {siteSpec.VisionRadius}{tariffHint}{upkeepHint}{upgradeHint}{weatherSuffix}");
        }
        else if (TryGetVisibleRivalAt(session, targetCoord, isFogEnabled, out string rivalTitle, out string rivalDetail))
        {
            _contextTitleLabel.Text = rivalTitle;
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{depositSuffix}{weatherSuffix} · {rivalDetail}{statusNote}");
        }
        else if (stage == SettlementStage.City)
        {
            _contextTitleLabel.Text = "Ancient City";
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{depositSuffix}{weatherSuffix} · Vision Radius 3 · City Map [0]{statusNote}");
        }
        else if (stage == SettlementStage.PioneerCamp)
        {
            _contextTitleLabel.Text = "Pioneer Camp";
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{depositSuffix}{weatherSuffix} · Upgrade [U] · City Map [0]{statusNote}");
        }
        else if (borderState.IsCrossing)
        {
            string regime = borderState.CrossingRegime?.ToString() ?? "Standard";
            _contextTitleLabel.Text = "Border Crossing";
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{weatherSuffix} · Regime: {regime}{statusNote}");
        }
        else
        {
            string borderSuffix = borderState.IsBorderTile ? string.Create(CultureInfo.InvariantCulture, $" · {borderState.Kind}") : string.Empty;
            _contextTitleLabel.Text = terrainLabel;
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{passText}{roadSuffix}{improvementSuffix}{depositSuffix}{borderSuffix}{weatherSuffix}{statusNote}");
        }
    }

    private static string FormatDepositContextSuffix(TileResourceDeposit deposit)
    {
        string secondary = deposit.SecondaryKind is { } secKind && deposit.SecondaryYieldPerTurn > 0
            ? string.Create(CultureInfo.InvariantCulture, $" +{deposit.SecondaryYieldPerTurn} {secKind.GetDisplayName()}")
            : string.Empty;
        return string.Create(
            CultureInfo.InvariantCulture,
            $" · {deposit.Flavor.GetDisplayName()} (+{deposit.YieldPerTurn} {deposit.Kind.GetDisplayName()}{secondary})");
    }

    private static string FormatImprovementContextSuffix(
        TileImprovementKind improvement,
        TerrainKind terrain,
        TileResourceDeposit? deposit)
    {
        ResourceYield bonus = TileImprovementCatalog.GetYieldBonus(improvement, terrain, deposit);
        string bonusText = FormatCompactCostOrBonus(bonus, prefix: "+");
        return string.IsNullOrWhiteSpace(bonusText)
            ? string.Create(CultureInfo.InvariantCulture, $" · {improvement.GetDisplayName()}")
            : string.Create(CultureInfo.InvariantCulture, $" · {improvement.GetDisplayName()} ({bonusText})");
    }

    private static string FormatCompactCostOrBonus(ResourceYield yield, string prefix = "")
    {
        var parts = new List<string>(4);
        if (yield.Food > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{prefix}{yield.Food}F"));
        if (yield.Materials > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{prefix}{yield.Materials}M"));
        if (yield.Energy > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{prefix}{yield.Energy}E"));
        if (yield.Credits > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{prefix}{yield.Credits}C"));
        return string.Join(" ", parts);
    }

    private void UpdateUnitMovementAndActionPips(PlanetTurnSession session, PlanetaryUnitState? selectedUnit)
    {
        int currentMp = selectedUnit?.MovementPoints ?? (session.Settler.IsAlive ? session.Settler.MovementPoints : 0);
        int maxMp = selectedUnit?.MaxMovementPoints ?? session.Settler.MaxMovementPoints;
        int currentAp = selectedUnit?.ActionPoints ?? (session.Settler.IsAlive ? 1 : 0);
        int maxAp = selectedUnit?.MaxActionPoints ?? 1;
        int health = selectedUnit?.Health ?? (session.Settler.IsAlive ? 100 : 0);
        bool unitAlive = selectedUnit is not null ? selectedUnit.IsAlive : session.Settler.IsAlive;

        if (_renderedMaxMp == maxMp &&
            _renderedCurrentMp == currentMp &&
            _renderedMaxAp == maxAp &&
            _renderedCurrentAp == currentAp &&
            _renderedHealth == health &&
            _renderedSettlerAlive == unitAlive)
        {
            return;
        }

        _renderedMaxMp = maxMp;
        _renderedCurrentMp = currentMp;
        _renderedMaxAp = maxAp;
        _renderedCurrentAp = currentAp;
        _renderedHealth = health;
        _renderedSettlerAlive = unitAlive;

        const int segmentCount = 8;
        int displaySegments = maxMp <= segmentCount
            ? Math.Max(1, maxMp)
            : segmentCount;

        while (_mpPipPanels.Count < displaySegments)
        {
            var pip = new Panel
            {
                CustomMinimumSize = new Vector2(12.0f, 9.0f),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _mpPipPanels.Add(pip);
            _mpPipsContainer.AddChild(pip);
        }

        int filledSegments = 0;
        if (unitAlive && currentMp > 0 && maxMp > 0)
        {
            filledSegments = Math.Clamp(
                (int)Math.Ceiling(currentMp * displaySegments / (double)maxMp),
                1,
                displaySegments);
        }

        for (int i = 0; i < _mpPipPanels.Count; i++)
        {
            bool visible = i < displaySegments;
            _mpPipPanels[i].Visible = visible;
            if (!visible)
            {
                continue;
            }

            bool filled = i < filledSegments;
            _mpPipPanels[i].AddThemeStyleboxOverride("panel", filled ? _pipFilledStyle : _pipEmptyStyle);
        }

        if (unitAlive)
        {
            _mpValueLabel.Text = string.Create(CultureInfo.InvariantCulture, $"MP: {currentMp}/{maxMp}");
            _mpValueLabel.AddThemeColorOverride("font_color", currentMp > 0 ? CivitasUiTheme.CyanAccent : CivitasUiTheme.TextMuted);
            _apValueLabel.Text = string.Create(CultureInfo.InvariantCulture, $"AP: {currentAp}/{maxAp}");
            _apValueLabel.AddThemeColorOverride("font_color", currentAp > 0 ? CivitasUiTheme.BrassAccent : CivitasUiTheme.TextMuted);
            _unitHealthLabel.Text = string.Create(CultureInfo.InvariantCulture, $"HP {health}");
        }
        else
        {
            _mpValueLabel.Text = "MP: 0/0";
            _mpValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
            _apValueLabel.Text = "AP: 0/0";
            _apValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
            _unitHealthLabel.Text = "No Unit";
        }
    }

    private void UpdatePlanetUnitActionAndRecruitControls(
        MapScale scale,
        PlanetTurnSession session,
        PlanetaryUnitState? selectedUnit)
    {
        if (_unitActionRow is null || _recruitUnitRow is null)
        {
            return;
        }

        bool isPlanet = scale == MapScale.Planet;
        _unitActionRow.Visible = isPlanet && selectedUnit is { IsAlive: true };
        _recruitUnitRow.Visible = isPlanet;

        if (_unitActionRow.Visible && selectedUnit is not null)
        {
            UnitActionKind primary = selectedUnit.Spec.PrimaryActionKind;
            _activePrimaryUnitAction = primary;
            HudKeycapFactory.SetButtonLabel(_primaryUnitActionButton, primary.GetDisplayName());
            HudKeycapFactory.SetButtonDisabled(
                _primaryUnitActionButton,
                selectedUnit.ActionPoints < PlanetaryUnitActionResolver.GetActionPointCost(primary));
            _primaryUnitActionButton.TooltipText = string.Create(
                CultureInfo.InvariantCulture,
                $"Execute {primary.GetDisplayName()} (1 AP) [E]");

            bool canFortifyKind = PlanetaryUnitActionResolver.CanPerformAction(selectedUnit.Kind, UnitActionKind.Fortify);
            _fortifyUnitButton.Visible = canFortifyKind;
            HudKeycapFactory.SetButtonDisabled(
                _fortifyUnitButton,
                !canFortifyKind || selectedUnit.IsFortified || selectedUnit.ActionPoints < 1);
        }

        UpdateEngineerActionRow(isPlanet, session, selectedUnit);

        if (isPlanet)
        {
            foreach ((UnitKind kind, Button button) in _recruitButtons)
            {
                ResourceYield cost = kind.GetRecruitmentCost();
                bool affordable =
                    session.Stockpile.Get(ResourceKind.Food) >= cost.Food &&
                    session.Stockpile.Get(ResourceKind.Materials) >= cost.Materials &&
                    session.Stockpile.Get(ResourceKind.Energy) >= cost.Energy &&
                    session.Stockpile.Get(ResourceKind.Credits) >= cost.Credits;
                button.Disabled = !affordable;
            }
        }
    }

    private void UpdateEngineerActionRow(
        bool isPlanet,
        PlanetTurnSession session,
        PlanetaryUnitState? selectedUnit)
    {
        if (_engineerActionRow is null)
        {
            return;
        }

        if (!isPlanet || selectedUnit is not { IsAlive: true, Kind: UnitKind.RoadBuilder })
        {
            _engineerActionRow.Visible = false;
            return;
        }

        _ = WorldMapSceneBuilder.ResolveBuildImprovementTarget(session, selectedUnit, out HexCoord impCoord, out TileImprovementKind impKind);
        TerrainKind currentTerrain = session.GetTerrain(selectedUnit.Position);
        bool hasTransformRule = TerrainTransformationCatalog.TryGetRule(currentTerrain, out TerrainTransformationRule? transformRule);

        _engineerActionRow.Visible = impKind != TileImprovementKind.None || hasTransformRule;
        if (!_engineerActionRow.Visible)
        {
            return;
        }

        _improveTileButton.Visible = impKind != TileImprovementKind.None;
        if (_improveTileButton.Visible)
        {
            TileImprovementSpec spec = TileImprovementCatalog.GetSpec(impKind);
            TerrainKind impTerrain = session.GetTerrain(impCoord);
            ResourceYield bonus = TileImprovementCatalog.GetYieldBonus(impKind, impTerrain, session.GetResourceDeposit(impCoord));
            string costText = FormatCompactCostOrBonus(spec.BuildCost);
            string bonusText = FormatCompactCostOrBonus(bonus, prefix: "+");
            bool canAffordImp = session.CanBuildTileImprovement(impCoord, impKind, checkCost: true);
            bool hasAp = selectedUnit.ActionPoints >= PlanetaryUnitActionResolver.GetActionPointCost(UnitActionKind.BuildImprovement);

            HudKeycapFactory.SetButtonLabel(_improveTileButton, impKind.GetDisplayName());
            HudKeycapFactory.SetButtonDisabled(_improveTileButton, !canAffordImp || !hasAp);
            string locationNote = impCoord == selectedUnit.Position ? string.Empty : " on nearby water";
            _improveTileButton.TooltipText = string.Create(
                CultureInfo.InvariantCulture,
                $"Build {spec.DisplayName}{locationNote} ({bonusText} / turn, Cost: {costText}, 1 AP) [I]");
        }

        _terraformTileButton.Visible = hasTransformRule;
        if (transformRule is not null)
        {
            string costText = FormatCompactCostOrBonus(transformRule.BuildCost);
            bool canTerraform = session.CanTerraformTile(selectedUnit.Position, checkCost: true);
            bool hasAp = selectedUnit.ActionPoints >= PlanetaryUnitActionResolver.GetActionPointCost(UnitActionKind.Terraform);

            HudKeycapFactory.SetButtonLabel(_terraformTileButton, transformRule.ActionLabel);
            HudKeycapFactory.SetButtonDisabled(_terraformTileButton, !canTerraform || !hasAp);
            _terraformTileButton.TooltipText = string.Create(
                CultureInfo.InvariantCulture,
                $"{transformRule.ActionLabel}: {transformRule.SourceTerrain.GetDisplayName()} -> {transformRule.TargetTerrain.GetDisplayName()} (Cost: {costText}, 1 AP) [M]");
        }
    }

    private static int CountBuiltTileImprovements(PlanetTurnSession session)
    {
        int count = 0;
        ReadOnlySpan<TileImprovementKind> improvements = session.TileImprovements;
        for (int i = 0; i < improvements.Length; i++)
        {
            if (improvements[i] != TileImprovementKind.None)
            {
                count++;
            }
        }

        return count;
    }

    private void SyncScaleButtons(MapScale activeScale)
    {
        if (_renderedScale == activeScale)
        {
            return;
        }

        _renderedScale = activeScale;
        foreach ((MapScale scale, Button button) in _scaleButtons)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: scale == activeScale, brassAccent: false, padH: 10, padV: 5, fontSize: 14);
        }
    }

    private void SyncCameraToggleButtons(
        bool isGridVisible,
        bool isFogEnabled,
        CameraViewMode viewMode,
        VisualSkin2DId skin2D,
        VisualSkin3DId visualSkin,
        TimeOfDayMode timeMode)
    {
        if (_renderedGridVisible != isGridVisible)
        {
            _renderedGridVisible = isGridVisible;
            HudKeycapFactory.SetButtonLabel(_gridToggleButton, isGridVisible ? "Grid: ON" : "Grid: OFF");
            CivitasUiTheme.ApplyPillButtonTheme(_gridToggleButton, isActive: isGridVisible, brassAccent: false, padH: 10, padV: 5, fontSize: 13);
        }

        if (_renderedFogEnabled != isFogEnabled)
        {
            _renderedFogEnabled = isFogEnabled;
            HudKeycapFactory.SetButtonLabel(_fogToggleButton, isFogEnabled ? "Fog: ON" : "Fog: OFF");
            CivitasUiTheme.ApplyPillButtonTheme(_fogToggleButton, isActive: isFogEnabled, brassAccent: false, padH: 10, padV: 5, fontSize: 13);
        }

        if (_renderedViewMode != viewMode)
        {
            _renderedViewMode = viewMode;
            HudKeycapFactory.SetButtonLabel(_viewModeToggleButton, viewMode == CameraViewMode.TopDown2D ? "90° 2D" : "32° 3D");
            CivitasUiTheme.ApplyPillButtonTheme(_viewModeToggleButton, isActive: viewMode == CameraViewMode.TopDown2D, brassAccent: false, padH: 10, padV: 5, fontSize: 13);
        }

        if (_renderedSkin2D != skin2D)
        {
            _renderedSkin2D = skin2D;
            bool isIllustrated = skin2D == VisualSkin2DId.IllustratedFigures;
            HudKeycapFactory.SetButtonLabel(_skin2DToggleButton, isIllustrated ? "2D: Figures" : "2D: Badges");
            CivitasUiTheme.ApplyPillButtonTheme(_skin2DToggleButton, isActive: isIllustrated, brassAccent: false, padH: 10, padV: 5, fontSize: 13);
        }

        if (_renderedVisualSkin != visualSkin)
        {
            _renderedVisualSkin = visualSkin;
            VisualSkin3DProfile profile = CivitasVisualSkinCatalog.GetProfile(visualSkin);
            HudKeycapFactory.SetButtonLabel(_skinToggleButton, profile.ShortButtonLabel);
            CivitasUiTheme.ApplyPillButtonTheme(_skinToggleButton, isActive: visualSkin == VisualSkin3DId.OrganicAtlas, brassAccent: false, padH: 10, padV: 5, fontSize: 13);
        }

        if (_renderedTimeMode != timeMode)
        {
            _renderedTimeMode = timeMode;
            HudKeycapFactory.SetButtonLabel(_timeCycleToggleButton, timeMode.GetButtonLabel());
            CivitasUiTheme.ApplyPillButtonTheme(_timeCycleToggleButton, isActive: timeMode != TimeOfDayMode.Day, brassAccent: true, padH: 10, padV: 5, fontSize: 13);
        }
    }

    private void SyncLedgerTabButtons(bool isOpen, LedgerTab activeTab)
    {
        foreach ((LedgerTab tab, Button button) in _dockTabButtons)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: isOpen && tab == activeTab, brassAccent: true, padH: 9, padV: 5, fontSize: 14);
        }

        foreach ((LedgerTab tab, Button button) in _overlayTabButtons)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: isOpen && tab == activeTab, brassAccent: true, padH: 11, padV: 5, fontSize: 14);
        }
    }

    private void PopulateLedger(IReadOnlyList<LedgerEntry> entries, MapScale activeScale)
    {
        _currentEntries = [.. entries];
        _currentScale = activeScale;
        _ledgerTitleLabel.Text = GetTabFullTitle(_activeLedgerTab);
        RenderSortedEntries();
    }

    private void RenderSortedEntries()
    {
        bool preserveCatalogOrder = _activeLedgerTab == LedgerTab.Trees && !_hasExplicitSort;
        IEnumerable<LedgerEntry> ordered = preserveCatalogOrder
            ? _currentEntries
            : _sortColumn switch
            {
                0 => _sortAscending
                    ? _currentEntries.OrderBy(static e => e.Category, StringComparer.OrdinalIgnoreCase)
                    : _currentEntries.OrderByDescending(static e => e.Category, StringComparer.OrdinalIgnoreCase),
                1 => _sortAscending
                    ? _currentEntries.OrderBy(static e => e.Item, StringComparer.OrdinalIgnoreCase)
                    : _currentEntries.OrderByDescending(static e => e.Item, StringComparer.OrdinalIgnoreCase),
                2 => _sortAscending
                    ? _currentEntries.OrderBy(static e => e.Location, StringComparer.OrdinalIgnoreCase)
                    : _currentEntries.OrderByDescending(static e => e.Location, StringComparer.OrdinalIgnoreCase),
                _ => _sortAscending
                    ? _currentEntries.OrderBy(static e => e.Status, StringComparer.OrdinalIgnoreCase)
                    : _currentEntries.OrderByDescending(static e => e.Status, StringComparer.OrdinalIgnoreCase),
            };

        string sortText = preserveCatalogOrder
            ? "Grouped (Tree · Era)"
            : string.Create(CultureInfo.InvariantCulture, $"{_ledgerTree.GetColumnTitle(_sortColumn)} ({(_sortAscending ? "ASC" : "DESC")})");
        _ledgerSubtitleLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Scale: {_currentScale}  |  Rows: {_currentEntries.Count}  |  Sort: {sortText}");

        _ledgerTree.Clear();
        _treeRowNodeIds.Clear();
        TreeItem root = _ledgerTree.CreateItem();
        TreeItem? firstRow = null;
        TreeItem? matchingSelectedRow = null;

        foreach (LedgerEntry entry in ordered)
        {
            TreeItem row = _ledgerTree.CreateItem(root);
            row.SetText(0, entry.Category);
            row.SetText(1, entry.Item);
            row.SetText(2, entry.Location);
            row.SetText(3, entry.Status);

            if (entry.NodeStatus.HasValue)
            {
                row.SetCustomColor(2, GetStatusBadgeColor(entry.NodeStatus.Value));
            }

            if (entry.ProgressionNodeId is not null)
            {
                _treeRowNodeIds[row] = entry.ProgressionNodeId;
                if (string.Equals(entry.ProgressionNodeId, _selectedProgressionNodeId, StringComparison.Ordinal))
                {
                    matchingSelectedRow = row;
                }
            }

            firstRow ??= row;
        }

        TreeItem? activeRow = matchingSelectedRow ?? firstRow;
        activeRow?.Select(0);
        if (activeRow is not null && _treeRowNodeIds.TryGetValue(activeRow, out string? activeNodeId))
        {
            _selectedProgressionNodeId = activeNodeId;
        }

        UpdateProgressionPreviewPanel();
    }

    private bool HandleLedgerSortKey(Key keycode)
    {
        if (!IsLedgerOpen)
        {
            return false;
        }

        int? targetCol = keycode switch
        {
            Key.Key1 => 0,
            Key.Key2 => 1,
            Key.Key3 => 2,
            Key.Key4 => 3,
            _ => null,
        };

        if (targetCol.HasValue)
        {
            SortByColumn(targetCol.Value);
            return true;
        }

        if (keycode == Key.Space)
        {
            Control? focused = GetViewport()?.GuiGetFocusOwner();
            if (focused is not null && focused != _ledgerTree)
            {
                return false;
            }

            _hasExplicitSort = true;
            _sortAscending = !_sortAscending;
            RenderSortedEntries();
            return true;
        }

        return false;
    }

    private void OnColumnTitleClicked(long column, long mouseButtonIndex)
    {
        if (mouseButtonIndex != (long)MouseButton.Left)
        {
            return;
        }

        SortByColumn((int)column);
    }

    private void SortByColumn(int colIndex)
    {
        if (_activeLedgerTab == LedgerTab.Trees && !_hasExplicitSort)
        {
            _hasExplicitSort = true;
            _sortColumn = colIndex;
            _sortAscending = true;
        }
        else if (_sortColumn == colIndex)
        {
            _sortAscending = !_sortAscending;
        }
        else
        {
            _hasExplicitSort = true;
            _sortColumn = colIndex;
            _sortAscending = true;
        }

        RenderSortedEntries();
    }

    private void BuildTopFloatingBar(Control root)
    {
        _topBarFlow = new HFlowContainer
        {
            Name = "TopFloatingBar",
            AnchorLeft = 0.0f,
            AnchorRight = 1.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetLeft = 14.0f,
            OffsetRight = -14.0f,
            OffsetTop = 14.0f,
            OffsetBottom = 122.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _topBarFlow.AddThemeConstantOverride("h_separation", 12);
        _topBarFlow.AddThemeConstantOverride("v_separation", 8);

        // Left: 4 Ancient Resources Pill
        var resourcePanel = new PanelContainer
        {
            Name = "ResourceStripPanel",
            CustomMinimumSize = new Vector2(0.0f, 48.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        resourcePanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 14, marginV: 7));

        var resourceRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        resourceRow.AddThemeConstantOverride("separation", 10);

        (_foodBox, _foodNameLabel, _foodValueLabel, _foodRateLabel) = CreateResourceChip("Food", ResourceIconKind.Food, CivitasUiTheme.FoodAccent);
        (_materialsBox, _materialsNameLabel, _materialsValueLabel, _materialsRateLabel) = CreateResourceChip("Materials", ResourceIconKind.Materials, CivitasUiTheme.MaterialsAccent);
        (_energyBox, _energyNameLabel, _energyValueLabel, _energyRateLabel) = CreateResourceChip("Energy", ResourceIconKind.Energy, CivitasUiTheme.EnergyAccent);
        (_creditsBox, _creditsNameLabel, _creditsValueLabel, _creditsRateLabel) = CreateResourceChip("Credits", ResourceIconKind.Credits, CivitasUiTheme.CreditsAccent);

        resourceRow.AddChild(_foodBox);
        resourceRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        resourceRow.AddChild(_materialsBox);
        resourceRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        resourceRow.AddChild(_energyBox);
        resourceRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        resourceRow.AddChild(_creditsBox);
        resourcePanel.AddChild(resourceRow);

        _topLeftSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        // Center: Era / Turn / Seed Brass Plaque
        _eraPanel = new PanelContainer
        {
            Name = "EraTurnSeedPlaque",
            CustomMinimumSize = new Vector2(0.0f, 48.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _eraPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 16, marginV: 7));

        var eraRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        eraRow.AddThemeConstantOverride("separation", 12);

        _eraLabel = new Label
        {
            Text = "ANCIENT ERA",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _eraLabel.AddThemeFontSizeOverride("font_size", 14);
        _eraLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _turnLabel = new Label
        {
            Text = "Turn 1",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _turnLabel.AddThemeFontSizeOverride("font_size", 16);
        _turnLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _seedLabel = new Label
        {
            Text = "Seed --",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _seedLabel.AddThemeFontSizeOverride("font_size", 14);
        _seedLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        eraRow.AddChild(_eraLabel);
        eraRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        eraRow.AddChild(_turnLabel);
        eraRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        eraRow.AddChild(_seedLabel);
        _eraPanel.AddChild(eraRow);

        _topRightSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        // Right: 3-Scale Switcher
        var scalePanel = new PanelContainer
        {
            Name = "ScaleSwitcherPanel",
            CustomMinimumSize = new Vector2(0.0f, 48.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        scalePanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 8, marginV: 6));

        var scaleRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        scaleRow.AddThemeConstantOverride("separation", 5);

        AddScaleButton(scaleRow, MapScale.City, "City", "0", "Enter City Map [0]");
        AddScaleButton(scaleRow, MapScale.Planet, "Earth", "1", "Jump to Planetary Theater [1]");
        AddScaleButton(scaleRow, MapScale.StarSystem, "Star System", "2", "Jump to Star System Theater [2]");
        AddScaleButton(scaleRow, MapScale.Galaxy, "Galaxy", "3", "Jump to Galactic Sector Theater [3]");
        scalePanel.AddChild(scaleRow);

        _topBarFlow.AddChild(resourcePanel);
        _topBarFlow.AddChild(_topLeftSpacer);
        _topBarFlow.AddChild(_eraPanel);
        _topBarFlow.AddChild(_topRightSpacer);
        _topBarFlow.AddChild(scalePanel);

        root.AddChild(_topBarFlow);
    }

    private void BuildCityBuildToolbar(Control root)
    {
        _cityToolbarPanel = new PanelContainer
        {
            Name = "CityBuildToolbar",
            AnchorLeft = 0.04f,
            AnchorRight = 0.96f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetTop = 70.0f,
            Visible = false,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _cityToolbarPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 10, marginV: 6));

        var flow = new HFlowContainer
        {
            Alignment = FlowContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        flow.AddThemeConstantOverride("h_separation", 6);
        flow.AddThemeConstantOverride("v_separation", 5);

        AddCityToolButton(flow, CityBuildTool.Inspect, "Inspect", "V", "Inspect City Hex [V]");
        AddCityToolButton(flow, CityBuildTool.Road, "Road", "4", "Pave Asphalt Road (1 Mat, 2 Cr) [4]");
        AddCityToolButton(flow, CityBuildTool.Residential, "Residential", "5", "Zone Green Residential (4 Cr) [5]");
        AddCityToolButton(flow, CityBuildTool.Commercial, "Commercial", "6", "Zone Blue Commercial (4 Cr) [6]");
        AddCityToolButton(flow, CityBuildTool.Industrial, "Industrial", "7", "Zone Yellow Industrial (4 Cr) [7]");
        AddCityToolButton(flow, CityBuildTool.Granary, "Granary", "8", "Build Granary (4 Mat, 8 Cr) [8]");
        AddCityToolButton(flow, CityBuildTool.Marketplace, "Market", "M", "Build Marketplace (4 Mat, 10 Cr) [M]");
        AddCityToolButton(flow, CityBuildTool.Barracks, "Barracks", "K", "Build Barracks (6 Mat, 12 Cr) [K]");
        AddCityToolButton(flow, CityBuildTool.University, "Univ", "Y", "Build University (6 Mat, 2 Eng, 16 Cr) [Y]");
        AddCityToolButton(flow, CityBuildTool.PowerPlant, "Power Plant", "9", "Build Power Plant (8 Mat, 14 Cr) [9]");
        AddCityToolButton(flow, CityBuildTool.Spaceport, "Spaceport", "P", "Build Spaceport (12 Mat, 6 Eng, 24 Cr) [P]");
        AddCityToolButton(flow, CityBuildTool.Demolish, "Clear", "X", "Clear built road, zone, or landmark [X]");

        flow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));

        Button backButton = HudKeycapFactory.CreateKeycapButton(
            "Back to Planet",
            "1",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 4,
            fontSize: 13,
            name: "CityBackToPlanetButton",
            tooltipText: "Return to Planetary Map [1]");
        CivitasUiTheme.ApplyPillButtonTheme(backButton, isActive: false, brassAccent: true, padH: 10, padV: 4, fontSize: 13);
        backButton.Pressed += () => _callbacks?.JumpToScale(MapScale.Planet);
        flow.AddChild(backButton);

        _cityToolbarPanel.AddChild(flow);
        root.AddChild(_cityToolbarPanel);
    }

    private void BuildPlanetSiteToolbar(Control root)
    {
        _planetSiteToolbarPanel = new PanelContainer
        {
            Name = "PlanetSiteBuildToolbar",
            AnchorLeft = 0.04f,
            AnchorRight = 0.96f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetTop = 70.0f,
            Visible = false,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _planetSiteToolbarPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 10, marginV: 6));

        var flow = new HFlowContainer
        {
            Alignment = FlowContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        flow.AddThemeConstantOverride("h_separation", 6);
        flow.AddThemeConstantOverride("v_separation", 5);

        foreach (SpecializedSiteKind kind in SpecializedSiteKindExtensions.All)
        {
            SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(kind);
            string shortLabel = kind switch
            {
                SpecializedSiteKind.Outpost => "Outpost",
                SpecializedSiteKind.SmallCity => "Small City",
                SpecializedSiteKind.LargeCity => "Large City",
                SpecializedSiteKind.BorderPost => "Border Post",
                SpecializedSiteKind.IndustrialDistrict => "Industrial",
                SpecializedSiteKind.SecretResearchFacility => "Area 51",
                SpecializedSiteKind.IntelligenceHeadquarters => "Intel HQ",
                SpecializedSiteKind.MilitaryZone => "Military Zone",
                _ => spec.DisplayName,
            };

            var button = new Button
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"PlanetSite_{kind}"),
                Text = shortLabel,
                TooltipText = FormatSiteBuildTooltip(spec, canPlaceOnTile: true, canAfford: true),
            };
            SpecializedSiteKind capturedKind = kind;
            button.Pressed += () => _callbacks?.EstablishSpecializedSite(capturedKind);
            _planetSiteButtons[kind] = button;
            flow.AddChild(button);
        }

        flow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));

        Button closeButton = HudKeycapFactory.CreateKeycapButton(
            "Hide",
            "Z",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 4,
            fontSize: 13,
            name: "PlanetSiteCloseButton",
            tooltipText: "Close specialized site construction bar [Z]");
        CivitasUiTheme.ApplyPillButtonTheme(closeButton, isActive: false, brassAccent: false, padH: 10, padV: 4, fontSize: 13);
        closeButton.Pressed += ToggleSitePalette;
        flow.AddChild(closeButton);

        _planetSiteToolbarPanel.AddChild(flow);
        root.AddChild(_planetSiteToolbarPanel);
    }

    private void UpdatePlanetSiteToolbar(MapScale scale, PlanetTurnSession session, HexCoord? selectedCoord)
    {
        if (_planetSiteToolbarPanel is null)
        {
            return;
        }

        _planetSiteToolbarPanel.Visible = scale == MapScale.Planet && _isSitePaletteOpen && !IsLedgerOpen;
        if (!_planetSiteToolbarPanel.Visible)
        {
            return;
        }

        HexCoord targetCoord = selectedCoord ?? session.Settler.Position;
        foreach ((SpecializedSiteKind kind, Button button) in _planetSiteButtons)
        {
            SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(kind);
            bool canPlaceOnTile = session.CanEstablishSpecializedSite(targetCoord, kind, checkCost: false);
            bool canAfford = session.CanEstablishSpecializedSite(targetCoord, kind, checkCost: true);
            button.Disabled = !canAfford;
            button.TooltipText = FormatSiteBuildTooltip(spec, canPlaceOnTile, canAfford);
            bool brass = kind is SpecializedSiteKind.SecretResearchFacility
                or SpecializedSiteKind.LargeCity
                or SpecializedSiteKind.MilitaryZone;
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: false, brassAccent: brass, padH: 9, padV: 5, fontSize: 13);
        }
    }

    private static string FormatSiteBuildTooltip(SpecializedSiteSpec spec, bool canPlaceOnTile, bool canAfford)
    {
        var costParts = new List<string>(4);
        if (spec.BuildCost.Food > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.Food} Food"));
        if (spec.BuildCost.Materials > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.Materials} Mat"));
        if (spec.BuildCost.Energy > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.Energy} Eng"));
        if (spec.BuildCost.Credits > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.Credits} Cr"));
        string costText = string.Join(", ", costParts);

        string statusNote = !canPlaceOnTile
            ? "Select an unoccupied passable land hex to construct."
            : !canAfford
                ? "Insufficient stockpile resources."
                : "Click to establish on selected hex.";
        string extra = spec.IsConcealed
            ? " | Classified / Area 51 (+Exotics, Concealed)"
            : spec.BorderTariffBonus > 0
                ? string.Create(CultureInfo.InvariantCulture, $" | Border Tariff +{spec.BorderTariffBonus} Cr")
                : spec.GarrisonUpkeepCredits > 0
                    ? string.Create(CultureInfo.InvariantCulture, $" | Garrison Upkeep -{spec.GarrisonUpkeepCredits} Cr")
                    : string.Empty;

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{spec.DisplayName} — Cost: {costText} | Def +{spec.DefenseBonus}, Vis {spec.VisionRadius}{extra}\n{statusNote}");
    }

    private void AddCityToolButton(HFlowContainer parent, CityBuildTool tool, string label, string keycapText, string tooltip)
    {
        Button button = HudKeycapFactory.CreateKeycapButton(
            label,
            keycapText,
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 4,
            fontSize: 13,
            name: string.Create(CultureInfo.InvariantCulture, $"CityTool_{tool}"),
            tooltipText: tooltip);
        CityBuildTool captured = tool;
        button.Pressed += () => _callbacks?.SelectCityTool(captured);
        _cityToolButtons[tool] = button;
        parent.AddChild(button);
    }

    private void UpdateCityToolbar(MapScale scale, CityMap? cityMap, CityBuildTool activeTool)
    {
        if (_cityToolbarPanel is null)
        {
            return;
        }

        _cityToolbarPanel.Visible = scale == MapScale.City && !IsLedgerOpen;
        if (!_cityToolbarPanel.Visible)
        {
            return;
        }

        foreach ((CityBuildTool tool, Button button) in _cityToolButtons)
        {
            bool builtLandmark = cityMap is not null && tool switch
            {
                CityBuildTool.Granary => cityMap.HasLandmark(CityLandmarkKind.Granary),
                CityBuildTool.Marketplace => cityMap.HasLandmark(CityLandmarkKind.Marketplace),
                CityBuildTool.Barracks => cityMap.HasLandmark(CityLandmarkKind.Barracks),
                CityBuildTool.University => cityMap.HasLandmark(CityLandmarkKind.University),
                CityBuildTool.PowerPlant => cityMap.HasLandmark(CityLandmarkKind.PowerPlant),
                CityBuildTool.Spaceport => cityMap.HasLandmark(CityLandmarkKind.Spaceport),
                _ => false,
            };

            HudKeycapFactory.SetButtonDisabled(button, builtLandmark);
            bool brass = tool is CityBuildTool.Granary or CityBuildTool.Marketplace or CityBuildTool.Barracks
                or CityBuildTool.University or CityBuildTool.PowerPlant or CityBuildTool.Spaceport;
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: tool == activeTool && !builtLandmark, brassAccent: brass, padH: 9, padV: 4, fontSize: 13);
        }
    }

    private static int ComputeCityFingerprint(CityMap? cityMap)
    {
        if (cityMap is null)
        {
            return 0;
        }

        var hash = new HashCode();
        hash.Add(cityMap.PlanetCoord);
        hash.Add(cityMap.Population);
        hash.Add(cityMap.HasSpaceport);
        foreach (CityTileState tile in cityMap.Tiles)
        {
            if (!tile.IsEmpty)
            {
                hash.Add(tile.Coord);
                hash.Add(tile.HasRoad);
                hash.Add(tile.Zone);
                hash.Add(tile.Landmark);
                hash.Add(tile.DevelopmentLevel);
            }
        }

        return hash.ToHashCode();
    }

    private void BuildBottomLeftContextCard(Control root)
    {
        _contextCardPanel = new PanelContainer
        {
            Name = "BottomLeftContextCard",
            AnchorLeft = 0.0f,
            AnchorRight = 0.0f,
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = 14.0f,
            OffsetRight = 438.0f,
            OffsetBottom = -14.0f,
            GrowVertical = Control.GrowDirection.Begin,
            CustomMinimumSize = new Vector2(424.0f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _contextCardPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 16, marginV: 12));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 7);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _contextTitleLabel = new Label
        {
            Text = "Settler Wagon",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextTitleLabel.AddThemeFontSizeOverride("font_size", 16);
        _contextTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        var headerSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        _contextCoordLabel = new Label
        {
            Text = "(0, 0)",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextCoordLabel.AddThemeFontSizeOverride("font_size", 14);
        _contextCoordLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        headerRow.AddChild(_contextTitleLabel);
        headerRow.AddChild(headerSpacer);
        headerRow.AddChild(_contextCoordLabel);

        _contextDetailLabel = new Label
        {
            Text = "Grassland · Passable",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextDetailLabel.AddThemeFontSizeOverride("font_size", 14);
        _contextDetailLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        var mpRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        mpRow.AddThemeConstantOverride("separation", 6);

        var mpPill = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        mpPill.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.CyanActiveFill, CivitasUiTheme.CyanBorder, padH: 8, padV: 2, cornerRadius: 4));

        _mpValueLabel = new Label
        {
            Text = "MP: 24/24",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _mpValueLabel.AddThemeFontSizeOverride("font_size", 13);
        _mpValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        mpPill.AddChild(_mpValueLabel);

        var apPill = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        apPill.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.BrassActiveFill, CivitasUiTheme.BrassBorder, padH: 8, padV: 2, cornerRadius: 4));

        _apValueLabel = new Label
        {
            Text = "AP: 1/1",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _apValueLabel.AddThemeFontSizeOverride("font_size", 13);
        _apValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        apPill.AddChild(_apValueLabel);

        _mpPipsContainer = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _mpPipsContainer.AddThemeConstantOverride("separation", 3);

        _unitHealthLabel = new Label
        {
            Text = "HP 100",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _unitHealthLabel.AddThemeFontSizeOverride("font_size", 13);
        _unitHealthLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        var mpSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        _settlementSummaryLabel = new Label
        {
            Text = "Camps 0 · Cities 0",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _settlementSummaryLabel.AddThemeFontSizeOverride("font_size", 14);
        _settlementSummaryLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        mpRow.AddChild(mpPill);
        mpRow.AddChild(apPill);
        mpRow.AddChild(_mpPipsContainer);
        mpRow.AddChild(_unitHealthLabel);
        mpRow.AddChild(mpSpacer);
        mpRow.AddChild(_settlementSummaryLabel);

        _unitActionRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _unitActionRow.AddThemeConstantOverride("separation", 6);

        _primaryUnitActionButton = HudKeycapFactory.CreateKeycapButton(
            "Action",
            "E",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 5,
            fontSize: 13,
            name: "PrimaryUnitActionButton",
            tooltipText: "Execute selected unit's primary specialized action [E]");
        _primaryUnitActionButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_primaryUnitActionButton, isActive: false, brassAccent: true, padH: 9, padV: 5, fontSize: 13);
        _primaryUnitActionButton.Pressed += () => _callbacks?.ExecuteUnitAction(_activePrimaryUnitAction);

        _fortifyUnitButton = HudKeycapFactory.CreateKeycapButton(
            "Fortify",
            "F",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 5,
            fontSize: 13,
            name: "FortifyUnitButton",
            tooltipText: "Fortify unit on current tile (+4 DEF, 1 AP) [F]");
        CivitasUiTheme.ApplyPillButtonTheme(_fortifyUnitButton, isActive: false, brassAccent: false, padH: 9, padV: 5, fontSize: 13);
        _fortifyUnitButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.Fortify);

        _unitActionRow.AddChild(_primaryUnitActionButton);
        _unitActionRow.AddChild(_fortifyUnitButton);

        _engineerActionRow = new HFlowContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _engineerActionRow.AddThemeConstantOverride("h_separation", 6);
        _engineerActionRow.AddThemeConstantOverride("v_separation", 4);

        _improveTileButton = HudKeycapFactory.CreateKeycapButton(
            "Improve",
            "I",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 5,
            fontSize: 13,
            name: "ImproveTileButton",
            tooltipText: "Build tile improvement (1 AP) [I]");
        _improveTileButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_improveTileButton, isActive: false, brassAccent: true, padH: 9, padV: 5, fontSize: 13);
        _improveTileButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.BuildImprovement);

        _terraformTileButton = HudKeycapFactory.CreateKeycapButton(
            "Terraform",
            "M",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 5,
            fontSize: 13,
            name: "TerraformTileButton",
            tooltipText: "Transform current tile terrain (1 AP) [M]");
        _terraformTileButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_terraformTileButton, isActive: false, brassAccent: false, padH: 9, padV: 5, fontSize: 13);
        _terraformTileButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.Terraform);

        _engineerActionRow.AddChild(_improveTileButton);
        _engineerActionRow.AddChild(_terraformTileButton);

        _recruitUnitRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _recruitUnitRow.AddThemeConstantOverride("h_separation", 4);
        _recruitUnitRow.AddThemeConstantOverride("v_separation", 4);

        AddRecruitUnitButton(_recruitUnitRow, UnitKind.Warrior, "+Warrior");
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.SecretAgent, "+Agent");
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.SecretPolice, "+Police");
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.BorderGuard, "+Guard");
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.RoadBuilder, "+Road");
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.Settler, "+Settler");

        var actionsRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        actionsRow.AddThemeConstantOverride("separation", 6);

        _settleButton = HudKeycapFactory.CreateKeycapButton(
            "Settle",
            "B",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 5,
            fontSize: 13,
            name: "SettleButton",
            tooltipText: "Found a Pioneer Camp at the Settler's location [B]");
        _settleButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_settleButton, isActive: false, brassAccent: true, padH: 8, padV: 5, fontSize: 13);
        _settleButton.Pressed += () => _callbacks?.Settle();

        _upgradeButton = HudKeycapFactory.CreateKeycapButton(
            "Upgrade",
            "U",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 5,
            fontSize: 13,
            name: "UpgradeButton",
            tooltipText: "Upgrade a Pioneer Camp or Specialized Outpost/Small City [U]");
        _upgradeButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_upgradeButton, isActive: false, brassAccent: false, padH: 8, padV: 5, fontSize: 13);
        _upgradeButton.Pressed += () => _callbacks?.UpgradeCamp();

        _buildSiteToggleButton = HudKeycapFactory.CreateKeycapButton(
            "Sites",
            "Z",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 5,
            fontSize: 13,
            name: "BuildSiteToggleButton",
            tooltipText: "Toggle specialized site construction bar (Outpost, Border Post, Industrial, Area 51, Intel HQ, Military Zone) [Z]");
        _buildSiteToggleButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_buildSiteToggleButton, isActive: false, brassAccent: true, padH: 8, padV: 5, fontSize: 13);
        _buildSiteToggleButton.Pressed += ToggleSitePalette;

        _newSeedButton = HudKeycapFactory.CreateKeycapButton(
            "New Seed",
            "N",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 5,
            fontSize: 13,
            name: "NewSeedButton",
            tooltipText: "Generate a fresh deterministic world seed [N]");
        _newSeedButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_newSeedButton, isActive: false, brassAccent: false, padH: 8, padV: 5, fontSize: 13);
        _newSeedButton.Pressed += () => _callbacks?.RegenerateSeed();

        actionsRow.AddChild(_settleButton);
        actionsRow.AddChild(_upgradeButton);
        actionsRow.AddChild(_buildSiteToggleButton);
        actionsRow.AddChild(_newSeedButton);

        _controlsHintLabel = new Label
        {
            Text = "LMB Select Unit · Hold RMB Drag Move Arrow · B Settle · U Upgrade · Space End Turn",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _controlsHintLabel.AddThemeFontSizeOverride("font_size", 12);
        _controlsHintLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);

        vbox.AddChild(headerRow);
        vbox.AddChild(_contextDetailLabel);
        vbox.AddChild(mpRow);
        vbox.AddChild(_unitActionRow);
        vbox.AddChild(_engineerActionRow);
        vbox.AddChild(_recruitUnitRow);
        vbox.AddChild(actionsRow);
        vbox.AddChild(_controlsHintLabel);
        _contextCardPanel.AddChild(vbox);

        root.AddChild(_contextCardPanel);
    }

    private void AddRecruitUnitButton(HFlowContainer parent, UnitKind kind, string label)
    {
        ResourceYield cost = kind.GetRecruitmentCost();
        var costParts = new List<string>(4);
        if (cost.Food > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Food}F"));
        if (cost.Materials > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Materials}M"));
        if (cost.Energy > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Energy}E"));
        if (cost.Credits > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Credits}C"));

        var button = new Button
        {
            Name = string.Create(CultureInfo.InvariantCulture, $"Recruit_{kind}"),
            Text = label,
            TooltipText = string.Create(CultureInfo.InvariantCulture, $"Recruit {kind.GetDisplayName()} ({string.Join(", ", costParts)})"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(button, isActive: false, brassAccent: false, padH: 7, padV: 4, fontSize: 12);
        UnitKind captured = kind;
        button.Pressed += () => _callbacks?.RecruitUnit(captured);
        _recruitButtons[kind] = button;
        parent.AddChild(button);
    }

    private void BuildBottomRightCommandHub(Control root)
    {
        var hub = new VBoxContainer
        {
            Name = "BottomRightCommandHub",
            AnchorLeft = 0.0f,
            AnchorRight = 1.0f,
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = 14.0f,
            OffsetRight = -14.0f,
            OffsetBottom = -14.0f,
            GrowVertical = Control.GrowDirection.Begin,
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        hub.AddThemeConstantOverride("separation", 8);

        // Top sub-row: Compact Camera Toggle Pill
        var cameraRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        var cameraPanel = new PanelContainer
        {
            Name = "CameraTogglePill",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        cameraPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 8, marginV: 5));

        var cameraControls = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        cameraControls.AddThemeConstantOverride("separation", 6);

        _gridToggleButton = HudKeycapFactory.CreateKeycapButton(
            "Grid: ON",
            "G",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "GridToggleButton",
            tooltipText: "Toggle tactical hex grid lines [G]");
        _gridToggleButton.Pressed += () => _callbacks?.ToggleGrid();

        _fogToggleButton = HudKeycapFactory.CreateKeycapButton(
            "Fog: ON",
            "O",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "FogToggleButton",
            tooltipText: "Toggle Fog-of-War overlay across Planet, Star System, and Galaxy [O]");
        _fogToggleButton.Pressed += () => _callbacks?.ToggleFog();

        _viewModeToggleButton = HudKeycapFactory.CreateKeycapButton(
            "32° 3D",
            "Tab",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "ViewModeToggleButton",
            tooltipText: "Switch between 32° 3D diorama and 90° 2D map [Tab]");
        _viewModeToggleButton.Pressed += () => _callbacks?.ToggleViewMode();

        _skin2DToggleButton = HudKeycapFactory.CreateKeycapButton(
            "2D: Figures",
            "H",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "Skin2DToggleButton",
            tooltipText: "Switch 2D map icons between Illustrated Figures and 3b Symbolic Badges [H]");
        _skin2DToggleButton.Pressed += () => _callbacks?.Toggle2DSkin();

        _skinToggleButton = HudKeycapFactory.CreateKeycapButton(
            "Skin: Organic",
            "T",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "VisualSkinToggleButton",
            tooltipText: "Switch 3D Visual Skin: Organic Atlas (1a/1b) <-> Tactile Diorama [T]");
        _skinToggleButton.Pressed += () => _callbacks?.ToggleVisualSkin();

        _timeCycleToggleButton = HudKeycapFactory.CreateKeycapButton(
            "Cycle: Auto",
            "F8",
            KeycapAccent.Amber,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "TimeCycleToggleButton",
            tooltipText: "Cycle Day/Night Lighting: Auto <-> Day <-> Dusk <-> Night [F8]");
        _timeCycleToggleButton.Pressed += () => _callbacks?.CycleTimeOfDay();

        cameraControls.AddChild(_gridToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_fogToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_viewModeToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_skin2DToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_skinToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_timeCycleToggleButton);
        cameraPanel.AddChild(cameraControls);
        cameraRow.AddChild(cameraPanel);

        // Bottom sub-row: Crisp horizontal F1-F7 Ledger Dock + Iconic End Turn button
        var bottomRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        bottomRow.AddThemeConstantOverride("separation", 10);

        var dockPanel = new PanelContainer
        {
            Name = "LedgerDockPanel",
            CustomMinimumSize = new Vector2(0.0f, 48.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        dockPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 6));

        _dockRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _dockRow.AddThemeConstantOverride("separation", 5);

        foreach (var (tab, keyText, shortName, fullTitle) in LedgerTabDefinitions)
        {
            Button tabButton = HudKeycapFactory.CreateKeycapButton(
                shortName,
                keyText,
                KeycapAccent.Amber,
                isActive: false,
                placement: KeycapPlacement.Leading,
                padH: 9,
                padV: 5,
                fontSize: 14,
                keycapFontSize: 11,
                name: string.Create(CultureInfo.InvariantCulture, $"DockTab_{tab}"),
                tooltipText: fullTitle);
            LedgerTab capturedTab = tab;
            tabButton.Pressed += () => _callbacks?.OpenOrSwitchLedger(capturedTab);
            _dockTabButtons[tab] = tabButton;
            _dockRow.AddChild(tabButton);
        }

        dockPanel.AddChild(_dockRow);

        _endTurnButton = CivitasUiTheme.CreateChamferedEndTurnButton();
        _endTurnButton.Pressed += () => _callbacks?.EndTurn();

        bottomRow.AddChild(dockPanel);
        bottomRow.AddChild(_endTurnButton);

        hub.AddChild(cameraRow);
        hub.AddChild(bottomRow);
        root.AddChild(hub);
    }

    private void BuildLedgerOverlay(Control root)
    {
        _ledgerOverlayRoot = new Control
        {
            Name = "LedgerOverlayRoot",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ledgerOverlayRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var backdrop = new ColorRect
        {
            Name = "LedgerBackdrop",
            Color = CivitasUiTheme.ObsidianBackdrop,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        backdrop.GuiInput += OnLedgerBackdropGuiInput;

        _ledgerPanel = new PanelContainer
        {
            Name = "CommandLedgerPanel",
            AnchorLeft = 0.08f,
            AnchorRight = 0.92f,
            AnchorTop = 0.11f,
            AnchorBottom = 0.85f,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _ledgerPanel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.BrassBorderStrong,
                marginH: 18,
                marginV: 14,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 5,
                borderWidth: 1,
                shadowSize: 16));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 10);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 10);

        _ledgerTitleLabel = new Label
        {
            Text = LedgerTabDefinitions[0].FullTitle,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ledgerTitleLabel.AddThemeFontSizeOverride("font_size", 19);
        _ledgerTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        Button closeButton = HudKeycapFactory.CreateKeycapButton(
            "Close",
            "Esc",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 12,
            padV: 5,
            fontSize: 14,
            name: "LedgerCloseButton",
            tooltipText: "Close Command Ledger [Esc]");
        CivitasUiTheme.ApplyPillButtonTheme(closeButton, isActive: false, brassAccent: true, padH: 12, padV: 5, fontSize: 14);
        closeButton.Pressed += () => _callbacks?.CloseLedger();

        headerRow.AddChild(_ledgerTitleLabel);
        headerRow.AddChild(closeButton);

        var overlayTabsRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        overlayTabsRow.AddThemeConstantOverride("h_separation", 6);
        overlayTabsRow.AddThemeConstantOverride("v_separation", 6);
        foreach (var (tab, keyText, shortName, fullTitle) in LedgerTabDefinitions)
        {
            Button overlayTabButton = HudKeycapFactory.CreateKeycapButton(
                shortName,
                keyText,
                KeycapAccent.Amber,
                isActive: false,
                placement: KeycapPlacement.Leading,
                padH: 11,
                padV: 5,
                fontSize: 14,
                keycapFontSize: 11,
                name: string.Create(CultureInfo.InvariantCulture, $"OverlayTab_{tab}"),
                tooltipText: fullTitle);
            LedgerTab capturedTab = tab;
            overlayTabButton.Pressed += () => _callbacks?.OpenOrSwitchLedger(capturedTab);
            _overlayTabButtons[tab] = overlayTabButton;
            overlayTabsRow.AddChild(overlayTabButton);
        }

        var subtitleRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        subtitleRow.AddThemeConstantOverride("h_separation", 14);
        subtitleRow.AddThemeConstantOverride("v_separation", 4);

        _ledgerSubtitleLabel = new Label
        {
            Text = "Scale: Planet",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ledgerSubtitleLabel.AddThemeFontSizeOverride("font_size", 14);
        _ledgerSubtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        var ledgerKeyLegend = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        ledgerKeyLegend.AddThemeConstantOverride("separation", 10);
        ledgerKeyLegend.AddChild(HudKeycapFactory.CreateKeycapHint("1-4", "Sort", KeycapAccent.Cyan));
        ledgerKeyLegend.AddChild(HudKeycapFactory.CreateKeycapHint("Space", "Flip", KeycapAccent.Amber));
        ledgerKeyLegend.AddChild(HudKeycapFactory.CreateKeycapHint("F1-F7", "Switch Tab", KeycapAccent.Amber));
        ledgerKeyLegend.AddChild(HudKeycapFactory.CreateKeycapHint("Esc", "Close", KeycapAccent.Cyan));

        subtitleRow.AddChild(_ledgerSubtitleLabel);
        subtitleRow.AddChild(ledgerKeyLegend);

        _ledgerTree = new Tree
        {
            Columns = 4,
            ColumnTitlesVisible = true,
            HideRoot = true,
            FocusMode = Control.FocusModeEnum.All,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SelectMode = Tree.SelectModeEnum.Row,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _ledgerTree.SetColumnTitle(0, "Category");
        _ledgerTree.SetColumnTitle(1, "Entity / Structure");
        _ledgerTree.SetColumnTitle(2, "Location / Scope");
        _ledgerTree.SetColumnTitle(3, "Status / Details");
        _ledgerTree.SetColumnExpandRatio(0, 1);
        _ledgerTree.SetColumnExpandRatio(1, 2);
        _ledgerTree.SetColumnExpandRatio(2, 1);
        _ledgerTree.SetColumnExpandRatio(3, 3);
        CivitasUiTheme.StyleLedgerTree(_ledgerTree);
        _ledgerTree.ColumnTitleClicked += OnColumnTitleClicked;
        _ledgerTree.ItemSelected += OnLedgerTreeItemSelected;

        BuildProgressionPreviewPanel();

        vbox.AddChild(headerRow);
        vbox.AddChild(overlayTabsRow);
        vbox.AddChild(subtitleRow);
        vbox.AddChild(_ledgerTree);
        vbox.AddChild(_progressionPreviewPanel);
        _ledgerPanel.AddChild(vbox);

        _ledgerOverlayRoot.AddChild(backdrop);
        _ledgerOverlayRoot.AddChild(_ledgerPanel);
        root.AddChild(_ledgerOverlayRoot);
    }

    private void BuildProgressionPreviewPanel()
    {
        _progressionPreviewPanel = new PanelContainer
        {
            Name = "ProgressionDecisionPreviewPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _progressionPreviewPanel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 14, marginV: 10));

        var previewVbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        previewVbox.AddThemeConstantOverride("separation", 6);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 10);

        _progressionPreviewTitleLabel = new Label
        {
            Text = "Select a progression node to inspect branch locks and cross-tree impacts",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _progressionPreviewTitleLabel.AddThemeFontSizeOverride("font_size", 15);
        _progressionPreviewTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _progressionPreviewBadgeLabel = new Label
        {
            Text = "[--]",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _progressionPreviewBadgeLabel.AddThemeFontSizeOverride("font_size", 13);
        _progressionPreviewBadgeLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

        _progressionUnlockButton = new Button
        {
            Name = "UnlockProgressionNodeButton",
            Text = "Unlock Node",
            Disabled = true,
            TooltipText = "Unlock the selected progression node using treasury Credits",
        };
        CivitasUiTheme.ApplyPillButtonTheme(_progressionUnlockButton, isActive: false, brassAccent: true, padH: 14, padV: 5, fontSize: 14);
        _progressionUnlockButton.Pressed += OnUnlockProgressionNodePressed;

        headerRow.AddChild(_progressionPreviewTitleLabel);
        headerRow.AddChild(_progressionPreviewBadgeLabel);
        headerRow.AddChild(_progressionUnlockButton);

        _progressionPreviewImpactLabel = new Label
        {
            Text = string.Empty,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _progressionPreviewImpactLabel.AddThemeFontSizeOverride("font_size", 13);
        _progressionPreviewImpactLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        previewVbox.AddChild(headerRow);
        previewVbox.AddChild(_progressionPreviewImpactLabel);
        _progressionPreviewPanel.AddChild(previewVbox);
    }

    private void OnLedgerTreeItemSelected()
    {
        if (_activeLedgerTab != LedgerTab.Trees)
        {
            return;
        }

        TreeItem? selected = _ledgerTree.GetSelected();
        if (selected is not null && _treeRowNodeIds.TryGetValue(selected, out string? nodeId))
        {
            _selectedProgressionNodeId = nodeId;
            UpdateProgressionPreviewPanel();
        }
    }

    private void OnUnlockProgressionNodePressed()
    {
        if (_selectedProgressionNodeId is { } nodeId)
        {
            _callbacks?.UnlockProgressionNode(nodeId);
        }
    }

    private void UpdateProgressionPreviewPanel()
    {
        if (_progressionPreviewPanel is null)
        {
            return;
        }

        if (_activeLedgerTab != LedgerTab.Trees ||
            _progressionState is null ||
            string.IsNullOrWhiteSpace(_selectedProgressionNodeId) ||
            !_progressionState.Graph.Contains(_selectedProgressionNodeId))
        {
            _progressionPreviewPanel.Visible = false;
            return;
        }

        ProgressionDecisionPreview preview = _progressionState.PreviewUnlock(_selectedProgressionNodeId);
        ProgressionNode node = preview.TargetNode;

        _progressionPreviewPanel.Visible = true;
        _progressionPreviewTitleLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{node.Tree.GetDisplayName()} · {node.Era.GetDisplayName()} — {node.Name} ({node.CreditCost} Cr)");
        _progressionPreviewBadgeLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"[{preview.Status.GetBadgeLabel()}]");
        _progressionPreviewBadgeLabel.AddThemeColorOverride("font_color", GetStatusBadgeColor(preview.Status));

        _progressionUnlockButton.Text = preview.Status == ProgressionNodeStatus.Unlocked
            ? "Unlocked"
            : string.Create(CultureInfo.InvariantCulture, $"Unlock ({node.CreditCost} Cr)");
        _progressionUnlockButton.Disabled = !preview.CanUnlock;

        var impactBuilder = new StringBuilder();
        if (preview.Status == ProgressionNodeStatus.Unlocked)
        {
            impactBuilder.Append("Status: Unlocked & Active  |  ");
            impactBuilder.Append(node.Summary);
        }
        else if (preview.Status.IsForbidden())
        {
            impactBuilder.Append("Status: Permanently Forbidden  |  Blocked By: ");
            AppendNodeListOrNone(impactBuilder, preview.BlockingUnlockedNodes, "Conflicting Choice");
            impactBuilder.Append('\n');
            impactBuilder.Append(node.Summary);
        }
        else
        {
            impactBuilder.Append("Direct Branch Locks: ");
            AppendNodeListOrNone(impactBuilder, preview.DirectBranchLocks, "None (Open Branch)");
            impactBuilder.Append("  |  Cross-Tree Forbids: ");
            AppendNodeListOrNone(impactBuilder, preview.CrossTreeForbiddenNodes, "None");
            AppendSplitCrossTreeUnlockPreview(impactBuilder, preview.CrossTreeUnlockedNodes, preview.CreditsAfterUnlock);

            if (preview.CrossTreeConditionalNodes.Count > 0)
            {
                impactBuilder.Append('\n');
                impactBuilder.Append("Cross-Tree Conditional Paths: ");
                AppendConditionalCrossTreePreview(impactBuilder, _progressionState, node.Id, preview.CrossTreeConditionalNodes);
            }

            if (preview.MissingPrerequisites.Count > 0)
            {
                impactBuilder.Append('\n');
                impactBuilder.Append("Missing Prerequisites: ");
                AppendNodeListOrNone(impactBuilder, preview.MissingPrerequisites, "None");
            }
        }

        _progressionPreviewImpactLabel.Text = impactBuilder.ToString();
    }

    private static void AppendSplitCrossTreeUnlockPreview(
        StringBuilder sb,
        IReadOnlyList<ProgressionNode> nodes,
        int creditsAfterUnlock)
    {
        var affordable = new List<ProgressionNode>();
        var creditGated = new List<ProgressionNode>();
        for (int i = 0; i < nodes.Count; i++)
        {
            ProgressionNode candidate = nodes[i];
            if (creditsAfterUnlock >= candidate.CreditCost)
            {
                affordable.Add(candidate);
            }
            else
            {
                creditGated.Add(candidate);
            }
        }

        sb.Append("  |  Cross-Tree Unlocks Now: ");
        AppendNodeListOrNone(sb, affordable, "None");

        if (creditGated.Count > 0)
        {
            sb.Append('\n');
            sb.Append("Cross-Tree Credit-Locked (Prereqs Met): ");
            for (int i = 0; i < creditGated.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                ProgressionNode candidate = creditGated[i];
                sb.Append(string.Create(CultureInfo.InvariantCulture, $"{candidate.Name} (needs {candidate.CreditCost} Cr)"));
            }
        }
    }

    private static void AppendConditionalCrossTreePreview(
        StringBuilder sb,
        ProgressionState progression,
        string sourceNodeId,
        IReadOnlyList<ProgressionNode> nodes)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append("; ");
            }

            ProgressionNode candidate = nodes[i];
            sb.Append(candidate.Name);
            sb.Append(" (also needs ");
            bool firstReq = true;
            foreach (string reqId in candidate.RequiresNodeIds)
            {
                if (string.Equals(reqId, sourceNodeId, StringComparison.Ordinal) || progression.IsUnlocked(reqId))
                {
                    continue;
                }

                if (!firstReq)
                {
                    sb.Append(", ");
                }

                sb.Append(progression.Graph.GetNode(reqId).Name);
                firstReq = false;
            }

            sb.Append(')');
        }
    }

    private static void AppendNodeListOrNone(StringBuilder sb, IReadOnlyList<ProgressionNode> nodes, string emptyText)
    {
        if (nodes.Count == 0)
        {
            sb.Append(emptyText);
            return;
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.Append(nodes[i].Name);
        }
    }

    private static Color GetStatusBadgeColor(ProgressionNodeStatus status) =>
        status switch
        {
            ProgressionNodeStatus.Unlocked => CivitasUiTheme.FoodAccent,
            ProgressionNodeStatus.Available => CivitasUiTheme.CyanAccent,
            ProgressionNodeStatus.InsufficientCredits => CivitasUiTheme.BrassAccent,
            ProgressionNodeStatus.ForbiddenByExclusiveBranch or ProgressionNodeStatus.ForbiddenByCrossTreeConstraint =>
                new Color(0.95f, 0.42f, 0.36f, 1.0f),
            _ => CivitasUiTheme.TextSecondary,
        };

    private void OnLedgerBackdropGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseButton &&
            mouseButton.Pressed &&
            mouseButton.ButtonIndex == MouseButton.Left)
        {
            _callbacks?.CloseLedger();
            GetViewport().SetInputAsHandled();
        }
    }

    private void AddScaleButton(HBoxContainer parent, MapScale scale, string label, string keycapText, string tooltip)
    {
        Button button = HudKeycapFactory.CreateKeycapButton(
            label,
            keycapText,
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Leading,
            padH: 10,
            padV: 5,
            fontSize: 14,
            keycapFontSize: 11,
            name: string.Create(CultureInfo.InvariantCulture, $"ScaleButton_{scale}"),
            tooltipText: tooltip);
        button.Pressed += () => _callbacks?.JumpToScale(scale);
        _scaleButtons[scale] = button;
        parent.AddChild(button);
    }

    private static (Control Container, Label NameLabel, Label ValueLabel, Label RateLabel) CreateResourceChip(
        string name,
        ResourceIconKind iconKind,
        Color accentColor)
    {
        var chip = new HBoxContainer
        {
            Name = string.Create(CultureInfo.InvariantCulture, $"ResourceChip_{name}"),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        chip.AddThemeConstantOverride("separation", 5);

        Control icon = CivitasUiTheme.CreateVectorIcon(iconKind, accentColor, 16.0f);
        icon.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        var nameLabel = new Label
        {
            Text = name,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        nameLabel.AddThemeFontSizeOverride("font_size", 14);
        nameLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        var valueLabel = new Label
        {
            Text = "0",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        valueLabel.AddThemeFontSizeOverride("font_size", 16);
        valueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        var rateLabel = new Label
        {
            Text = "+0",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rateLabel.AddThemeFontSizeOverride("font_size", 14);
        rateLabel.AddThemeColorOverride("font_color", accentColor);

        chip.AddChild(icon);
        chip.AddChild(nameLabel);
        chip.AddChild(valueLabel);
        chip.AddChild(rateLabel);
        return (chip, nameLabel, valueLabel, rateLabel);
    }

    private static string GetTabFullTitle(LedgerTab tab)
    {
        foreach (var (candidate, _, _, fullTitle) in LedgerTabDefinitions)
        {
            if (candidate == tab)
            {
                return fullTitle;
            }
        }

        return LedgerTabDefinitions[0].FullTitle;
    }

    private static bool HasAnyPlayerSpecializedCity(PlanetTurnSession session)
    {
        foreach (SpecializedSiteState site in session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            if (site.Kind is SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetVisibleSpecializedSiteAt(
        PlanetTurnSession session,
        HexCoord targetCoord,
        bool isFogEnabled,
        [NotNullWhen(true)] out SpecializedSiteState? visibleSite)
    {
        IReadOnlyList<SpecializedSiteState> sites = isFogEnabled
            ? session.Sites.GetSitesVisibleTo(
                PlanetTurnSession.PlayerCivilizationId,
                session.Fog,
                session.HasPlayerCounterIntelligence)
            : session.Sites.AllSites;
        foreach (SpecializedSiteState site in sites)
        {
            if (site.Position == targetCoord)
            {
                visibleSite = site;
                return true;
            }
        }

        visibleSite = null;
        return false;
    }

    private static bool TryGetVisibleRivalAt(
        PlanetTurnSession session,
        HexCoord targetCoord,
        bool isFogEnabled,
        out string title,
        out string detail)
    {
        VisibilityState vis = isFogEnabled ? session.Fog.GetVisibility(targetCoord) : VisibilityState.Visible;
        if (vis == VisibilityState.Unexplored)
        {
            title = string.Empty;
            detail = string.Empty;
            return false;
        }

        foreach (RivalNationState rival in session.RivalNations)
        {
            if (vis == VisibilityState.Visible && rival.SettlerPosition == targetCoord)
            {
                title = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Settler");
                detail = string.Create(CultureInfo.InvariantCulture, $"{rival.Strategy.GetDisplayName()} Polity");
                return true;
            }

            if (rival.CityPositions.Contains(targetCoord))
            {
                title = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} City");
                detail = string.Create(CultureInfo.InvariantCulture, $"{rival.Strategy.GetDisplayName()} Capital");
                return true;
            }

            if (rival.CampPositions.Contains(targetCoord))
            {
                title = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Camp");
                detail = string.Create(CultureInfo.InvariantCulture, $"{rival.Strategy.GetDisplayName()} Outpost");
                return true;
            }
        }

        title = string.Empty;
        detail = string.Empty;
        return false;
    }
}
