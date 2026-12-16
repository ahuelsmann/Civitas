using System.Globalization;
using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Application.Localization;

/// <summary>
/// Convenience helpers translating <c>Civitas.Core</c> enums and scales through an <see cref="ILocalizationService"/>
/// while keeping <c>Civitas.Core</c> completely free of localization dependencies.
/// </summary>
public static class LocalizationDisplayHelpers
{
    public static string GetScaleName(this ILocalizationService localization, MapScale scale)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"scale.{scale}");
    }

    public static string GetTerrainName(this ILocalizationService localization, TerrainKind terrain)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.terrain.{terrain}");
    }

    public static string GetUnitName(this ILocalizationService localization, UnitKind unitKind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.unit.{unitKind}");
    }

    public static string GetUnitActionName(this ILocalizationService localization, UnitActionKind actionKind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.unit_action.{actionKind}");
    }

    public static string GetWeatherName(this ILocalizationService localization, WeatherKind weatherKind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.weather.{weatherKind}");
    }

    public static string GetImprovementName(this ILocalizationService localization, TileImprovementKind improvement)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.improvement.{improvement}");
    }

    public static string GetSiteName(this ILocalizationService localization, SpecializedSiteKind siteKind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.site.{siteKind}");
    }

    public static string GetCityLandmarkName(this ILocalizationService localization, CityLandmarkKind landmark)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.city_landmark.{landmark}");
    }

    public static string GetCityZoneName(this ILocalizationService localization, CityZoneKind zone)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.city_zone.{zone}");
    }

    public static string GetResourceName(this ILocalizationService localization, ResourceKind resource)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.resource.{resource}");
    }

    public static string GetPlanetBodyKindName(this ILocalizationService localization, PlanetBodyKind bodyKind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.body_kind.{bodyKind}");
    }

    public static bool TryGet(this ILocalizationService localization, string key, out string value)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (string.IsNullOrWhiteSpace(key))
        {
            value = string.Empty;
            return false;
        }

        CivitasLanguage language = localization.CurrentLanguage;
        if (localization.GetCatalog(language).TryGetValue(key, out string? found) &&
            !string.IsNullOrWhiteSpace(found))
        {
            value = found;
            return true;
        }

        if (language != CivitasLanguage.English &&
            localization.GetCatalog(CivitasLanguage.English).TryGetValue(key, out string? fallback) &&
            !string.IsNullOrWhiteSpace(fallback))
        {
            value = fallback;
            return true;
        }

        value = string.Empty;
        return false;
    }

    public static string GetCelestialBodyName(this ILocalizationService localization, string canonicalName)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (string.IsNullOrWhiteSpace(canonicalName))
        {
            return string.Empty;
        }

        return localization.TryGet($"enum.celestial_body.{canonicalName}", out string localized)
            ? localized
            : canonicalName;
    }

    public static string GetSpaceUnitName(this ILocalizationService localization, SpaceUnitKind unitKind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.space_unit.{unitKind}");
    }

    public static string GetSpaceUnitName(
        this ILocalizationService localization,
        IGameContentCatalog? contentCatalog,
        SpaceUnitKind unitKind,
        string? civilizationId = null,
        MapScale targetLayer = MapScale.StarSystem)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (contentCatalog is not null &&
            (GameContentCatalog.TryResolveSpaceUnit(contentCatalog, unitKind, out UnitDefinition? unitDef, civilizationId, targetLayer) ||
             (targetLayer == MapScale.Galaxy &&
              GameContentCatalog.TryResolveSpaceUnit(contentCatalog, unitKind, out unitDef, civilizationId, MapScale.StarSystem))))
        {
            return localization.TryGet(unitDef.DisplayNameKey, out string localized)
                ? localized
                : unitDef.DisplayNameKey;
        }

        return localization.GetSpaceUnitName(unitKind);
    }

    public static string GetSpectralClassName(this ILocalizationService localization, SunSpectralClass spectral)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.spectral.{spectral}");
    }

    public static string GetStarColorName(this ILocalizationService localization, StarColor color)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.star_color.{color}");
    }

    public static string GetStarSizeName(this ILocalizationService localization, StarSize size)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.star_size.{size}");
    }

    public static string GetStrategyName(this ILocalizationService localization, AiStrategyProfile strategy)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.strategy.{strategy}");
    }

    public static string GetPlanetKindName(this ILocalizationService localization, PlanetKind kind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.planet_kind.{kind}");
    }

    public static string GetBorderTileKindName(this ILocalizationService localization, BorderTileKind kind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.border_kind.{kind}");
    }

    public static string GetBorderCrossingRegimeName(this ILocalizationService localization, BorderCrossingRegime regime)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.crossing_regime.{regime}");
    }

    public static string GetQuadrantName(this ILocalizationService localization, GalacticQuadrant quadrant)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.quadrant.{quadrant}");
    }

    public static string GetDepositFlavorName(this ILocalizationService localization, ResourceDepositFlavor flavor)
    {
        ArgumentNullException.ThrowIfNull(localization);
        string resolved = localization.Get($"enum.flavor.{flavor}");
        return resolved.StartsWith('[') ? flavor.GetDisplayName() : resolved;
    }

    public static string GetTerraformActionLabel(this ILocalizationService localization, TerrainTransformationRule rule)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(rule);

        string key = string.Create(CultureInfo.InvariantCulture, $"enum.terraform.{rule.SourceTerrain}");
        string resolved = localization.Get(key);
        return resolved.StartsWith('[') ? rule.ActionLabel : resolved;
    }

    public static string GetWeatherEffectSummary(
        this ILocalizationService localization,
        WeatherKind weather,
        bool hasSpaceEraEnergyBonus = false)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return weather switch
        {
            WeatherKind.Clear => localization.Get("inspector.weather_effect.clear"),
            WeatherKind.RainCloud => localization.Get("inspector.weather_effect.rain"),
            WeatherKind.StormCloud => localization.Get(hasSpaceEraEnergyBonus ? "inspector.weather_effect.storm_space" : "inspector.weather_effect.storm"),
            WeatherKind.Tornado => localization.Get("inspector.weather_effect.tornado"),
            WeatherKind.Blizzard => localization.Get("inspector.weather_effect.blizzard"),
            _ => weather.GetEffectSummary(hasSpaceEraEnergyBonus),
        };
    }

    public static string GetTerrainVariantName(
        this ILocalizationService localization,
        TerrainKind terrain,
        TerrainVariant variant,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial,
        string? planetArchetypeId = null)
    {
        ArgumentNullException.ThrowIfNull(localization);

        if (!string.IsNullOrWhiteSpace(planetArchetypeId))
        {
            string archKey = string.Create(CultureInfo.InvariantCulture, $"enum.variant.{planetArchetypeId}.{terrain}.{variant.Index}");
            string archResolved = localization.Get(archKey);
            if (!archResolved.StartsWith('['))
            {
                return archResolved;
            }

            if (TerrainVariantCatalog.HasExoticArchetypeVariantName(planetArchetypeId, terrain, variant.Index))
            {
                return TerrainVariantCatalog.GetVariantDisplayName(terrain, variant, bodyKind, planetArchetypeId);
            }
        }

        string specializedKey = string.Create(CultureInfo.InvariantCulture, $"enum.variant.{bodyKind}.{terrain}.{variant.Index}");
        string specialized = localization.Get(specializedKey);
        if (!specialized.StartsWith('['))
        {
            return specialized;
        }

        string standardKey = string.Create(CultureInfo.InvariantCulture, $"enum.variant.{terrain}.{variant.Index}");
        string standard = localization.Get(standardKey);
        if (!standard.StartsWith('['))
        {
            return standard;
        }

        return TerrainVariantCatalog.GetVariantDisplayName(terrain, variant, bodyKind, planetArchetypeId);
    }

    public static string GetProgressionNodeName(this ILocalizationService localization, ProgressionNode node)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(node);
        return localization.TryGet(node.Name, out string localized) ? localized : node.Name;
    }

    public static string GetTechName(
        this ILocalizationService localization,
        IGameContentCatalog? contentCatalog,
        string techId)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (string.IsNullOrWhiteSpace(techId))
        {
            return string.Empty;
        }

        if (contentCatalog is not null &&
            contentCatalog.TryGetTech(techId, out TechDefinition? tech))
        {
            return localization.TryGet(tech.DisplayNameKey, out string localized)
                ? localized
                : tech.DisplayNameKey;
        }

        return localization.TryGet(techId, out string fallback) ? fallback : techId;
    }

    public static string GetSiteName(
        this ILocalizationService localization,
        IGameContentCatalog? contentCatalog,
        SpecializedSiteKind kind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (contentCatalog is not null &&
            contentCatalog.TryGetSiteByKind(kind, out SiteDefinition? siteDef))
        {
            return localization.TryGet(siteDef.DisplayNameKey, out string localized)
                ? localized
                : siteDef.DisplayNameKey;
        }

        return localization.GetSiteName(kind);
    }

    public static string GetBiomeName(
        this ILocalizationService localization,
        IGameContentCatalog? contentCatalog,
        TerrainKind terrain,
        string? planetArchetypeId = null)
    {
        ArgumentNullException.ThrowIfNull(localization);
        IGameContentCatalog? scoped = contentCatalog is not null
            ? GameContentCatalog.ScopeToPlanet(contentCatalog, planetArchetypeId)
            : null;
        if (scoped is not null &&
            scoped.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biomeDef))
        {
            return localization.TryGet(biomeDef.DisplayNameKey, out string localized)
                ? localized
                : biomeDef.DisplayNameKey;
        }

        return localization.GetTerrainName(terrain);
    }

    public static string GetPlanetArchetypeName(
        this ILocalizationService localization,
        IGameContentCatalog? contentCatalog,
        PlanetKind kind,
        PlanetBodyKind? bodyKind = null,
        string? archetypeId = null)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (contentCatalog is not null &&
            GameContentCatalog.ResolvePlanetArchetype(contentCatalog, kind, bodyKind, archetypeId) is { } arch)
        {
            return localization.TryGet(arch.DisplayNameKey, out string localized)
                ? localized
                : arch.DisplayNameKey;
        }

        return localization.GetPlanetKindName(kind);
    }

    public static string GetPlanetBodyDisplayName(
        this ILocalizationService localization,
        PlanetArchetypeDefinition? planetArch,
        PlanetBodyKind bodyKind)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (planetArch is not null &&
            (planetArch.DisplayNameKey.StartsWith("enum.planet_archetype.", StringComparison.Ordinal) ||
             !GameContentCatalog.Default.TryGetPlanetArchetype(planetArch.Id, out PlanetArchetypeDefinition? defaultArch) ||
             !string.Equals(planetArch.DisplayNameKey, defaultArch.DisplayNameKey, StringComparison.Ordinal)))
        {
            return localization.TryGet(planetArch.DisplayNameKey, out string localized)
                ? localized
                : planetArch.DisplayNameKey;
        }

        return localization.GetPlanetBodyKindName(bodyKind);
    }

    public static string GetProgressionNodeSummary(this ILocalizationService localization, ProgressionNode node)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(node);
        return localization.TryGet(node.Summary, out string localized) ? localized : node.Summary;
    }

    public static string GetDiplomaticStanceName(this ILocalizationService localization, DiplomaticStance stance)
    {
        ArgumentNullException.ThrowIfNull(localization);
        return localization.Get($"enum.diplomatic_stance.{stance}");
    }

    public static string FormatUnitActionStatus(this ILocalizationService localization, UnitActionResult? result)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (result is null)
        {
            return string.Empty;
        }

        if (result.Succeeded)
        {
            if (result.ActionKind is UnitActionKind.SurveyArea or UnitActionKind.ChartWaters or UnitActionKind.AerialRecon &&
                result.RevealedRadius > 0)
            {
                return localization.Format(
                    "hud.unit_action.recon_revealed",
                    localization.GetUnitActionName(result.ActionKind),
                    result.RevealedRadius,
                    result.RevealedTileCount);
            }

            if (result.ActionKind == UnitActionKind.DiplomaticMission &&
                result.DiplomaticMissionCompleted &&
                !string.IsNullOrWhiteSpace(result.DiplomaticRivalName) &&
                result.DiplomaticNewStance is { } stance)
            {
                return localization.Format(
                    "hud.unit_action.diplomatic_mission",
                    result.DiplomaticRivalName,
                    result.DiplomaticRelationDelta,
                    localization.GetDiplomaticStanceName(stance),
                    result.DiplomaticCreditsGained);
            }

            if (result.ActionKind == UnitActionKind.BuildImprovement &&
                result.ImprovementBuilt &&
                result.BuiltImprovementKind != TileImprovementKind.None)
            {
                (int col, int row) = result.TargetCoord.ToOffset();
                return localization.Format(
                    "hud.unit_action.improvement_built",
                    localization.GetImprovementName(result.BuiltImprovementKind),
                    col,
                    row);
            }
        }
        else if (result.ActionKind is UnitActionKind.SurveyArea or UnitActionKind.ChartWaters or UnitActionKind.AerialRecon or UnitActionKind.DiplomaticMission or UnitActionKind.BuildImprovement)
        {
            string actionName = localization.GetUnitActionName(result.ActionKind);
            if (result.Summary.Contains("requires", StringComparison.Ordinal))
            {
                return localization.Format("hud.unit_action.no_ap", actionName);
            }

            if (result.Summary.Contains("within", StringComparison.Ordinal))
            {
                return localization.Format("hud.unit_action.out_of_range", actionName);
            }

            if (result.ActionKind == UnitActionKind.DiplomaticMission &&
                result.Summary.Contains("No rival", StringComparison.Ordinal))
            {
                return localization.Get("hud.unit_action.no_diplomatic_target");
            }

            if (result.ActionKind != UnitActionKind.BuildImprovement)
            {
                return localization.Format("hud.unit_action.failed", actionName);
            }
        }

        return result.Summary;
    }
}
