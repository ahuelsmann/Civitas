using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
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
                CustomMinimumSize = new Vector2(10.0f, 8.0f),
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

        _mpValueLabel.Text = string.Create(CultureInfo.InvariantCulture, $"MP: {currentMp}/{maxMp}");
        _mpValueLabel.AddThemeColorOverride("font_color", currentMp > 0 ? CivitasUiTheme.CyanAccent : CivitasUiTheme.TextMuted);

        _apPillPanel.Visible = hasAp;
        if (hasAp)
        {
            _apValueLabel.Text = string.Create(CultureInfo.InvariantCulture, $"AP: {currentAp}/{maxAp}");
            _apValueLabel.AddThemeColorOverride("font_color", currentAp > 0 ? CivitasUiTheme.BrassAccent : CivitasUiTheme.TextMuted);
        }

        _unitHealthLabel.Visible = hasHealth;
        if (hasHealth)
        {
            _unitHealthLabel.Text = string.Create(CultureInfo.InvariantCulture, $"HP {health}");
        }
    }

    private static string BuildUnitStatsHintLine(InspectorUnitStats? unitStats)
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

        parts.Add(string.Create(CultureInfo.InvariantCulture, $"Vis {unitStats.VisionRadius}"));
        if (unitStats.CombatStrength.HasValue)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"Str {unitStats.CombatStrength.Value}"));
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
}
