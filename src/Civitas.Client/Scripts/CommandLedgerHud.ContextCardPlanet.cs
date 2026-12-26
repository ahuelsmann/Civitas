using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private string? _renderedUnitTitle;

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
        string unitTitle = BuildUnitSectionTitle(unitStats);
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
            string.Equals(_renderedUnitTitle, unitTitle, StringComparison.Ordinal) &&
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
        _renderedUnitTitle = unitTitle;
        _renderedUnitStatsLine = statsLine;

        _unitSectionDivider.Visible = hasStats;
        _unitSectionTitleLabel.Visible = hasStats;
        _unitSectionTitleLabel.Text = unitTitle;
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

    private static string BuildUnitSectionTitle(InspectorUnitStats? unitStats)
    {
        if (unitStats is null)
        {
            return string.Empty;
        }

        if (!unitStats.IsPlayerOwned && !string.IsNullOrWhiteSpace(unitStats.OwnerDisplay))
        {
            return string.Create(CultureInfo.InvariantCulture, $"{unitStats.DisplayName} · {unitStats.OwnerDisplay}");
        }

        return unitStats.DisplayName;
    }

    private string BuildUnitStatsHintLine(InspectorUnitStats? unitStats)
    {
        if (unitStats is null)
        {
            return string.Empty;
        }

        var parts = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(unitStats.StatusSummary))
        {
            parts.Add(unitStats.StatusSummary);
        }

        parts.Add(Loc.Format("hud.context.vis_format", unitStats.VisionRadius));
        if (unitStats.CombatStrength.HasValue)
        {
            parts.Add(Loc.Format("hud.context.str_format", unitStats.CombatStrength.Value));
        }

        string baseLine = string.Join(" · ", parts);
        if (unitStats.StealthLevel > 0 || unitStats.DetectionLevel > 0)
        {
            return Loc.Format("inspector.planet.stealth_info", baseLine, unitStats.StealthLevel, unitStats.DetectionLevel);
        }

        return baseLine;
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
