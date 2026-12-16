using System.Diagnostics.CodeAnalysis;
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;

namespace Civitas.Core.Catalogs;

public sealed partial class GameContentCatalog
{
    private static bool IsExoticOnlyBuiltInArchetypeId(string id) =>
        id is "planet.lava_world" or
            "planet.ocean_world" or
            "planet.crystal_world" or
            "planet.bio_alien_world" or
            "planet.gas_giant" or
            "planet.ringed_ice_giant" or
            "planet.ice_moon" or
            "planet.volcanic_moon" or
            "planet.basalt_moon" or
            "planet.desert_moon" or
            "planet.cryo_world";

    /// <summary>
    /// Resolves the <see cref="PlanetArchetypeDefinition"/> in <paramref name="catalog"/> matching
    /// <paramref name="archetypeId"/>, <paramref name="bodyKind"/>, or <paramref name="kind"/>.
    /// </summary>
    public static PlanetArchetypeDefinition? ResolvePlanetArchetype(
        IGameContentCatalog catalog,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        string? archetypeId = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!string.IsNullOrWhiteSpace(archetypeId) &&
            catalog.TryGetPlanetArchetype(archetypeId, out PlanetArchetypeDefinition? explicitArchetype))
        {
            return explicitArchetype;
        }

        string? canonicalId = GetCanonicalPlanetArchetypeId(kind);
        PlanetArchetypeDefinition? canonical = null;
        if (canonicalId is not null)
        {
            _ = catalog.TryGetPlanetArchetype(canonicalId, out canonical);
        }

        if (canonical is not null && (!bodyKind.HasValue || canonical.BodyKind == bodyKind.Value))
        {
            return canonical;
        }

        if (bodyKind.HasValue)
        {
            PlanetArchetypeDefinition? builtInExact = null;
            foreach (PlanetArchetypeDefinition candidate in catalog.PlanetArchetypes)
            {
                if (IsExoticOnlyBuiltInArchetypeId(candidate.Id))
                {
                    continue;
                }

                if (candidate.PlanetType == kind && candidate.BodyKind == bodyKind.Value)
                {
                    if (!Default.TryGetPlanetArchetype(candidate.Id, out _))
                    {
                        return candidate;
                    }

                    builtInExact ??= candidate;
                }
            }

            if (builtInExact is not null)
            {
                return builtInExact;
            }

            if (canonical is not null &&
                Default.TryGetPlanetArchetype(canonicalId!, out PlanetArchetypeDefinition? defCanonical) &&
                bodyKind.Value == defCanonical.BodyKind &&
                canonical.BodyKind != defCanonical.BodyKind)
            {
                return canonical;
            }
        }

        if (bodyKind == PlanetBodyKind.Moon)
        {
            return catalog.TryGetPlanetArchetype("planet.lunar_moon", out PlanetArchetypeDefinition? moon) &&
                   moon.BodyKind == PlanetBodyKind.Moon
                ? moon
                : FindFirstArchetypeByBodyKind(catalog, PlanetBodyKind.Moon);
        }

        if (bodyKind == PlanetBodyKind.Barren)
        {
            return catalog.TryGetPlanetArchetype("planet.barren_rock", out PlanetArchetypeDefinition? barren) &&
                   barren.BodyKind == PlanetBodyKind.Barren
                ? barren
                : FindFirstArchetypeByBodyKind(catalog, PlanetBodyKind.Barren);
        }

        if (bodyKind == PlanetBodyKind.GasGiant)
        {
            return FindFirstArchetypeByBodyKind(catalog, PlanetBodyKind.GasGiant);
        }

        if (!bodyKind.HasValue)
        {
            foreach (PlanetArchetypeDefinition candidate in catalog.PlanetArchetypes)
            {
                if (!IsExoticOnlyBuiltInArchetypeId(candidate.Id) && candidate.PlanetType == kind)
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    internal static string? GetCanonicalPlanetArchetypeId(PlanetKind kind) => kind switch
    {
        PlanetKind.EarthLike => "planet.earth_like",
        PlanetKind.AridMars => "planet.arid_mars",
        PlanetKind.Mars => "planet.mars",
        PlanetKind.IceWorld => "planet.ice_world",
        PlanetKind.VolcanicToxic => "planet.volcanic_toxic",
        _ => null,
    };

    private static PlanetBodyKind? GetDefaultCanonicalBodyKind(PlanetKind kind) => kind switch
    {
        PlanetKind.EarthLike => PlanetBodyKind.Terrestrial,
        PlanetKind.AridMars => PlanetBodyKind.DesertWorld,
        PlanetKind.Mars => PlanetBodyKind.DesertWorld,
        PlanetKind.IceWorld => PlanetBodyKind.IceWorld,
        PlanetKind.VolcanicToxic => PlanetBodyKind.Volcanic,
        _ => null,
    };

    internal static bool HasPlanetArchetypeCoverage(
        IReadOnlyList<PlanetArchetypeDefinition> planets,
        PlanetKind kind,
        PlanetBodyKind bodyKind)
    {
        string? canonicalId = GetCanonicalPlanetArchetypeId(kind);
        PlanetArchetypeDefinition? canonical = null;
        if (canonicalId is not null)
        {
            foreach (PlanetArchetypeDefinition p in planets)
            {
                if (string.Equals(p.Id, canonicalId, StringComparison.Ordinal))
                {
                    canonical = p;
                    break;
                }
            }
        }

        if (canonical is not null && canonical.BodyKind == bodyKind)
        {
            return true;
        }

        foreach (PlanetArchetypeDefinition candidate in planets)
        {
            if (IsExoticOnlyBuiltInArchetypeId(candidate.Id))
            {
                continue;
            }

            if (candidate.PlanetType == kind && candidate.BodyKind == bodyKind)
            {
                return true;
            }
        }

        if (canonical is not null &&
            GetDefaultCanonicalBodyKind(kind) is { } defaultBodyKind &&
            bodyKind == defaultBodyKind)
        {
            return true;
        }

        if (bodyKind is PlanetBodyKind.Moon or PlanetBodyKind.Barren or PlanetBodyKind.GasGiant)
        {
            foreach (PlanetArchetypeDefinition candidate in planets)
            {
                if (!IsExoticOnlyBuiltInArchetypeId(candidate.Id) && candidate.BodyKind == bodyKind)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static PlanetArchetypeDefinition? FindFirstArchetypeByBodyKind(
        IGameContentCatalog catalog,
        PlanetBodyKind bodyKind)
    {
        foreach (PlanetArchetypeDefinition candidate in catalog.PlanetArchetypes)
        {
            if (!IsExoticOnlyBuiltInArchetypeId(candidate.Id) && candidate.BodyKind == bodyKind)
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns a view of <paramref name="catalog"/> whose terrain-to-biome lookups prefer biomes listed in
    /// <paramref name="planetArchetypeId"/>'s <see cref="PlanetArchetypeDefinition.AllowedBiomeIds"/>.
    /// </summary>
    public static IGameContentCatalog ScopeToPlanet(IGameContentCatalog catalog, string? planetArchetypeId)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (string.IsNullOrWhiteSpace(planetArchetypeId) ||
            !catalog.TryGetPlanetArchetype(planetArchetypeId, out PlanetArchetypeDefinition? archetype))
        {
            return catalog;
        }

        var scopedBiomes = new Dictionary<TerrainKind, BiomeDefinition>();
        bool differsFromGlobalLookup = false;
        foreach (string biomeId in archetype.AllowedBiomeIds)
        {
            if (catalog.TryGetBiome(biomeId, out BiomeDefinition? biome) &&
                scopedBiomes.TryAdd(biome.TerrainType, biome) &&
                (!catalog.TryGetBiomeByTerrain(biome.TerrainType, out BiomeDefinition? globalBiome) ||
                 !ReferenceEquals(globalBiome, biome)))
            {
                differsFromGlobalLookup = true;
            }
        }

        return differsFromGlobalLookup ? new PlanetScopedCatalogView(catalog, scopedBiomes) : catalog;
    }

    internal static bool IsSpaceUnitUnlocked(
        IGameContentCatalog catalog,
        Space.SpaceUnitKind kind,
        Progression.ProgressionState progression) =>
        !TryResolveSpaceUnit(catalog, kind, out UnitDefinition? unitDef) ||
        IsUnitUnlocked(catalog, unitDef.Id, progression);

    internal static bool IsUnitUnlocked(
        IGameContentCatalog catalog,
        string unitId,
        Progression.ProgressionState progression)
    {
        bool declaredUnlock = false;
        foreach (TechDefinition tech in catalog.Techs)
        {
            if (tech.UnlocksUnitIds.Contains(unitId, StringComparer.Ordinal))
            {
                declaredUnlock = true;
                if (progression.IsUnlocked(tech.Id))
                {
                    return true;
                }
            }
        }

        return !declaredUnlock;
    }

    internal static int ScaleTransferMovementPoints(int sourceRemainingMp, int sourceMaxMp, int targetMaxMp)
    {
        if (targetMaxMp <= 0 || sourceRemainingMp <= 0)
        {
            return 0;
        }

        if (sourceMaxMp <= 0)
        {
            return Math.Min(sourceRemainingMp, targetMaxMp);
        }

        return (int)Math.Clamp(((long)sourceRemainingMp * targetMaxMp) / sourceMaxMp, 0L, targetMaxMp);
    }

    internal static bool IsSiteUnlocked(
        IGameContentCatalog catalog,
        SiteDefinition site,
        Progression.ProgressionState progression)
    {
        if (site.UnlockTechId is not null && !progression.IsUnlocked(site.UnlockTechId))
        {
            return false;
        }

        bool declaredUnlock = false;
        foreach (TechDefinition tech in catalog.Techs)
        {
            if (tech.UnlocksSiteIds.Contains(site.Id, StringComparer.Ordinal))
            {
                declaredUnlock = true;
                if (progression.IsUnlocked(tech.Id))
                {
                    return true;
                }
            }
        }

        return !declaredUnlock;
    }

    private sealed class PlanetScopedCatalogView(
        IGameContentCatalog inner,
        Dictionary<TerrainKind, BiomeDefinition> scopedBiomesByTerrain) : IGameContentCatalog
    {
        public IReadOnlyList<BiomeDefinition> Biomes => inner.Biomes;
        public IReadOnlyList<UnitDefinition> Units => inner.Units;
        public IReadOnlyList<SiteDefinition> Sites => inner.Sites;
        public IReadOnlyList<TechDefinition> Techs => inner.Techs;
        public IReadOnlyList<PlanetArchetypeDefinition> PlanetArchetypes => inner.PlanetArchetypes;
        public IReadOnlyList<CityBuildingDefinition> CityBuildings => inner.CityBuildings;

        public bool TryGetBiome(string id, [NotNullWhen(true)] out BiomeDefinition? biome) =>
            inner.TryGetBiome(id, out biome);

        public bool TryGetBiomeByTerrain(TerrainKind terrainType, [NotNullWhen(true)] out BiomeDefinition? biome) =>
            scopedBiomesByTerrain.TryGetValue(terrainType, out biome) ||
            inner.TryGetBiomeByTerrain(terrainType, out biome);

        public bool TryGetUnit(string id, [NotNullWhen(true)] out UnitDefinition? unit) => inner.TryGetUnit(id, out unit);
        public IReadOnlyList<UnitDefinition> GetUnitsForCivilization(string? civilizationId) => inner.GetUnitsForCivilization(civilizationId);
        public bool TryGetUnitVariant(UnitKind unitType, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit) => inner.TryGetUnitVariant(unitType, civilizationId, out unit);
        public IReadOnlyList<UnitDefinition> GetUnitsByArchetype(string archetypeId) => inner.GetUnitsByArchetype(archetypeId);
        public bool TryGetUnitByArchetype(string archetypeId, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit) => inner.TryGetUnitByArchetype(archetypeId, civilizationId, out unit);
        public bool TryGetSite(string id, [NotNullWhen(true)] out SiteDefinition? site) => inner.TryGetSite(id, out site);
        public bool TryGetSiteByKind(SpecializedSiteKind siteKind, [NotNullWhen(true)] out SiteDefinition? site) => inner.TryGetSiteByKind(siteKind, out site);
        public bool TryGetTech(string id, [NotNullWhen(true)] out TechDefinition? tech) => inner.TryGetTech(id, out tech);
        public bool TryGetPlanetArchetype(string id, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) => inner.TryGetPlanetArchetype(id, out planet);
        public bool TryGetPlanetArchetypeByKind(PlanetKind planetType, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) => inner.TryGetPlanetArchetypeByKind(planetType, out planet);
        public bool TryGetCityBuilding(string id, [NotNullWhen(true)] out CityBuildingDefinition? building) => inner.TryGetCityBuilding(id, out building);
        public bool TryGetCityBuildingByLandmark(CityLandmarkKind landmarkKind, [NotNullWhen(true)] out CityBuildingDefinition? building) => inner.TryGetCityBuildingByLandmark(landmarkKind, out building);
    }
}
