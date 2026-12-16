using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private const double SpaceHexRadius = 1.15;
    private const double HyperlaneMaxDistanceSquared = 120.0;

    private SelectionInspectorSnapshot InspectGalaxy(
        MultiScaleCampaignSession campaign,
        HexCoord? selectedCoord,
        bool isFogEnabled,
        int? selectedSpaceUnitId,
        string settlementSummary,
        string? statusNotice)
    {
        GalaxyTurnSession galSession = campaign.GalaxySession;
        GalaxyMap galMap = galSession.Map;
        string activePlanetName = ResolveActivePlanetName(campaign);

        SpaceUnitState? explicitUnit = ResolveSpaceUnit(galSession.Units, selectedSpaceUnitId);
        HexCoord resolvedCoord = selectedCoord ?? explicitUnit?.Position ?? campaign.ActiveStarSystemCoord;

        if (!TryResolveCanonicalCoord(galMap.Dimensions, resolvedCoord, out HexCoord canonicalCoord))
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.Galaxy,
                Title: _localization.Get("inspector.galaxy.title"),
                Subtitle: campaign.Universe.Name,
                CoordBadge: "--",
                SummaryLine: _localization.Get("inspector.galaxy.empty_summary"),
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: _localization.Format("inspector.galaxy.hint_empty", activePlanetName),
                StatusNotice: statusNotice);
        }

        (int col, int row) = canonicalCoord.ToOffset();
        string coordBadge = FormatOffset(col, row);
        GalacticQuadrant quadrant = galMap.GetQuadrant(canonicalCoord);
        string quadrantLabel = _localization.GetQuadrantName(quadrant);
        VisibilityState vis = isFogEnabled
            ? (galMap.TryResolveStarSystemAnchor(canonicalCoord, out HexCoord visAnchor)
                ? ResolveFootprintBestVisibility(galMap, visAnchor)
                : galMap.Fog.GetVisibility(col, row))
            : VisibilityState.Visible;

        if (vis == VisibilityState.Unexplored)
        {
            string sectorNote = _localization.Get("inspector.galaxy.deep_fog");
            string telemetryNote = _localization.Get("inspector.galaxy.no_hyperlane");
            return new SelectionInspectorSnapshot(
                Scale: MapScale.Galaxy,
                Title: _localization.Get("inspector.galaxy.unexplored_title"),
                Subtitle: _localization.Format("inspector.galaxy.unexplored_subtitle", campaign.Universe.Name),
                CoordBadge: coordBadge,
                SummaryLine: _localization.Get("inspector.galaxy.unexplored_summary"),
                IsUnexplored: true,
                SettlementSummary: settlementSummary,
                Properties:
                [
                    new(PropLabel("Visibility"), _localization.Get("inspector.planet.unexplored_val"), InspectorPropertyTone.Muted, telemetryNote),
                    new(PropLabel("Quadrant"), quadrantLabel, InspectorPropertyTone.AccentCyan, sectorNote),
                ],
                UnitStats: null,
                ControlsHint: _localization.Format("inspector.galaxy.hint_empty", activePlanetName),
                StatusNotice: statusNotice,
                HeaderTooltip: string.Create(CultureInfo.InvariantCulture, $"{sectorNote} · {telemetryNote}"));
        }

        SpaceObjectKind obj = galMap.GetObject(col, row);
        SpaceUnitState? unitAtCoord = ResolveSpaceUnitAtCoord(galSession.Units, canonicalCoord, explicitUnit);
        InspectorUnitStats? unitStats = BuildSpaceUnitStats(
            galSession.ContentCatalog,
            unitAtCoord,
            explicitUnit,
            canLand: false,
            isAtJumpGate: obj == SpaceObjectKind.StarSystem);

        var properties = new List<InspectorPropertyEntry>(6);
        string title;
        string subtitle;
        string summary;
        string? headerDetail = null;

        if (obj == SpaceObjectKind.StarSystem)
        {
            HexCoord systemAnchor = galMap.TryResolveStarSystemAnchor(canonicalCoord, out HexCoord resolvedAnchor)
                ? resolvedAnchor
                : canonicalCoord;
            StarSystem? system = campaign.Universe.FindStarSystem(systemAnchor);
            bool isMultiTile = system?.IsMultiTile ?? galMap.IsMultiTileStarSystem(systemAnchor);
            if (unitAtCoord is null && isMultiTile)
            {
                unitAtCoord = ResolveSpaceUnitOnFootprint(galSession.Units, galMap.GetStarSystemFootprint(systemAnchor), explicitUnit);
                unitStats = BuildSpaceUnitStats(
                    galSession.ContentCatalog,
                    unitAtCoord,
                    explicitUnit,
                    canLand: false,
                    isAtJumpGate: true);
            }

            bool isHome = systemAnchor == galMap.HomeSystemCoord;
            bool isVisited = galSession.VisitedStarSystems.TryGetValue(systemAnchor, out StarSystemTurnSession? visitedSys);
            bool isSimRevealed = IsFootprintRevealed(galMap, systemAnchor);

            (int anchorCol, int anchorRow) = systemAnchor.ToOffset();
            string sysName = system?.Name ?? (isHome ? "Sol" : _localization.Format("inspector.galaxy.sector_name", anchorCol, anchorRow));
            int sunCount = system?.Suns.Count ?? 1;
            Sun? primarySun = system?.PrimarySun;
            int planetCount = system?.Planets.Count ?? 0;

            string spectralName = primarySun is not null
                ? _localization.GetSpectralClassName(primarySun.SpectralClass)
                : _localization.GetSpectralClassName(SunSpectralClass.ClassG);
            string primarySunText = primarySun is not null
                ? string.Create(CultureInfo.InvariantCulture, $"{spectralName} ({_localization.GetStarColorName(primarySun.Color)} · {_localization.GetStarSizeName(primarySun.Size)})")
                : string.Create(CultureInfo.InvariantCulture, $"{spectralName} ({_localization.GetStarColorName(StarColor.Yellow)} · {_localization.GetStarSizeName(StarSize.Small)})");

            string hyperlaneText = ResolveVisibleHyperlaneSummary(campaign, galMap, systemAnchor, isFogEnabled);
            string statusText;
            InspectorPropertyTone statusTone;
            if (isHome)
            {
                int totalColonies = 1 + (visitedSys?.ColonizedPlanets.Count ?? 0);
                statusText = totalColonies == 1
                    ? _localization.Format("inspector.galaxy.home_colony_1", totalColonies)
                    : _localization.Format("inspector.galaxy.home_colony_n", totalColonies);
                statusTone = InspectorPropertyTone.Positive;
            }
            else if (isVisited && visitedSys is not null)
            {
                statusText = visitedSys.ColonizedPlanets.Count > 0
                    ? _localization.Format("inspector.galaxy.surveyed_colonies", visitedSys.ColonizedPlanets.Count)
                    : _localization.Get("inspector.galaxy.surveyed_uncolonized");
                statusTone = InspectorPropertyTone.Positive;
            }
            else if (isSimRevealed)
            {
                statusText = _localization.Get("inspector.galaxy.revealed_unvisited");
                statusTone = InspectorPropertyTone.AccentBrass;
            }
            else
            {
                statusText = _localization.Get("inspector.starsys.drill_locked");
                statusTone = InspectorPropertyTone.Muted;
            }

            string drillDownText = isSimRevealed
                ? _localization.Get("inspector.starsys.drill_ready")
                : _localization.Get("inspector.starsys.drill_locked");

            string sunWord = sunCount == 1
                ? _localization.Get("inspector.galaxy.sun_singular")
                : _localization.Get("inspector.galaxy.sun_plural");
            string designationText = isHome
                ? _localization.Get("inspector.galaxy.home_beacon")
                : isMultiTile
                    ? _localization.Get("inspector.galaxy.supergiant_beacon")
                    : _localization.Get("inspector.galaxy.foreign_system");

            title = sysName;
            subtitle = isHome
                ? _localization.Get("inspector.galaxy.home_subtitle")
                : isMultiTile
                    ? _localization.Get("inspector.galaxy.supergiant_subtitle")
                    : string.Create(CultureInfo.InvariantCulture, $"{designationText} · {statusText}");
            summary = isSimRevealed
                ? _localization.Format("inspector.galaxy.summary_ready", sysName, sunCount, sunWord, planetCount)
                : _localization.Format("inspector.galaxy.summary_locked", sysName, sunCount, sunWord, planetCount);
            headerDetail = string.Create(CultureInfo.InvariantCulture, $"{designationText}\n{statusText}");

            properties.Add(new(PropLabel("Quadrant"), quadrantLabel, InspectorPropertyTone.AccentCyan, designationText));
            properties.Add(new(PropLabel("Suns"), string.Create(CultureInfo.InvariantCulture, $"{sunCount} · {spectralName}"), InspectorPropertyTone.AccentBrass, string.Create(CultureInfo.InvariantCulture, $"{sunCount} {sunWord} · {primarySunText}")));
            properties.Add(new(PropLabel("Planets"), _localization.Format("inspector.galaxy.planets_short", planetCount), statusTone, string.Create(CultureInfo.InvariantCulture, $"{_localization.Format("inspector.galaxy.planets_moons", planetCount)} — {statusText}")));
            properties.Add(new(PropLabel("Hyperlanes"), hyperlaneText, InspectorPropertyTone.AccentCyan, statusText));
            properties.Add(new(PropLabel("DrillDown"), drillDownText, isSimRevealed ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted, statusText));
        }
        else if (obj == SpaceObjectKind.JumpGate)
        {
            string hyperlaneText = ResolveVisibleHyperlaneSummary(campaign, galMap, canonicalCoord, isFogEnabled);
            string roleText = _localization.Get("inspector.galaxy.jump_gate_role");
            title = _localization.Get("inspector.galaxy.jump_gate_title");
            subtitle = _localization.Format("inspector.galaxy.jump_gate_sub", campaign.Universe.Name);
            summary = _localization.Get("inspector.galaxy.jump_gate_sum");
            headerDetail = roleText;
            properties.Add(new(PropLabel("Quadrant"), quadrantLabel, InspectorPropertyTone.AccentCyan, roleText));
            properties.Add(new(PropLabel("Hyperlanes"), hyperlaneText, InspectorPropertyTone.AccentCyan, roleText));
            properties.Add(new(PropLabel("Traversal"), _localization.Get("inspector.starsys.passable_1mp"), InspectorPropertyTone.Positive));
        }
        else if (obj == SpaceObjectKind.Nebula)
        {
            string sectorNote = _localization.Format("inspector.galaxy.nebula_sector", coordBadge);
            title = _localization.Get("inspector.galaxy.nebula_title");
            subtitle = _localization.Format("inspector.galaxy.nebula_sub", campaign.Universe.Name);
            summary = _localization.Get("inspector.galaxy.nebula_sum");
            headerDetail = sectorNote;
            properties.Add(new(PropLabel("Quadrant"), quadrantLabel, InspectorPropertyTone.AccentCyan, sectorNote));
            properties.Add(new(PropLabel("Traversal"), _localization.Get("inspector.starsys.passable_1mp"), InspectorPropertyTone.Positive, sectorNote));
        }
        else
        {
            string sectorNote = _localization.Format("inspector.galaxy.void_sector", coordBadge);
            string traversalNote = _localization.Get("inspector.starsys.passable_1mp");
            title = _localization.Get("inspector.galaxy.title");
            subtitle = _localization.Format("inspector.galaxy.void_sub", campaign.Universe.Name);
            summary = _localization.Format("inspector.galaxy.void_sum", coordBadge);
            headerDetail = string.Create(CultureInfo.InvariantCulture, $"{sectorNote} · {traversalNote}");
            properties.Add(new(PropLabel("Quadrant"), quadrantLabel, InspectorPropertyTone.AccentCyan, sectorNote));
            properties.Add(new(
                PropLabel("Visibility"),
                vis == VisibilityState.Visible
                    ? _localization.Get("inspector.starsys.vis_active")
                    : _localization.Get("inspector.galaxy.vis_surveyed"),
                vis == VisibilityState.Visible ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted,
                traversalNote));
        }

        if (unitStats is not null)
        {
            properties.Add(new(
                PropLabel("Fleet"),
                string.Create(CultureInfo.InvariantCulture, $"{unitStats.OwnerDisplay} · {unitStats.DisplayName} ({unitStats.StatusSummary}) · {_localization.Format("hud.context.vis_format", unitStats.VisionRadius)}"),
                unitStats.IsPlayerOwned ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Warning));
        }

        string headerTooltip = string.IsNullOrWhiteSpace(headerDetail)
            ? string.Create(CultureInfo.InvariantCulture, $"{subtitle}\n{summary}")
            : string.Create(CultureInfo.InvariantCulture, $"{subtitle}\n{headerDetail}\n{summary}");

        return new SelectionInspectorSnapshot(
            Scale: MapScale.Galaxy,
            Title: title,
            Subtitle: subtitle,
            CoordBadge: coordBadge,
            SummaryLine: summary,
            IsUnexplored: false,
            SettlementSummary: settlementSummary,
            Properties: properties,
            UnitStats: unitStats,
            ControlsHint: _localization.Format("inspector.galaxy.hint_main", activePlanetName),
            StatusNotice: statusNotice,
            HeaderTooltip: headerTooltip);
    }

    private static SpaceUnitState? ResolveSpaceUnit(IReadOnlyList<SpaceUnitState> units, int? unitId)
    {
        if (!unitId.HasValue)
        {
            return null;
        }

        foreach (SpaceUnitState unit in units)
        {
            if (unit.Id == unitId.Value)
            {
                return unit;
            }
        }

        return null;
    }

    private static SpaceUnitState? ResolveSpaceUnitAtCoord(
        IReadOnlyList<SpaceUnitState> units,
        HexCoord coord,
        SpaceUnitState? explicitUnit)
    {
        if (explicitUnit is not null && explicitUnit.Position == coord)
        {
            return explicitUnit;
        }

        foreach (SpaceUnitState unit in units)
        {
            if (unit.Position == coord)
            {
                return unit;
            }
        }

        return null;
    }

    private static SpaceUnitState? ResolveSpaceUnitOnFootprint(
        IReadOnlyList<SpaceUnitState> units,
        IReadOnlyList<HexCoord> footprint,
        SpaceUnitState? explicitUnit)
    {
        if (explicitUnit is not null)
        {
            foreach (HexCoord tile in footprint)
            {
                if (explicitUnit.Position == tile)
                {
                    return explicitUnit;
                }
            }
        }

        foreach (HexCoord tile in footprint)
        {
            foreach (SpaceUnitState unit in units)
            {
                if (unit.Position == tile)
                {
                    return unit;
                }
            }
        }

        return null;
    }

    private static bool IsFootprintRevealed(GalaxyMap galMap, HexCoord anchorCoord) =>
        ResolveFootprintBestVisibility(galMap, anchorCoord) != VisibilityState.Unexplored;

    private static VisibilityState ResolveFootprintBestVisibility(GalaxyMap galMap, HexCoord anchorCoord)
    {
        var best = VisibilityState.Unexplored;
        foreach (HexCoord tile in galMap.GetStarSystemFootprint(anchorCoord))
        {
            VisibilityState state = galMap.Fog.GetVisibility(tile);
            if (state == VisibilityState.Visible)
            {
                return VisibilityState.Visible;
            }

            if (state == VisibilityState.Explored)
            {
                best = VisibilityState.Explored;
            }
        }

        return best;
    }

    private InspectorUnitStats? BuildSpaceUnitStats(
        Civitas.Core.Catalogs.IGameContentCatalog? contentCatalog,
        SpaceUnitState? unit,
        SpaceUnitState? explicitUnit,
        bool canLand,
        bool isAtJumpGate)
    {
        if (unit is null)
        {
            return null;
        }

        bool isPlayer = string.Equals(unit.OwnerCivId, SpaceUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
        string ownerDisplay = isPlayer ? _localization.Get("inspector.space_unit.player_fleet") : unit.OwnerCivId;
        bool isSelected = explicitUnit is not null && explicitUnit.Id == unit.Id;
        string status = unit.IsDeployed
            ? _localization.Get("inspector.space_unit.deployed")
            : unit.AutoExplore
                ? _localization.Get("inspector.space_unit.auto_on")
                : _localization.Get("inspector.space_unit.manual");
        string primaryHint = !isPlayer
            ? _localization.Get("inspector.space_unit.foreign")
            : unit.Kind == SpaceUnitKind.SensorBuoy && !unit.IsDeployed
                ? _localization.Get("inspector.space_unit.deploy")
                : unit.Kind == SpaceUnitKind.MiningVessel
                    ? _localization.Get("inspector.space_unit.mine")
                    : canLand
                        ? _localization.Get("inspector.space_unit.land")
                        : isAtJumpGate
                            ? _localization.Get("inspector.space_unit.transit")
                            : _localization.Get("inspector.space_unit.auto");

        return new InspectorUnitStats(
            UnitId: unit.Id,
            DisplayName: _localization.GetSpaceUnitName(contentCatalog, unit.Kind, unit.OwnerCivId, unit.Scale),
            OwnerDisplay: ownerDisplay,
            IsPlayerOwned: isPlayer,
            IsSelected: isSelected,
            MovementPoints: unit.MovementPoints,
            MaxMovementPoints: unit.MaxMovementPoints,
            ActionPoints: null,
            MaxActionPoints: null,
            Health: null,
            MaxHealth: null,
            VisionRadius: unit.VisionRadius,
            CombatStrength: null,
            StealthLevel: 0,
            DetectionLevel: 0,
            IsFortified: false,
            IsStealthed: false,
            AutoExplore: unit.AutoExplore,
            StatusSummary: status,
            PrimaryActionHint: primaryHint,
            SecondaryActionHint: _localization.Get("inspector.space_unit.rmb_move"));
    }

    private string ResolveVisibleHyperlaneSummary(
        MultiScaleCampaignSession campaign,
        GalaxyMap galMap,
        HexCoord sourceCoord,
        bool isFogEnabled)
    {
        HexCoord sourceAnchor = galMap.TryResolveStarSystemAnchor(sourceCoord, out HexCoord resolvedSource)
            ? resolvedSource
            : sourceCoord;
        var revealedNodes = new List<(HexCoord Coord, string Label, double X, double Z)>();
        var seenAnchors = new HashSet<HexCoord>();
        int sourceIndex = -1;

        for (int r = 0; r < galMap.Dimensions.Height; r++)
        {
            for (int c = 0; c < galMap.Dimensions.Width; c++)
            {
                if (isFogEnabled && galMap.Fog.GetVisibility(c, r) == VisibilityState.Unexplored)
                {
                    continue;
                }

                SpaceObjectKind obj = galMap.GetObject(c, r);
                if (obj is not (SpaceObjectKind.StarSystem or SpaceObjectKind.JumpGate))
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(c, r);
                HexCoord nodeCoord = coord;
                double x;
                double z;
                string label;
                if (obj == SpaceObjectKind.StarSystem)
                {
                    nodeCoord = galMap.TryResolveStarSystemAnchor(coord, out HexCoord sysAnchor) ? sysAnchor : coord;
                    if (!seenAnchors.Add(nodeCoord))
                    {
                        continue;
                    }

                    (int ac, int ar) = nodeCoord.ToOffset();
                    label = campaign.Universe.FindStarSystem(nodeCoord)?.Name
                        ?? _localization.Format("inspector.galaxy.sys_short", ac, ar);
                    (float cx, float cz) = ScaleFocusCalculator.GetFootprintCenterXZ(
                        galMap.GetStarSystemFootprint(nodeCoord),
                        (float)SpaceHexRadius);
                    x = cx;
                    z = cz;
                }
                else
                {
                    label = _localization.Format("inspector.galaxy.gate_short", c, r);
                    x = Math.Sqrt(3.0) * (c + ((r & 1) != 0 ? 0.5 : 0.0)) * SpaceHexRadius;
                    z = 1.5 * r * SpaceHexRadius;
                }

                if (nodeCoord == sourceAnchor)
                {
                    sourceIndex = revealedNodes.Count;
                }

                revealedNodes.Add((nodeCoord, label, x, z));
            }
        }

        if (sourceIndex < 0 || revealedNodes.Count <= 1)
        {
            return _localization.Get("inspector.galaxy.links_zero");
        }

        var connectedIndices = new HashSet<int>[revealedNodes.Count];
        for (int i = 0; i < revealedNodes.Count; i++)
        {
            connectedIndices[i] = [];
        }

        for (int i = 0; i < revealedNodes.Count; i++)
        {
            var nodeA = revealedNodes[i];
            for (int j = i + 1; j < revealedNodes.Count; j++)
            {
                var nodeB = revealedNodes[j];
                double dx = nodeB.X - nodeA.X;
                double dz = nodeB.Z - nodeA.Z;
                if ((dx * dx) + (dz * dz) <= HyperlaneMaxDistanceSquared)
                {
                    connectedIndices[i].Add(j);
                    connectedIndices[j].Add(i);
                }
            }
        }

        for (int i = 0; i < revealedNodes.Count; i++)
        {
            if (connectedIndices[i].Count > 0)
            {
                continue;
            }

            var nodeA = revealedNodes[i];
            int bestJ = -1;
            double bestDistSq = double.MaxValue;
            for (int j = 0; j < revealedNodes.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                var nodeB = revealedNodes[j];
                double dx = nodeB.X - nodeA.X;
                double dz = nodeB.Z - nodeA.Z;
                double dSq = (dx * dx) + (dz * dz);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestJ = j;
                }
            }

            if (bestJ >= 0)
            {
                connectedIndices[i].Add(bestJ);
                connectedIndices[bestJ].Add(i);
            }
        }

        var directLinks = new List<string>(connectedIndices[sourceIndex].Count);
        foreach (int targetIdx in connectedIndices[sourceIndex])
        {
            directLinks.Add(revealedNodes[targetIdx].Label);
        }

        directLinks.Sort(StringComparer.Ordinal);

        if (directLinks.Count == 0)
        {
            return _localization.Get("inspector.galaxy.links_zero");
        }

        if (directLinks.Count <= 2)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{directLinks.Count} ({string.Join(", ", directLinks)})");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{directLinks.Count} ({directLinks[0]}, {directLinks[1]}, +{directLinks.Count - 2})");
    }
}
