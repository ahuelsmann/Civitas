using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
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
            LedgerTabKind capturedTab = tab;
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
}
