using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.AI;
using Civitas.Core.Catalogs;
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
    private SelectionInspectorSnapshot InspectPlanet(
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
                Title: _localization.Get("inspector.planet.survey_title"),
                Subtitle: planetName,
                CoordBadge: "--",
                SummaryLine: _localization.Get("inspector.planet.survey_summary"),
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: _localization.Get("inspector.planet.survey_hint"),
                StatusNotice: statusNotice);
        }

        (int col, int row) = canonicalCoord.ToOffset();
        string coordBadge = FormatOffset(col, row);
        VisibilityState vis = isFogEnabled ? session.Fog.GetVisibility(col, row) : VisibilityState.Visible;

        if (vis == VisibilityState.Unexplored)
        {
            return new SelectionInspectorSnapshot(
                Scale: MapScale.Planet,
                Title: _localization.Get("inspector.planet.unexplored_title"),
                Subtitle: _localization.Format("inspector.planet.unexplored_subtitle", planetName),
                CoordBadge: coordBadge,
                SummaryLine: _localization.Get("inspector.planet.unexplored_summary"),
                IsUnexplored: true,
                SettlementSummary: settlementSummary,
                Properties:
                [
                    new(PropLabel("Visibility"), _localization.Get("inspector.planet.unexplored_val"), InspectorPropertyTone.Muted),
                    new(PropLabel("Terrain"), _localization.Get("inspector.planet.unknown_val"), InspectorPropertyTone.Muted),
                    new(PropLabel("Resources"), _localization.Get("inspector.planet.unscanned_val"), InspectorPropertyTone.Muted),
                    new(PropLabel("Weather"), session.HasAtmosphere ? _localization.Get("inspector.planet.unknown_val") : _localization.Get("inspector.planet.airless"), InspectorPropertyTone.Muted),
                ],
                UnitStats: null,
                ControlsHint: _localization.Get("inspector.planet.unexplored_hint"),
                StatusNotice: statusNotice);
        }

        TerrainKind terrain = session.GetTerrain(col, row);
        TerrainVariant rawVariant = Equals(planetMap.Dimensions, session.Dimensions)
            ? planetMap.GetTerrainVariant(col, row)
            : TerrainVariant.Standard;
        TerrainVariant effectiveVariant = TerrainVariantCatalog.ResolveEffectiveVariant(bodyKind, terrain, rawVariant);
        string variantName = _localization.GetTerrainVariantName(terrain, effectiveVariant, bodyKind);
        string biomeName = _localization.GetBiomeName(session.ContentCatalog, terrain, session.PlanetArchetypeId);
        string terrainLabel = string.Create(CultureInfo.InvariantCulture, $"{biomeName} · {variantName}");

        bool hasRoad = session.RoadTiles.Contains(canonicalCoord);
        bool hasRiver = session.HasRiver(canonicalCoord);
        SettlementStage settlementStage = session.GetSettlementStage(canonicalCoord);
        bool hasSettlementFreshWater = !hasRiver && settlementStage != SettlementStage.None && session.HasFreshWaterAccess(canonicalCoord);
        string passabilityText = FormatPassabilityAndDefense(session.ContentCatalog, terrain, hasRoad);

        string climateText = ResolveClimateBiome(bodyKind, planetMap.Kind, terrain, row, session.Dimensions.Height);
        TileResourceDeposit? deposit = session.GetResourceDeposit(col, row);
        TileImprovementKind improvement = session.GetTileImprovement(col, row);
        bool isWorked = session.IsTileWorked(canonicalCoord);
        bool hasVisibleVolcanicAsh = GameContentCatalog.IsTerrainPassable(session.ContentCatalog, terrain) && HasAdjacentVolcano(session, canonicalCoord, isFogEnabled);
        bool includeLiveWeatherInYield = !isFogEnabled || vis == VisibilityState.Visible;
        ResourceYield tileYield = CalculateFogSafeTileYield(
            session,
            terrain,
            deposit,
            improvement,
            canonicalCoord,
            hasRiver || hasSettlementFreshWater,
            hasVisibleVolcanicAsh,
            includeLiveWeatherInYield,
            out string yieldBreakdown);

        SpecializedSiteState? visibleSite = FindVisibleSpecializedSiteAt(session, canonicalCoord, isFogEnabled);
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

        bool isPassable = GameContentCatalog.IsTerrainPassable(session.ContentCatalog, terrain);
        bool hasPositiveYield =
            (long)tileYield.Food + tileYield.Materials + tileYield.Energy + tileYield.Credits +
            tileYield.SpaceMetals + tileYield.FusionFuel + tileYield.Exotics > 0L;

        var properties = new List<InspectorPropertyEntry>(12)
        {
            new(PropLabel("Terrain"), terrainLabel, InspectorPropertyTone.AccentCyan),
            new(PropLabel("Climate"), climateText, InspectorPropertyTone.Neutral),
            new(PropLabel("Access"), passabilityText, isPassable ? InspectorPropertyTone.Positive : InspectorPropertyTone.Warning),
            new(PropLabel("Yield"), FormatTileYieldProperty(tileYield, isWorked, yieldBreakdown), hasPositiveYield ? InspectorPropertyTone.Positive : InspectorPropertyTone.Muted),
        };

        if (deposit is { } activeDeposit)
        {
            properties.Add(new(PropLabel("Deposit"), FormatDepositSummary(activeDeposit), InspectorPropertyTone.AccentBrass));
            if (activeDeposit.Flavor is ResourceDepositFlavor.AncientRuins or ResourceDepositFlavor.AncientTreasure)
            {
                string poiKey = activeDeposit.Flavor == ResourceDepositFlavor.AncientRuins
                    ? "inspector.planet.poi_ruins"
                    : "inspector.planet.poi_treasure";
                properties.Add(new(PropLabel("Exploration"), _localization.Get(poiKey), InspectorPropertyTone.AccentBrass));
            }
        }

        if (hasRiver && !terrain.IsWaterTerrain())
        {
            properties.Add(new(PropLabel("River"), _localization.Get("inspector.planet.river_fresh_water"), InspectorPropertyTone.AccentCyan));
        }

        if (improvement != TileImprovementKind.None)
        {
            TileResourceDeposit? effectiveImpDeposit =
                deposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !session.HasSpaceport
                    ? null
                    : deposit;
            ResourceYield impBonus = TileImprovementCatalog.GetYieldBonus(improvement, terrain, effectiveImpDeposit, session.ContentCatalog);
            string impText = string.Create(
                CultureInfo.InvariantCulture,
                $"{_localization.GetImprovementName(improvement)} ({FormatStandardYield(impBonus)})");
            properties.Add(new(PropLabel("Improve"), impText, InspectorPropertyTone.Positive));
        }

        properties.Add(new(
            PropLabel("Road"),
            hasRoad ? _localization.Get("inspector.planet.road_paved") : _localization.Get("inspector.planet.road_none"),
            hasRoad ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Muted));

        (string weatherText, InspectorPropertyTone weatherTone) = FormatPlanetWeather(session, terrain, canonicalCoord, vis);
        properties.Add(new(PropLabel("Weather"), weatherText, weatherTone));

        (string ownerText, InspectorPropertyTone ownerTone) = FormatTerritoryAndBorder(
            session,
            canonicalCoord,
            borderState,
            visibleSite,
            settlementStage,
            rivalOwner);
        properties.Add(new(PropLabel("Territory"), ownerText, ownerTone));

        AppendSiteOrSettlementProperties(
            session,
            canonicalCoord,
            visibleSite,
            settlementStage,
            rivalStructureLabel,
            properties);

        if (unitStats is not null)
        {
            string combatInfo = _localization.Format("inspector.planet.combat_info", unitStats.VisionRadius, unitStats.CombatStrength ?? 0);
            if (unitStats.StealthLevel > 0 || unitStats.DetectionLevel > 0)
            {
                combatInfo = _localization.Format("inspector.planet.stealth_info", combatInfo, unitStats.StealthLevel, unitStats.DetectionLevel);
            }

            properties.Add(new(PropLabel("Unit"), string.Create(CultureInfo.InvariantCulture, $"{unitStats.StatusSummary} · {combatInfo}"), unitStats.IsPlayerOwned ? InspectorPropertyTone.AccentCyan : InspectorPropertyTone.Warning));
        }

        (string title, string subtitle, string summary) = BuildPlanetHeaderAndSummary(
            planetName,
            session.ContentCatalog,
            terrainLabel,
            passabilityText,
            unitStats,
            visibleSite,
            settlementStage,
            rivalStructureLabel,
            borderState,
            statusNotice);

        string controlsHint = displayUnit is { Kind: UnitKind.RoadBuilder, IsAlive: true } && unitStats?.IsPlayerOwned == true
            ? _localization.Get("inspector.planet.hint_engineer")
            : _localization.Get("inspector.planet.hint_default");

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
