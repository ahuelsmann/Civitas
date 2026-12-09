using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private void UpdateContextCard(
        SelectionInspectorSnapshot snapshot,
        MapScale scale,
        PlanetTurnSession session,
        bool canUpgradeCamp,
        PlanetaryUnitState? selectedUnit)
    {
        _settlementSummaryLabel.Text = snapshot.SettlementSummary;
        _contextTitleLabel.Text = snapshot.Title;
        _contextSubtitleLabel.Text = snapshot.Subtitle;
        _contextSubtitleLabel.Visible = !string.IsNullOrWhiteSpace(snapshot.Subtitle);
        _contextCoordLabel.Text = snapshot.CoordBadge;
        _contextDetailLabel.Text = snapshot.SummaryLine;
        _controlsHintLabel.Text = snapshot.ControlsHint;

        UpdateInspectorPropertiesGrid(snapshot.Properties);
        UpdateUnitMovementAndActionPips(snapshot.UnitStats);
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

    private void UpdateInspectorPropertiesGrid(IReadOnlyList<InspectorPropertyEntry> properties)
    {
        if (_inspectorPropertiesGrid is null)
        {
            return;
        }

        int visibleCount = Math.Min(properties.Count, _propertyChips.Count);
        _inspectorPropertiesGrid.Visible = visibleCount > 0;

        for (int i = 0; i < _propertyChips.Count; i++)
        {
            InspectorPropertyChip chip = _propertyChips[i];
            if (i >= visibleCount)
            {
                chip.Panel.Visible = false;
                continue;
            }

            InspectorPropertyEntry entry = properties[i];
            chip.Panel.Visible = true;
            chip.KeyLabel.Text = entry.Label.ToUpperInvariant();
            chip.ValueLabel.Text = entry.Value;

            if (chip.RenderedTone != entry.Tone)
            {
                chip.RenderedTone = entry.Tone;
                ApplyInspectorChipTone(chip, entry.Tone);
            }
        }
    }

    private static void ApplyInspectorChipTone(InspectorPropertyChip chip, InspectorPropertyTone tone)
    {
        (Color valueColor, Color borderColor) = tone switch
        {
            InspectorPropertyTone.AccentCyan => (CivitasUiTheme.CyanAccent, CivitasUiTheme.CyanBorder with { A = 0.44f }),
            InspectorPropertyTone.AccentBrass => (CivitasUiTheme.BrassAccent, CivitasUiTheme.BrassBorder with { A = 0.50f }),
            InspectorPropertyTone.Positive => (CivitasUiTheme.FoodAccent, CivitasUiTheme.FoodAccent with { A = 0.36f }),
            InspectorPropertyTone.Warning => (new Color(0.98f, 0.56f, 0.32f, 1.0f), new Color(0.96f, 0.44f, 0.26f, 0.48f)),
            InspectorPropertyTone.Muted => (CivitasUiTheme.TextMuted, CivitasUiTheme.HairlineDivider),
            _ => (CivitasUiTheme.TextPrimary, CivitasUiTheme.CyanBorder with { A = 0.22f }),
        };

        chip.ValueLabel.AddThemeColorOverride("font_color", valueColor);
        chip.Panel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateButtonBox(
                new Color(0.043f, 0.071f, 0.114f, 0.88f),
                borderColor,
                padH: 7,
                padV: 3,
                cornerRadius: 4));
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
        _contextCardPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 14, marginV: 11));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 6);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 8);

        var titleCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        titleCol.AddThemeConstantOverride("separation", 1);

        _contextTitleLabel = new Label
        {
            Text = "Settler Wagon",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextTitleLabel.AddThemeFontSizeOverride("font_size", 15);
        _contextTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _contextSubtitleLabel = new Label
        {
            Text = "Earth · Planetary Hex",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextSubtitleLabel.AddThemeFontSizeOverride("font_size", 12);
        _contextSubtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

        titleCol.AddChild(_contextTitleLabel);
        titleCol.AddChild(_contextSubtitleLabel);

        var coordBadge = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
        };
        coordBadge.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.BrassActiveFill, CivitasUiTheme.BrassBorder, padH: 7, padV: 2, cornerRadius: 4));

        _contextCoordLabel = new Label
        {
            Text = "(0, 0)",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextCoordLabel.AddThemeFontSizeOverride("font_size", 13);
        _contextCoordLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        coordBadge.AddChild(_contextCoordLabel);

        headerRow.AddChild(titleCol);
        headerRow.AddChild(coordBadge);

        _contextDetailLabel = new Label
        {
            Text = "Grassland · Passable",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextDetailLabel.AddThemeFontSizeOverride("font_size", 13);
        _contextDetailLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        _inspectorPropertiesGrid = new GridContainer
        {
            Name = "InspectorPropertiesGrid",
            Columns = 2,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _inspectorPropertiesGrid.AddThemeConstantOverride("h_separation", 6);
        _inspectorPropertiesGrid.AddThemeConstantOverride("v_separation", 4);

        for (int i = 0; i < MaxInspectorPropertyChips; i++)
        {
            var chipPanel = new PanelContainer
            {
                Visible = false,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            var chipBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            chipBox.AddThemeConstantOverride("separation", 1);

            var keyLabel = new Label
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            keyLabel.AddThemeFontSizeOverride("font_size", 10);
            keyLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);

            var valueLabel = new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            valueLabel.AddThemeFontSizeOverride("font_size", 12);
            valueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

            chipBox.AddChild(keyLabel);
            chipBox.AddChild(valueLabel);
            chipPanel.AddChild(chipBox);
            _inspectorPropertiesGrid.AddChild(chipPanel);

            var chip = new InspectorPropertyChip(chipPanel, keyLabel, valueLabel);
            ApplyInspectorChipTone(chip, InspectorPropertyTone.Neutral);
            _propertyChips.Add(chip);
        }

        var mpRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        mpRow.AddThemeConstantOverride("separation", 6);

        _unitStatsGroup = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _unitStatsGroup.AddThemeConstantOverride("separation", 6);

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
        _mpValueLabel.AddThemeFontSizeOverride("font_size", 12);
        _mpValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        mpPill.AddChild(_mpValueLabel);

        _apPillPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        _apPillPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.BrassActiveFill, CivitasUiTheme.BrassBorder, padH: 8, padV: 2, cornerRadius: 4));

        _apValueLabel = new Label
        {
            Text = "AP: 1/1",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _apValueLabel.AddThemeFontSizeOverride("font_size", 12);
        _apValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _apPillPanel.AddChild(_apValueLabel);

        _mpPipsContainer = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _mpPipsContainer.AddThemeConstantOverride("separation", 3);

        _unitHealthLabel = new Label
        {
            Text = "HP 100",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _unitHealthLabel.AddThemeFontSizeOverride("font_size", 12);
        _unitHealthLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _unitStatsGroup.AddChild(mpPill);
        _unitStatsGroup.AddChild(_apPillPanel);
        _unitStatsGroup.AddChild(_mpPipsContainer);
        _unitStatsGroup.AddChild(_unitHealthLabel);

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
        _settlementSummaryLabel.AddThemeFontSizeOverride("font_size", 13);
        _settlementSummaryLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        mpRow.AddChild(_unitStatsGroup);
        mpRow.AddChild(mpSpacer);
        mpRow.AddChild(_settlementSummaryLabel);

        _unitStatsLineLabel = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitStatsLineLabel.AddThemeFontSizeOverride("font_size", 12);
        _unitStatsLineLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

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
        _controlsHintLabel.AddThemeFontSizeOverride("font_size", 11);
        _controlsHintLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);

        vbox.AddChild(headerRow);
        vbox.AddChild(_contextDetailLabel);
        vbox.AddChild(_inspectorPropertiesGrid);
        vbox.AddChild(mpRow);
        vbox.AddChild(_unitStatsLineLabel);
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
