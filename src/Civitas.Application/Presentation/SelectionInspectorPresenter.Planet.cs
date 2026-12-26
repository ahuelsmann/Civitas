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
            string surveySummary = _localization.Get("inspector.planet.survey_summary");
            return new SelectionInspectorSnapshot(
                Scale: MapScale.Planet,
                Title: _localization.Get("inspector.planet.survey_title"),
                Subtitle: planetName,
                CoordBadge: "--",
                SummaryLine: surveySummary,
                IsUnexplored: false,
                SettlementSummary: settlementSummary,
                Properties: [],
                UnitStats: null,
                ControlsHint: _localization.Get("inspector.planet.survey_hint"),
                StatusNotice: statusNotice,
                HeaderTooltip: surveySummary);
        }

        (int col, int row) = canonicalCoord.ToOffset();
        string coordBadge = FormatOffset(col, row);
        VisibilityState vis = isFogEnabled ? session.Fog.GetVisibility(col, row) : VisibilityState.Visible;

        if (vis == VisibilityState.Unexplored)
        {
            string unexploredSummary = _localization.Get("inspector.planet.unexplored_summary");
            var unexploredProps = new List<InspectorPropertyEntry>(2)
            {
                new(PropLabel("Visibility"), _localization.Get("inspector.planet.unexplored_val"), InspectorPropertyTone.Muted),
            };
            if (!session.HasAtmosphere)
            {
                unexploredProps.Add(new(PropLabel("Weather"), _localization.Get("inspector.planet.airless"), InspectorPropertyTone.Muted));
            }

            return new SelectionInspectorSnapshot(
                Scale: MapScale.Planet,
                Title: _localization.Get("inspector.planet.unexplored_title"),
                Subtitle: _localization.Format("inspector.planet.unexplored_subtitle", planetName),
                CoordBadge: coordBadge,
                SummaryLine: unexploredSummary,
                IsUnexplored: true,
                SettlementSummary: settlementSummary,
                Properties: unexploredProps,
                UnitStats: null,
                ControlsHint: _localization.Get("inspector.planet.unexplored_hint"),
                StatusNotice: statusNotice,
                HeaderTooltip: unexploredSummary);
        }

        TerrainKind terrain = session.GetTerrain(col, row);
        TerrainVariant rawVariant = Equals(planetMap.Dimensions, session.Dimensions)
            ? planetMap.GetTerrainVariant(col, row)
            : TerrainVariant.Standard;
        TerrainVariant effectiveVariant = TerrainVariantCatalog.ResolveEffectiveVariant(bodyKind, terrain, rawVariant);
        string variantName = _localization.GetTerrainVariantName(terrain, effectiveVariant, bodyKind, session.PlanetArchetypeId);
        string biomeName = _localization.GetBiomeName(session.ContentCatalog, terrain, session.PlanetArchetypeId);
        string terrainLabel = string.Create(CultureInfo.InvariantCulture, $"{biomeName} · {variantName}");

        bool hasRoad = session.RoadTiles.Contains(canonicalCoord);
        bool hasRiver = session.HasRiver(canonicalCoord);
        SettlementStage settlementStage = session.GetSettlementStage(canonicalCoord);
        bool hasSettlementFreshWater = !hasRiver && settlementStage != SettlementStage.None && session.HasFreshWaterAccess(canonicalCoord);
        string passabilityText = FormatPassabilityAndDefense(session.ContentCatalog, terrain, hasRoad);
        string compactAccessText = FormatCompactAccess(session.ContentCatalog, terrain, hasRoad);

        string climateText = ResolveClimateBiome(bodyKind, planetMap.Kind, terrain, row, session.Dimensions.Height, session.PlanetArchetypeId);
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

        bool hasPositiveYield =
            (long)tileYield.Food + tileYield.Materials + tileYield.Energy + tileYield.Credits +
            tileYield.SpaceMetals + tileYield.FusionFuel + tileYield.Exotics > 0L;

        string yieldValue = hasPositiveYield
            ? FormatStandardYield(tileYield, includeZero: false, separator: " · ")
            : _localization.Get("inspector.planet.yield_zero_short");
        string yieldTooltip = FormatTileYieldTooltip(isWorked, yieldBreakdown);

        var properties = new List<InspectorPropertyEntry>(8)
        {
            new(PropLabel("Yield"), yieldValue, hasPositiveYield ? InspectorPropertyTone.Positive : InspectorPropertyTone.Muted, yieldTooltip),
        };

        if (deposit is { } activeDeposit)
        {
            properties.Add(new(PropLabel("Deposit"), FormatDepositSummary(activeDeposit), InspectorPropertyTone.AccentBrass, FormatDepositTooltip(activeDeposit)));
            if (activeDeposit.Flavor is ResourceDepositFlavor.AncientRuins or ResourceDepositFlavor.AncientTreasure)
            {
                string poiKey = activeDeposit.Flavor == ResourceDepositFlavor.AncientRuins
                    ? "inspector.planet.poi_ruins"
                    : "inspector.planet.poi_treasure";
                properties.Add(new(PropLabel("Exploration"), _localization.Get(poiKey), InspectorPropertyTone.AccentBrass));
            }
        }

        string? riverText = hasRiver && !terrain.IsWaterTerrain()
            ? _localization.Get("inspector.planet.river_fresh_water")
            : null;
        if (riverText is not null)
        {
            properties.Add(new(PropLabel("River"), riverText, InspectorPropertyTone.AccentCyan));
        }

        string? improvementText = null;
        if (improvement != TileImprovementKind.None)
        {
            TileResourceDeposit? effectiveImpDeposit =
                deposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !session.HasSpaceport
                    ? null
                    : deposit;
            ResourceYield impBonus = TileImprovementCatalog.GetYieldBonus(improvement, terrain, effectiveImpDeposit, session.ContentCatalog);
            improvementText = string.Create(
                CultureInfo.InvariantCulture,
                $"{_localization.GetImprovementName(improvement)} ({FormatStandardYield(impBonus, includeZero: false, separator: " · ")})");
            properties.Add(new(PropLabel("Improve"), improvementText, InspectorPropertyTone.Positive));
        }

        if (hasRoad)
        {
            properties.Add(new(PropLabel("Road"), _localization.Get("inspector.planet.road_paved"), InspectorPropertyTone.AccentCyan));
        }

        (string weatherText, InspectorPropertyTone weatherTone, bool weatherNoteworthy) = FormatPlanetWeather(session, terrain, canonicalCoord, vis);
        if (weatherNoteworthy)
        {
            properties.Add(new(PropLabel("Weather"), weatherText, weatherTone));
        }

        (string ownerText, InspectorPropertyTone ownerTone, bool territoryNoteworthy) = FormatTerritoryAndBorder(
            session,
            canonicalCoord,
            borderState,
            visibleSite,
            settlementStage,
            rivalOwner);
        if (territoryNoteworthy)
        {
            properties.Add(new(PropLabel("Territory"), ownerText, ownerTone));
        }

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
            climateText,
            compactAccessText,
            unitStats,
            visibleSite,
            settlementStage,
            rivalStructureLabel,
            borderState,
            statusNotice);

        string headerTooltip = BuildPlanetHeaderTooltip(
            terrainLabel,
            climateText,
            passabilityText,
            weatherText,
            ownerText,
            hasRoad,
            riverText,
            improvementText);

        string controlsHint = displayUnit is { Kind: UnitKind.RoadBuilder, IsAlive: true } && unitStats?.IsPlayerOwned == true
            ? _localization.Get("inspector.planet.hint_engineer")
            : _localization.Get("inspector.planet.hint_default");

        bool hasPlayerSettlementOrSite =
            session.CountSettlements(SettlementStage.PioneerCamp) +
            session.CountSettlements(SettlementStage.Outpost) +
            session.CountSettlements(SettlementStage.City) > 0 ||
            session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId).Count > 0;
        bool canRecruitUnits = settlementStage != SettlementStage.None ||
            (visibleSite is not null &&
             string.Equals(visibleSite.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal)) ||
            (!hasPlayerSettlementOrSite && displayUnit is { Kind: UnitKind.Settler, IsAlive: true } && unitStats?.IsPlayerOwned == true);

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
            StatusNotice: statusNotice,
            HeaderTooltip: headerTooltip,
            CanRecruitUnits: canRecruitUnits);
    }
}
