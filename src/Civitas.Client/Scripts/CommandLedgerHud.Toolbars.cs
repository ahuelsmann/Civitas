using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private VBoxContainer? _bottomRightHub;

    internal void SetUndoRedoService(IUndoRedoService undoRedoService)
    {
        ArgumentNullException.ThrowIfNull(undoRedoService);
        if (ReferenceEquals(_undoRedoService, undoRedoService) && _subscribedUndoRedo is not null)
        {
            return;
        }

        UnsubscribeFromUndoRedo();
        _undoRedoService = undoRedoService;
        _undoRedoDirty = true;
        if (IsInsideTree())
        {
            SubscribeToUndoRedo();
            SyncUndoRedoButtons();
        }
    }

    private void SubscribeToUndoRedo()
    {
        if (_undoRedoService is null || ReferenceEquals(_subscribedUndoRedo, _undoRedoService))
        {
            return;
        }

        UnsubscribeFromUndoRedo();
        _subscribedUndoRedo = _undoRedoService;
        _subscribedUndoRedo.HistoryChanged += OnUndoRedoHistoryChanged;
    }

    private void UnsubscribeFromUndoRedo()
    {
        if (_subscribedUndoRedo is not null)
        {
            _subscribedUndoRedo.HistoryChanged -= OnUndoRedoHistoryChanged;
            _subscribedUndoRedo = null;
        }
    }

    private void OnUndoRedoHistoryChanged(object? sender, EventArgs e)
    {
        _undoRedoDirty = true;
        if (!IsInsideTree())
        {
            return;
        }

        if (OS.GetThreadCallerId() == OS.GetMainThreadId())
        {
            SyncUndoRedoButtons();
            return;
        }

        Callable.From(SyncUndoRedoButtonsIfInsideTree).CallDeferred();
    }

    private void SyncUndoRedoButtonsIfInsideTree()
    {
        if (IsInsideTree() && !IsQueuedForDeletion())
        {
            SyncUndoRedoButtons();
        }
    }

    private void SyncUndoRedoButtons()
    {
        if (_undoButton is null || _redoButton is null)
        {
            return;
        }

        _undoRedoDirty = false;
        bool canUndo = _undoRedoService?.CanUndo ?? false;
        bool canRedo = _undoRedoService?.CanRedo ?? false;

        HudKeycapFactory.SetButtonLabel(_undoButton, Loc.Get("hud.toolbar.undo"));
        HudKeycapFactory.SetKeycapText(_undoButton, Loc.Get("hud.toolbar.undo_keycap"));
        HudKeycapFactory.SetButtonDisabled(_undoButton, !canUndo);
        CivitasUiTheme.ApplyPillButtonTheme(_undoButton, isActive: false, brassAccent: canUndo, padH: 9, padV: 5, fontSize: 13);
        _undoButton.TooltipText = canUndo && _undoRedoService?.NextUndoLabel is { } undoLabel
            ? Loc.Format("hud.toolbar.undo_tooltip", undoLabel)
            : Loc.Get("hud.toolbar.undo_empty_tooltip");

        HudKeycapFactory.SetButtonLabel(_redoButton, Loc.Get("hud.toolbar.redo"));
        HudKeycapFactory.SetKeycapText(_redoButton, Loc.Get("hud.toolbar.redo_keycap"));
        HudKeycapFactory.SetButtonDisabled(_redoButton, !canRedo);
        CivitasUiTheme.ApplyPillButtonTheme(_redoButton, isActive: false, brassAccent: false, padH: 9, padV: 5, fontSize: 13);
        _redoButton.TooltipText = canRedo && _undoRedoService?.NextRedoLabel is { } redoLabel
            ? Loc.Format("hud.toolbar.redo_tooltip", redoLabel)
            : Loc.Get("hud.toolbar.redo_empty_tooltip");
    }

    private void SyncCameraToggleButtons(
        bool isGridVisible,
        bool isOrbitsVisible,
        MapScale activeScale,
        CameraViewMode viewMode,
        TimeOfDayMode timeMode)
    {
        if (_renderedGridVisible != isGridVisible)
        {
            _renderedGridVisible = isGridVisible;
            HudKeycapFactory.SetButtonLabel(_gridToggleButton, Loc.Get(isGridVisible ? "hud.toolbar.grid_on" : "hud.toolbar.grid_off"));
            CivitasUiTheme.ApplyPillButtonTheme(_gridToggleButton, isActive: isGridVisible, brassAccent: false, padH: 10, padV: 5, fontSize: 13);
        }

        bool showOrbitsToggle = activeScale == MapScale.StarSystem;
        if (_orbitToggleButton is not null)
        {
            _orbitToggleButton.Visible = showOrbitsToggle;
            _orbitToggleDivider.Visible = showOrbitsToggle;
            if (_renderedOrbitsVisible != isOrbitsVisible)
            {
                _renderedOrbitsVisible = isOrbitsVisible;
                HudKeycapFactory.SetButtonLabel(_orbitToggleButton, Loc.Get(isOrbitsVisible ? "hud.toolbar.orbits_on" : "hud.toolbar.orbits_off"));
                CivitasUiTheme.ApplyPillButtonTheme(_orbitToggleButton, isActive: isOrbitsVisible, brassAccent: false, padH: 10, padV: 5, fontSize: 13);
            }
        }

        if (_renderedViewMode != viewMode)
        {
            _renderedViewMode = viewMode;
            HudKeycapFactory.SetButtonLabel(_viewModeToggleButton, Loc.Get(viewMode == CameraViewMode.TopDown2D ? "hud.toolbar.view_2d" : "hud.toolbar.view_3d"));
            CivitasUiTheme.ApplyPillButtonTheme(_viewModeToggleButton, isActive: viewMode == CameraViewMode.TopDown2D, brassAccent: false, padH: 10, padV: 5, fontSize: 13);
        }

        if (_renderedTimeMode != timeMode)
        {
            _renderedTimeMode = timeMode;
            HudKeycapFactory.SetButtonLabel(_timeCycleToggleButton, Loc.Get(GetTimeOfDayLabelKey(timeMode)));
            CivitasUiTheme.ApplyPillButtonTheme(_timeCycleToggleButton, isActive: timeMode != TimeOfDayMode.Day, brassAccent: true, padH: 10, padV: 5, fontSize: 13);
        }
    }

    private static string GetTimeOfDayLabelKey(TimeOfDayMode mode) =>
        mode switch
        {
            TimeOfDayMode.Day => "hud.toolbar.cycle_day",
            TimeOfDayMode.Dusk => "hud.toolbar.cycle_dusk",
            TimeOfDayMode.Night => "hud.toolbar.cycle_night",
            TimeOfDayMode.Dawn => "hud.toolbar.cycle_dawn",
            _ => "hud.toolbar.cycle_auto",
        };

    private void BuildCityBuildToolbar(Control root)
    {
        _cityToolbarPanel = new PanelContainer
        {
            Name = "CityBuildToolbar",
            AnchorLeft = 0.04f,
            AnchorRight = 0.96f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetTop = 78.0f,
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

        AddCityToolButton(flow, CityBuildTool.Inspect, Loc.Get("hud.city.inspect"), "V", Loc.Get("hud.city.inspect_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Road, Loc.Get("hud.city.road"), "4", Loc.Get("hud.city.road_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Residential, Loc.Get("hud.city.residential"), "5", Loc.Get("hud.city.residential_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Commercial, Loc.Get("hud.city.commercial"), "6", Loc.Get("hud.city.commercial_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Industrial, Loc.Get("hud.city.industrial"), "7", Loc.Get("hud.city.industrial_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Granary, Loc.Get("hud.city.granary"), "8", Loc.Get("hud.city.granary_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Marketplace, Loc.Get("hud.city.market"), "M", Loc.Get("hud.city.market_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Barracks, Loc.Get("hud.city.barracks"), "K", Loc.Get("hud.city.barracks_tooltip"));
        AddCityToolButton(flow, CityBuildTool.University, Loc.Get("hud.city.univ"), "Y", Loc.Get("hud.city.univ_tooltip"));
        AddCityToolButton(flow, CityBuildTool.PowerPlant, Loc.Get("hud.city.power_plant"), "9", Loc.Get("hud.city.power_plant_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Spaceport, Loc.Get("hud.city.spaceport"), "P", Loc.Get("hud.city.spaceport_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Demolish, Loc.Get("hud.city.clear"), "X", Loc.Get("hud.city.clear_tooltip"));

        flow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));

        _cityBackToPlanetButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.city.back_to_planet"),
            "1",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 4,
            fontSize: 13,
            name: "CityBackToPlanetButton",
            tooltipText: Loc.Get("hud.city.back_to_planet_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_cityBackToPlanetButton, isActive: false, brassAccent: true, padH: 10, padV: 4, fontSize: 13);
        _cityBackToPlanetButton.Pressed += () => _callbacks?.JumpToScale(MapScale.Planet);
        flow.AddChild(_cityBackToPlanetButton);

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
            OffsetTop = 78.0f,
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
            string shortLabel = Loc.Get(GetSiteShortLabelKey(kind));

            var button = new Button
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"PlanetSite_{kind}"),
                Text = shortLabel,
                TooltipText = FormatSiteBuildTooltip(spec, isUnlocked: true, canPlaceOnTile: true, canAfford: true),
            };
            SpecializedSiteKind capturedKind = kind;
            button.Pressed += () => _callbacks?.EstablishSpecializedSite(capturedKind);
            _planetSiteButtons[kind] = button;
            flow.AddChild(button);
        }

        flow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));

        _planetSiteCloseButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.sites.hide"),
            "Z",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 4,
            fontSize: 13,
            name: "PlanetSiteCloseButton",
            tooltipText: Loc.Get("hud.sites.hide_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_planetSiteCloseButton, isActive: false, brassAccent: false, padH: 10, padV: 4, fontSize: 13);
        _planetSiteCloseButton.Pressed += ToggleSitePalette;
        flow.AddChild(_planetSiteCloseButton);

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
            if (session.ContentCatalog.TryGetSiteByKind(kind, out Civitas.Core.Catalogs.SiteDefinition? siteDef))
            {
                spec = new SpecializedSiteSpec(
                    kind,
                    spec.DisplayName,
                    siteDef.BuildCost,
                    siteDef.YieldBonus,
                    siteDef.WorkedTileRadius,
                    siteDef.VisionRadius,
                    siteDef.DefenseBonus,
                    siteDef.BorderTariffBonus,
                    siteDef.IsConcealed,
                    siteDef.IsRestrictedAccess,
                    spec.UpgradeTarget,
                    siteDef.MaintenanceCredits);
            }

            bool isUnlocked = session.IsSiteUnlocked(kind);
            bool canPlaceOnTile = session.CanEstablishSpecializedSite(targetCoord, kind, checkCost: false);
            bool canAfford = session.CanEstablishSpecializedSite(targetCoord, kind, checkCost: true);
            button.Text = siteDef is not null && !string.Equals(siteDef.DisplayNameKey, $"enum.site.{kind}", StringComparison.Ordinal)
                ? Loc.GetSiteName(session.ContentCatalog, kind)
                : Loc.Get(GetSiteShortLabelKey(kind));
            button.Disabled = !canAfford;
            button.TooltipText = FormatSiteBuildTooltip(spec, isUnlocked, canPlaceOnTile, canAfford, session.ContentCatalog);
            bool brass = kind is SpecializedSiteKind.SecretResearchFacility
                or SpecializedSiteKind.LargeCity
                or SpecializedSiteKind.MilitaryZone;
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: false, brassAccent: brass, padH: 9, padV: 5, fontSize: 13);
        }
    }

    private string FormatSiteBuildTooltip(SpecializedSiteSpec spec, bool isUnlocked, bool canPlaceOnTile, bool canAfford, Civitas.Core.Catalogs.IGameContentCatalog? contentCatalog = null)
    {
        var costParts = new List<string>(7);
        if (spec.BuildCost.Food > 0) costParts.Add(Loc.Format("hud.sites.cost_food", spec.BuildCost.Food));
        if (spec.BuildCost.Materials > 0) costParts.Add(Loc.Format("hud.sites.cost_mat", spec.BuildCost.Materials));
        if (spec.BuildCost.Energy > 0) costParts.Add(Loc.Format("hud.sites.cost_eng", spec.BuildCost.Energy));
        if (spec.BuildCost.SpaceMetals > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.SpaceMetals} {Loc.GetResourceName(Civitas.Core.Economy.ResourceKind.SpaceMetals)}"));
        if (spec.BuildCost.FusionFuel > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.FusionFuel} {Loc.GetResourceName(Civitas.Core.Economy.ResourceKind.FusionFuel)}"));
        if (spec.BuildCost.Exotics > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.Exotics} {Loc.GetResourceName(Civitas.Core.Economy.ResourceKind.Exotics)}"));
        if (spec.BuildCost.Credits > 0) costParts.Add(Loc.Format("hud.sites.cost_cr", spec.BuildCost.Credits));
        string costText = string.Join(", ", costParts);

        string statusNote = !isUnlocked
            ? Loc.Get("hud.sites.status_tech_locked")
            : !canPlaceOnTile
                ? Loc.Get("hud.sites.status_unoccupied")
                : !canAfford
                    ? Loc.Get("hud.sites.status_insufficient")
                    : Loc.Get("hud.sites.status_ready");
        string extra = spec.IsConcealed
            ? Loc.Get("hud.sites.extra_classified")
            : spec.BorderTariffBonus > 0
                ? Loc.Format("hud.sites.extra_tariff", spec.BorderTariffBonus)
                : spec.GarrisonUpkeepCredits > 0
                    ? Loc.Format("hud.sites.extra_upkeep", spec.GarrisonUpkeepCredits)
                    : string.Empty;

        return Loc.Format(
            "hud.sites.tooltip_format",
            Loc.GetSiteName(contentCatalog, spec.Kind),
            costText,
            spec.DefenseBonus,
            spec.VisionRadius,
            extra,
            statusNote);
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

        var cameraRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        cameraRow.AddThemeConstantOverride("separation", 8);

        var undoRedoPanel = new PanelContainer
        {
            Name = "UndoRedoPill",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        undoRedoPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 5));

        var undoRedoControls = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        undoRedoControls.AddThemeConstantOverride("separation", 6);

        _undoButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.undo"),
            "Ctrl+Z",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 5,
            fontSize: 13,
            name: "UndoButton",
            tooltipText: Loc.Get("hud.toolbar.undo_empty_tooltip"));
        _undoButton.Pressed += () => _callbacks?.Undo();

        _redoButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.redo"),
            "Ctrl+Y",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 5,
            fontSize: 13,
            name: "RedoButton",
            tooltipText: Loc.Get("hud.toolbar.redo_empty_tooltip"));
        _redoButton.Pressed += () => _callbacks?.Redo();

        undoRedoControls.AddChild(_undoButton);
        undoRedoControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        undoRedoControls.AddChild(_redoButton);
        undoRedoPanel.AddChild(undoRedoControls);
        cameraRow.AddChild(undoRedoPanel);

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
            Loc.Get("hud.toolbar.grid_on"),
            "G",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "GridToggleButton",
            tooltipText: Loc.Get("hud.toolbar.grid_tooltip"));
        _gridToggleButton.Pressed += () => _callbacks?.ToggleGrid();

        _orbitToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.orbits_on"),
            "V",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "OrbitToggleButton",
            tooltipText: Loc.Get("hud.toolbar.orbits_tooltip"));
        _orbitToggleButton.Pressed += () => _callbacks?.ToggleOrbits();
        _orbitToggleDivider = CivitasUiTheme.CreateVerticalDivider(20.0f);

        _viewModeToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.view_3d"),
            "Tab",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "ViewModeToggleButton",
            tooltipText: Loc.Get("hud.toolbar.view_tooltip"));
        _viewModeToggleButton.Pressed += () => _callbacks?.ToggleViewMode();

        _timeCycleToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.cycle_auto"),
            "F8",
            KeycapAccent.Amber,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 13,
            name: "TimeCycleToggleButton",
            tooltipText: Loc.Get("hud.toolbar.cycle_tooltip"));
        _timeCycleToggleButton.Pressed += () => _callbacks?.CycleTimeOfDay();

        cameraControls.AddChild(_gridToggleButton);
        AttachYieldToggleButton(cameraControls);
        cameraControls.AddChild(_orbitToggleDivider);
        cameraControls.AddChild(_orbitToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_viewModeToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_timeCycleToggleButton);
        cameraPanel.AddChild(cameraControls);
        cameraRow.AddChild(cameraPanel);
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

        foreach (var (tab, keyText, slug) in LedgerTabDefinitions)
        {
            Button tabButton = HudKeycapFactory.CreateKeycapButton(
                Loc.Get($"hud.tabs.{slug}_short"),
                keyText,
                KeycapAccent.Amber,
                isActive: false,
                placement: KeycapPlacement.Leading,
                padH: 9,
                padV: 5,
                fontSize: 14,
                keycapFontSize: 11,
                name: string.Create(CultureInfo.InvariantCulture, $"DockTab_{tab}"),
                tooltipText: Loc.Get($"hud.tabs.{slug}_full"));
            LedgerTabKind capturedTab = tab;
            tabButton.Pressed += () => _callbacks?.OpenOrSwitchLedger(capturedTab);
            _dockTabButtons[tab] = tabButton;
            _dockRow.AddChild(tabButton);
        }

        dockPanel.AddChild(_dockRow);

        _endTurnButton = CivitasUiTheme.CreateChamferedEndTurnButton();
        CivitasUiTheme.UpdateChamferedEndTurnButton(_endTurnButton, Loc.Get("hud.toolbar.turn"), Loc.Get("hud.toolbar.turn_tooltip"));
        _endTurnButton.Pressed += () => _callbacks?.EndTurn();

        bottomRow.AddChild(dockPanel);
        bottomRow.AddChild(_endTurnButton);

        hub.AddChild(cameraRow);
        hub.AddChild(bottomRow);
        _bottomRightHub = hub;
        root.AddChild(hub);
    }

    internal bool IsPointOverBlockingHud(Vector2 screenPosition)
    {
        if (IsLedgerOpen)
        {
            return true;
        }

        if (_contextCardPanel is { Visible: true } && _contextCardPanel.GetGlobalRect().HasPoint(screenPosition))
        {
            return true;
        }

        if (_cityToolbarPanel is { Visible: true } && _cityToolbarPanel.GetGlobalRect().HasPoint(screenPosition))
        {
            return true;
        }

        if (_planetSiteToolbarPanel is { Visible: true } && _planetSiteToolbarPanel.GetGlobalRect().HasPoint(screenPosition))
        {
            return true;
        }

        if (_topBarFlow is not null && HasPointInVisiblePanelChildren(_topBarFlow, screenPosition))
        {
            return true;
        }

        if (_bottomRightHub is { Visible: true } hub)
        {
            foreach (Node child in hub.GetChildren())
            {
                if (child is Control row && row.Visible && HasPointInVisiblePanelChildren(row, screenPosition))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasPointInVisiblePanelChildren(Control parent, Vector2 screenPosition)
    {
        foreach (Node child in parent.GetChildren())
        {
            if (child is (PanelContainer or Button) && child is Control ctrl && ctrl.Visible && ctrl.GetGlobalRect().HasPoint(screenPosition))
                return true;
        }

        return false;
    }
}
