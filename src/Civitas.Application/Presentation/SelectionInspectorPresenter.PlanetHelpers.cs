using System.Globalization;
using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private static string FormatPassabilityAndDefense(TerrainKind terrain, bool hasRoad)
    {
        int defBonus = GetTerrainDefenseBonus(terrain);
        string defSuffix = defBonus > 0
            ? string.Create(CultureInfo.InvariantCulture, $" · +{defBonus} DEF")
            : string.Empty;

        if (!terrain.IsPassableByLandUnit())
        {
            return terrain.IsWaterTerrain()
                ? "Impassable (Marine)"
                : "Impassable";
        }

        return hasRoad
            ? string.Create(CultureInfo.InvariantCulture, $"Passable ({terrain.GetMovementCost()} MP · Road Stride{defSuffix})")
            : string.Create(CultureInfo.InvariantCulture, $"Passable ({terrain.GetMovementCost()} MP{defSuffix})");
    }

    private static int GetTerrainDefenseBonus(TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Hills => 3,
            TerrainKind.Forest or TerrainKind.Jungle => 2,
            TerrainKind.Marsh or TerrainKind.DesertDunes => 1,
            _ => 0,
        };

    private static ResourceYield CalculateFogSafeTileYield(
        PlanetTurnSession session,
        PlanetBodyKind bodyKind,
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        TileImprovementKind improvement,
        HexCoord coord,
        bool hasVisibleVolcanicAsh,
        bool includeLiveWeather,
        out string breakdown)
    {
        ResourceYield baseYield = PlanetTurnSession.GetTerrainBaseYield(terrain);
        ResourceYield total = baseYield;
        var sources = new List<string>(5);

        if (baseYield != ResourceYield.Zero)
        {
            sources.Add(string.Create(CultureInfo.InvariantCulture, $"Base {FormatStandardYield(baseYield)}"));
        }

        if (deposit is { } dep)
        {
            bool needsSpaceport = dep.RequiresSpaceport || dep.Kind.IsSpace();
            if (!needsSpaceport || session.HasSpaceport)
            {
                ResourceYield depYield = dep.ToYield();
                total = total.Add(depYield);
                sources.Add(string.Create(CultureInfo.InvariantCulture, $"Dep {FormatStandardYield(depYield)}"));
            }
        }

        if (improvement != TileImprovementKind.None)
        {
            ResourceYield impBonus = TileImprovementCatalog.GetYieldBonus(improvement, terrain, deposit);
            total = total.Add(impBonus);
            if (impBonus != ResourceYield.Zero)
            {
                sources.Add(string.Create(CultureInfo.InvariantCulture, $"{improvement.GetDisplayName()} {FormatStandardYield(impBonus)}"));
            }
        }

        if (hasVisibleVolcanicAsh)
        {
            total = total.Add(new ResourceYield(food: 1));
            sources.Add("Ash +1F");
        }

        if (includeLiveWeather && bodyKind.SupportsWeather())
        {
            WeatherKind weather = session.GetWeatherAt(coord);
            if (weather != WeatherKind.Clear && !(weather == WeatherKind.RainCloud && !terrain.IsPassableByLandUnit()))
            {
                total = WeatherSimulation.ApplyWeatherToTileYield(total, weather, session.HasSpaceEraUnlocked());
                sources.Add(weather.GetDisplayName());
            }
        }

        breakdown = sources.Count > 0 ? string.Join(", ", sources) : "No Base Yield";
        return total;
    }

    private static PlanetaryUnitState? ResolveExplicitPlayerUnit(PlanetTurnSession session, int? selectedPlanetUnitId)
    {
        if (!selectedPlanetUnitId.HasValue)
        {
            return null;
        }

        return session.TryGetUnit(selectedPlanetUnitId.Value, out PlanetaryUnitState? unit) &&
               unit.IsAlive &&
               string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal)
            ? unit
            : null;
    }

    private static (PlanetaryUnitState? Unit, int PlayerStackCount) ResolveDisplayUnitAtCoord(
        PlanetTurnSession session,
        HexCoord coord,
        PlanetaryUnitState? explicitUnit,
        bool isFogEnabled,
        VisibilityState vis)
    {
        int playerStackCount = 0;
        PlanetaryUnitState? firstPlayerUnit = null;
        PlanetaryUnitState? visibleRivalUnit = null;

        foreach (PlanetaryUnitState unit in session.Units)
        {
            if (!unit.IsAlive || unit.Position != coord)
            {
                continue;
            }

            if (string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                playerStackCount++;
                firstPlayerUnit ??= unit;
            }
            else if (visibleRivalUnit is null && (!isFogEnabled || (vis == VisibilityState.Visible && !unit.IsStealthed)))
            {
                visibleRivalUnit = unit;
            }
        }

        if (explicitUnit is not null && explicitUnit.Position == coord)
        {
            return (explicitUnit, playerStackCount);
        }

        if (firstPlayerUnit is not null)
        {
            return (firstPlayerUnit, playerStackCount);
        }

        return (visibleRivalUnit, 0);
    }

    private static InspectorUnitStats? BuildPlanetUnitStats(
        PlanetTurnSession session,
        PlanetaryUnitState? unit,
        int playerStackCount,
        PlanetaryUnitState? explicitUnit,
        bool isSettlerSelected)
    {
        if (unit is null)
        {
            return null;
        }

        bool isPlayer = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
        bool isSelected = isPlayer &&
            ((explicitUnit is not null && explicitUnit.Id == unit.Id) ||
             (unit.Kind == UnitKind.Settler && isSettlerSelected));

        string ownerDisplay = isPlayer
            ? "Player"
            : ResolveRivalNameByCivId(session, unit.OwnerCivId);

        var tags = new List<string>(4);
        if (unit.IsFortified) tags.Add("Fortified");
        if (unit.IsStealthed) tags.Add("Stealthed");
        if (unit.BorderDefenseBonus > 0) tags.Add(string.Create(CultureInfo.InvariantCulture, $"Patrol +{unit.BorderDefenseBonus}"));
        if (playerStackCount > 1) tags.Add(string.Create(CultureInfo.InvariantCulture, $"Stack {playerStackCount}"));
        string statusSummary = tags.Count > 0 ? string.Join(", ", tags) : "Ready";

        UnitSpec spec = unit.Spec;
        string primaryHint = isPlayer
            ? string.Create(CultureInfo.InvariantCulture, $"{spec.PrimaryActionKind.GetDisplayName()} [E]")
            : "Hostile / Rival Unit";
        string? secondaryHint = isPlayer && unit.Kind == UnitKind.RoadBuilder
            ? "Improve [I] · Terraform [M]"
            : isPlayer && unit.Kind == UnitKind.Settler
                ? "Settle [B]"
                : null;

        return new InspectorUnitStats(
            UnitId: unit.Id,
            DisplayName: spec.DisplayName,
            OwnerDisplay: ownerDisplay,
            IsPlayerOwned: isPlayer,
            IsSelected: isSelected,
            MovementPoints: unit.MovementPoints,
            MaxMovementPoints: unit.MaxMovementPoints,
            ActionPoints: unit.ActionPoints,
            MaxActionPoints: unit.MaxActionPoints,
            Health: unit.Health,
            MaxHealth: PlanetaryUnitState.MaxHealth,
            VisionRadius: unit.VisionRadius,
            CombatStrength: spec.CombatStrength,
            StealthLevel: spec.StealthLevel,
            DetectionLevel: spec.DetectionLevel,
            IsFortified: unit.IsFortified,
            IsStealthed: unit.IsStealthed,
            AutoExplore: false,
            StatusSummary: statusSummary,
            PrimaryActionHint: primaryHint,
            SecondaryActionHint: secondaryHint);
    }

    private static string ResolveRivalNameByCivId(PlanetTurnSession session, string civId)
    {
        foreach (RivalNationState rival in session.RivalNations)
        {
            if (string.Equals(rival.CivilizationId, civId, StringComparison.Ordinal))
            {
                return rival.Name;
            }
        }

        return civId;
    }

    private static SpecializedSiteState? FindVisibleSpecializedSiteAt(
        PlanetTurnSession session,
        HexCoord coord,
        bool isFogEnabled)
    {
        IReadOnlyList<SpecializedSiteState> sites = isFogEnabled
            ? session.Sites.GetSitesVisibleTo(
                PlanetTurnSession.PlayerCivilizationId,
                session.Fog,
                session.HasPlayerCounterIntelligence)
            : session.Sites.AllSites;

        foreach (SpecializedSiteState site in sites)
        {
            if (site.Position == coord)
            {
                return site;
            }
        }

        return null;
    }

    private static RivalNationState? ResolveRivalAt(
        PlanetTurnSession session,
        HexCoord coord,
        VisibilityState vis,
        out string? structureLabel)
    {
        foreach (RivalNationState rival in session.RivalNations)
        {
            if (vis == VisibilityState.Visible && rival.SettlerPosition == coord)
            {
                structureLabel = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Settler ({rival.Strategy.GetDisplayName()})");
                return rival;
            }

            if (rival.CityPositions.Contains(coord))
            {
                structureLabel = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} City ({rival.Strategy.GetDisplayName()})");
                return rival;
            }

            if (rival.CampPositions.Contains(coord))
            {
                structureLabel = string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Camp ({rival.Strategy.GetDisplayName()})");
                return rival;
            }
        }

        structureLabel = null;
        return null;
    }

    private static (string Text, InspectorPropertyTone Tone) FormatPlanetWeather(
        PlanetTurnSession session,
        PlanetBodyKind bodyKind,
        TerrainKind terrain,
        HexCoord coord,
        VisibilityState vis)
    {
        if (!bodyKind.SupportsWeather())
        {
            return ("Airless / No Weather", InspectorPropertyTone.Muted);
        }

        if (vis != VisibilityState.Visible)
        {
            return ("Out of Sight (Explored)", InspectorPropertyTone.Muted);
        }

        WeatherCell cell = session.GetWeatherCellAt(coord);
        if (!cell.IsActive)
        {
            return ("Clear Skies", InspectorPropertyTone.Neutral);
        }

        string effect = cell.Kind == WeatherKind.RainCloud && !terrain.IsPassableByLandUnit()
            ? (terrain.IsWaterTerrain() ? "No water irrigation" : "No irrigation")
            : cell.Kind.GetEffectSummary(session.HasSpaceEraUnlocked());
        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"{cell.Kind.GetDisplayName()} ({effect}, {cell.RemainingTurns}t)");
        InspectorPropertyTone tone = cell.Kind == WeatherKind.Tornado
            ? InspectorPropertyTone.Warning
            : InspectorPropertyTone.AccentCyan;
        return (text, tone);
    }

    private static (string Text, InspectorPropertyTone Tone) FormatTerritoryAndBorder(
        PlanetTurnSession session,
        HexCoord coord,
        TileBorderState borderState,
        SpecializedSiteState? visibleSite,
        SettlementStage settlementStage,
        RivalNationState? rivalOwner)
    {
        bool isRivalBorder = session.IsRivalBorderTile(coord);
        string owner = settlementStage != SettlementStage.None ||
                       (visibleSite is not null && string.Equals(visibleSite.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal))
            ? "Player"
            : rivalOwner is not null
                ? rivalOwner.Name
                : isRivalBorder
                    ? ResolveRivalBorderOwnerName(session, coord)
                    : borderState.IsBorderTile
                        ? "Player"
                        : "Unclaimed";

        if (borderState.IsCrossing)
        {
            string regime = borderState.CrossingRegime?.ToString() ?? "Standard";
            return (string.Create(CultureInfo.InvariantCulture, $"{owner} · Crossing ({regime})"), InspectorPropertyTone.AccentCyan);
        }

        if (borderState.IsBorderTile)
        {
            return (string.Create(CultureInfo.InvariantCulture, $"{owner} ({borderState.Kind})"), InspectorPropertyTone.AccentCyan);
        }

        if (!string.Equals(owner, "Unclaimed", StringComparison.Ordinal))
        {
            return (string.Create(CultureInfo.InvariantCulture, $"{owner} Territory"), string.Equals(owner, "Player", StringComparison.Ordinal) ? InspectorPropertyTone.Positive : InspectorPropertyTone.Warning);
        }

        return ("Unclaimed Frontier", InspectorPropertyTone.Muted);
    }

    private static string ResolveRivalBorderOwnerName(PlanetTurnSession session, HexCoord coord)
    {
        foreach (RivalNationState rival in session.RivalNations)
        {
            if (rival.OwnedBorderCoords.Contains(coord))
            {
                return rival.Name;
            }
        }

        return "Rival Polity";
    }

    private static void AppendSiteOrSettlementProperties(
        PlanetTurnSession session,
        HexCoord coord,
        SpecializedSiteState? visibleSite,
        SettlementStage settlementStage,
        string? rivalStructureLabel,
        List<InspectorPropertyEntry> properties)
    {
        if (visibleSite is not null)
        {
            SpecializedSiteSpec siteSpec = SpecializedSiteCatalog.GetSpec(visibleSite.Kind);
            ResourceYield siteYield = session.CalculateSpecializedSiteYield(coord);
            string role = visibleSite.IsConcealed
                ? string.Create(CultureInfo.InvariantCulture, $"{siteSpec.DisplayName} [Classified]")
                : siteSpec.DisplayName;
            string popTag = session.TryGetCityMap(coord, out CityMap? siteCityMap)
                ? string.Create(CultureInfo.InvariantCulture, $" · Pop {siteCityMap.Population:N0}")
                : string.Empty;
            string stats = string.Create(
                CultureInfo.InvariantCulture,
                $"{FormatStandardYield(siteYield)}{popTag} · Def +{siteSpec.DefenseBonus} · Vis {siteSpec.VisionRadius}");
            if (siteSpec.UpgradeTarget is { } nextKind)
            {
                stats = string.Create(CultureInfo.InvariantCulture, $"{stats} · Next: {nextKind.GetDisplayName()} [U]");
            }

            properties.Add(new("Site", string.Create(CultureInfo.InvariantCulture, $"{visibleSite.Name} ({role})"), InspectorPropertyTone.AccentBrass));
            properties.Add(new("Site Stats", stats, InspectorPropertyTone.Positive));
            return;
        }

        if (settlementStage != SettlementStage.None)
        {
            ResourceYield setYield = session.CalculateSettlementYield(coord);
            string stageName = settlementStage == SettlementStage.City ? "Ancient City" : "Pioneer Camp";
            string popSuffix = session.TryGetCityMap(coord, out CityMap? cityMap)
                ? string.Create(CultureInfo.InvariantCulture, $"Pop {cityMap.Population:N0}")
                : string.Create(CultureInfo.InvariantCulture, $"Vis {(settlementStage == SettlementStage.City ? 3 : 2)}");
            properties.Add(new("Settlement", string.Create(CultureInfo.InvariantCulture, $"{stageName} ({popSuffix})"), InspectorPropertyTone.AccentBrass));
            properties.Add(new("City Yield", string.Create(CultureInfo.InvariantCulture, $"{FormatStandardYield(setYield, includeZero: true)} · City [0]"), InspectorPropertyTone.Positive));
            return;
        }

        if (!string.IsNullOrWhiteSpace(rivalStructureLabel))
        {
            properties.Add(new("Polity", rivalStructureLabel, InspectorPropertyTone.Warning));
        }
    }

    private static (string Title, string Subtitle, string Summary) BuildPlanetHeaderAndSummary(
        string planetName,
        string terrainLabel,
        string passabilityText,
        InspectorUnitStats? unitStats,
        SpecializedSiteState? visibleSite,
        SettlementStage settlementStage,
        string? rivalStructureLabel,
        TileBorderState borderState,
        string? statusNotice)
    {
        if (unitStats is not null)
        {
            string selTag = unitStats.IsSelected ? " (Selected)" : string.Empty;
            string statusTag = string.Equals(unitStats.StatusSummary, "Ready", StringComparison.Ordinal)
                ? string.Empty
                : string.Create(CultureInfo.InvariantCulture, $" [{unitStats.StatusSummary}]");
            string title = string.Create(CultureInfo.InvariantCulture, $"{unitStats.DisplayName}{selTag}{statusTag}");
            string subtitle = string.Create(CultureInfo.InvariantCulture, $"{planetName} · {unitStats.OwnerDisplay}");
            string summary = string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passabilityText} · {unitStats.PrimaryActionHint}");
            if (!string.IsNullOrWhiteSpace(statusNotice))
            {
                summary = string.Create(CultureInfo.InvariantCulture, $"{summary} · {statusNotice}");
            }

            return (title, subtitle, summary);
        }

        if (visibleSite is not null)
        {
            SpecializedSiteSpec siteSpec = SpecializedSiteCatalog.GetSpec(visibleSite.Kind);
            string classified = visibleSite.IsConcealed ? " [Classified]" : string.Empty;
            return (
                string.Create(CultureInfo.InvariantCulture, $"{visibleSite.Name}{classified}"),
                string.Create(CultureInfo.InvariantCulture, $"{planetName} · {siteSpec.DisplayName}"),
                string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passabilityText}"));
        }

        if (settlementStage != SettlementStage.None)
        {
            string stageTitle = settlementStage == SettlementStage.City ? "Ancient City" : "Pioneer Camp";
            string action = settlementStage == SettlementStage.City ? "City Map [0]" : "Upgrade [U] · City Map [0]";
            return (
                stageTitle,
                string.Create(CultureInfo.InvariantCulture, $"{planetName} · Player Settlement"),
                string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {action}"));
        }

        if (!string.IsNullOrWhiteSpace(rivalStructureLabel))
        {
            return (
                rivalStructureLabel,
                string.Create(CultureInfo.InvariantCulture, $"{planetName} · Rival Presence"),
                string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passabilityText}"));
        }

        if (borderState.IsCrossing)
        {
            return (
                "Border Crossing",
                string.Create(CultureInfo.InvariantCulture, $"{planetName} · Frontier Gate"),
                string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passabilityText}"));
        }

        return (
            terrainLabel,
            string.Create(CultureInfo.InvariantCulture, $"{planetName} · Planetary Hex"),
            string.IsNullOrWhiteSpace(statusNotice) ? passabilityText : string.Create(CultureInfo.InvariantCulture, $"{passabilityText} · {statusNotice}"));
    }

    private static string FormatTileYieldProperty(ResourceYield tileYield, bool isWorked, string breakdown)
    {
        string yieldText = FormatStandardYield(tileYield, includeZero: true);
        string workedTag = isWorked ? "Worked" : "Unworked";
        return string.Create(CultureInfo.InvariantCulture, $"{yieldText} ({workedTag} · {breakdown})");
    }

    private static bool HasAdjacentVolcano(PlanetTurnSession session, HexCoord coord, bool isFogEnabled)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (session.Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                (!isFogEnabled || session.Fog.GetVisibility(neighbor) != VisibilityState.Unexplored) &&
                session.GetTerrain(neighbor) == TerrainKind.Volcano)
            {
                return true;
            }
        }

        return false;
    }

    private static string ResolveClimateBiome(
        PlanetBodyKind bodyKind,
        PlanetKind planetKind,
        TerrainKind terrain,
        int row,
        int mapHeight)
    {
        if (bodyKind == PlanetBodyKind.Moon)
        {
            return terrain switch
            {
                TerrainKind.Mountain => "Lunar Highlands",
                TerrainKind.Hills => "Cratered Rim",
                TerrainKind.DesertDunes => "Regolith Drift",
                _ => "Airless Lunar Mare",
            };
        }

        if (bodyKind == PlanetBodyKind.DesertWorld || planetKind is PlanetKind.Mars or PlanetKind.AridMars)
        {
            return terrain is TerrainKind.Snow or TerrainKind.Glacier
                ? "Martian Polar Cap"
                : terrain == TerrainKind.Volcano
                    ? "Volcanic Shield"
                    : "Martian Arid";
        }

        if (bodyKind == PlanetBodyKind.IceWorld || planetKind == PlanetKind.IceWorld)
        {
            return "Cryogenic Ice World";
        }

        if (terrain.IsWaterTerrain())
        {
            return terrain == TerrainKind.CoralReef ? "Tropical Reef" : "Marine Basin";
        }

        double halfH = Math.Max(1.0, (mapHeight - 1) * 0.5);
        double absLat = Math.Abs(row - halfH) / halfH;
        if (terrain is TerrainKind.Snow or TerrainKind.Glacier || absLat >= 0.86)
        {
            return "Polar / Glacial";
        }

        if (terrain == TerrainKind.Tundra || absLat >= 0.76)
        {
            return "Subpolar Boreal";
        }

        if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Oasis or TerrainKind.Jungle || absLat <= 0.35)
        {
            return terrain is TerrainKind.Jungle or TerrainKind.Oasis ? "Tropical / Equatorial" : "Subtropical Arid";
        }

        return "Temperate";
    }
}
