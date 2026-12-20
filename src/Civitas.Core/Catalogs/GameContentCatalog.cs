using System.Diagnostics.CodeAnalysis;
using Civitas.Core.City;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;

namespace Civitas.Core.Catalogs;

/// <summary>
/// Immutable, validated registry of all data-driven Civitas gameplay content definitions.
/// </summary>
public sealed partial class GameContentCatalog : IGameContentCatalog
{
    private readonly Dictionary<string, BiomeDefinition> _biomesById;
    private readonly Dictionary<TerrainKind, BiomeDefinition> _biomesByTerrain;
    private readonly Dictionary<string, UnitDefinition> _unitsById;
    private readonly Dictionary<string, IReadOnlyList<UnitDefinition>> _unitsByCivilization;
    private readonly Dictionary<string, IReadOnlyList<UnitDefinition>> _unitsByArchetype;
    private readonly IReadOnlyList<UnitDefinition> _universalUnits;
    private readonly Dictionary<string, SiteDefinition> _sitesById;
    private readonly Dictionary<SpecializedSiteKind, SiteDefinition> _sitesByKind;
    private readonly Dictionary<string, TechDefinition> _techsById;
    private readonly Dictionary<string, PlanetArchetypeDefinition> _planetsById;
    private readonly Dictionary<PlanetKind, PlanetArchetypeDefinition> _planetsByKind;
    private readonly Dictionary<string, CityBuildingDefinition> _cityBuildingsById;
    private readonly Dictionary<CityLandmarkKind, CityBuildingDefinition> _cityBuildingsByLandmark;

    /// <summary>
    /// Initializes and strictly validates a <see cref="GameContentCatalog"/>.
    /// </summary>
    public GameContentCatalog(
        IEnumerable<BiomeDefinition> biomes,
        IEnumerable<UnitDefinition> units,
        IEnumerable<SiteDefinition> sites,
        IEnumerable<TechDefinition> techs,
        IEnumerable<PlanetArchetypeDefinition> planetArchetypes)
        : this(biomes, units, sites, techs, planetArchetypes, CreateDefaultCityBuildings())
    {
    }

    /// <summary>
    /// Initializes and strictly validates a <see cref="GameContentCatalog"/> including explicit city building definitions.
    /// </summary>
    public GameContentCatalog(
        IEnumerable<BiomeDefinition> biomes,
        IEnumerable<UnitDefinition> units,
        IEnumerable<SiteDefinition> sites,
        IEnumerable<TechDefinition> techs,
        IEnumerable<PlanetArchetypeDefinition> planetArchetypes,
        IEnumerable<CityBuildingDefinition> cityBuildings)
    {
        ArgumentNullException.ThrowIfNull(biomes);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(techs);
        ArgumentNullException.ThrowIfNull(planetArchetypes);
        ArgumentNullException.ThrowIfNull(cityBuildings);

        Biomes = Array.AsReadOnly([.. biomes]);
        Units = Array.AsReadOnly([.. units]);
        Sites = Array.AsReadOnly([.. sites]);
        Techs = Array.AsReadOnly([.. techs]);
        PlanetArchetypes = Array.AsReadOnly([.. planetArchetypes]);
        CityBuildings = Array.AsReadOnly([.. cityBuildings]);

        GameContentCatalogValidator.ValidateAndThrow(this);

        _biomesById = new Dictionary<string, BiomeDefinition>(Biomes.Count, StringComparer.Ordinal);
        _biomesByTerrain = new Dictionary<TerrainKind, BiomeDefinition>();
        foreach (BiomeDefinition biome in Biomes)
        {
            _biomesById.Add(biome.Id, biome);
            _biomesByTerrain.TryAdd(biome.TerrainType, biome);
        }

        _unitsById = new Dictionary<string, UnitDefinition>(Units.Count, StringComparer.Ordinal);
        var universal = new List<UnitDefinition>();
        var civBuckets = new Dictionary<string, List<UnitDefinition>>(StringComparer.OrdinalIgnoreCase);
        var archetypeBuckets = new Dictionary<string, List<UnitDefinition>>(StringComparer.OrdinalIgnoreCase);
        foreach (UnitDefinition unit in Units)
        {
            _unitsById.Add(unit.Id, unit);
            if (unit.CivilizationId is null)
            {
                universal.Add(unit);
            }
            else
            {
                if (!civBuckets.TryGetValue(unit.CivilizationId, out List<UnitDefinition>? list))
                {
                    list = [];
                    civBuckets[unit.CivilizationId] = list;
                }

                list.Add(unit);
            }

            if (unit.ArchetypeId is not null)
            {
                if (!archetypeBuckets.TryGetValue(unit.ArchetypeId, out List<UnitDefinition>? archList))
                {
                    archList = [];
                    archetypeBuckets[unit.ArchetypeId] = archList;
                }

                archList.Add(unit);
            }
        }

        _universalUnits = universal.AsReadOnly();
        _unitsByCivilization = new Dictionary<string, IReadOnlyList<UnitDefinition>>(civBuckets.Count, StringComparer.OrdinalIgnoreCase);
        foreach ((string civId, List<UnitDefinition> list) in civBuckets)
        {
            _unitsByCivilization[civId] = list.AsReadOnly();
        }

        _unitsByArchetype = new Dictionary<string, IReadOnlyList<UnitDefinition>>(archetypeBuckets.Count, StringComparer.OrdinalIgnoreCase);
        foreach ((string archId, List<UnitDefinition> list) in archetypeBuckets)
        {
            _unitsByArchetype[archId] = list.AsReadOnly();
        }

        _sitesById = new Dictionary<string, SiteDefinition>(Sites.Count, StringComparer.Ordinal);
        _sitesByKind = new Dictionary<SpecializedSiteKind, SiteDefinition>();
        foreach (SiteDefinition site in Sites)
        {
            _sitesById.Add(site.Id, site);
            _sitesByKind.TryAdd(site.SiteKind, site);
        }

        _techsById = new Dictionary<string, TechDefinition>(Techs.Count, StringComparer.Ordinal);
        foreach (TechDefinition tech in Techs)
        {
            _techsById.Add(tech.Id, tech);
        }

        _planetsById = new Dictionary<string, PlanetArchetypeDefinition>(PlanetArchetypes.Count, StringComparer.Ordinal);
        _planetsByKind = new Dictionary<PlanetKind, PlanetArchetypeDefinition>();
        foreach (PlanetArchetypeDefinition planet in PlanetArchetypes)
        {
            _planetsById.Add(planet.Id, planet);
            _planetsByKind.TryAdd(planet.PlanetType, planet);
        }

        _cityBuildingsById = new Dictionary<string, CityBuildingDefinition>(CityBuildings.Count, StringComparer.Ordinal);
        _cityBuildingsByLandmark = new Dictionary<CityLandmarkKind, CityBuildingDefinition>();
        foreach (CityBuildingDefinition building in CityBuildings)
        {
            _cityBuildingsById.Add(building.Id, building);
            _cityBuildingsByLandmark.TryAdd(building.LandmarkKind, building);
        }
    }

    /// <summary>Gets the cached immutable built-in default <see cref="GameContentCatalog"/>.</summary>
    public static GameContentCatalog Default { get; } = CreateDefault();

    /// <inheritdoc />
    public IReadOnlyList<BiomeDefinition> Biomes { get; }

    /// <inheritdoc />
    public IReadOnlyList<UnitDefinition> Units { get; }

    /// <inheritdoc />
    public IReadOnlyList<SiteDefinition> Sites { get; }

    /// <inheritdoc />
    public IReadOnlyList<TechDefinition> Techs { get; }

    /// <inheritdoc />
    public IReadOnlyList<PlanetArchetypeDefinition> PlanetArchetypes { get; }

    /// <inheritdoc />
    public IReadOnlyList<CityBuildingDefinition> CityBuildings { get; }

    /// <inheritdoc />
    public bool TryGetBiome(string id, [NotNullWhen(true)] out BiomeDefinition? biome)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            biome = null;
            return false;
        }

        return _biomesById.TryGetValue(id, out biome);
    }

    /// <inheritdoc />
    public bool TryGetBiomeByTerrain(TerrainKind terrainType, [NotNullWhen(true)] out BiomeDefinition? biome) =>
        _biomesByTerrain.TryGetValue(terrainType, out biome);

    /// <inheritdoc />
    public bool TryGetUnit(string id, [NotNullWhen(true)] out UnitDefinition? unit)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            unit = null;
            return false;
        }

        return _unitsById.TryGetValue(id, out unit);
    }

    /// <inheritdoc />
    public IReadOnlyList<UnitDefinition> GetUnitsForCivilization(string? civilizationId)
    {
        if (string.IsNullOrWhiteSpace(civilizationId))
        {
            return _universalUnits;
        }

        return _unitsByCivilization.TryGetValue(civilizationId, out IReadOnlyList<UnitDefinition>? units)
            ? units
            : Array.Empty<UnitDefinition>();
    }

    /// <inheritdoc />
    public bool TryGetUnitVariant(UnitKind unitType, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit)
    {
        if (!string.IsNullOrWhiteSpace(civilizationId) &&
            _unitsByCivilization.TryGetValue(civilizationId, out IReadOnlyList<UnitDefinition>? civUnits))
        {
            foreach (UnitDefinition candidate in civUnits)
            {
                if (candidate.UnitType == unitType)
                {
                    unit = candidate;
                    return true;
                }
            }
        }

        foreach (UnitDefinition candidate in _universalUnits)
        {
            if (candidate.UnitType == unitType)
            {
                unit = candidate;
                return true;
            }
        }

        unit = null;
        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<UnitDefinition> GetUnitsByArchetype(string archetypeId)
    {
        if (string.IsNullOrWhiteSpace(archetypeId))
        {
            return Array.Empty<UnitDefinition>();
        }

        return _unitsByArchetype.TryGetValue(archetypeId, out IReadOnlyList<UnitDefinition>? units)
            ? units
            : Array.Empty<UnitDefinition>();
    }

    /// <inheritdoc />
    public bool TryGetUnitByArchetype(string archetypeId, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit)
    {
        if (string.IsNullOrWhiteSpace(archetypeId) ||
            !_unitsByArchetype.TryGetValue(archetypeId, out IReadOnlyList<UnitDefinition>? candidates))
        {
            unit = null;
            return false;
        }

        if (!string.IsNullOrWhiteSpace(civilizationId))
        {
            foreach (UnitDefinition candidate in candidates)
            {
                if (string.Equals(candidate.CivilizationId, civilizationId, StringComparison.OrdinalIgnoreCase))
                {
                    unit = candidate;
                    return true;
                }
            }
        }

        foreach (UnitDefinition candidate in candidates)
        {
            if (candidate.CivilizationId is null)
            {
                unit = candidate;
                return true;
            }
        }

        unit = null;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetSite(string id, [NotNullWhen(true)] out SiteDefinition? site)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            site = null;
            return false;
        }

        return _sitesById.TryGetValue(id, out site);
    }

    /// <inheritdoc />
    public bool TryGetSiteByKind(SpecializedSiteKind siteKind, [NotNullWhen(true)] out SiteDefinition? site) =>
        _sitesByKind.TryGetValue(siteKind, out site);

    /// <inheritdoc />
    public bool TryGetTech(string id, [NotNullWhen(true)] out TechDefinition? tech)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            tech = null;
            return false;
        }

        return _techsById.TryGetValue(id, out tech);
    }

    /// <inheritdoc />
    public bool TryGetPlanetArchetype(string id, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            planet = null;
            return false;
        }

        return _planetsById.TryGetValue(id, out planet);
    }

    /// <inheritdoc />
    public bool TryGetPlanetArchetypeByKind(PlanetKind planetType, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) =>
        _planetsByKind.TryGetValue(planetType, out planet);

    /// <inheritdoc />
    public bool TryGetCityBuilding(string id, [NotNullWhen(true)] out CityBuildingDefinition? building)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            building = null;
            return false;
        }

        return _cityBuildingsById.TryGetValue(id, out building);
    }

    /// <inheritdoc />
    public bool TryGetCityBuildingByLandmark(CityLandmarkKind landmarkKind, [NotNullWhen(true)] out CityBuildingDefinition? building) =>
        _cityBuildingsByLandmark.TryGetValue(landmarkKind, out building);

    /// <summary>
    /// Resolves Earth-like planetary dimensions from <paramref name="catalog"/>, falling back to
    /// <paramref name="fallback"/> when absent or (if <paramref name="overrideOnlyWhenCustom"/> is true) unmodified from built-in defaults.
    /// </summary>
    public static World.HexMapDimensions ResolveEarthPlanetDimensions(
        IGameContentCatalog catalog,
        World.HexMapDimensions fallback,
        bool overrideOnlyWhenCustom = false)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(fallback);

        PlanetArchetypeDefinition? earth = ResolvePlanetArchetype(
            catalog,
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial);
        if (earth is not null)
        {
            bool isUnmodifiedBuiltIn = Default.TryGetPlanetArchetype(earth.Id, out PlanetArchetypeDefinition? defaultArch) &&
                earth.DefaultWidth == defaultArch.DefaultWidth &&
                earth.DefaultHeight == defaultArch.DefaultHeight;
            if (!overrideOnlyWhenCustom || !isUnmodifiedBuiltIn)
            {
                return new World.HexMapDimensions(earth.DefaultWidth, earth.DefaultHeight, wrapsEastWest: true);
            }
        }

        return fallback;
    }

    /// <summary>
    /// Resolves planetary dimensions for a body archetype from <paramref name="catalog"/>, returning
    /// <paramref name="fallback"/> when absent or when built-in archetype dimensions are unmodified.
    /// </summary>
    public static World.HexMapDimensions ResolveBodyPlanetDimensions(
        IGameContentCatalog? catalog,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        string? archetypeId,
        World.HexMapDimensions fallback,
        bool allowImplicitCatalogArchetype = true)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        if (catalog is null || (!allowImplicitCatalogArchetype && string.IsNullOrWhiteSpace(archetypeId)))
        {
            return fallback;
        }

        PlanetArchetypeDefinition? archetype = ResolvePlanetArchetype(catalog, kind, bodyKind, archetypeId);
        if (archetype is null)
        {
            return fallback;
        }

        bool isUnmodifiedBuiltIn = Default.TryGetPlanetArchetype(archetype.Id, out PlanetArchetypeDefinition? defaultArch) &&
            archetype.DefaultWidth == defaultArch.DefaultWidth &&
            archetype.DefaultHeight == defaultArch.DefaultHeight;
        return !isUnmodifiedBuiltIn
            ? new World.HexMapDimensions(archetype.DefaultWidth, archetype.DefaultHeight, wrapsEastWest: true)
            : fallback;
    }

    /// <summary>
    /// Resolves the catalog archetype and effective <see cref="PlanetBodyKind"/> for a planetary body in one step
    /// so explicit <see cref="PlanetBodyKind"/> overrides never switch the selected archetype mid-generation.
    /// </summary>
    public static PlanetBodyKind ResolveArchetypeAndBodyKind(
        IGameContentCatalog? catalog,
        PlanetKind kind,
        PlanetBodyKind legacyBodyKind,
        string? explicitArchetypeId,
        out string? resolvedArchetypeId)
    {
        if (catalog is null)
        {
            resolvedArchetypeId = explicitArchetypeId;
            return legacyBodyKind;
        }

        PlanetArchetypeDefinition? archetype = ResolvePlanetArchetype(catalog, kind, legacyBodyKind, explicitArchetypeId);
        resolvedArchetypeId = archetype?.Id ?? explicitArchetypeId;
        if (archetype is null)
        {
            return legacyBodyKind;
        }

        if (!Default.TryGetPlanetArchetype(archetype.Id, out PlanetArchetypeDefinition? defaultArch) ||
            archetype.BodyKind != defaultArch.BodyKind)
        {
            return archetype.BodyKind;
        }

        return legacyBodyKind;
    }

    /// <summary>
    /// Resolves whether <paramref name="terrain"/> is passable by land units according to <paramref name="catalog"/>,
    /// falling back to <see cref="TerrainKindExtensions.IsPassableByLandUnit"/> when absent.
    /// </summary>
    public static bool IsTerrainPassable(IGameContentCatalog? catalog, TerrainKind terrain) =>
        catalog is not null && catalog.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biome)
            ? biome.Passable
            : terrain.IsPassableByLandUnit();

    /// <summary>
    /// Resolves the movement point cost of entering <paramref name="terrain"/> according to <paramref name="catalog"/>,
    /// falling back to <see cref="TerrainKindExtensions.GetMovementCost"/> when absent.
    /// </summary>
    public static int GetTerrainMovementCost(IGameContentCatalog? catalog, TerrainKind terrain) =>
        catalog is not null && catalog.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biome)
            ? biome.MovementCost
            : terrain.GetMovementCost();

    /// <summary>
    /// Resolves whether <paramref name="terrain"/> is passable by a planetary unit operating in <paramref name="domain"/>
    /// according to <paramref name="catalog"/>.
    /// </summary>
    public static bool IsTerrainPassableForUnit(IGameContentCatalog? catalog, UnitDomain domain, TerrainKind terrain) =>
        domain switch
        {
            UnitDomain.Naval => terrain.IsWaterTerrain(),
            UnitDomain.Air => true,
            _ => IsTerrainPassable(catalog, terrain),
        };

    /// <summary>
    /// Resolves the movement point cost of entering <paramref name="terrain"/> for a planetary unit in <paramref name="domain"/>
    /// according to <paramref name="catalog"/>.
    /// </summary>
    public static int GetTerrainMovementCostForUnit(IGameContentCatalog? catalog, UnitDomain domain, TerrainKind terrain) =>
        domain switch
        {
            UnitDomain.Naval => catalog is not null && catalog.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biome)
                ? Math.Max(1, biome.MovementCost)
                : terrain == TerrainKind.CoralReef ? 2 : 1,
            UnitDomain.Air => 1,
            _ => GetTerrainMovementCost(catalog, terrain),
        };

    /// <summary>
    /// Resolves the <see cref="UnitDefinition"/> matching <paramref name="spaceUnitKind"/> in <paramref name="catalog"/>,
    /// preferring a civilization-specific entry before a universal entry.
    /// </summary>
    public static bool TryResolveSpaceUnit(
        IGameContentCatalog catalog,
        Space.SpaceUnitKind spaceUnitKind,
        [NotNullWhen(true)] out UnitDefinition? unitDef,
        string? civilizationId = null,
        World.MapScale targetLayer = World.MapScale.StarSystem)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        string targetCiv = civilizationId ?? Space.SpaceUnitState.DefaultPlayerCivId;
        unitDef = null;
        foreach (UnitDefinition candidate in catalog.Units)
        {
            if (candidate.SpaceUnitType != spaceUnitKind || candidate.Layer != targetLayer)
            {
                continue;
            }

            if (string.Equals(candidate.CivilizationId, targetCiv, StringComparison.OrdinalIgnoreCase))
            {
                unitDef = candidate;
                return true;
            }

            if (candidate.CivilizationId is null && unitDef is null)
            {
                unitDef = candidate;
            }
        }

        return unitDef is not null;
    }

    /// <summary>
    /// Resolves the <see cref="UnitDefinition"/> backing <paramref name="unit"/> from <paramref name="catalog"/>,
    /// preferring an explicit <see cref="Units.PlanetaryUnitState.CatalogUnitId"/> before falling back to
    /// <see cref="IGameContentCatalog.TryGetUnitVariant"/>.
    /// </summary>
    public static bool TryResolveUnit(
        IGameContentCatalog catalog,
        Units.PlanetaryUnitState unit,
        [NotNullWhen(true)] out UnitDefinition? unitDef)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(unit);

        if (!string.IsNullOrWhiteSpace(unit.CatalogUnitId) &&
            catalog.TryGetUnit(unit.CatalogUnitId, out unitDef) &&
            unitDef.Layer == World.MapScale.Planet &&
            unitDef.Domain == unit.Kind.GetDomain() &&
            unitDef.UnitType == unit.Kind)
        {
            return true;
        }

        return catalog.TryGetUnitVariant(unit.Kind, unit.OwnerCivId, out unitDef);
    }
}
