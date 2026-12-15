using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private const float MaxRecruitScrollHeight = 96.0f;
    private const float FallbackRecruitRowHeight = 28.0f;
    private ScrollContainer _recruitUnitScroll = null!;
    private PanelContainer _mpPillPanel = null!;

    private void UpdateContextCard(
        SelectionInspectorSnapshot snapshot,
        MapScale scale,
        PlanetTurnSession session,
        bool canUpgradeCamp,
        PlanetaryUnitState? selectedUnit,
        ShowcaseFigureKind? selectedShowcaseFigure = null,
        string? activePlanetName = null,
        HexCoord? selectedCoord = null)
    {
        _settlementSummaryLabel.Text = snapshot.SettlementSummary;
        _contextTitleLabel.Text = snapshot.Title;
        _contextSubtitleLabel.Text = snapshot.Subtitle;
        _contextSubtitleLabel.Visible = !string.IsNullOrWhiteSpace(snapshot.Subtitle);
        _contextCoordLabel.Text = snapshot.CoordBadge;
        string detailText = !string.IsNullOrWhiteSpace(snapshot.StatusNotice) &&
                            !snapshot.SummaryLine.Contains(snapshot.StatusNotice, StringComparison.Ordinal)
            ? (string.IsNullOrWhiteSpace(snapshot.SummaryLine)
                ? snapshot.StatusNotice
                : string.Create(CultureInfo.InvariantCulture, $"{snapshot.StatusNotice}\n{snapshot.SummaryLine}"))
            : snapshot.SummaryLine;

        if (scale == MapScale.Planet &&
            selectedShowcaseFigure is { } showcaseKind &&
            snapshot.UnitStats is null &&
            !snapshot.IsUnexplored &&
            FigureToolboxCatalog.TryGetByShowcaseKind(showcaseKind, out FigureToolboxEntry? showcaseEntry))
        {
            string planetLabel = string.IsNullOrWhiteSpace(activePlanetName)
                ? Loc.GetCelestialBodyName("Earth")
                : Loc.GetCelestialBodyName(activePlanetName);
            _contextTitleLabel.Text = Loc.Get(showcaseEntry.LocalizationNameKey);
            _contextSubtitleLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"{planetLabel} · {Loc.Get("toolbox.showcase_badge")}");
            _contextSubtitleLabel.Visible = true;
            string showcaseText = string.IsNullOrWhiteSpace(snapshot.SummaryLine)
                ? Loc.Get(showcaseEntry.LocalizationRoleKey)
                : string.Create(CultureInfo.InvariantCulture, $"{Loc.Get(showcaseEntry.LocalizationRoleKey)} · {snapshot.SummaryLine}");
            detailText = !string.IsNullOrWhiteSpace(snapshot.StatusNotice) &&
                         !showcaseText.Contains(snapshot.StatusNotice, StringComparison.Ordinal)
                ? string.Create(CultureInfo.InvariantCulture, $"{snapshot.StatusNotice}\n{showcaseText}")
                : showcaseText;
        }

        if (_showControlsInCard && !string.IsNullOrWhiteSpace(snapshot.ControlsHint))
        {
            detailText = string.IsNullOrWhiteSpace(detailText)
                ? snapshot.ControlsHint
                : string.Create(CultureInfo.InvariantCulture, $"{detailText}\n{snapshot.ControlsHint}");
        }

        _contextDetailLabel.Text = detailText;
        _contextDetailLabel.Visible = !string.IsNullOrWhiteSpace(detailText);

        string headerTooltip = snapshot.HeaderTooltip ?? string.Empty;
        _contextHeaderRow.TooltipText = headerTooltip;
        _contextTitleCol.TooltipText = headerTooltip;
        _contextTitleLabel.TooltipText = headerTooltip;
        _contextSubtitleLabel.TooltipText = headerTooltip;
        _contextCoordBadge.TooltipText = headerTooltip;
        _contextDetailLabel.TooltipText = headerTooltip;
        _contextHelpButton.TooltipText = Loc.Format("hud.context.help_tooltip", snapshot.ControlsHint);
        if (_renderedShowControlsInCard != _showControlsInCard)
        {
            _renderedShowControlsInCard = _showControlsInCard;
            CivitasUiTheme.ApplyPillButtonTheme(_contextHelpButton, isActive: _showControlsInCard, brassAccent: false, padH: 6, padV: 1, fontSize: 12, preserveFocus: true);
        }

        UpdateInspectorPropertiesGrid(snapshot.Properties);
        UpdateUnitMovementAndActionPips(snapshot.UnitStats);
        UpdatePlanetUnitActionAndRecruitControls(scale, session, selectedUnit, selectedCoord, snapshot.CanRecruitUnits);

        bool isPlanet = scale == MapScale.Planet;
        _actionsRow.Visible = isPlanet;
        bool canSettle = isPlanet &&
            ((selectedUnit is { Kind: UnitKind.Settler, IsAlive: true } && selectedUnit.ActionPoints > 0) ||
             session.Settler.IsAlive);
        bool canUpgrade = isPlanet && canUpgradeCamp;
        HudKeycapFactory.SetButtonDisabled(_buildSiteToggleButton, !isPlanet);
        CivitasUiTheme.ApplyPillButtonTheme(
            _buildSiteToggleButton,
            isActive: isPlanet && _isSitePaletteOpen,
            brassAccent: true,
            padH: 8,
            padV: 3,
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
            chip.Panel.TooltipText = entry.Tooltip ?? string.Empty;
            chip.Panel.MouseDefaultCursorShape = !string.IsNullOrWhiteSpace(entry.Tooltip)
                ? Control.CursorShape.Help
                : Control.CursorShape.Arrow;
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
            InspectorPropertyTone.Warning => (CivitasUiTheme.WarningAccent, CivitasUiTheme.WarningAccent with { A = 0.48f }),
            InspectorPropertyTone.Muted => (CivitasUiTheme.TextMuted, CivitasUiTheme.HairlineDivider),
            _ => (CivitasUiTheme.TextPrimary, CivitasUiTheme.CyanBorder with { A = 0.24f }),
        };

        chip.KeyLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
        chip.ValueLabel.AddThemeColorOverride("font_color", valueColor);
        chip.Panel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateButtonBox(
                CivitasUiTheme.InsetCardBg,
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
            OffsetLeft = 10.0f,
            OffsetRight = 360.0f,
            OffsetBottom = -10.0f,
            GrowVertical = Control.GrowDirection.Begin,
            CustomMinimumSize = new Vector2(350.0f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _contextCardPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 11, marginV: 8));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 5);

        _contextHeaderRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
        _contextHeaderRow.AddThemeConstantOverride("separation", 6);

        _contextTitleCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        _contextTitleCol.AddThemeConstantOverride("separation", 1);

        _contextTitleLabel = new Label
        {
            Text = "Settler Wagon",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        _contextTitleLabel.AddThemeFontSizeOverride("font_size", 16);
        _contextTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _contextSubtitleLabel = new Label
        {
            Text = "Earth · Planetary Hex",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        _contextSubtitleLabel.AddThemeFontSizeOverride("font_size", 12);
        _contextSubtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

        _contextTitleCol.AddChild(_contextTitleLabel);
        _contextTitleCol.AddChild(_contextSubtitleLabel);

        _contextCoordBadge = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Pass,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
        };
        _contextCoordBadge.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.BrassActiveFill, CivitasUiTheme.BrassBorder, padH: 6, padV: 2, cornerRadius: 4));

        _contextCoordLabel = new Label
        {
            Text = "(0, 0)",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextCoordLabel.AddThemeFontSizeOverride("font_size", 12);
        _contextCoordLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _contextCoordBadge.AddChild(_contextCoordLabel);

        _contextHelpButton = new Button
        {
            Name = "ContextHelpButton",
            Text = "?",
            MouseDefaultCursorShape = Control.CursorShape.Help,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(22.0f, 0.0f),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_contextHelpButton, isActive: false, brassAccent: false, padH: 6, padV: 1, fontSize: 12, preserveFocus: true);
        _contextHelpButton.FocusMode = Control.FocusModeEnum.All;
        _contextHelpButton.AddThemeStyleboxOverride("focus", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.ObsidianButtonHover, CivitasUiTheme.CyanBorderActive, padH: 6, padV: 1, cornerRadius: 4, borderWidth: 2));
        _contextHelpButton.Pressed += ToggleInspectorHelp;

        _contextHeaderRow.AddChild(_contextTitleCol);
        _contextHeaderRow.AddChild(_contextCoordBadge);
        _contextHeaderRow.AddChild(_contextHelpButton);

        _contextDetailLabel = new Label
        {
            Text = string.Empty,
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        _contextDetailLabel.AddThemeFontSizeOverride("font_size", 12);
        _contextDetailLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        _inspectorPropertiesGrid = new GridContainer
        {
            Name = "InspectorPropertiesGrid",
            Columns = 2,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _inspectorPropertiesGrid.AddThemeConstantOverride("h_separation", 5);
        _inspectorPropertiesGrid.AddThemeConstantOverride("v_separation", 4);

        for (int i = 0; i < MaxInspectorPropertyChips; i++)
        {
            var chipPanel = new PanelContainer
            {
                Visible = false,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Pass,
            };
            var chipBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            chipBox.AddThemeConstantOverride("separation", 0);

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
        mpRow.AddThemeConstantOverride("separation", 5);

        _unitStatsGroup = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _unitStatsGroup.AddThemeConstantOverride("separation", 5);

        _mpPillPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        _mpPillPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.CyanActiveFill, CivitasUiTheme.CyanBorder, padH: 7, padV: 2, cornerRadius: 4));

        _mpValueLabel = new Label
        {
            Text = "MP: 24/24",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _mpValueLabel.AddThemeFontSizeOverride("font_size", 12);
        _mpValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        _mpPillPanel.AddChild(_mpValueLabel);

        _apPillPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        _apPillPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.BrassActiveFill, CivitasUiTheme.BrassBorder, padH: 7, padV: 2, cornerRadius: 4));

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
        _mpPipsContainer.AddThemeConstantOverride("separation", 2);

        _unitHealthLabel = new Label
        {
            Text = "HP 100",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _unitHealthLabel.AddThemeFontSizeOverride("font_size", 12);
        _unitHealthLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _unitStatsGroup.AddChild(_mpPillPanel);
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
        _settlementSummaryLabel.AddThemeFontSizeOverride("font_size", 12);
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
        _unitActionRow.AddThemeConstantOverride("separation", 5);

        _primaryUnitActionButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.action"),
            "E",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "PrimaryUnitActionButton",
            tooltipText: Loc.Get("hud.context.action_tooltip"));
        _primaryUnitActionButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_primaryUnitActionButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        _primaryUnitActionButton.Pressed += () => _callbacks?.ExecuteUnitAction(_activePrimaryUnitAction);

        _fortifyUnitButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.fortify"),
            "F",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "FortifyUnitButton",
            tooltipText: Loc.Get("hud.context.fortify_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_fortifyUnitButton, isActive: false, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
        _fortifyUnitButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.Fortify);

        _unitActionRow.AddChild(_primaryUnitActionButton);
        _unitActionRow.AddChild(_fortifyUnitButton);

        _engineerActionRow = new HFlowContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _engineerActionRow.AddThemeConstantOverride("h_separation", 5);
        _engineerActionRow.AddThemeConstantOverride("v_separation", 4);

        _improveTileButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.improve"),
            "I",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "ImproveTileButton",
            tooltipText: Loc.Get("hud.context.improve_tooltip"));
        _improveTileButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_improveTileButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        _improveTileButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.BuildImprovement);

        _terraformTileButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.terraform"),
            "M",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "TerraformTileButton",
            tooltipText: Loc.Get("hud.context.terraform_tooltip"));
        _terraformTileButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_terraformTileButton, isActive: false, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
        _terraformTileButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.Terraform);

        _engineerActionRow.AddChild(_improveTileButton);
        _engineerActionRow.AddChild(_terraformTileButton);

        _recruitUnitScroll = new ScrollContainer
        {
            Name = "RecruitUnitScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
            MouseForcePassScrollEvents = false,
        };

        _recruitUnitRow = new HFlowContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _recruitUnitRow.AddThemeConstantOverride("h_separation", 4);
        _recruitUnitRow.AddThemeConstantOverride("v_separation", 4);
        _recruitUnitRow.MinimumSizeChanged += UpdateRecruitScrollHeight;

        AddRecruitUnitButton(_recruitUnitRow, UnitKind.Warrior);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.SecretAgent);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.SecretPolice);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.BorderGuard);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.RoadBuilder);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.Settler);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.Scout);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.ExplorerShip);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.Envoy);
        AddRecruitUnitButton(_recruitUnitRow, UnitKind.ReconAirship);
        _recruitUnitScroll.AddChild(_recruitUnitRow);

        _actionsRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _actionsRow.AddThemeConstantOverride("separation", 5);

        _settleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.settle"),
            "B",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "SettleButton",
            tooltipText: Loc.Get("hud.context.settle_tooltip"));
        _settleButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_settleButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        _settleButton.Pressed += () => _callbacks?.Settle();

        _upgradeButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.upgrade"),
            "U",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "UpgradeButton",
            tooltipText: Loc.Get("hud.context.upgrade_tooltip"));
        _upgradeButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_upgradeButton, isActive: false, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
        _upgradeButton.Pressed += () => _callbacks?.UpgradeCamp();

        _buildSiteToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.sites"),
            "Z",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "BuildSiteToggleButton",
            tooltipText: Loc.Get("hud.context.sites_tooltip"));
        _buildSiteToggleButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_buildSiteToggleButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        _buildSiteToggleButton.Pressed += ToggleSitePalette;

        _actionsRow.AddChild(_settleButton);
        _actionsRow.AddChild(_upgradeButton);
        _actionsRow.AddChild(_buildSiteToggleButton);

        vbox.AddChild(_contextHeaderRow);
        vbox.AddChild(_contextDetailLabel);
        vbox.AddChild(_inspectorPropertiesGrid);
        vbox.AddChild(mpRow);
        vbox.AddChild(_unitStatsLineLabel);
        vbox.AddChild(_unitActionRow);
        vbox.AddChild(_engineerActionRow);
        vbox.AddChild(_recruitUnitScroll);
        vbox.AddChild(_actionsRow);
        _contextCardPanel.AddChild(vbox);

        root.AddChild(_contextCardPanel);
    }

    private void AddRecruitUnitButton(HFlowContainer parent, UnitKind kind)
    {
        var button = new Button
        {
            Name = string.Create(CultureInfo.InvariantCulture, $"Recruit_{kind}"),
            Text = Loc.Get($"hud.context.recruit.{kind}"),
            TooltipText = FormatRecruitButtonTooltip(kind),
        };
        CivitasUiTheme.ApplyPillButtonTheme(button, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        button.MouseForcePassScrollEvents = true;
        UnitKind captured = kind;
        button.Pressed += () => _callbacks?.RecruitUnit(captured);
        _recruitButtons[kind] = button;
        parent.AddChild(button);
    }

    private string FormatRecruitButtonTooltip(UnitKind kind, ResourceYield? overrideCost = null, string? overrideDisplayName = null)
    {
        ResourceYield cost = overrideCost ?? kind.GetRecruitmentCost();
        var costParts = new List<string>(4);
        if (cost.Food > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Food}F"));
        if (cost.Materials > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Materials}M"));
        if (cost.Energy > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Energy}E"));
        if (cost.Credits > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Credits}C"));
        if (cost.SpaceMetals > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.SpaceMetals}SM"));
        if (cost.FusionFuel > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.FusionFuel}FF"));
        if (cost.Exotics > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Exotics}EX"));
        string unitName = string.IsNullOrWhiteSpace(overrideDisplayName) ? Loc.GetUnitName(kind) : overrideDisplayName;
        return Loc.Format("hud.context.recruit_tooltip", unitName, string.Join(", ", costParts));
    }
}
