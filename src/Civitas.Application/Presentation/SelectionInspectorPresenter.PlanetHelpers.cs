using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.AI;
using Civitas.Core.Catalogs;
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
    private string FormatPassabilityAndDefense(IGameContentCatalog contentCatalog, TerrainKind terrain, bool hasRoad)
    {
        int defBonus = GetTerrainDefenseBonus(terrain);
        string defSuffix = defBonus > 0
            ? _localization.Format("inspector.planet.def_suffix", defBonus)
            : string.Empty;

        if (!GameContentCatalog.IsTerrainPassable(contentCatalog, terrain))
        {
            return terrain.IsWaterTerrain()
                ? _localization.Get("inspector.planet.impassable_marine")
                : _localization.Get("inspector.planet.impassable");
        }

        int moveCost = GameContentCatalog.GetTerrainMovementCost(contentCatalog, terrain);
        return hasRoad
            ? _localization.Format("inspector.planet.passable_road", moveCost, defSuffix)
            : _localization.Format("inspector.planet.passable", moveCost, defSuffix);
    }

    private static int GetTerrainDefenseBonus(TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Hills => 3,
            TerrainKind.Forest or TerrainKind.Jungle => 2,
            TerrainKind.Marsh or TerrainKind.DesertDunes => 1,
            _ => 0,
        };

    private ResourceYield CalculateFogSafeTileYield(
        PlanetTurnSession session,
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        TileImprovementKind improvement,
        HexCoord coord,
        bool hasRiver,
        bool hasVisibleVolcanicAsh,
        bool includeLiveWeather,
        out string breakdown)
    {
        ResourceYield baseYield = session.ContentCatalog.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biome)
            ? biome.BaseYield
            : PlanetTurnSession.GetTerrainBaseYield(terrain);
        long food = baseYield.Food;
        long materials = baseYield.Materials;
        long energy = baseYield.Energy;
        long credits = baseYield.Credits;
        long spaceMetals = baseYield.SpaceMetals;
        long fusionFuel = baseYield.FusionFuel;
        long exotics = baseYield.Exotics;
        var sources = new List<string>(6);

        void AddYield(ResourceYield yield)
        {
            food += yield.Food;
            materials += yield.Materials;
            energy += yield.Energy;
            credits += yield.Credits;
            spaceMetals += yield.SpaceMetals;
            fusionFuel += yield.FusionFuel;
            exotics += yield.Exotics;
        }

        if (baseYield != ResourceYield.Zero)
        {
            sources.Add(_localization.Format("inspector.planet.yield_base", FormatStandardYield(baseYield)));
        }

        if (deposit is { } dep)
        {
            bool needsSpaceport = dep.RequiresSpaceport || dep.Kind.IsSpace();
            if (!needsSpaceport || session.HasSpaceport)
            {
                ResourceYield depYield = dep.ToYield();
                AddYield(depYield);
                sources.Add(_localization.Format("inspector.planet.yield_dep", FormatStandardYield(depYield)));
            }
        }

        if (improvement != TileImprovementKind.None)
        {
            TileResourceDeposit? effectiveImpDeposit =
                deposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !session.HasSpaceport
                    ? null
                    : deposit;
            ResourceYield impBonus = TileImprovementCatalog.GetYieldBonus(improvement, terrain, effectiveImpDeposit, session.ContentCatalog);
            AddYield(impBonus);
            if (impBonus != ResourceYield.Zero)
            {
                sources.Add(string.Create(CultureInfo.InvariantCulture, $"{_localization.GetImprovementName(improvement)} {FormatStandardYield(impBonus)}"));
            }
        }

        if (hasRiver && !terrain.IsWaterTerrain())
        {
            food += 1L;
            sources.Add(_localization.Get("inspector.planet.yield_river"));
        }

        if (hasVisibleVolcanicAsh)
        {
            food += 1L;
            sources.Add(_localization.Get("inspector.planet.yield_ash"));
        }

        if (includeLiveWeather && session.HasAtmosphere)
        {
            WeatherKind weather = session.GetWeatherAt(coord);
            if (weather != WeatherKind.Clear && !(weather == WeatherKind.RainCloud && !GameContentCatalog.IsTerrainPassable(session.ContentCatalog, terrain)))
            {
                ResourceYield weatherBaseline = new(food: 10, materials: 10, energy: 10, credits: 10);
                ResourceYield weatherAdjusted = WeatherSimulation.ApplyWeatherToTileYield(weatherBaseline, weather, session.HasSpaceEraUnlocked());
                food = Math.Max(0L, food + (weatherAdjusted.Food - weatherBaseline.Food));
                materials = Math.Max(0L, materials + (weatherAdjusted.Materials - weatherBaseline.Materials));
                energy = Math.Max(0L, energy + (weatherAdjusted.Energy - weatherBaseline.Energy));
                credits = Math.Max(0L, credits + (weatherAdjusted.Credits - weatherBaseline.Credits));
                sources.Add(_localization.GetWeatherName(weather));
            }
        }

        breakdown = sources.Count > 0 ? string.Join(", ", sources) : _localization.Get("inspector.planet.yield_none");
        return new ResourceYield(
            food: (int)Math.Clamp(food, 0L, int.MaxValue),
            materials: (int)Math.Clamp(materials, 0L, int.MaxValue),
            energy: (int)Math.Clamp(energy, 0L, int.MaxValue),
            credits: (int)Math.Clamp(credits, 0L, int.MaxValue),
            spaceMetals: (int)Math.Clamp(spaceMetals, 0L, int.MaxValue),
            fusionFuel: (int)Math.Clamp(fusionFuel, 0L, int.MaxValue),
            exotics: (int)Math.Clamp(exotics, 0L, int.MaxValue));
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

    private InspectorUnitStats? BuildPlanetUnitStats(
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
            ? _localization.Get("inspector.planet.unit_player")
            : ResolveRivalNameByCivId(session, unit.OwnerCivId);

        var tags = new List<string>(4);
        if (unit.IsFortified) tags.Add(_localization.Get("inspector.planet.unit_fortified"));
        if (unit.IsStealthed) tags.Add(_localization.Get("inspector.planet.unit_stealthed"));
        if (unit.BorderDefenseBonus > 0) tags.Add(_localization.Format("inspector.planet.unit_patrol", unit.BorderDefenseBonus));
        if (playerStackCount > 1) tags.Add(_localization.Format("inspector.planet.unit_stack", playerStackCount));
        string statusSummary = tags.Count > 0 ? string.Join(", ", tags) : _localization.Get("inspector.planet.unit_ready");

        UnitSpec spec = unit.Spec;
        string primaryHint = isPlayer
            ? _localization.Format("inspector.planet.unit_primary_hint", _localization.GetUnitActionName(spec.PrimaryActionKind))
            : _localization.Get("inspector.planet.unit_rival_hint");
        string? secondaryHint = isPlayer && unit.Kind == UnitKind.RoadBuilder
            ? _localization.Get("inspector.planet.unit_roadbuilder_hint")
            : isPlayer && unit.Kind == UnitKind.Settler
                ? _localization.Get("inspector.planet.unit_settler_hint")
                : null;

        bool hasCatalogUnit = GameContentCatalog.TryResolveUnit(session.ContentCatalog, unit, out UnitDefinition? unitDef);
        int combatStrength = hasCatalogUnit
            ? Math.Max(unitDef!.AttackStrength, unitDef.DefenseStrength)
            : spec.CombatStrength;
        string displayName = !string.IsNullOrWhiteSpace(unit.CatalogUnitId) &&
                             hasCatalogUnit &&
                             _localization.TryGet(unitDef!.DisplayNameKey, out string localizedName)
            ? localizedName
            : _localization.GetUnitName(unit.Kind);

        return new InspectorUnitStats(
            UnitId: unit.Id,
            DisplayName: displayName,
            OwnerDisplay: ownerDisplay,
            IsPlayerOwned: isPlayer,
            IsSelected: isSelected,
            MovementPoints: unit.MovementPoints,
            MaxMovementPoints: unit.MaxMovementPoints,
            ActionPoints: unit.ActionPoints,
            MaxActionPoints: unit.MaxActionPoints,
            Health: unit.Health,
            MaxHealth: unit.MaxUnitHealth,
            VisionRadius: unit.VisionRadius,
            CombatStrength: combatStrength,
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

    private RivalNationState? ResolveRivalAt(
        PlanetTurnSession session,
        HexCoord coord,
        VisibilityState vis,
        out string? structureLabel)
    {
        foreach (RivalNationState rival in session.RivalNations)
        {
            string strat = _localization.GetStrategyName(rival.Strategy);
            if (vis == VisibilityState.Visible && rival.SettlerPosition == coord)
            {
                structureLabel = _localization.Format("inspector.planet.rival_settler", rival.Name, strat);
                return rival;
            }

            if (rival.CityPositions.Contains(coord))
            {
                structureLabel = _localization.Format("inspector.planet.rival_city", rival.Name, strat);
                return rival;
            }

            if (rival.CampPositions.Contains(coord))
            {
                structureLabel = _localization.Format("inspector.planet.rival_camp", rival.Name, strat);
                return rival;
            }
        }

        structureLabel = null;
        return null;
    }

    private (string Text, InspectorPropertyTone Tone) FormatPlanetWeather(
        PlanetTurnSession session,
        TerrainKind terrain,
        HexCoord coord,
        VisibilityState vis)
    {
        if (!session.HasAtmosphere)
        {
            return (_localization.Get("inspector.planet.airless"), InspectorPropertyTone.Muted);
        }

        if (vis != VisibilityState.Visible)
        {
            return (_localization.Get("inspector.planet.weather_out_of_sight"), InspectorPropertyTone.Muted);
        }

        WeatherCell cell = session.GetWeatherCellAt(coord);
        if (!cell.IsActive)
        {
            return (_localization.Get("inspector.planet.weather_clear"), InspectorPropertyTone.Neutral);
        }

        string effect = cell.Kind == WeatherKind.RainCloud && !GameContentCatalog.IsTerrainPassable(session.ContentCatalog, terrain)
            ? (terrain.IsWaterTerrain()
                ? _localization.Get("inspector.planet.weather_no_water_irrigation")
                : _localization.Get("inspector.planet.weather_no_irrigation"))
            : _localization.GetWeatherEffectSummary(cell.Kind, session.HasSpaceEraUnlocked());
        string text = _localization.Format("inspector.planet.weather_active", _localization.GetWeatherName(cell.Kind), effect, cell.RemainingTurns);
        InspectorPropertyTone tone = cell.Kind is WeatherKind.Tornado or WeatherKind.Blizzard
            ? InspectorPropertyTone.Warning
            : InspectorPropertyTone.AccentCyan;
        return (text, tone);
    }

    private (string Text, InspectorPropertyTone Tone) FormatTerritoryAndBorder(
        PlanetTurnSession session,
        HexCoord coord,
        TileBorderState borderState,
        SpecializedSiteState? visibleSite,
        SettlementStage settlementStage,
        RivalNationState? rivalOwner)
    {
        string playerLabel = _localization.Get("inspector.planet.unit_player");
        bool isRivalBorder = session.IsRivalBorderTile(coord);
        string? owner = settlementStage != SettlementStage.None ||
                        (visibleSite is not null && string.Equals(visibleSite.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal))
            ? playerLabel
            : rivalOwner is not null
                ? rivalOwner.Name
                : isRivalBorder
                    ? ResolveRivalBorderOwnerName(session, coord)
                    : borderState.IsBorderTile
                        ? playerLabel
                        : null;

        string displayOwner = owner ?? _localization.Get("inspector.planet.territory_unclaimed");
        if (borderState.IsCrossing)
        {
            string regime = borderState.CrossingRegime is { } crossingRegime
                ? _localization.GetBorderCrossingRegimeName(crossingRegime)
                : _localization.Get("enum.crossing_regime.Standard");
            return (_localization.Format("inspector.planet.territory_crossing", displayOwner, regime), InspectorPropertyTone.AccentCyan);
        }

        if (borderState.IsBorderTile)
        {
            return (_localization.Format("inspector.planet.territory_border", displayOwner, _localization.GetBorderTileKindName(borderState.Kind)), InspectorPropertyTone.AccentCyan);
        }

        if (owner is not null)
        {
            bool isPlayerOwned = string.Equals(owner, playerLabel, StringComparison.Ordinal);
            return (_localization.Format("inspector.planet.territory_owned", owner), isPlayerOwned ? InspectorPropertyTone.Positive : InspectorPropertyTone.Warning);
        }

        return (_localization.Get("inspector.planet.territory_unclaimed_frontier"), InspectorPropertyTone.Muted);
    }

    private string ResolveRivalBorderOwnerName(PlanetTurnSession session, HexCoord coord)
    {
        foreach (RivalNationState rival in session.RivalNations)
        {
            if (rival.OwnedBorderCoords.Contains(coord))
            {
                return rival.Name;
            }
        }

        return _localization.Get("inspector.planet.territory_rival_polity");
    }

    private void AppendSiteOrSettlementProperties(
        PlanetTurnSession session,
        HexCoord coord,
        SpecializedSiteState? visibleSite,
        SettlementStage settlementStage,
        string? rivalStructureLabel,
        List<InspectorPropertyEntry> properties)
    {
        CultureInfo culture = _localization.CurrentLanguage.GetCultureInfo();
        if (visibleSite is not null)
        {
            SpecializedSiteSpec siteSpec = session.Sites.GetSiteSpec(visibleSite.Kind);
            ResourceYield siteYield = session.CalculateSpecializedSiteYield(coord);
            string siteName = _localization.GetSiteName(session.ContentCatalog, visibleSite.Kind);
            string role = visibleSite.IsConcealed
                ? _localization.Format("inspector.planet.classified_inline", siteName)
                : siteName;
            string popTag = session.TryGetCityMap(coord, out CityMap? siteCityMap)
                ? _localization.Format("inspector.planet.pop_tag", siteCityMap.Population.ToString("N0", culture))
                : string.Empty;
            string stats = _localization.Format("inspector.planet.site_stats", FormatStandardYield(siteYield), popTag, siteSpec.DefenseBonus, siteSpec.VisionRadius);
            if (siteSpec.UpgradeTarget is { } nextKind)
            {
                stats = string.Create(CultureInfo.InvariantCulture, $"{stats}{_localization.Format("inspector.planet.site_next", _localization.GetSiteName(session.ContentCatalog, nextKind))}");
            }

            properties.Add(new(PropLabel("Site"), string.Create(CultureInfo.InvariantCulture, $"{visibleSite.Name} ({role})"), InspectorPropertyTone.AccentBrass));
            properties.Add(new(PropLabel("SiteStats"), stats, InspectorPropertyTone.Positive));
            return;
        }

        if (settlementStage != SettlementStage.None)
        {
            ResourceYield setYield = session.CalculateSettlementYield(coord);
            string stageName = settlementStage == SettlementStage.City
                ? _localization.Get("inspector.planet.ancient_city")
                : _localization.Get("inspector.planet.pioneer_camp");
            string popSuffix = session.TryGetCityMap(coord, out CityMap? cityMap)
                ? _localization.Format("inspector.planet.pop_inline", cityMap.Population.ToString("N0", culture))
                : _localization.Format("inspector.planet.vis_inline", settlementStage == SettlementStage.City ? 3 : 2);
            properties.Add(new(PropLabel("Settlement"), string.Create(CultureInfo.InvariantCulture, $"{stageName} ({popSuffix})"), InspectorPropertyTone.AccentBrass));
            properties.Add(new(PropLabel("CityYield"), _localization.Format("inspector.planet.city_yield_val", FormatStandardYield(setYield, includeZero: true)), InspectorPropertyTone.Positive));
            return;
        }

        if (!string.IsNullOrWhiteSpace(rivalStructureLabel))
        {
            properties.Add(new(PropLabel("Polity"), rivalStructureLabel, InspectorPropertyTone.Warning));
        }
    }

    private (string Title, string Subtitle, string Summary) BuildPlanetHeaderAndSummary(
        string planetName,
        IGameContentCatalog contentCatalog,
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
            string selTag = unitStats.IsSelected ? _localization.Get("inspector.planet.selected_tag") : string.Empty;
            string readyStr = _localization.Get("inspector.planet.unit_ready");
            string statusTag = string.Equals(unitStats.StatusSummary, readyStr, StringComparison.Ordinal)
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
            string classified = visibleSite.IsConcealed ? _localization.Get("inspector.planet.classified_tag") : string.Empty;
            return (
                string.Create(CultureInfo.InvariantCulture, $"{visibleSite.Name}{classified}"),
                string.Create(CultureInfo.InvariantCulture, $"{planetName} · {_localization.GetSiteName(contentCatalog, visibleSite.Kind)}"),
                string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passabilityText}"));
        }

        if (settlementStage != SettlementStage.None)
        {
            string stageTitle = settlementStage == SettlementStage.City
                ? _localization.Get("inspector.planet.ancient_city")
                : _localization.Get("inspector.planet.pioneer_camp");
            string action = settlementStage == SettlementStage.City
                ? _localization.Get("inspector.planet.action_city")
                : _localization.Get("inspector.planet.action_camp");
            return (
                stageTitle,
                _localization.Format("inspector.planet.subtitle_player_settlement", planetName),
                string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {action}"));
        }

        if (!string.IsNullOrWhiteSpace(rivalStructureLabel))
        {
            return (
                rivalStructureLabel,
                _localization.Format("inspector.planet.subtitle_rival", planetName),
                string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passabilityText}"));
        }

        if (borderState.IsCrossing)
        {
            return (
                _localization.Get("inspector.planet.border_crossing_title"),
                _localization.Format("inspector.planet.border_crossing_subtitle", planetName),
                string.Create(CultureInfo.InvariantCulture, $"{terrainLabel} · {passabilityText}"));
        }

        return (
            terrainLabel,
            _localization.Format("inspector.planet.hex_subtitle", planetName),
            string.IsNullOrWhiteSpace(statusNotice) ? passabilityText : string.Create(CultureInfo.InvariantCulture, $"{passabilityText} · {statusNotice}"));
    }

    private string FormatTileYieldProperty(ResourceYield tileYield, bool isWorked, string breakdown)
    {
        string yieldText = FormatStandardYield(tileYield, includeZero: true);
        string workedTag = isWorked
            ? _localization.Get("inspector.planet.yield_worked")
            : _localization.Get("inspector.planet.yield_unworked");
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

    private string ResolveClimateBiome(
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
                TerrainKind.Mountain => _localization.Get("inspector.climate.lunar_highlands"),
                TerrainKind.Hills => _localization.Get("inspector.climate.cratered_rim"),
                TerrainKind.DesertDunes => _localization.Get("inspector.climate.regolith_drift"),
                _ => _localization.Get("inspector.climate.lunar_mare"),
            };
        }

        if (bodyKind == PlanetBodyKind.DesertWorld || planetKind is PlanetKind.Mars or PlanetKind.AridMars)
        {
            return terrain is TerrainKind.Snow or TerrainKind.Glacier
                ? _localization.Get("inspector.climate.martian_polar")
                : terrain == TerrainKind.Volcano
                    ? _localization.Get("inspector.climate.volcanic_shield")
                    : _localization.Get("inspector.climate.martian_arid");
        }

        if (bodyKind == PlanetBodyKind.IceWorld || planetKind == PlanetKind.IceWorld)
        {
            return _localization.Get("inspector.climate.cryo_ice");
        }

        if (bodyKind == PlanetBodyKind.Volcanic)
        {
            return _localization.Get("inspector.climate.volcanic_shield");
        }

        if (terrain.IsWaterTerrain())
        {
            return terrain == TerrainKind.CoralReef
                ? _localization.Get("inspector.climate.tropical_reef")
                : _localization.Get("inspector.climate.marine_basin");
        }

        double halfH = Math.Max(1.0, (mapHeight - 1) * 0.5);
        double absLat = Math.Abs(row - halfH) / halfH;
        if (terrain is TerrainKind.Snow or TerrainKind.Glacier || absLat >= 0.86)
        {
            return _localization.Get("inspector.climate.polar_glacial");
        }

        if (terrain == TerrainKind.Tundra || absLat >= 0.76)
        {
            return _localization.Get("inspector.climate.subpolar_boreal");
        }

        if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Oasis or TerrainKind.Jungle || absLat <= 0.35)
        {
            return terrain is TerrainKind.Jungle or TerrainKind.Oasis
                ? _localization.Get("inspector.climate.tropical_equatorial")
                : _localization.Get("inspector.climate.subtropical_arid");
        }

        return _localization.Get("inspector.climate.temperate");
    }
}
