using System.Globalization;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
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
        bool isFogEnabled,
        TerrainVariant contextVariant,
        PlanetBodyKind activeBodyKind,
        string activePlanetName,
        string activeStarSystemName)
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
            UpdateCityContextText(session, activeCityMap, activeCityTool, citySelectedCoord, cityStatusMessage, activePlanetName);
        }
        else if (scale != MapScale.Planet)
        {
            bool isHomeSystem = string.Equals(activeStarSystemName, "Sol", StringComparison.Ordinal);
            _contextTitleLabel.Text = scale == MapScale.StarSystem
                ? string.Create(CultureInfo.InvariantCulture, $"{activeStarSystemName} Star System")
                : "Galactic Sector";
            _contextCoordLabel.Text = scale == MapScale.StarSystem ? "Orbital View" : "Sector View";
            _contextDetailLabel.Text = scale == MapScale.StarSystem
                ? (isHomeSystem
                    ? string.Create(CultureInfo.InvariantCulture, $"Sol, Earth, Luna & Mars surveyed. Double-click or zoom onto a planet, or switch to {activePlanetName} [1].")
                    : string.Create(CultureInfo.InvariantCulture, $"{activeStarSystemName} surveyed. Double-click or zoom onto any revealed planet."))
                : string.Create(CultureInfo.InvariantCulture, $"Home beacon active. Double-click or zoom into a Star System, or switch to {activePlanetName} [1] / System [2].");
            _controlsHintLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"1 {activePlanetName} · 2 Star System · 3 Galaxy · Tab 2D/3D · G Grid · O Fog · Enter End Turn");
        }
        else
        {
            UpdatePlanetContextText(session, borderGrid, selectedCoord, isSettlerSelected, selectedPlanetUnitId, selectedUnit, unitStatusMessage, isFogEnabled, contextVariant, activeBodyKind);
            _controlsHintLabel.Text = selectedUnit is { Kind: UnitKind.RoadBuilder, IsAlive: true }
                ? "LMB Select · RMB Drag Move · E Road · I Improve · M Terraform · Enter Turn"
                : "LMB Select · RMB Drag Move · E Action · F Fortify · B Settle · Z Site · Enter Turn";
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
        string? cityStatusMessage,
        string activePlanetName)
    {
        if (cityMap is null)
        {
            _contextTitleLabel.Text = "City Map";
            _contextCoordLabel.Text = "--";
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"No active settlement selected. Return to {activePlanetName} [1] and press [B] to settle.");
            _controlsHintLabel.Text = string.Create(CultureInfo.InvariantCulture, $"1 Back to {activePlanetName} · B Settle");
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
            Text = "LMB Select Unit · Hold RMB Drag Move Arrow · B Settle · U Upgrade · Enter End Turn",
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
}
