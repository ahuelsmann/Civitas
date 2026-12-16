using System.Diagnostics.CodeAnalysis;
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Read-only, validated registry of all data-driven Civitas gameplay content definitions.
/// </summary>
public interface IGameContentCatalog
{
    /// <summary>Gets all cataloged biomes in canonical order.</summary>
    IReadOnlyList<BiomeDefinition> Biomes { get; }

    /// <summary>Gets all cataloged standard and civilization-specific units in canonical order.</summary>
    IReadOnlyList<UnitDefinition> Units { get; }

    /// <summary>Gets all cataloged specialized sites in canonical order.</summary>
    IReadOnlyList<SiteDefinition> Sites { get; }

    /// <summary>Gets all cataloged technologies in canonical order.</summary>
    IReadOnlyList<TechDefinition> Techs { get; }

    /// <summary>Gets all cataloged planet archetypes in canonical order.</summary>
    IReadOnlyList<PlanetArchetypeDefinition> PlanetArchetypes { get; }

    /// <summary>Gets all cataloged city buildings and landmarks in canonical order.</summary>
    IReadOnlyList<CityBuildingDefinition> CityBuildings { get; }

    /// <summary>Attempts to retrieve a <see cref="BiomeDefinition"/> by its unique <paramref name="id"/>.</summary>
    bool TryGetBiome(string id, [NotNullWhen(true)] out BiomeDefinition? biome);

    /// <summary>Attempts to retrieve the primary <see cref="BiomeDefinition"/> for <paramref name="terrainType"/>.</summary>
    bool TryGetBiomeByTerrain(TerrainKind terrainType, [NotNullWhen(true)] out BiomeDefinition? biome);

    /// <summary>Attempts to retrieve a <see cref="UnitDefinition"/> by its unique <paramref name="id"/>.</summary>
    bool TryGetUnit(string id, [NotNullWhen(true)] out UnitDefinition? unit);

    /// <summary>Returns all <see cref="UnitDefinition"/> entries registered for <paramref name="civilizationId"/> (or universal units when <see langword="null"/>).</summary>
    IReadOnlyList<UnitDefinition> GetUnitsForCivilization(string? civilizationId);

    /// <summary>
    /// Attempts to resolve a <see cref="UnitDefinition"/> matching <paramref name="unitType"/> for
    /// <paramref name="civilizationId"/>, falling back to the universal unit definition if no civ-specific variant exists.
    /// </summary>
    bool TryGetUnitVariant(UnitKind unitType, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit);

    /// <summary>Returns all <see cref="UnitDefinition"/> entries sharing horizontal <paramref name="archetypeId"/>.</summary>
    IReadOnlyList<UnitDefinition> GetUnitsByArchetype(string archetypeId);

    /// <summary>
    /// Attempts to resolve a <see cref="UnitDefinition"/> matching horizontal <paramref name="archetypeId"/>
    /// for <paramref name="civilizationId"/>, falling back to the universal archetype entry if no civ-specific variant exists.
    /// </summary>
    bool TryGetUnitByArchetype(string archetypeId, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit);

    /// <summary>Attempts to retrieve a <see cref="SiteDefinition"/> by its unique <paramref name="id"/>.</summary>
    bool TryGetSite(string id, [NotNullWhen(true)] out SiteDefinition? site);

    /// <summary>Attempts to retrieve the primary <see cref="SiteDefinition"/> for <paramref name="siteKind"/>.</summary>
    bool TryGetSiteByKind(SpecializedSiteKind siteKind, [NotNullWhen(true)] out SiteDefinition? site);

    /// <summary>Attempts to retrieve a <see cref="TechDefinition"/> by its unique <paramref name="id"/>.</summary>
    bool TryGetTech(string id, [NotNullWhen(true)] out TechDefinition? tech);

    /// <summary>Attempts to retrieve a <see cref="PlanetArchetypeDefinition"/> by its unique <paramref name="id"/>.</summary>
    bool TryGetPlanetArchetype(string id, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet);

    /// <summary>Attempts to retrieve the primary <see cref="PlanetArchetypeDefinition"/> for <paramref name="planetType"/>.</summary>
    bool TryGetPlanetArchetypeByKind(PlanetKind planetType, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet);

    /// <summary>Attempts to retrieve a <see cref="CityBuildingDefinition"/> by its unique <paramref name="id"/>.</summary>
    bool TryGetCityBuilding(string id, [NotNullWhen(true)] out CityBuildingDefinition? building);

    /// <summary>Attempts to retrieve the primary <see cref="CityBuildingDefinition"/> for <paramref name="landmarkKind"/>.</summary>
    bool TryGetCityBuildingByLandmark(CityLandmarkKind landmarkKind, [NotNullWhen(true)] out CityBuildingDefinition? building);
}
