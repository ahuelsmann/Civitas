using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private void UpdatePlanetContextText(
        PlanetTurnSession session,
        BorderGrid borderGrid,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedPlanetUnitId,
        PlanetaryUnitState? selectedUnit,
        string? unitStatusMessage,
        bool isFogEnabled,
        TerrainVariant terrainVariant,
        PlanetBodyKind bodyKind)
    {
        HexCoord targetCoord = selectedCoord ?? selectedUnit?.Position ?? session.Settler.Position;
        (int col, int row) = targetCoord.ToOffset();
        if (!session.Dimensions.IsOffsetInBounds(col, row))
        {
            _contextTitleLabel.Text = "Planetary Survey";
            _contextCoordLabel.Text = "--";
            _contextDetailLabel.Text = "LMB Select Unit · Hold RMB Drag Move Arrow · Click any hex to inspect.";
            return;
        }

        _contextCoordLabel.Text = string.Create(CultureInfo.InvariantCulture, $"({col}, {row})");

        if (isFogEnabled && session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
        {
            _contextTitleLabel.Text = "Unexplored Frontier";
            _contextDetailLabel.Text = "Shrouded in Cloud Fog. Drag unit path near frontier to reveal.";
            return;
        }

        TerrainKind terrain = session.GetTerrain(col, row);
        TerrainVariant effectiveVariant = TerrainVariantCatalog.ResolveEffectiveVariant(bodyKind, terrain, terrainVariant);
        string terrainLabel = string.Create(CultureInfo.InvariantCulture, $"{terrain.GetDisplayName()} · {TerrainVariantCatalog.GetVariantDisplayName(terrain, effectiveVariant, bodyKind)}");
        string passText = terrain.IsPassableByLandUnit()
            ? string.Create(CultureInfo.InvariantCulture, $"Passable ({terrain.GetMovementCost()} MP)")
            : "Impassable";
        TileBorderState borderState = borderGrid.GetTile(col, row);
        SettlementStage stage = session.GetSettlementStage(targetCoord);
        string roadSuffix = session.RoadTiles.Contains(targetCoord) ? " · Paved Road" : string.Empty;
        TileResourceDeposit? deposit = session.GetResourceDeposit(col, row);
        TileImprovementKind improvement = session.GetTileImprovement(col, row);
        string improvementSuffix = improvement != TileImprovementKind.None
            ? FormatImprovementContextSuffix(improvement, terrain, deposit)
            : string.Empty;
        string depositSuffix = deposit is { } activeDeposit
            ? FormatDepositContextSuffix(activeDeposit)
            : string.Empty;
        string weatherSuffix = string.Empty;
        if (!isFogEnabled || session.Fog.GetVisibility(col, row) == VisibilityState.Visible)
        {
            WeatherCell weatherCell = session.GetWeatherCellAt(targetCoord);
            if (weatherCell.IsActive)
            {
                string effectSummary = weatherCell.Kind == WeatherKind.RainCloud && !terrain.IsPassableByLandUnit()
                    ? (terrain.IsWaterTerrain() ? "No irrigation on water" : "No irrigation on impassable terrain")
                    : weatherCell.Kind.GetEffectSummary(session.HasSpaceEraUnlocked());
                weatherSuffix = string.Create(
                    CultureInfo.InvariantCulture,
                    $" · {weatherCell.Kind.GetDisplayName()} ({effectSummary}, {weatherCell.RemainingTurns}t)");
            }
        }

        string statusNote = !string.IsNullOrWhiteSpace(unitStatusMessage)
            ? string.Create(CultureInfo.InvariantCulture, $" · {unitStatusMessage}")
            : string.Empty;

        if (selectedUnit is not null && selectedUnit.Position == targetCoord)
        {
            bool explicitSel = (selectedPlanetUnitId.HasValue && selectedUnit.Id == selectedPlanetUnitId.Value) ||
                (selectedUnit.Kind == UnitKind.Settler && isSettlerSelected);
            var statusTags = new List<string>(3);
            if (selectedUnit.IsFortified)
            {
                statusTags.Add("Fortified");
            }

            if (selectedUnit.IsStealthed)
            {
                statusTags.Add("Stealthed");
            }

            if (selectedUnit.BorderDefenseBonus > 0)
            {
                statusTags.Add(string.Create(CultureInfo.InvariantCulture, $"Patrol +{selectedUnit.BorderDefenseBonus}"));
            }

            string tagLabel = statusTags.Count > 0
                ? string.Create(CultureInfo.InvariantCulture, $" [{string.Join(", ", statusTags)}]")
                : string.Empty;
            _contextTitleLabel.Text = explicitSel
                ? string.Create(CultureInfo.InvariantCulture, $"{selectedUnit.Spec.DisplayName} (Selected){tagLabel}")
                : string.Create(CultureInfo.InvariantCulture, $"{selectedUnit.Spec.DisplayName}{tagLabel}");
            _contextDetailLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{depositSuffix}{weatherSuffix} · {selectedUnit.Spec.PrimaryActionKind.GetDisplayName()} [E]{statusNote}");
        }
        else if (session.Settler.IsAlive && targetCoord == session.Settler.Position)
        {
            _contextTitleLabel.Text = isSettlerSelected ? "Settler Wagon (Selected)" : "Settler Wagon";
            _contextDetailLabel.Text = isSettlerSelected
                ? string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{depositSuffix}{weatherSuffix} · Hold RMB Drag Move Arrow · Settle [B]{statusNote}")
                : string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{depositSuffix}{weatherSuffix} · LMB Select Unit · Settle [B]{statusNote}");
        }
        else if (TryGetVisibleSpecializedSiteAt(session, targetCoord, isFogEnabled, out SpecializedSiteState? specializedSite))
        {
            SpecializedSiteSpec siteSpec = SpecializedSiteCatalog.GetSpec(specializedSite.Kind);
            ResourceYield siteYield = session.CalculateSpecializedSiteYield(targetCoord);
            string badge = specializedSite.IsConcealed ? " [Classified / Area 51]" : string.Empty;
            string upgradeHint = siteSpec.UpgradeTarget is { } nextKind
                ? string.Create(CultureInfo.InvariantCulture, $" · Upgrade [U] -> {nextKind.GetDisplayName()}")
                : string.Empty;
            string tariffHint = siteSpec.BorderTariffBonus > 0
                ? string.Create(CultureInfo.InvariantCulture, $" · Tariff +{siteSpec.BorderTariffBonus}C")
                : string.Empty;
            string upkeepHint = siteSpec.GarrisonUpkeepCredits > 0
                ? string.Create(CultureInfo.InvariantCulture, $" · Upkeep -{siteSpec.GarrisonUpkeepCredits}C")
                : string.Empty;
            _contextTitleLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{specializedSite.Name}{badge}");
            _contextDetailLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"{siteSpec.DisplayName} · +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C{(siteYield.Exotics > 0 ? $" +{siteYield.Exotics} Ex" : string.Empty)} · Def +{siteSpec.DefenseBonus} · Vis {siteSpec.VisionRadius}{tariffHint}{upkeepHint}{upgradeHint}{weatherSuffix}");
        }
        else if (TryGetVisibleRivalAt(session, targetCoord, isFogEnabled, out string rivalTitle, out string rivalDetail))
        {
            _contextTitleLabel.Text = rivalTitle;
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{depositSuffix}{weatherSuffix} · {rivalDetail}{statusNote}");
        }
        else if (stage == SettlementStage.City)
        {
            _contextTitleLabel.Text = "Ancient City";
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{depositSuffix}{weatherSuffix} · Vision Radius 3 · City Map [0]{statusNote}");
        }
        else if (stage == SettlementStage.PioneerCamp)
        {
            _contextTitleLabel.Text = "Pioneer Camp";
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{depositSuffix}{weatherSuffix} · Upgrade [U] · City Map [0]{statusNote}");
        }
        else if (borderState.IsCrossing)
        {
            string regime = borderState.CrossingRegime?.ToString() ?? "Standard";
            _contextTitleLabel.Text = "Border Crossing";
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passText}{roadSuffix}{improvementSuffix}{weatherSuffix} · Regime: {regime}{statusNote}");
        }
        else
        {
            string borderSuffix = borderState.IsBorderTile ? string.Create(CultureInfo.InvariantCulture, $" · {borderState.Kind}") : string.Empty;
            _contextTitleLabel.Text = terrainLabel;
            _contextDetailLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{passText}{roadSuffix}{improvementSuffix}{depositSuffix}{borderSuffix}{weatherSuffix}{statusNote}");
        }
    }

    private static string FormatDepositContextSuffix(TileResourceDeposit deposit)
    {
        string secondary = deposit.SecondaryKind is { } secKind && deposit.SecondaryYieldPerTurn > 0
            ? string.Create(CultureInfo.InvariantCulture, $" +{deposit.SecondaryYieldPerTurn} {secKind.GetDisplayName()}")
            : string.Empty;
        return string.Create(
            CultureInfo.InvariantCulture,
            $" · {deposit.Flavor.GetDisplayName()} (+{deposit.YieldPerTurn} {deposit.Kind.GetDisplayName()}{secondary})");
    }

    private static string FormatImprovementContextSuffix(
        TileImprovementKind improvement,
        TerrainKind terrain,
        TileResourceDeposit? deposit)
    {
        ResourceYield bonus = TileImprovementCatalog.GetYieldBonus(improvement, terrain, deposit);
        string bonusText = FormatCompactCostOrBonus(bonus, prefix: "+");
        return string.IsNullOrWhiteSpace(bonusText)
            ? string.Create(CultureInfo.InvariantCulture, $" · {improvement.GetDisplayName()}")
            : string.Create(CultureInfo.InvariantCulture, $" · {improvement.GetDisplayName()} ({bonusText})");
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

    private void UpdateUnitMovementAndActionPips(PlanetTurnSession session, PlanetaryUnitState? selectedUnit)
    {
        int currentMp = selectedUnit?.MovementPoints ?? (session.Settler.IsAlive ? session.Settler.MovementPoints : 0);
        int maxMp = selectedUnit?.MaxMovementPoints ?? session.Settler.MaxMovementPoints;
        int currentAp = selectedUnit?.ActionPoints ?? (session.Settler.IsAlive ? 1 : 0);
        int maxAp = selectedUnit?.MaxActionPoints ?? 1;
        int health = selectedUnit?.Health ?? (session.Settler.IsAlive ? 100 : 0);
        bool unitAlive = selectedUnit is not null ? selectedUnit.IsAlive : session.Settler.IsAlive;

        if (_renderedMaxMp == maxMp &&
            _renderedCurrentMp == currentMp &&
            _renderedMaxAp == maxAp &&
            _renderedCurrentAp == currentAp &&
            _renderedHealth == health &&
            _renderedSettlerAlive == unitAlive)
        {
            return;
        }

        _renderedMaxMp = maxMp;
        _renderedCurrentMp = currentMp;
        _renderedMaxAp = maxAp;
        _renderedCurrentAp = currentAp;
        _renderedHealth = health;
        _renderedSettlerAlive = unitAlive;

        const int segmentCount = 8;
        int displaySegments = maxMp <= segmentCount
            ? Math.Max(1, maxMp)
            : segmentCount;

        while (_mpPipPanels.Count < displaySegments)
        {
            var pip = new Panel
            {
                CustomMinimumSize = new Vector2(12.0f, 9.0f),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _mpPipPanels.Add(pip);
            _mpPipsContainer.AddChild(pip);
        }

        int filledSegments = 0;
        if (unitAlive && currentMp > 0 && maxMp > 0)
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

        if (unitAlive)
        {
            _mpValueLabel.Text = string.Create(CultureInfo.InvariantCulture, $"MP: {currentMp}/{maxMp}");
            _mpValueLabel.AddThemeColorOverride("font_color", currentMp > 0 ? CivitasUiTheme.CyanAccent : CivitasUiTheme.TextMuted);
            _apValueLabel.Text = string.Create(CultureInfo.InvariantCulture, $"AP: {currentAp}/{maxAp}");
            _apValueLabel.AddThemeColorOverride("font_color", currentAp > 0 ? CivitasUiTheme.BrassAccent : CivitasUiTheme.TextMuted);
            _unitHealthLabel.Text = string.Create(CultureInfo.InvariantCulture, $"HP {health}");
        }
        else
        {
            _mpValueLabel.Text = "MP: 0/0";
            _mpValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
            _apValueLabel.Text = "AP: 0/0";
            _apValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
            _unitHealthLabel.Text = "No Unit";
        }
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

    private static bool TryGetVisibleSpecializedSiteAt(
        PlanetTurnSession session,
        HexCoord targetCoord,
        bool isFogEnabled,
        [NotNullWhen(true)] out SpecializedSiteState? visibleSite)
    {
        IReadOnlyList<SpecializedSiteState> sites = isFogEnabled
            ? session.Sites.GetSitesVisibleTo(
                PlanetTurnSession.PlayerCivilizationId,
                session.Fog,
                session.HasPlayerCounterIntelligence)
            : session.Sites.AllSites;
        foreach (SpecializedSiteState site in sites)
        {
            if (site.Position == targetCoord)
            {
                visibleSite = site;
                return true;
            }
        }

        visibleSite = null;
        return false;
    }

    private static bool TryGetVisibleRivalAt(
        PlanetTurnSession session,
        HexCoord targetCoord,
        bool isFogEnabled,
        out string title,
        out string detail)
    {
        VisibilityState vis = isFogEnabled ? session.Fog.GetVisibility(targetCoord) : VisibilityState.Visible;
        if (vis == VisibilityState.Unexplored)
        {
            title = string.Empty;
            detail = string.Empty;
            return false;
        }

        foreach (RivalNationState rival in session.RivalNations)
        {
            if (vis == VisibilityState.Visible && rival.SettlerPosition == targetCoord)
            {
                title = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Settler");
                detail = string.Create(CultureInfo.InvariantCulture, $"{rival.Strategy.GetDisplayName()} Polity");
                return true;
            }

            if (rival.CityPositions.Contains(targetCoord))
            {
                title = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} City");
                detail = string.Create(CultureInfo.InvariantCulture, $"{rival.Strategy.GetDisplayName()} Capital");
                return true;
            }

            if (rival.CampPositions.Contains(targetCoord))
            {
                title = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Camp");
                detail = string.Create(CultureInfo.InvariantCulture, $"{rival.Strategy.GetDisplayName()} Outpost");
                return true;
            }
        }

        title = string.Empty;
        detail = string.Empty;
        return false;
    }
}
