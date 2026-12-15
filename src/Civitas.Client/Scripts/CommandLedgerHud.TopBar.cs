using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Economy;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private PanelContainer _resourcePanel = null!;
    private PanelContainer _scalePanel = null!;
    private readonly List<Control> _topBarDividers = [];
    private readonly List<Control> _topBarIcons = [];
    private readonly List<ColorRect> _zoomThresholdTicks = [];
    private StyleBoxFlat _zoomSegmentStyle = null!;

    internal float GetTopBarBottomEdge()
    {
        if (_topBarFlow is null || !_topBarFlow.Visible)
        {
            return 0.0f;
        }

        float maxBottom = 0.0f;
        foreach (Node child in _topBarFlow.GetChildren())
        {
            if (child is PanelContainer panel && panel.Visible && panel.Size.Y > 0.0f)
            {
                maxBottom = MathF.Max(maxBottom, panel.GetGlobalRect().End.Y);
            }
        }

        return maxBottom;
    }

    internal float GetBottomRightHudTopEdge(float rightColumnWidth)
    {
        if (_bottomRightHub is null || !_bottomRightHub.Visible)
        {
            return 0.0f;
        }

        float viewportWidth = _hudRoot is not null && _hudRoot.Size.X > 0.0f
            ? _hudRoot.Size.X
            : GetViewport().GetVisibleRect().Size.X;
        float columnLeft = viewportWidth - rightColumnWidth - HudOverlayDockLayoutCalculator.PanelEdgeMargin;
        float minTop = 0.0f;

        foreach (Node rowNode in _bottomRightHub.GetChildren())
        {
            if (rowNode is not Control row || !row.Visible)
            {
                continue;
            }

            foreach (Node child in row.GetChildren())
            {
                if (child is (PanelContainer or Button) &&
                    child is Control ctrl &&
                    ctrl.Visible &&
                    ctrl.Size.Y > 0.0f)
                {
                    Rect2 rect = ctrl.GetGlobalRect();
                    if (rect.End.X >= columnLeft)
                    {
                        minTop = minTop <= 0.0f ? rect.Position.Y : MathF.Min(minTop, rect.Position.Y);
                    }
                }
            }
        }

        return minTop;
    }

#if DEBUG
    internal void SetDeveloperToolsOpen(bool isOpen)
    {
        if (_devToolsButton is null || _renderedDevToolsOpen == isOpen)
        {
            return;
        }

        _renderedDevToolsOpen = isOpen;
        CivitasUiTheme.ApplyPillButtonTheme(_devToolsButton, isActive: isOpen, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
    }
#endif

    private void UpdateTopBar(MapScale scale, int turnNumber, CampaignEconomySnapshot eco, bool hasAnySettlement, bool isSpaceEra, string activePlanetName)
    {
        _eraLabel.Text = isSpaceEra
            ? Loc.Get(_isCompactViewport ? "hud.top.era_space_short" : "hud.top.era_space")
            : Loc.Get(_isCompactViewport ? "hud.top.era_ancient_short" : "hud.top.era_ancient");
        ResourceYield stock = eco.Stockpile;
        ResourceYield yield = eco.YieldPerTurn;

        _foodValueLabel.Text = stock.Food.ToString(CultureInfo.InvariantCulture);
        _foodRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Food}");
        _foodBox.TooltipText = Loc.Format("hud.top.food_tooltip", stock.Food, yield.Food);

        _materialsValueLabel.Text = stock.Materials.ToString(CultureInfo.InvariantCulture);
        _materialsRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Materials}");
        _materialsBox.TooltipText = Loc.Format("hud.top.materials_tooltip", stock.Materials, yield.Materials);

        _energyValueLabel.Text = stock.Energy.ToString(CultureInfo.InvariantCulture);
        _energyRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Energy}");
        _energyBox.TooltipText = Loc.Format("hud.top.energy_tooltip", stock.Energy, yield.Energy);

        _creditsValueLabel.Text = stock.Credits.ToString(CultureInfo.InvariantCulture);
        _creditsRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Credits}");
        _creditsBox.TooltipText = Loc.Format("hud.top.credits_tooltip", stock.Credits, yield.Credits);

        _turnLabel.Text = Loc.Format("hud.top.turn", turnNumber);

        if (_scaleButtons.TryGetValue(MapScale.City, out Button? cityButton))
        {
            HudKeycapFactory.SetButtonDisabled(cityButton, !hasAnySettlement);
            cityButton.TooltipText = hasAnySettlement
                ? Loc.Get("hud.top.scale_city_tooltip")
                : Loc.Get("hud.top.scale_city_disabled_tooltip");
        }

        if (_scaleButtons.TryGetValue(MapScale.Planet, out Button? planetButton))
        {
            string planetLabel = string.IsNullOrWhiteSpace(activePlanetName) ? "Earth" : activePlanetName;
            HudKeycapFactory.SetButtonLabel(planetButton, planetLabel);
            planetButton.TooltipText = Loc.Format("hud.top.scale_planet_tooltip", planetLabel);
        }

        SyncScaleButtons(scale);
    }

    internal void UpdateZoomProgress(float globalZoomProgress, MapScale activeScale)
    {
        if (_zoomProgressTrack is null)
        {
            return;
        }

        float clamped = float.IsNaN(globalZoomProgress) ? 0.0f : Math.Clamp(globalZoomProgress, 0.0f, 1.0f);
        if (MathF.Abs(clamped - _renderedZoomProgress) < 0.0005f &&
            _renderedZoomProgressScale == activeScale)
        {
            return;
        }

        _renderedZoomProgress = clamped;
        _renderedZoomProgressScale = activeScale;

        _zoomProgressFill.Visible = clamped > 0.001f;
        _zoomProgressFill.SetAnchorAndOffset(Side.Right, clamped, 0.0f);
        _zoomProgressMarker.SetAnchorAndOffset(Side.Left, clamped, -2.0f);
        _zoomProgressMarker.SetAnchorAndOffset(Side.Right, clamped, 2.0f);

        int activeIndex = ZoomProgressCalculator.GetSegmentIndex(activeScale);
        for (int i = 0; i < _zoomSegmentHighlights.Length; i++)
        {
            _zoomSegmentHighlights[i].Visible = i == activeIndex;
        }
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
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: scale == activeScale, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
        }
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
            OffsetLeft = 10.0f,
            OffsetRight = -10.0f,
            OffsetTop = 10.0f,
            OffsetBottom = 104.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _topBarFlow.AddThemeConstantOverride("h_separation", 8);
        _topBarFlow.AddThemeConstantOverride("v_separation", 6);

        _resourcePanel = new PanelContainer
        {
            Name = "ResourceStripPanel",
            CustomMinimumSize = new Vector2(0.0f, 38.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _resourcePanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 11, marginV: 5));

        var resourceRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        resourceRow.AddThemeConstantOverride("separation", 7);

        (_foodBox, _foodNameLabel, _foodValueLabel, _foodRateLabel) = CreateResourceChip("Food", Loc.Get("hud.top.food"), ResourceIconKind.Food, () => CivitasUiTheme.FoodAccent);
        (_materialsBox, _materialsNameLabel, _materialsValueLabel, _materialsRateLabel) = CreateResourceChip("Materials", Loc.Get("hud.top.materials"), ResourceIconKind.Materials, () => CivitasUiTheme.MaterialsAccent);
        (_energyBox, _energyNameLabel, _energyValueLabel, _energyRateLabel) = CreateResourceChip("Energy", Loc.Get("hud.top.energy"), ResourceIconKind.Energy, () => CivitasUiTheme.EnergyAccent);
        (_creditsBox, _creditsNameLabel, _creditsValueLabel, _creditsRateLabel) = CreateResourceChip("Credits", Loc.Get("hud.top.credits"), ResourceIconKind.Credits, () => CivitasUiTheme.CreditsAccent);

        resourceRow.AddChild(_foodBox);
        resourceRow.AddChild(TrackTopBarDivider(16.0f));
        resourceRow.AddChild(_materialsBox);
        resourceRow.AddChild(TrackTopBarDivider(16.0f));
        resourceRow.AddChild(_energyBox);
        resourceRow.AddChild(TrackTopBarDivider(16.0f));
        resourceRow.AddChild(_creditsBox);
        _resourcePanel.AddChild(resourceRow);

        _topLeftSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        _eraPanel = new PanelContainer
        {
            Name = "EraTurnPlaque",
            CustomMinimumSize = new Vector2(0.0f, 38.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _eraPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 11, marginV: 5));

        var eraRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        eraRow.AddThemeConstantOverride("separation", 8);

        _eraLabel = new Label
        {
            Text = Loc.Get("hud.top.era_ancient"),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _eraLabel.AddThemeFontSizeOverride("font_size", 12);
        _eraLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _turnLabel = new Label
        {
            Text = Loc.Format("hud.top.turn", 1),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _turnLabel.AddThemeFontSizeOverride("font_size", 14);
        _turnLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        eraRow.AddChild(_eraLabel);
        eraRow.AddChild(TrackTopBarDivider(16.0f));
        eraRow.AddChild(_turnLabel);
        _eraPanel.AddChild(eraRow);

        _topRightSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        _scalePanel = new PanelContainer
        {
            Name = "ScaleSwitcherPanel",
            CustomMinimumSize = new Vector2(0.0f, 42.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _scalePanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 8, marginV: 4));

        var scaleRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        scaleRow.AddThemeConstantOverride("separation", 6);

        var scaleButtonsColumn = new VBoxContainer
        {
            Name = "ScaleButtonsAndZoomBarColumn",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        scaleButtonsColumn.AddThemeConstantOverride("separation", 3);

        var scaleButtonsRow = new HBoxContainer
        {
            Name = "ScaleButtonsRow",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        scaleButtonsRow.AddThemeConstantOverride("separation", 4);

        AddScaleButton(scaleButtonsRow, MapScale.City, Loc.Get("hud.top.scale_city"), "0", Loc.Get("hud.top.scale_city_tooltip"));
        AddScaleButton(scaleButtonsRow, MapScale.Planet, "Earth", "1", Loc.Format("hud.top.scale_planet_tooltip", "Earth"));
        AddScaleButton(scaleButtonsRow, MapScale.StarSystem, Loc.Get("hud.top.scale_starsystem"), "2", Loc.Get("hud.top.scale_starsystem_tooltip"));
        AddScaleButton(scaleButtonsRow, MapScale.Galaxy, Loc.Get("hud.top.scale_galaxy"), "3", Loc.Get("hud.top.scale_galaxy_tooltip"));

        scaleButtonsColumn.AddChild(scaleButtonsRow);
        scaleButtonsColumn.AddChild(BuildZoomProgressBar());

        scaleRow.AddChild(scaleButtonsColumn);

        Control menuDivider = TrackTopBarDivider(22.0f);
        menuDivider.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        scaleRow.AddChild(menuDivider);

        _menuButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.top.menu"),
            "Esc",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Leading,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "TopBarMenuButton",
            tooltipText: Loc.Get("hud.top.menu_tooltip"));
        _menuButton.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        CivitasUiTheme.ApplyPillButtonTheme(_menuButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        _menuButton.Pressed += () => _callbacks?.OpenPauseMenu();
        scaleRow.AddChild(_menuButton);
#if DEBUG
        Control devDivider = TrackTopBarDivider(22.0f);
        devDivider.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        scaleRow.AddChild(devDivider);

        _devToolsButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("devtools.pill_label"),
            "F12",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Leading,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "TopBarDevToolsButton",
            tooltipText: Loc.Get("devtools.pill_tooltip"));
        _devToolsButton.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        CivitasUiTheme.ApplyPillButtonTheme(_devToolsButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        _devToolsButton.Pressed += () => _callbacks?.ToggleDeveloperTools();
        scaleRow.AddChild(_devToolsButton);
#endif
        _scalePanel.AddChild(scaleRow);

        _topBarFlow.AddChild(_resourcePanel);
        _topBarFlow.AddChild(_topLeftSpacer);
        _topBarFlow.AddChild(_eraPanel);
        _topBarFlow.AddChild(_topRightSpacer);
        _topBarFlow.AddChild(_scalePanel);

        root.AddChild(_topBarFlow);
    }

    private Control TrackTopBarDivider(float height)
    {
        Control divider = CivitasUiTheme.CreateVerticalDivider(height);
        _topBarDividers.Add(divider);
        return divider;
    }

    private Panel BuildZoomProgressBar()
    {
        _zoomProgressTrack = new Panel
        {
            Name = "ZoomProgressTrack",
            CustomMinimumSize = new Vector2(0.0f, 5.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        _zoomSegmentStyle = new StyleBoxFlat
        {
            BgColor = CivitasUiTheme.CyanAccent with { A = 0.16f },
            CornerRadiusTopLeft = 2,
            CornerRadiusTopRight = 2,
            CornerRadiusBottomLeft = 2,
            CornerRadiusBottomRight = 2,
        };

        for (int i = 0; i < ZoomProgressCalculator.ScaleCount; i++)
        {
            float start = i * ZoomProgressCalculator.SegmentWidth;
            float end = (i + 1) * ZoomProgressCalculator.SegmentWidth;
            var highlight = new Panel
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"ZoomSegmentHighlight_{i}"),
                AnchorLeft = start,
                AnchorRight = end,
                AnchorTop = 0.0f,
                AnchorBottom = 1.0f,
                OffsetLeft = 1.0f,
                OffsetRight = -1.0f,
                OffsetTop = 1.0f,
                OffsetBottom = -1.0f,
                Visible = false,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            highlight.AddThemeStyleboxOverride("panel", _zoomSegmentStyle);
            _zoomSegmentHighlights[i] = highlight;
            _zoomProgressTrack.AddChild(highlight);
        }

        _zoomProgressFill = new Panel
        {
            Name = "ZoomProgressFill",
            AnchorLeft = 0.0f,
            AnchorRight = 0.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = 1.0f,
            OffsetRight = 0.0f,
            OffsetTop = 1.0f,
            OffsetBottom = -1.0f,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _zoomProgressTrack.AddChild(_zoomProgressFill);

        for (int i = 1; i < ZoomProgressCalculator.ScaleCount; i++)
        {
            float threshold = i * ZoomProgressCalculator.SegmentWidth;
            var tick = new ColorRect
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"ZoomThresholdTick_{i}"),
                AnchorLeft = threshold,
                AnchorRight = threshold,
                AnchorTop = 0.0f,
                AnchorBottom = 1.0f,
                OffsetLeft = -0.5f,
                OffsetRight = 0.5f,
                OffsetTop = 0.0f,
                OffsetBottom = 0.0f,
                Color = CivitasUiTheme.TextPrimary with { A = 0.45f },
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _zoomThresholdTicks.Add(tick);
            _zoomProgressTrack.AddChild(tick);
        }

        _zoomProgressMarker = new Panel
        {
            Name = "ZoomProgressMarker",
            AnchorLeft = 0.0f,
            AnchorRight = 0.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = -2.0f,
            OffsetRight = 2.0f,
            OffsetTop = -1.0f,
            OffsetBottom = 1.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _zoomProgressTrack.AddChild(_zoomProgressMarker);
        ApplyZoomProgressBarTheme();

        return _zoomProgressTrack;
    }

    private void ApplyZoomProgressBarTheme()
    {
        if (_zoomProgressTrack is null)
        {
            return;
        }

        _zoomProgressTrack.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = CivitasUiTheme.ActivePalette.ZoomTrackBg,
            BorderColor = CivitasUiTheme.CyanBorder with { A = 0.34f },
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3,
        });

        _zoomSegmentStyle.BgColor = CivitasUiTheme.CyanAccent with { A = 0.16f };

        _zoomProgressFill.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = CivitasUiTheme.CyanAccent with { A = 0.80f },
            CornerRadiusTopLeft = 2,
            CornerRadiusBottomLeft = 2,
            CornerRadiusTopRight = 1,
            CornerRadiusBottomRight = 1,
            ShadowColor = CivitasUiTheme.CyanAccent with { A = 0.40f },
            ShadowSize = 2,
        });

        foreach (ColorRect tick in _zoomThresholdTicks)
        {
            tick.Color = CivitasUiTheme.TextPrimary with { A = 0.45f };
        }

        _zoomProgressMarker.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = CivitasUiTheme.TextPrimary,
            BorderColor = CivitasUiTheme.CyanAccent,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 2,
            CornerRadiusTopRight = 2,
            CornerRadiusBottomLeft = 2,
            CornerRadiusBottomRight = 2,
            ShadowColor = CivitasUiTheme.CyanAccent with { A = 0.80f },
            ShadowSize = 2,
        });
    }

    private void AddScaleButton(HBoxContainer parent, MapScale scale, string label, string keycapText, string tooltip)
    {
        Button button = HudKeycapFactory.CreateKeycapButton(
            label,
            keycapText,
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Leading,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: string.Create(CultureInfo.InvariantCulture, $"ScaleButton_{scale}"),
            tooltipText: tooltip);
        button.Pressed += () => _callbacks?.JumpToScale(scale);
        _scaleButtons[scale] = button;
        parent.AddChild(button);
    }

    private (Control Container, Label NameLabel, Label ValueLabel, Label RateLabel) CreateResourceChip(
        string chipKey,
        string displayName,
        ResourceIconKind iconKind,
        Func<Color> accentSelector)
    {
        var chip = new HBoxContainer
        {
            Name = string.Create(CultureInfo.InvariantCulture, $"ResourceChip_{chipKey}"),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        chip.AddThemeConstantOverride("separation", 4);

        Control icon = CivitasUiTheme.CreateVectorIcon(iconKind, accentSelector, 14.0f);
        icon.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _topBarIcons.Add(icon);

        var nameLabel = new Label
        {
            Text = displayName,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        nameLabel.AddThemeFontSizeOverride("font_size", 12);
        nameLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        var valueLabel = new Label
        {
            Text = "0",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        valueLabel.AddThemeFontSizeOverride("font_size", 14);
        valueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        var rateLabel = new Label
        {
            Text = "+0",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rateLabel.AddThemeFontSizeOverride("font_size", 12);
        rateLabel.AddThemeColorOverride("font_color", accentSelector());

        chip.AddChild(icon);
        chip.AddChild(nameLabel);
        chip.AddChild(valueLabel);
        chip.AddChild(rateLabel);
        return (chip, nameLabel, valueLabel, rateLabel);
    }
}
