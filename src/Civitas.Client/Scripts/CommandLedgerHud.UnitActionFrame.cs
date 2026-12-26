using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private ScrollContainer _contextCardScroll = null!;
    private VBoxContainer _contextCardVBox = null!;
    private BoxContainer _bottomLeftDock = null!;
    private PanelContainer _unitActionFramePanel = null!;
    private ScrollContainer _unitActionScroll = null!;
    private VBoxContainer _unitActionVBox = null!;
    private Label _unitActionFrameHeaderLabel = null!;

    private void BuildUnitActionFramePanel(BoxContainer bottomLeftDock)
    {
        _unitActionFramePanel = new PanelContainer
        {
            Name = "UnitActionBuildFrame",
            Visible = false,
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
            CustomMinimumSize = new Vector2(196.0f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _unitActionFramePanel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 9, marginV: 8));

        _unitActionScroll = new ScrollContainer
        {
            Name = "UnitActionBuildScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };

        _unitActionVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitActionVBox.AddThemeConstantOverride("separation", 5);
        _unitActionVBox.MinimumSizeChanged += () => UpdateBottomLeftScrollSizing();
        _unitActionVBox.Resized += () => UpdateBottomLeftScrollSizing();

        _unitActionFrameHeaderLabel = new Label
        {
            Text = Loc.Get("hud.context.actions_header").ToUpperInvariant(),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitActionFrameHeaderLabel.AddThemeFontSizeOverride("font_size", 10);
        _unitActionFrameHeaderLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);

        _primaryUnitActionButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.action"),
            "B",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            keycapFontSize: 11,
            name: "PrimaryUnitActionButton",
            tooltipText: Loc.Get("hud.context.action_tooltip"));
        _primaryUnitActionButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _primaryUnitActionButton.FocusMode = Control.FocusModeEnum.None;
        CivitasUiTheme.ApplyPillButtonTheme(_primaryUnitActionButton, isActive: false, brassAccent: true, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
        _primaryUnitActionButton.Pressed += () =>
        {
            if (_activePrimaryUnitAction == UnitActionKind.FoundSettlement)
            {
                _callbacks?.Settle();
            }
            else
            {
                _callbacks?.ExecuteUnitAction(_activePrimaryUnitAction);
            }
        };

        _improveTileButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.improve"),
            "I",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            keycapFontSize: 11,
            name: "ImproveTileButton",
            tooltipText: Loc.Get("hud.context.improve_tooltip"));
        _improveTileButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _improveTileButton.FocusMode = Control.FocusModeEnum.None;
        _improveTileButton.Visible = false;
        CivitasUiTheme.ApplyPillButtonTheme(_improveTileButton, isActive: false, brassAccent: true, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
        _improveTileButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.BuildImprovement);

        _terraformTileButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.terraform"),
            "M",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            keycapFontSize: 11,
            name: "TerraformTileButton",
            tooltipText: Loc.Get("hud.context.terraform_tooltip"));
        _terraformTileButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _terraformTileButton.FocusMode = Control.FocusModeEnum.None;
        _terraformTileButton.Visible = false;
        CivitasUiTheme.ApplyPillButtonTheme(_terraformTileButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
        _terraformTileButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.Terraform);

        _fortifyUnitButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.fortify"),
            "F",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            keycapFontSize: 11,
            name: "FortifyUnitButton",
            tooltipText: Loc.Get("hud.context.fortify_tooltip"));
        _fortifyUnitButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _fortifyUnitButton.FocusMode = Control.FocusModeEnum.None;
        _fortifyUnitButton.Visible = false;
        CivitasUiTheme.ApplyPillButtonTheme(_fortifyUnitButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
        _fortifyUnitButton.Pressed += () => _callbacks?.ExecuteUnitAction(UnitActionKind.Fortify);

        _upgradeButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.context.upgrade"),
            "U",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            keycapFontSize: 11,
            name: "UpgradeButton",
            tooltipText: Loc.Get("hud.context.upgrade_tooltip"));
        _upgradeButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _upgradeButton.FocusMode = Control.FocusModeEnum.None;
        _upgradeButton.Visible = false;
        CivitasUiTheme.ApplyPillButtonTheme(_upgradeButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
        _upgradeButton.Pressed += () => _callbacks?.UpgradeCamp();

        _unitActionVBox.AddChild(_unitActionFrameHeaderLabel);
        _unitActionVBox.AddChild(_primaryUnitActionButton);
        _unitActionVBox.AddChild(_improveTileButton);
        _unitActionVBox.AddChild(_terraformTileButton);
        _unitActionVBox.AddChild(_fortifyUnitButton);
        _unitActionVBox.AddChild(_upgradeButton);

        _unitActionScroll.AddChild(_unitActionVBox);
        _unitActionFramePanel.AddChild(_unitActionScroll);
        bottomLeftDock.AddChild(_unitActionFramePanel);
    }

    private void UpdateUnitActionFrame(
        MapScale scale,
        PlanetTurnSession session,
        PlanetaryUnitState? selectedUnit,
        bool canUpgradeCamp)
    {
        if (_unitActionFramePanel is null)
        {
            return;
        }

        bool isPlanet = scale == MapScale.Planet;
        bool hasUnit = isPlanet && selectedUnit is { IsAlive: true };
        bool showPrimary = false;
        bool showFortify = false;
        bool showImprove = false;
        bool showTerraform = false;

        if (hasUnit && selectedUnit is not null)
        {
            UnitActionKind primary = selectedUnit.Spec.PrimaryActionKind;
            _activePrimaryUnitAction = primary;
            showPrimary = true;

            string actionDisplay = Loc.GetUnitActionName(primary);
            bool isSettleAction = primary == UnitActionKind.FoundSettlement;
            string keycap = isSettleAction ? "B" : "E";
            HudKeycapFactory.SetButtonLabel(_primaryUnitActionButton, actionDisplay);
            HudKeycapFactory.SetKeycapText(_primaryUnitActionButton, keycap);

            bool hasApForPrimary = selectedUnit.ActionPoints >= PlanetaryUnitActionResolver.GetActionPointCost(primary);
            bool canSettleHere = !isSettleAction ||
                (GameContentCatalog.IsTerrainPassable(session.ContentCatalog, session.GetTerrain(selectedUnit.Position)) &&
                 session.GetSettlementStage(selectedUnit.Position) == SettlementStage.None &&
                 !session.Sites.TryGetSiteAt(selectedUnit.Position, out _) &&
                 !session.IsRivalSettlementTile(selectedUnit.Position) &&
                 !session.RoadTiles.Contains(selectedUnit.Position));
            HudKeycapFactory.SetButtonDisabled(_primaryUnitActionButton, !hasApForPrimary || !canSettleHere);
            _primaryUnitActionButton.TooltipText = isSettleAction
                ? Loc.Get("hud.context.settle_tooltip")
                : Loc.Format("hud.context.execute_action_tooltip", actionDisplay);

            showFortify = PlanetaryUnitActionResolver.CanPerformAction(selectedUnit.Kind, UnitActionKind.Fortify);
            if (showFortify)
            {
                HudKeycapFactory.SetButtonDisabled(
                    _fortifyUnitButton,
                    selectedUnit.IsFortified || selectedUnit.ActionPoints < 1);
            }

            if (selectedUnit.Kind is UnitKind.RoadBuilder or UnitKind.ExplorerShip)
            {
                _ = WorldMapSceneBuilder.ResolveBuildImprovementTarget(session, selectedUnit, out HexCoord impCoord, out TileImprovementKind impKind);
                if (impKind != TileImprovementKind.None)
                {
                    showImprove = true;
                    TerrainKind impTerrain = session.GetTerrain(impCoord);
                    TileImprovementSpec spec = TileImprovementCatalog.GetSpec(impKind);
                    TileResourceDeposit? impDeposit = session.GetResourceDeposit(impCoord);
                    TileResourceDeposit? effectiveImpDeposit =
                        impDeposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !session.HasSpaceport
                            ? null
                            : impDeposit;
                    ResourceYield bonus = TileImprovementCatalog.GetYieldBonus(impKind, impTerrain, effectiveImpDeposit, session.ContentCatalog);
                    string costText = YieldDisplayFormatter.FormatYield(spec.BuildCost, Loc, prefix: string.Empty);
                    string bonusText = YieldDisplayFormatter.FormatYield(bonus, Loc);
                    bool canAffordImp = session.CanBuildTileImprovement(impCoord, impKind, checkCost: true);
                    bool hasAp = selectedUnit.ActionPoints >= PlanetaryUnitActionResolver.GetActionPointCost(UnitActionKind.BuildImprovement);
                    string impName = Loc.GetImprovementName(impKind);

                    HudKeycapFactory.SetButtonLabel(_improveTileButton, impName);
                    HudKeycapFactory.SetButtonDisabled(_improveTileButton, !canAffordImp || !hasAp);
                    string locationNote = impCoord == selectedUnit.Position ? string.Empty : Loc.Get("hud.context.nearby_water");
                    _improveTileButton.TooltipText = Loc.Format("hud.context.improve_detail_tooltip", impName, locationNote, bonusText, costText);
                }

                if (selectedUnit.Kind == UnitKind.RoadBuilder &&
                    TerrainTransformationCatalog.TryGetRule(session.GetTerrain(selectedUnit.Position), out TerrainTransformationRule? transformRule) &&
                    transformRule is not null)
                {
                    showTerraform = true;
                    string costText = YieldDisplayFormatter.FormatYield(transformRule.BuildCost, Loc, prefix: string.Empty);
                    bool canTerraform = session.CanTerraformTile(selectedUnit.Position, checkCost: true);
                    bool hasAp = selectedUnit.ActionPoints >= PlanetaryUnitActionResolver.GetActionPointCost(UnitActionKind.Terraform);
                    string actionLabel = Loc.GetTerraformActionLabel(transformRule);

                    HudKeycapFactory.SetButtonLabel(_terraformTileButton, actionLabel);
                    HudKeycapFactory.SetButtonDisabled(_terraformTileButton, !canTerraform || !hasAp);
                    _terraformTileButton.TooltipText = Loc.Format(
                        "hud.context.terraform_detail_tooltip",
                        actionLabel,
                        Loc.GetTerrainName(transformRule.SourceTerrain),
                        Loc.GetTerrainName(transformRule.TargetTerrain),
                        costText);
                }
            }
        }

        bool unitOnUpgradableTile = selectedUnit is not null &&
            (session.GetSettlementStage(selectedUnit.Position) is SettlementStage.PioneerCamp or SettlementStage.Outpost ||
             session.CanUpgradeSpecializedSite(selectedUnit.Position, checkCost: true));
        bool showUpgrade = isPlanet && canUpgradeCamp && (!hasUnit || unitOnUpgradableTile);
        if (showUpgrade)
        {
            HudKeycapFactory.SetButtonDisabled(_upgradeButton, false);
        }

        _primaryUnitActionButton.Visible = showPrimary;
        _improveTileButton.Visible = showImprove;
        _terraformTileButton.Visible = showTerraform;
        _fortifyUnitButton.Visible = showFortify;
        _upgradeButton.Visible = showUpgrade;
        _unitActionFrameHeaderLabel.Text = Loc.Get("hud.context.actions_header").ToUpperInvariant();
        _unitActionFramePanel.Visible = isPlanet && (showPrimary || showImprove || showTerraform || showFortify || showUpgrade);
        UpdateBottomLeftScrollSizing();
    }

    private void ApplyUnitActionFrameTheme()
    {
        _unitActionFramePanel?.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 9, marginV: 8));
        _unitActionFrameHeaderLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
        if (_primaryUnitActionButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_primaryUnitActionButton, isActive: false, brassAccent: true, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
            CivitasUiTheme.ApplyPillButtonTheme(_improveTileButton, isActive: false, brassAccent: true, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
            CivitasUiTheme.ApplyPillButtonTheme(_terraformTileButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
            CivitasUiTheme.ApplyPillButtonTheme(_fortifyUnitButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
            CivitasUiTheme.ApplyPillButtonTheme(_upgradeButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13, preserveFocus: true, passScrollEvents: true);
            _primaryUnitActionButton.FocusMode = Control.FocusModeEnum.None;
            _improveTileButton.FocusMode = Control.FocusModeEnum.None;
            _terraformTileButton.FocusMode = Control.FocusModeEnum.None;
            _fortifyUnitButton.FocusMode = Control.FocusModeEnum.None;
            _upgradeButton.FocusMode = Control.FocusModeEnum.None;
        }
    }

    private void ResizeBottomLeftContextDock(float width, float height, bool compact)
    {
        if (_contextCardPanel is null)
        {
            return;
        }

        float cardWidth = compact
            ? Math.Clamp(width > 0.0f ? width - 20.0f : 310.0f, 220.0f, 310.0f)
            : 350.0f;

        float dockWidth = _dockPanel is not null
            ? MathF.Max(_dockPanel.Size.X, _dockPanel.GetCombinedMinimumSize().X)
            : 0.0f;
        float endTurnWidth = _endTurnButton is not null
            ? MathF.Max(_endTurnButton.Size.X, _endTurnButton.GetCombinedMinimumSize().X)
            : 0.0f;
        float bottomRightRowWidth = dockWidth > 0.0f && endTurnWidth > 0.0f
            ? dockWidth + 8.0f + endTurnWidth
            : (_isCompactDock ? 720.0f : 980.0f);
        float availableBottomRowWidth = width > 0.0f
            ? width - bottomRightRowWidth - 28.0f
            : float.PositiveInfinity;

        const float actionPanelWidth = 196.0f;
        bool stackVertical = width > 0.0f &&
            (width < 560.0f || availableBottomRowWidth < cardWidth + 8.0f + actionPanelWidth);
        if (_bottomLeftDock is not null)
        {
            _bottomLeftDock.Vertical = stackVertical;
        }

        _contextCardPanel.CustomMinimumSize = new Vector2(cardWidth, 0.0f);
        if (_unitActionFramePanel is not null)
        {
            float frameWidth = stackVertical ? cardWidth : actionPanelWidth;
            _unitActionFramePanel.CustomMinimumSize = new Vector2(frameWidth, 0.0f);
            _unitActionFramePanel.SizeFlagsVertical = stackVertical
                ? Control.SizeFlags.ShrinkBegin
                : Control.SizeFlags.ShrinkEnd;
        }

        float bottomRightHubHeight = _bottomRightHub is not null
            ? MathF.Max(_bottomRightHub.Size.Y, _bottomRightHub.GetCombinedMinimumSize().Y)
            : 0.0f;
        float bottomOffset;
        if (width > 0.0f && width < 640.0f)
        {
            bottomOffset = -MathF.Max(172.0f, bottomRightHubHeight + 18.0f);
        }
        else if (width > 0.0f && (width < 1180.0f || availableBottomRowWidth < cardWidth))
        {
            bottomOffset = -MathF.Max(116.0f, bottomRightHubHeight + 18.0f);
        }
        else
        {
            bottomOffset = -10.0f;
        }

        if (_bottomLeftDock is not null)
        {
            _bottomLeftDock.OffsetBottom = bottomOffset;
        }

        if (_inspectorPropertiesGrid is not null)
        {
            _inspectorPropertiesGrid.Columns = cardWidth < 260.0f ? 1 : 2;
        }

        UpdateBottomLeftScrollSizing(height, bottomOffset);
    }

    private void UpdateBottomLeftScrollSizing(float? viewportHeight = null, float? bottomOffsetOverride = null)
    {
        if (_contextCardScroll is null || _contextCardVBox is null || _bottomLeftDock is null)
        {
            return;
        }

        float height = viewportHeight ?? (_hudRoot is not null && _hudRoot.Size.Y > 0.0f
            ? _hudRoot.Size.Y
            : GetViewport()?.GetVisibleRect().Size.Y ?? 0.0f);
        float width = _hudRoot is not null && _hudRoot.Size.X > 0.0f
            ? _hudRoot.Size.X
            : GetViewport()?.GetVisibleRect().Size.X ?? 0.0f;
        if (height <= 0.0f || _contextCardVBox.Size.X < 180.0f)
        {
            _contextCardScroll.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled;
            _contextCardScroll.CustomMinimumSize = Vector2.Zero;
            if (_unitActionScroll is not null)
            {
                _unitActionScroll.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled;
                _unitActionScroll.CustomMinimumSize = Vector2.Zero;
            }

            return;
        }

        float bottomOffset = bottomOffsetOverride ?? _bottomLeftDock.OffsetBottom;
        float topEdge = GetTopBarBottomEdge();
        float topClearance = topEdge > 0.0f
            ? topEdge + 6.0f
            : (width > 0.0f && width < CompactHudWidthThreshold ? 104.0f : 64.0f);
        float maxDockHeight = MathF.Max(48.0f, height + bottomOffset - topClearance);

        bool stackVertical = _bottomLeftDock.Vertical;
        bool hasActionPanel = _unitActionFramePanel is { Visible: true } && _unitActionScroll is not null && _unitActionVBox is not null;
        float actionVBoxMinY = hasActionPanel ? MathF.Max(0.0f, _unitActionVBox!.GetCombinedMinimumSize().Y) : 0.0f;
        float maxActionOuterHeight = hasActionPanel
            ? (stackVertical ? MathF.Max(44.0f, maxDockHeight * 0.44f) : maxDockHeight)
            : 0.0f;
        float maxActionScrollHeight = MathF.Max(28.0f, maxActionOuterHeight - 16.0f);
        bool actionNeedsScroll = hasActionPanel && actionVBoxMinY > maxActionScrollHeight + 1.0f;
        if (_unitActionScroll is not null)
        {
            _unitActionScroll.VerticalScrollMode = actionNeedsScroll
                ? ScrollContainer.ScrollMode.Auto
                : ScrollContainer.ScrollMode.Disabled;
            _unitActionScroll.CustomMinimumSize = actionNeedsScroll
                ? new Vector2(0.0f, maxActionScrollHeight)
                : Vector2.Zero;
        }

        float actualActionOuterHeight = hasActionPanel
            ? (actionNeedsScroll ? maxActionOuterHeight : actionVBoxMinY + 16.0f) + 8.0f
            : 0.0f;
        float maxCardOuterHeight = stackVertical
            ? MathF.Max(44.0f, maxDockHeight - actualActionOuterHeight)
            : maxDockHeight;
        float maxCardScrollHeight = MathF.Max(28.0f, maxCardOuterHeight - 16.0f);
        float vboxMinY = MathF.Max(0.0f, _contextCardVBox.GetCombinedMinimumSize().Y);
        bool needsScroll = vboxMinY > maxCardScrollHeight + 1.0f;
        _contextCardScroll.VerticalScrollMode = needsScroll
            ? ScrollContainer.ScrollMode.Auto
            : ScrollContainer.ScrollMode.Disabled;
        _contextCardScroll.CustomMinimumSize = needsScroll
            ? new Vector2(0.0f, maxCardScrollHeight)
            : Vector2.Zero;
    }
}
