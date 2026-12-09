using System.Globalization;
using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private static SelectionInspectorSnapshot InspectPlanet(
        MultiScaleCampaignSession campaign,
        HexCoord? selectedCoord,
        bool isFogEnabled,
        int? selectedPlanetUnitId,
        bool isSettlerSelected,
        string settlementSummary,
        string? statusNotice)
    {
        PlanetTurnSession session = campaign.ActivePlanetSession;
        PlanetMap planetMap = campaign.ActivePlanetMap;
        string planetName = ResolveActivePlanetName(campaign);
        PlanetBodyKind bodyKind = ResolveActiveBodyKind(campaign);

        PlanetaryUnitState? explicitUnit = ResolveExplicitPlayerUnit(session, selectedPlanetUnitId);
        HexCoord? resolvedCoord = selectedCoord ?? explicitUnit?.Position ?? (session.Settler.IsAlive ? session.Settler.Position : null);

        if (!resolvedCoord.HasValue ||
            !TryResolveCanonicalCoord(session.Dimensions, resolvedCoord.Value, out HexCoord canonicalCoord))
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.Planet,
                Title: "Planetary Survey",
                Subtitle: planetName,
                CoordBadge: "--",
                SummaryLine: "Click any planetary hex to inspect terrain, yields, weather, sites, or units.",
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: "LMB Select · RMB Drag Move · E Action · B Settle · Enter Turn",
                StatusNotice: statusNotice);
        }

        (int col, int row) = canonicalCoord.ToOffset();
        string coordBadge = FormatOffset(col, row);
        VisibilityState vis = isFogEnabled ? session.Fog.GetVisibility(col, row) : VisibilityState.Visible;

        if (vis == VisibilityState.Unexplored)
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.Planet,
                Title: "Unexplored Territory",
                Subtitle: string.Create(CultureInfo.InvariantCulture, $"{planetName} · Cloud Fog"),
                CoordBadge: coordBadge,
                SummaryLine: "Shrouded in Cloud Fog. Move a unit near the frontier to survey.",
                IsUnexplored: true,
                SettlementSummary: settlementSummary,
                Properties:
                [
                    new("Visibility", "Unexplored", InspectorPropertyTone.Muted),
                    new("Terrain", "Unknown", InspectorPropertyTone.Muted),
                    new("Resources", "Unscanned", InspectorPropertyTone.Muted),
                    new("Weather", bodyKind.SupportsWeather() ? "Unknown" : "Airless / No Weather", InspectorPropertyTone.Muted),
                ],
                UnitStats: null,
                ControlsHint: "LMB Select · RMB Drag Move near Frontier · O Fog · Enter Turn",
                StatusNotice: statusNotice);
        }

        TerrainKind terrain = session.GetTerrain(col, row);
        TerrainVariant rawVariant = Equals(planetMap.Dimensions, session.Dimensions)
            ? planetMap.GetTerrainVariant(col, row)
            : TerrainVariant.Standard;
        TerrainVariant effectiveVariant = TerrainVariantCatalog.ResolveEffectiveVariant(bodyKind, terrain, rawVariant);
        string variantName = TerrainVariantCatalog.GetVariantDisplayName(terrain, effectiveVariant, bodyKind);
        string terrainLabel = string.Create(CultureInfo.InvariantCulture, $"{terrain.GetDisplayName()} · {variantName}");

        bool hasRoad = session.RoadTiles.Contains(canonicalCoord);
        string passabilityText = FormatPassabilityAndDefense(terrain, hasRoad);

        string climateText = ResolveClimateBiome(bodyKind, planetMap.Kind, terrain, row, session.Dimensions.Height);
        TileResourceDeposit? deposit = session.GetResourceDeposit(col, row);
        TileImprovementKind improvement = session.GetTileImprovement(col, row);
        bool isWorked = session.IsTileWorked(canonicalCoord);
        bool hasVisibleVolcanicAsh = terrain.IsPassableByLandUnit() && HasAdjacentVolcano(session, canonicalCoord, isFogEnabled);
        bool includeLiveWeatherInYield = !isFogEnabled || vis == VisibilityState.Visible;
        ResourceYield tileYield = CalculateFogSafeTileYield(
            session,
            bodyKind,
            terrain,
            deposit,
            improvement,
            canonicalCoord,
            hasVisibleVolcanicAsh,
            includeLiveWeatherInYield,
            out string yieldBreakdown);

        SpecializedSiteState? visibleSite = FindVisibleSpecializedSiteAt(session, canonicalCoord, isFogEnabled);
        SettlementStage settlementStage = session.GetSettlementStage(canonicalCoord);
        RivalNationState? rivalOwner = ResolveRivalAt(session, canonicalCoord, vis, out string? rivalStructureLabel);
        TileBorderState borderState = session.BorderGrid.GetTile(col, row);
        (PlanetaryUnitState? displayUnit, int playerStackCount) = ResolveDisplayUnitAtCoord(
            session,
            canonicalCoord,
            explicitUnit,
            isFogEnabled,
            vis);

        InspectorUnitStats? unitStats = BuildPlanetUnitStats(
            session,
            displayUnit,
            playerStackCount,
            explicitUnit,
            isSettlerSelected);

        bool hasPositiveYield =
            tileYield.Food + tileYield.Materials + tileYield.Energy + tileYield.Credits +
            tileYield.SpaceMetals + tileYield.FusionFuel + tileYield.Exotics > 0;

        var properties = new List<InspectorPropertyEntry>(12)
        {
            new("Terrain", terrainLabel, InspectorPropertyTone.AccentCyan),
            new("Climate", climateText, InspectorPropertyTone.Neutral),
            new("Access", passabilityText, terrain.IsPassableByLandUnit() ? InspectorPropertyTone.Positive : InspectorPropertyTone.Warning),
            new("Yield", FormatTileYieldProperty(tileYield, isWorked, yieldBreakdown), hasPositiveYield ? InspectorPropertyTone.Positive : InspectorPropertyTone.Muted),
        };

        if (deposit is { } activeDeposit)
        {
            properties.Add(new("Deposit", FormatDepositSummary(activeDeposit), InspectorPropertyTone.AccentBrass));
        }

        if (improvement != TileImprovementKind.None)
        {
            ResourceYield impBonus = TileImprovementCatalog.GetYieldBonus(improvement, terrain, deposit);
            string impText = string.Create(
                CultureInfo.InvariantCulture,
                $"{improvement.GetDisplayName()} ({FormatStandardYield(impBonus)})");
            properties.Add(new("Improve", impText, InspectorPropertyTone.Positive));
        }

        properties.Add(new(
            "Road",
            hasRoad ? "Paved Road (Road Stride)" : "None",
            hasRoad ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted));

        (string weatherText, InspectorPropertyTone weatherTone) = FormatPlanetWeather(session, bodyKind, terrain, canonicalCoord, vis);
        properties.Add(new("Weather", weatherText, weatherTone));

        (string ownerText, InspectorPropertyTone ownerTone) = FormatTerritoryAndBorder(
            session,
            canonicalCoord,
            borderState,
            visibleSite,
            settlementStage,
            rivalOwner);
        properties.Add(new("Territory", ownerText, ownerTone));

        AppendSiteOrSettlementProperties(
            session,
            canonicalCoord,
            visibleSite,
            settlementStage,
            rivalStructureLabel,
            properties);

        if (unitStats is not null)
        {
            string combatInfo = string.Create(
                CultureInfo.InvariantCulture,
                $"Vis {unitStats.VisionRadius} · Str {unitStats.CombatStrength ?? 0}");
            if (unitStats.StealthLevel > 0 || unitStats.DetectionLevel > 0)
            {
                combatInfo = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{combatInfo} · Stl {unitStats.StealthLevel}/Det {unitStats.DetectionLevel}");
            }

            properties.Add(new("Unit", string.Create(CultureInfo.InvariantCulture, $"{unitStats.StatusSummary} · {combatInfo}"), unitStats.IsPlayerOwned ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Warning));
        }

        (string title, string subtitle, string summary) = BuildPlanetHeaderAndSummary(
            planetName,
            terrainLabel,
            passabilityText,
            unitStats,
            visibleSite,
            settlementStage,
            rivalStructureLabel,
            borderState,
            statusNotice);

        string controlsHint = displayUnit is { Kind: UnitKind.RoadBuilder, IsAlive: true } && unitStats?.IsPlayerOwned == true
            ? "LMB Select · RMB Drag Move · E Road · I Improve · M Terraform · Enter Turn"
            : "LMB Select · RMB Drag Move · E Action · F Fortify · B Settle · Z Site · Enter Turn";

        return new SelectionInspectorSnapshot(
            Scale: MapScale.Planet,
            Title: title,
            Subtitle: subtitle,
            CoordBadge: coordBadge,
            SummaryLine: summary,
            IsUnexplored: false,
            SettlementSummary: settlementSummary,
            Properties: properties,
            UnitStats: unitStats,
            ControlsHint: controlsHint,
            StatusNotice: statusNotice);
    }
}
