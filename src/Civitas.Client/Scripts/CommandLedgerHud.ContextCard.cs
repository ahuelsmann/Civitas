using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private PanelContainer _mpPillPanel = null!;

    private void UpdateContextCard(
        SelectionInspectorSnapshot snapshot,
        MapScale scale,
        PlanetTurnSession session,
        PlanetMap activePlanetMap,
        PlanetBodyKind activeBodyKind,
        bool canUpgradeCamp,
        PlanetaryUnitState? selectedUnit,
        ShowcaseFigureKind? selectedShowcaseFigure = null,
        string? activePlanetName = null,
        HexCoord? selectedCoord = null)
    {
        _settlementSummaryLabel.Text = snapshot.SettlementSummary;
        string planetLabel = string.IsNullOrWhiteSpace(activePlanetName)
            ? Loc.GetCelestialBodyName("Earth")
            : Loc.GetCelestialBodyName(activePlanetName);

        bool hasPlanetTileHeader = false;
        string fieldTitle = snapshot.Title;
        string fieldSubtitle = snapshot.Subtitle;
        string detailText = string.Empty;

        if (scale == MapScale.Planet &&
            selectedShowcaseFigure is null &&
            !snapshot.IsUnexplored &&
            TryResolvePlanetDisplayCoord(session, selectedCoord, selectedUnit, out HexCoord canonicalCoord))
        {
            hasPlanetTileHeader = true;
            (int col, int row) = canonicalCoord.ToOffset();
            TerrainKind terrain = session.GetTerrain(col, row);
            TerrainVariant rawVariant = Equals(activePlanetMap.Dimensions, session.Dimensions)
                ? activePlanetMap.GetTerrainVariant(col, row)
                : TerrainVariant.Standard;
            TerrainVariant effectiveVariant = TerrainVariantCatalog.ResolveEffectiveVariant(activeBodyKind, terrain, rawVariant);
            string biomeName = Loc.GetBiomeName(session.ContentCatalog, terrain, session.PlanetArchetypeId);
            string variantName = Loc.GetTerrainVariantName(terrain, effectiveVariant, activeBodyKind, session.PlanetArchetypeId);

            fieldTitle = string.Create(CultureInfo.InvariantCulture, $"{biomeName} · {variantName}");
            fieldSubtitle = snapshot.UnitStats is null && !string.IsNullOrWhiteSpace(snapshot.Subtitle)
                ? snapshot.Subtitle
                : planetLabel;

            if (snapshot.UnitStats is null)
            {
                string expandedSummary = YieldDisplayFormatter.ExpandCompactYieldTokens(snapshot.SummaryLine, Loc);
                detailText = !string.IsNullOrWhiteSpace(snapshot.StatusNotice) &&
                             !expandedSummary.Contains(snapshot.StatusNotice, StringComparison.Ordinal)
                    ? (string.IsNullOrWhiteSpace(expandedSummary)
                        ? snapshot.StatusNotice
                        : string.Create(CultureInfo.InvariantCulture, $"{snapshot.StatusNotice}\n{expandedSummary}"))
                    : expandedSummary;
            }
            else if (!string.IsNullOrWhiteSpace(snapshot.StatusNotice))
            {
                detailText = snapshot.StatusNotice;
            }
        }
        else
        {
            string expandedSummary = YieldDisplayFormatter.ExpandCompactYieldTokens(snapshot.SummaryLine, Loc);
            detailText = !string.IsNullOrWhiteSpace(snapshot.StatusNotice) &&
                         !expandedSummary.Contains(snapshot.StatusNotice, StringComparison.Ordinal)
                ? (string.IsNullOrWhiteSpace(expandedSummary)
                    ? snapshot.StatusNotice
                    : string.Create(CultureInfo.InvariantCulture, $"{snapshot.StatusNotice}\n{expandedSummary}"))
                : expandedSummary;
        }

        if (scale == MapScale.Planet &&
            selectedShowcaseFigure is { } showcaseKind &&
            snapshot.UnitStats is null &&
            !snapshot.IsUnexplored &&
            FigureToolboxCatalog.TryGetByShowcaseKind(showcaseKind, out FigureToolboxEntry? showcaseEntry))
        {
            fieldTitle = Loc.Get(showcaseEntry.LocalizationNameKey);
            fieldSubtitle = string.Create(
                CultureInfo.InvariantCulture,
                $"{planetLabel} · {Loc.Get("toolbox.showcase_badge")}");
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

        _contextTitleLabel.Text = fieldTitle;
        _contextSubtitleLabel.Text = fieldSubtitle;
        _contextSubtitleLabel.Visible = !string.IsNullOrWhiteSpace(fieldSubtitle);
        _contextCoordLabel.Text = snapshot.CoordBadge;
        _contextDetailLabel.Text = detailText;
        _contextDetailLabel.Visible = !string.IsNullOrWhiteSpace(detailText);

        string headerTooltip = string.IsNullOrWhiteSpace(snapshot.HeaderTooltip)
            ? string.Empty
            : YieldDisplayFormatter.ExpandCompactYieldTokens(snapshot.HeaderTooltip, Loc);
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

        bool separateUnitSection = snapshot.UnitStats is not null && (hasPlanetTileHeader || scale == MapScale.Planet);
        UpdateInspectorPropertiesGrid(snapshot.Properties, skipUnitProperty: separateUnitSection);
        UpdateUnitMovementAndActionPips(snapshot.UnitStats);
        UpdateUnitActionFrame(scale, session, selectedUnit, canUpgradeCamp);
        UpdateBottomLeftScrollSizing();
    }

    private static bool TryResolvePlanetDisplayCoord(
        PlanetTurnSession session,
        HexCoord? selectedCoord,
        PlanetaryUnitState? selectedUnit,
        out HexCoord canonicalCoord)
    {
        HexCoord? candidate = selectedCoord ?? selectedUnit?.Position ?? (session.Settler.IsAlive ? session.Settler.Position : null);
        if (!candidate.HasValue)
        {
            canonicalCoord = default;
            return false;
        }

        (int rawCol, int row) = candidate.Value.ToOffset();
        if (!session.Dimensions.IsRowInBounds(row))
        {
            canonicalCoord = default;
            return false;
        }

        int col = session.Dimensions.WrapsEastWest
            ? session.Dimensions.WrapOffsetColumn(rawCol)
            : rawCol;
        if (!session.Dimensions.IsOffsetInBounds(col, row))
        {
            canonicalCoord = default;
            return false;
        }

        canonicalCoord = HexCoord.FromOffset(col, row);
        return true;
    }

    private void UpdateInspectorPropertiesGrid(IReadOnlyList<InspectorPropertyEntry> properties, bool skipUnitProperty)
    {
        if (_inspectorPropertiesGrid is null)
        {
            return;
        }

        string unitPropLabel = Loc.Get("inspector.prop.Unit");
        int chipIdx = 0;
        for (int i = 0; i < properties.Count && chipIdx < _propertyChips.Count; i++)
        {
            InspectorPropertyEntry entry = properties[i];
            if (skipUnitProperty &&
                (string.Equals(entry.Label, unitPropLabel, StringComparison.Ordinal) ||
                 string.Equals(entry.Label, "Unit", StringComparison.Ordinal)))
            {
                continue;
            }

            InspectorPropertyChip chip = _propertyChips[chipIdx++];
            chip.Panel.Visible = true;
            bool shouldExpandYields = ShouldExpandPropertyYieldTokens(entry.Label);
            string expandedTooltip = string.IsNullOrWhiteSpace(entry.Tooltip)
                ? string.Empty
                : (shouldExpandYields ? YieldDisplayFormatter.ExpandCompactYieldTokens(entry.Tooltip, Loc) : entry.Tooltip);
            chip.Panel.TooltipText = expandedTooltip;
            chip.Panel.MouseDefaultCursorShape = !string.IsNullOrWhiteSpace(expandedTooltip)
                ? Control.CursorShape.Help
                : Control.CursorShape.Arrow;
            chip.KeyLabel.Text = entry.Label.ToUpperInvariant();
            chip.ValueLabel.Text = shouldExpandYields
                ? YieldDisplayFormatter.ExpandCompactYieldTokens(entry.Value, Loc)
                : entry.Value;

            if (chip.RenderedTone != entry.Tone)
            {
                chip.RenderedTone = entry.Tone;
                ApplyInspectorChipTone(chip, entry.Tone);
            }
        }

        _inspectorPropertiesGrid.Visible = chipIdx > 0;
        for (int i = chipIdx; i < _propertyChips.Count; i++)
        {
            _propertyChips[i].Panel.Visible = false;
        }
    }

    private bool ShouldExpandPropertyYieldTokens(string label) =>
        string.Equals(label, Loc.Get("inspector.prop.Yield"), StringComparison.Ordinal) ||
        string.Equals(label, Loc.Get("inspector.prop.Deposit"), StringComparison.Ordinal) ||
        string.Equals(label, Loc.Get("inspector.prop.Improve"), StringComparison.Ordinal) ||
        string.Equals(label, Loc.Get("inspector.prop.SiteStats"), StringComparison.Ordinal) ||
        string.Equals(label, Loc.Get("inspector.prop.CityYield"), StringComparison.Ordinal) ||
        string.Equals(label, Loc.Get("inspector.prop.CityTotal"), StringComparison.Ordinal) ||
        string.Equals(label, Loc.Get("inspector.prop.ParcelYield"), StringComparison.Ordinal) ||
        string.Equals(label, Loc.Get("inspector.prop.Bonus"), StringComparison.Ordinal) ||
        string.Equals(label, Loc.Get("inspector.prop.Cost"), StringComparison.Ordinal) ||
        label is "Yield" or "Deposit" or "Improve" or "SiteStats" or "CityYield" or "CityTotal" or "ParcelYield" or "Bonus" or "Cost";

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
        _bottomLeftDock = new BoxContainer
        {
            Name = "BottomLeftContextDock",
            Vertical = false,
            AnchorLeft = 0.0f,
            AnchorRight = 0.0f,
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = 10.0f,
            OffsetBottom = -10.0f,
            GrowVertical = Control.GrowDirection.Begin,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _bottomLeftDock.AddThemeConstantOverride("separation", 8);

        _contextCardPanel = new PanelContainer
        {
            Name = "BottomLeftContextCard",
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
            CustomMinimumSize = new Vector2(350.0f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _contextCardPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 11, marginV: 8));

        _contextCardScroll = new ScrollContainer
        {
            Name = "BottomLeftContextCardScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };

        _contextCardVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextCardVBox.AddThemeConstantOverride("separation", 5);
        _contextCardVBox.MinimumSizeChanged += () => UpdateBottomLeftScrollSizing();
        _contextCardVBox.Resized += () => UpdateBottomLeftScrollSizing();

        _contextHeaderRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
        _contextHeaderRow.AddThemeConstantOverride("separation", 6);

        _contextTitleCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        _contextTitleCol.AddThemeConstantOverride("separation", 2);

        _contextTitleLabel = new Label
        {
            Text = "Grasland",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        _contextTitleLabel.AddThemeFontSizeOverride("font_size", 15);
        _contextTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        var fieldSubRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        fieldSubRow.AddThemeConstantOverride("separation", 8);

        _contextSubtitleLabel = new Label
        {
            Text = "Erde",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        _contextSubtitleLabel.AddThemeFontSizeOverride("font_size", 12);
        _contextSubtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

        _settlementSummaryLabel = new Label
        {
            Text = "Lager 0 · Städte 0",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _settlementSummaryLabel.AddThemeFontSizeOverride("font_size", 11);
        _settlementSummaryLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        fieldSubRow.AddChild(_contextSubtitleLabel);
        fieldSubRow.AddChild(_settlementSummaryLabel);

        _contextTitleCol.AddChild(_contextTitleLabel);
        _contextTitleCol.AddChild(fieldSubRow);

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

        _unitSectionDivider = new ColorRect
        {
            Name = "UnitSectionDivider",
            Color = CivitasUiTheme.HairlineDivider,
            CustomMinimumSize = new Vector2(0.0f, 1.0f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        _unitSectionTitleLabel = new Label
        {
            Name = "UnitSectionTitle",
            Text = "Siedler",
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitSectionTitleLabel.AddThemeFontSizeOverride("font_size", 15);
        _unitSectionTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _unitStatsLineLabel = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitStatsLineLabel.AddThemeFontSizeOverride("font_size", 12);
        _unitStatsLineLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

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
            Text = "BP: 24/24",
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
            Text = "LP 100",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _unitHealthLabel.AddThemeFontSizeOverride("font_size", 12);
        _unitHealthLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _unitStatsGroup.AddChild(_mpPillPanel);
        _unitStatsGroup.AddChild(_apPillPanel);
        _unitStatsGroup.AddChild(_mpPipsContainer);
        _unitStatsGroup.AddChild(_unitHealthLabel);

        _contextCardVBox.AddChild(_contextHeaderRow);
        _contextCardVBox.AddChild(_contextDetailLabel);
        _contextCardVBox.AddChild(_inspectorPropertiesGrid);
        _contextCardVBox.AddChild(_unitSectionDivider);
        _contextCardVBox.AddChild(_unitSectionTitleLabel);
        _contextCardVBox.AddChild(_unitStatsLineLabel);
        _contextCardVBox.AddChild(_unitStatsGroup);
        _contextCardScroll.AddChild(_contextCardVBox);
        _contextCardPanel.AddChild(_contextCardScroll);

        _bottomLeftDock.AddChild(_contextCardPanel);
        BuildUnitActionFramePanel(_bottomLeftDock);
        root.AddChild(_bottomLeftDock);
    }
}
