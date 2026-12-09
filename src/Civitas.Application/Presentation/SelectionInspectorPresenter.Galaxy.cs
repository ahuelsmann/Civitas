using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private const double SpaceHexRadius = 1.15;
    private const double HyperlaneMaxDistanceSquared = 58.0;

    private static SelectionInspectorSnapshot InspectGalaxy(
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
                Title: "Galactic Sector",
                Subtitle: campaign.Universe.Name,
                CoordBadge: "--",
                SummaryLine: "Click any Star System, Jump Gate, or galactic hex to inspect.",
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: string.Create(CultureInfo.InvariantCulture, $"1 {activePlanetName} · 2 System · 3 Galaxy · O Fog · Enter Turn"),
                StatusNotice: statusNotice);
        }

        (int col, int row) = canonicalCoord.ToOffset();
        string coordBadge = FormatOffset(col, row);
        VisibilityState vis = isFogEnabled ? galMap.Fog.GetVisibility(col, row) : VisibilityState.Visible;

        if (vis == VisibilityState.Unexplored)
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.Galaxy,
                Title: "Unexplored Galactic Sector",
                Subtitle: string.Create(CultureInfo.InvariantCulture, $"{campaign.Universe.Name} · Deep Fog"),
                CoordBadge: coordBadge,
                SummaryLine: "Uncharted region beyond active sensor range. Dispatch a Space Probe via Jump Gate.",
                IsUnexplored: true,
                SettlementSummary: settlementSummary,
                Properties:
                [
                    new("Visibility", "Unexplored", InspectorPropertyTone.Muted),
                    new("Sector", "Deep Interstellar Fog", InspectorPropertyTone.Muted),
                    new("Telemetry", "No Hyperlane Lock", InspectorPropertyTone.Muted),
                ],
                UnitStats: null,
                ControlsHint: string.Create(CultureInfo.InvariantCulture, $"1 {activePlanetName} · 2 System · 3 Galaxy · O Fog · Enter Turn"),
                StatusNotice: statusNotice);
        }

        SpaceObjectKind obj = galMap.GetObject(col, row);
        SpaceUnitState? unitAtCoord = ResolveSpaceUnitAtCoord(galSession.Units, canonicalCoord, explicitUnit);
        InspectorUnitStats? unitStats = BuildSpaceUnitStats(
            unitAtCoord,
            explicitUnit,
            canLand: false,
            isAtJumpGate: obj == SpaceObjectKind.StarSystem);

        var properties = new List<InspectorPropertyEntry>(8);
        string title;
        string subtitle;
        string summary;

        if (obj == SpaceObjectKind.StarSystem)
        {
            StarSystem? system = campaign.Universe.FindStarSystem(canonicalCoord);
            bool isHome = canonicalCoord == galMap.HomeSystemCoord;
            bool isVisited = galSession.VisitedStarSystems.TryGetValue(canonicalCoord, out StarSystemTurnSession? visitedSys);
            bool isSimRevealed = galMap.Fog.GetVisibility(col, row) != VisibilityState.Unexplored;

            string sysName = system?.Name ?? (isHome ? "Sol" : string.Create(CultureInfo.InvariantCulture, $"Sector ({col}, {row})"));
            int sunCount = system?.Suns.Count ?? 1;
            Sun? primarySun = system?.PrimarySun;
            int planetCount = system?.Planets.Count ?? 0;

            string primarySunText = primarySun is not null
                ? string.Create(CultureInfo.InvariantCulture, $"{primarySun.SpectralClass.GetDisplayName()} ({primarySun.Color} · {primarySun.Size})")
                : "Class G Yellow Dwarf (Yellow · Small)";

            string hyperlaneText = ResolveVisibleHyperlaneSummary(campaign, galMap, canonicalCoord, isFogEnabled);
            string statusText;
            InspectorPropertyTone statusTone;
            if (isHome)
            {
                int totalColonies = 1 + (visitedSys?.ColonizedPlanets.Count ?? 0);
                statusText = string.Create(CultureInfo.InvariantCulture, $"Homeworld Active · {totalColonies} {(totalColonies == 1 ? "Colony" : "Colonies")}");
                statusTone = InspectorPropertyTone.Positive;
            }
            else if (isVisited && visitedSys is not null)
            {
                statusText = visitedSys.ColonizedPlanets.Count > 0
                    ? string.Create(CultureInfo.InvariantCulture, $"Surveyed · {visitedSys.ColonizedPlanets.Count} Colonies")
                    : "Surveyed · Uncolonized";
                statusTone = InspectorPropertyTone.Positive;
            }
            else if (isSimRevealed)
            {
                statusText = "Revealed · Unvisited";
                statusTone = InspectorPropertyTone.AccentBrass;
            }
            else
            {
                statusText = "Unexplored in Sim (Scout to Enter)";
                statusTone = InspectorPropertyTone.Muted;
            }

            string drillDownText = isSimRevealed
                ? "Double-click or Zoom-In"
                : "Unexplored in Sim (Scout to Enter)";

            title = sysName;
            subtitle = isHome ? "Home Star System (Sol · Outer Arm)" : "Star System";
            summary = isSimRevealed
                ? string.Create(CultureInfo.InvariantCulture, $"{sysName}: {sunCount} {(sunCount == 1 ? "Sun" : "Suns")}, {planetCount} Celestial Bodies. Double-click or Zoom-In to enter.")
                : string.Create(CultureInfo.InvariantCulture, $"{sysName}: {sunCount} {(sunCount == 1 ? "Sun" : "Suns")}, {planetCount} Celestial Bodies. Send a Space Probe to unlock system entry.");

            properties.Add(new("Designation", isHome ? "Sol · Home Beacon" : "Foreign Star System", isHome ? InspectorPropertyTone.AccentBrass : InspectorPropertyTone.Neutral));
            properties.Add(new("Suns", string.Create(CultureInfo.InvariantCulture, $"{sunCount} · {primarySunText}"), InspectorPropertyTone.AccentBrass));
            properties.Add(new("Planets", string.Create(CultureInfo.InvariantCulture, $"{planetCount} Planets & Moons"), InspectorPropertyTone.AccentCyan));
            properties.Add(new("Hyperlanes", hyperlaneText, InspectorPropertyTone.AccentCyan));
            properties.Add(new("Status", statusText, statusTone));
            properties.Add(new("Drill-Down", drillDownText, isSimRevealed ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted));
        }
        else if (obj == SpaceObjectKind.JumpGate)
        {
            string hyperlaneText = ResolveVisibleHyperlaneSummary(campaign, galMap, canonicalCoord, isFogEnabled);
            title = "Galactic Jump Gate";
            subtitle = string.Create(CultureInfo.InvariantCulture, $"{campaign.Universe.Name} · Corridor Relay");
            summary = "Deep-space transit beacon bridging nearby star systems.";
            properties.Add(new("Role", "Interstellar Relay Gate", InspectorPropertyTone.AccentCyan));
            properties.Add(new("Hyperlanes", hyperlaneText, InspectorPropertyTone.AccentCyan));
            properties.Add(new("Traversal", "Passable (1 MP)", InspectorPropertyTone.Positive));
        }
        else if (obj == SpaceObjectKind.Nebula)
        {
            title = "Galactic Nebula";
            subtitle = string.Create(CultureInfo.InvariantCulture, $"{campaign.Universe.Name} · Dust Cloud");
            summary = "Dense interstellar gas and plasma nebula.";
            properties.Add(new("Sector", string.Create(CultureInfo.InvariantCulture, $"Nebula at {coordBadge}"), InspectorPropertyTone.Neutral));
            properties.Add(new("Traversal", "Passable (1 MP)", InspectorPropertyTone.Positive));
        }
        else
        {
            title = "Galactic Sector";
            subtitle = string.Create(CultureInfo.InvariantCulture, $"{campaign.Universe.Name} · Interstellar Space");
            summary = string.Create(CultureInfo.InvariantCulture, $"Deep galactic void at {coordBadge}.");
            properties.Add(new("Sector", string.Create(CultureInfo.InvariantCulture, $"Sector {coordBadge}"), InspectorPropertyTone.Neutral));
            properties.Add(new("Traversal", "Passable (1 MP)", InspectorPropertyTone.Positive));
            properties.Add(new("Visibility", vis == VisibilityState.Visible ? "Active Sensor Range" : "Surveyed Sector", vis == VisibilityState.Visible ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted));
        }

        if (unitStats is not null)
        {
            properties.Add(new(
                "Fleet",
                string.Create(CultureInfo.InvariantCulture, $"{unitStats.OwnerDisplay} · {unitStats.DisplayName} ({unitStats.StatusSummary}) · Vis {unitStats.VisionRadius}"),
                unitStats.IsPlayerOwned ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Warning));
        }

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
            ControlsHint: string.Create(CultureInfo.InvariantCulture, $"1 {activePlanetName} · 2 System · 3 Galaxy · X Auto · J Enter System · Enter Turn"),
            StatusNotice: statusNotice);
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

    private static InspectorUnitStats? BuildSpaceUnitStats(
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
        string ownerDisplay = isPlayer ? "Player Fleet" : unit.OwnerCivId;
        bool isSelected = explicitUnit is not null && explicitUnit.Id == unit.Id;
        string status = unit.AutoExplore ? "Auto-Explore ON" : "Manual Control";
        string primaryHint = !isPlayer
            ? "Foreign Fleet"
            : canLand
                ? "Land Colony [L]"
                : isAtJumpGate
                    ? "Transit Gate [J]"
                    : "Auto-Explore [X]";

        return new InspectorUnitStats(
            UnitId: unit.Id,
            DisplayName: unit.Kind.GetDisplayName(),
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
            SecondaryActionHint: "RMB Drag Move");
    }

    private static string ResolveVisibleHyperlaneSummary(
        MultiScaleCampaignSession campaign,
        GalaxyMap galMap,
        HexCoord sourceCoord,
        bool isFogEnabled)
    {
        var revealedNodes = new List<(HexCoord Coord, string Label, double X, double Z)>();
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
                string label = obj == SpaceObjectKind.StarSystem
                    ? (campaign.Universe.FindStarSystem(coord)?.Name ?? string.Create(CultureInfo.InvariantCulture, $"Sys ({c},{r})"))
                    : string.Create(CultureInfo.InvariantCulture, $"Gate ({c},{r})");

                double x = Math.Sqrt(3.0) * (c + ((r & 1) != 0 ? 0.5 : 0.0)) * SpaceHexRadius;
                double z = 1.5 * r * SpaceHexRadius;

                if (coord == sourceCoord)
                {
                    sourceIndex = revealedNodes.Count;
                }

                revealedNodes.Add((coord, label, x, z));
            }
        }

        if (sourceIndex < 0 || revealedNodes.Count <= 1)
        {
            return "0 Revealed Links";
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
            return "0 Revealed Links";
        }

        if (directLinks.Count <= 2)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{directLinks.Count} ({string.Join(", ", directLinks)})");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{directLinks.Count} ({directLinks[0]}, {directLinks[1]}, +{directLinks.Count - 2})");
    }
}
