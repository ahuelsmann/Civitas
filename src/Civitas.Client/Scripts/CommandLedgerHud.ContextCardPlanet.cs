using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private void UpdateUnitMovementAndActionPips(InspectorUnitStats? unitStats)
    {
        bool hasStats = unitStats is not null;
        int currentMp = unitStats?.MovementPoints ?? 0;
        int maxMp = unitStats?.MaxMovementPoints ?? 0;
        bool hasAp = unitStats?.ActionPoints is not null && unitStats.MaxActionPoints is not null;
        int currentAp = unitStats?.ActionPoints ?? 0;
        int maxAp = unitStats?.MaxActionPoints ?? 0;
        bool hasHealth = unitStats?.Health is not null;
        int health = unitStats?.Health ?? 0;
        string statsLine = BuildUnitStatsHintLine(unitStats);

        if (_hasRenderedUnitStats &&
            _renderedUnitHasStats == hasStats &&
            _renderedMaxMp == maxMp &&
            _renderedCurrentMp == currentMp &&
            _renderedUnitHasAp == hasAp &&
            _renderedMaxAp == maxAp &&
            _renderedCurrentAp == currentAp &&
            _renderedUnitHasHealth == hasHealth &&
            _renderedHealth == health &&
            string.Equals(_renderedUnitStatsLine, statsLine, StringComparison.Ordinal))
        {
            return;
        }

        _hasRenderedUnitStats = true;
        _renderedUnitHasStats = hasStats;
        _renderedMaxMp = maxMp;
        _renderedCurrentMp = currentMp;
        _renderedUnitHasAp = hasAp;
        _renderedMaxAp = maxAp;
        _renderedCurrentAp = currentAp;
        _renderedUnitHasHealth = hasHealth;
        _renderedHealth = health;
        _renderedUnitStatsLine = statsLine;

        _unitStatsGroup.Visible = hasStats;
        _unitStatsLineLabel.Visible = hasStats && !string.IsNullOrWhiteSpace(statsLine);
        _unitStatsLineLabel.Text = statsLine;

        if (!hasStats)
        {
            return;
        }

        const int segmentCount = 8;
        int displaySegments = maxMp <= segmentCount
            ? Math.Max(1, maxMp)
            : segmentCount;

        while (_mpPipPanels.Count < displaySegments)
        {
            var pip = new Panel
            {
                CustomMinimumSize = new Vector2(8.0f, 6.0f),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _mpPipPanels.Add(pip);
            _mpPipsContainer.AddChild(pip);
        }

        int filledSegments = 0;
        if (currentMp > 0 && maxMp > 0)
        {
            filledSegments = Math.Clamp(
                (int)Math.Ceiling((double)currentMp * displaySegments / maxMp),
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

        _mpValueLabel.Text = Loc.Format("hud.context.mp_format", currentMp, maxMp);
        _mpValueLabel.AddThemeColorOverride("font_color", currentMp > 0 ? CivitasUiTheme.CyanAccent : CivitasUiTheme.TextMuted);

        _apPillPanel.Visible = hasAp;
        if (hasAp)
        {
            _apValueLabel.Text = Loc.Format("hud.context.ap_format", currentAp, maxAp);
            _apValueLabel.AddThemeColorOverride("font_color", currentAp > 0 ? CivitasUiTheme.BrassAccent : CivitasUiTheme.TextMuted);
        }

        _unitHealthLabel.Visible = hasHealth;
        if (hasHealth)
        {
            _unitHealthLabel.Text = Loc.Format("hud.context.hp_format", health);
        }
    }

    private string BuildUnitStatsHintLine(InspectorUnitStats? unitStats)
    {
        if (unitStats is null)
        {
            return string.Empty;
        }

        var parts = new List<string>(5);
        if (!unitStats.ActionPoints.HasValue)
        {
            parts.Add(unitStats.OwnerDisplay);
        }

        parts.Add(unitStats.PrimaryActionHint);
        if (!string.IsNullOrWhiteSpace(unitStats.SecondaryActionHint))
        {
            parts.Add(unitStats.SecondaryActionHint);
        }

        parts.Add(Loc.Format("hud.context.vis_format", unitStats.VisionRadius));
        if (unitStats.CombatStrength.HasValue)
        {
            parts.Add(Loc.Format("hud.context.str_format", unitStats.CombatStrength.Value));
        }

        return string.Join(" · ", parts);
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

    private void UpdatePlanetUnitActionAndRecruitControls(
        MapScale scale,
        PlanetTurnSession session,
        PlanetaryUnitState? selectedUnit,
        HexCoord? selectedCoord,
        bool canRecruitUnits)
    {
        if (_unitActionRow is null || _recruitUnitRow is null)
        {
            return;
        }

        bool isPlanet = scale == MapScale.Planet;
        _unitActionRow.Visible = isPlanet && selectedUnit is { IsAlive: true };
        bool showRecruit = isPlanet && canRecruitUnits;
        _recruitUnitRow.Visible = showRecruit;
        if (_recruitUnitScroll is not null)
        {
            _recruitUnitScroll.Visible = showRecruit;
        }

        if (_unitActionRow.Visible && selectedUnit is not null)
        {
            UnitActionKind primary = selectedUnit.Spec.PrimaryActionKind;
            _activePrimaryUnitAction = primary;
            string actionDisplay = Loc.GetUnitActionName(primary);
            HudKeycapFactory.SetButtonLabel(_primaryUnitActionButton, actionDisplay);
            HudKeycapFactory.SetButtonDisabled(
                _primaryUnitActionButton,
                selectedUnit.ActionPoints < PlanetaryUnitActionResolver.GetActionPointCost(primary));
            _primaryUnitActionButton.TooltipText = Loc.Format("hud.context.execute_action_tooltip", actionDisplay);

            bool canFortifyKind = PlanetaryUnitActionResolver.CanPerformAction(selectedUnit.Kind, UnitActionKind.Fortify);
            _fortifyUnitButton.Visible = canFortifyKind;
            HudKeycapFactory.SetButtonDisabled(
                _fortifyUnitButton,
                !canFortifyKind || selectedUnit.IsFortified || selectedUnit.ActionPoints < 1);
        }

        UpdateEngineerActionRow(isPlanet, session, selectedUnit);

        if (showRecruit)
        {
            HexCoord landSpawnCoord = session.ResolveRecruitSpawnCoord(selectedCoord, selectedUnit);
            foreach ((UnitKind kind, Button button) in _recruitButtons)
            {
                HexCoord unitSpawnCoord = kind.GetDomain() == UnitDomain.Naval
                    ? session.ResolveRecruitSpawnCoordForUnit(kind, selectedCoord, selectedUnit)
                    : landSpawnCoord;
                bool hasUnitDef = session.ContentCatalog.TryGetUnitVariant(
                    kind,
                    PlanetTurnSession.PlayerCivilizationId,
                    out UnitDefinition? unitDef);
                ResourceYield cost = hasUnitDef ? unitDef!.RecruitmentCost : kind.GetRecruitmentCost();
                string? customName = hasUnitDef &&
                                     !string.Equals(unitDef!.DisplayNameKey, $"enum.unit.{kind}", StringComparison.Ordinal)
                    ? (Loc.TryGet(unitDef.DisplayNameKey, out string localizedName) ? localizedName : unitDef.Id)
                    : null;
                button.Text = customName ?? Loc.Get($"hud.context.recruit.{kind}");
                button.TooltipText = FormatRecruitButtonTooltip(kind, cost, customName);
                button.Disabled = !session.CanRecruitUnit(kind, unitSpawnCoord);
            }

            SyncCatalogVariantRecruitButtons(session, selectedCoord, selectedUnit, landSpawnCoord);
        }

        UpdateRecruitScrollHeight();
    }

    private void UpdateRecruitScrollHeight()
    {
        if (_recruitUnitScroll is null || _recruitUnitRow is null)
        {
            return;
        }

        if (!_recruitUnitScroll.Visible)
        {
            if (_recruitUnitScroll.CustomMinimumSize != Vector2.Zero)
            {
                _recruitUnitScroll.CustomMinimumSize = Vector2.Zero;
            }
            return;
        }

        float rowHeight = _recruitUnitRow.GetCombinedMinimumSize().Y;
        float clampedHeight = Math.Clamp(
            rowHeight > 1.0f ? rowHeight : FallbackRecruitRowHeight,
            FallbackRecruitRowHeight,
            MaxRecruitScrollHeight);
        if (MathF.Abs(_recruitUnitScroll.CustomMinimumSize.Y - clampedHeight) > 0.5f)
        {
            _recruitUnitScroll.CustomMinimumSize = new Vector2(0.0f, clampedHeight);
        }
    }

    private void SyncCatalogVariantRecruitButtons(
        PlanetTurnSession session,
        HexCoord? selectedCoord,
        PlanetaryUnitState? selectedUnit,
        HexCoord landSpawnCoord)
    {
        var activeVariantIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (UnitDefinition def in session.ContentCatalog.Units)
        {
            if (def.Layer != MapScale.Planet ||
                !def.UnitType.HasValue ||
                def.Domain != def.UnitType.Value.GetDomain() ||
                string.IsNullOrWhiteSpace(def.VariantId))
            {
                continue;
            }

            _ = activeVariantIds.Add(def.Id);
            if (!_catalogRecruitButtons.TryGetValue(def.Id, out Button? button))
            {
                button = new Button
                {
                    Name = string.Create(CultureInfo.InvariantCulture, $"RecruitVariant_{def.Id}"),
                };
                CivitasUiTheme.ApplyPillButtonTheme(button, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
                button.MouseForcePassScrollEvents = true;
                string capturedId = def.Id;
                button.Pressed += () => _callbacks?.RecruitCatalogUnit(capturedId);
                _catalogRecruitButtons[def.Id] = button;
                _recruitUnitRow.AddChild(button);
            }

            HexCoord variantSpawnCoord = def.UnitType.Value.GetDomain() == UnitDomain.Naval
                ? session.ResolveRecruitSpawnCoordForUnit(def.UnitType.Value, selectedCoord, selectedUnit)
                : landSpawnCoord;
            string displayName = Loc.TryGet(def.DisplayNameKey, out string localized) ? localized : def.Id;
            button.Text = string.Create(CultureInfo.InvariantCulture, $"+ {displayName}");
            button.TooltipText = FormatRecruitButtonTooltip(def.UnitType.Value, def.RecruitmentCost, displayName);
            button.Disabled = !session.CanRecruitUnitByCatalogId(def.Id, variantSpawnCoord);
            button.Visible = true;
            _catalogRecruitMetadata[def.Id] = (def.UnitType.Value, def.DisplayNameKey, def.RecruitmentCost);
        }

        foreach ((string id, Button btn) in _catalogRecruitButtons)
        {
            if (!activeVariantIds.Contains(id))
            {
                btn.Visible = false;
            }
        }
    }

    private readonly Dictionary<string, (UnitKind Kind, string DisplayNameKey, ResourceYield Cost)> _catalogRecruitMetadata =
        new(StringComparer.Ordinal);

    private void UpdateEngineerActionRow(
        bool isPlanet,
        PlanetTurnSession session,
        PlanetaryUnitState? selectedUnit)
    {
        if (_engineerActionRow is null)
        {
            return;
        }

        if (!isPlanet || selectedUnit is not { IsAlive: true, Kind: UnitKind.RoadBuilder or UnitKind.ExplorerShip })
        {
            _engineerActionRow.Visible = false;
            return;
        }

        _ = WorldMapSceneBuilder.ResolveBuildImprovementTarget(session, selectedUnit, out HexCoord impCoord, out TileImprovementKind impKind);
        TerrainKind currentTerrain = session.GetTerrain(selectedUnit.Position);
        TerrainTransformationRule? transformRule = null;
        bool hasTransformRule = selectedUnit.Kind == UnitKind.RoadBuilder &&
                                TerrainTransformationCatalog.TryGetRule(currentTerrain, out transformRule);

        _engineerActionRow.Visible = impKind != TileImprovementKind.None || hasTransformRule;
        if (!_engineerActionRow.Visible)
        {
            return;
        }

        _improveTileButton.Visible = impKind != TileImprovementKind.None;
        if (_improveTileButton.Visible)
        {
            TerrainKind impTerrain = session.GetTerrain(impCoord);
            TileImprovementSpec spec = TileImprovementCatalog.GetSpec(impKind);
            TileResourceDeposit? impDeposit = session.GetResourceDeposit(impCoord);
            TileResourceDeposit? effectiveImpDeposit =
                impDeposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !session.HasSpaceport
                    ? null
                    : impDeposit;
            ResourceYield bonus = TileImprovementCatalog.GetYieldBonus(impKind, impTerrain, effectiveImpDeposit, session.ContentCatalog);
            string costText = FormatCompactCostOrBonus(spec.BuildCost);
            string bonusText = FormatCompactCostOrBonus(bonus, prefix: "+");
            bool canAffordImp = session.CanBuildTileImprovement(impCoord, impKind, checkCost: true);
            bool hasAp = selectedUnit.ActionPoints >= PlanetaryUnitActionResolver.GetActionPointCost(UnitActionKind.BuildImprovement);
            string impName = Loc.GetImprovementName(impKind);

            HudKeycapFactory.SetButtonLabel(_improveTileButton, impName);
            HudKeycapFactory.SetButtonDisabled(_improveTileButton, !canAffordImp || !hasAp);
            string locationNote = impCoord == selectedUnit.Position ? string.Empty : Loc.Get("hud.context.nearby_water");
            _improveTileButton.TooltipText = Loc.Format("hud.context.improve_detail_tooltip", impName, locationNote, bonusText, costText);
        }

        _terraformTileButton.Visible = hasTransformRule;
        if (transformRule is not null)
        {
            string costText = FormatCompactCostOrBonus(transformRule.BuildCost);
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

    private static SpaceUnitState? ResolveDisplaySpaceUnit(
        MultiScaleCampaignSession campaign,
        MapScale scale,
        int? selectedSpaceUnitId)
    {
        if (!selectedSpaceUnitId.HasValue)
        {
            return null;
        }

        IReadOnlyList<SpaceUnitState> units = scale == MapScale.Galaxy
            ? campaign.GalaxySession.Units
            : campaign.ActiveStarSystemSession.Units;

        foreach (SpaceUnitState unit in units)
        {
            if (unit.Id == selectedSpaceUnitId.Value)
            {
                return unit;
            }
        }

        return null;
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
}
