using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// High-level celestial body classification for a <see cref="Planet"/> inside a <see cref="StarSystem"/>.
/// </summary>
public enum PlanetBodyKind
{
    Terrestrial = 0,
    DesertWorld = 1,
    IceWorld = 2,
    GasGiant = 3,
    Moon = 4,
    Barren = 5,
    Volcanic = 6,
}

/// <summary>
/// Domain helpers for <see cref="PlanetBodyKind"/> atmospheric and environmental rules.
/// </summary>
public static class PlanetBodyKindExtensions
{
    /// <summary>
    /// Returns whether <paramref name="bodyKind"/> supports an atmosphere with dynamic weather systems.
    /// Airless moons (<see cref="PlanetBodyKind.Moon"/>) and barren worlds (<see cref="PlanetBodyKind.Barren"/>)
    /// have no weather.
    /// </summary>
    public static bool SupportsWeather(this PlanetBodyKind bodyKind)
    {
        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        return bodyKind is not (PlanetBodyKind.Moon or PlanetBodyKind.Barren);
    }

    /// <summary>
    /// Returns whether <paramref name="bodyKind"/> supports high-latitude polar blizzards.
    /// Excludes airless moons, barren worlds, and arid Mars-class desert worlds.
    /// </summary>
    public static bool SupportsBlizzards(this PlanetBodyKind bodyKind)
    {
        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        return bodyKind is PlanetBodyKind.Terrestrial or PlanetBodyKind.IceWorld;
    }

    /// <summary>
    /// Returns whether <paramref name="bodyKind"/> with <paramref name="kind"/> supports surface liquid rivers.
    /// Strictly limited to wet Earth-like terrestrial worlds.
    /// </summary>
    public static bool SupportsRivers(this PlanetBodyKind bodyKind, PlanetKind kind)
    {
        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        return bodyKind == PlanetBodyKind.Terrestrial && kind == PlanetKind.EarthLike;
    }

    /// <summary>
    /// Returns whether <paramref name="bodyKind"/> with <paramref name="kind"/> supports living biosphere deposits
    /// such as herds, crops, sea life, and terrestrial exploration POIs.
    /// </summary>
    public static bool SupportsLivingDeposits(this PlanetBodyKind bodyKind, PlanetKind kind)
    {
        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        return bodyKind == PlanetBodyKind.Terrestrial && kind is PlanetKind.EarthLike or PlanetKind.IceWorld or PlanetKind.AridMars;
    }

    /// <summary>
    /// Returns whether <paramref name="bodyKind"/> supports terrestrial surface colonization and
    /// land-based Settler units (<see langword="false"/> for <see cref="PlanetBodyKind.GasGiant"/>).
    /// </summary>
    public static bool SupportsTerrestrialSettler(this PlanetBodyKind bodyKind)
    {
        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        return bodyKind != PlanetBodyKind.GasGiant;
    }
}

/// <summary>
/// Strongly-typed planetary domain object supporting zero-waste lazy deterministic <see cref="PlanetWorldMap"/>
/// materialization on first access or direct injection for already-generated worlds such as Earth.
/// </summary>
[CLSCompliant(false)]
public sealed class Planet
{
    private PlanetWorldMap? _map;
    private readonly IGameContentCatalog? _contentCatalog;
    private readonly string? _planetArchetypeId;
    private readonly bool _preserveLegacyKindWhenImplicit;
    private readonly bool _allowImplicitCatalogArchetype;

    /// <summary>
    /// Initializes a <see cref="Planet"/> with lazy deterministic map generation from <paramref name="planetSeed"/>
    /// or an injected <paramref name="existingMap"/>.
    /// </summary>
    public Planet(
        int id,
        string name,
        WorldSeed planetSeed,
        HexCoord coord,
        PlanetBodyKind bodyKind,
        PlanetKind generationKind,
        HexMapDimensions mapDimensions,
        bool isHomeworld = false,
        PlanetMap? existingMap = null,
        IGameContentCatalog? contentCatalog = null,
        string? planetArchetypeId = null,
        bool preserveLegacyKindWhenImplicit = false,
        bool hasRings = false,
        int? parentPlanetId = null,
        bool allowImplicitCatalogArchetype = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (parentPlanetId.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(parentPlanetId.Value);
        }
        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(generationKind))
        {
            throw new ArgumentOutOfRangeException(nameof(generationKind), generationKind, "PlanetKind must be a defined enum value.");
        }

        ArgumentNullException.ThrowIfNull(mapDimensions);

        if (existingMap is not null)
        {
            if (!Equals(existingMap.Dimensions, mapDimensions))
            {
                throw new ArgumentException(
                    "Injected PlanetMap dimensions must match MapDimensions.",
                    nameof(existingMap));
            }

            _map = new PlanetWorldMap(existingMap);
        }

        Id = id;
        Name = name;
        PlanetSeed = planetSeed;
        Coord = coord;
        BodyKind = bodyKind;
        GenerationKind = generationKind;
        MapDimensions = mapDimensions;
        IsHomeworld = isHomeworld;
        HasRings = hasRings;
        ParentPlanetId = parentPlanetId;
        _contentCatalog = contentCatalog;
        _planetArchetypeId = planetArchetypeId;
        _preserveLegacyKindWhenImplicit = preserveLegacyKindWhenImplicit;
        _allowImplicitCatalogArchetype = allowImplicitCatalogArchetype;
    }

    /// <summary>Gets the planet identifier within its <see cref="StarSystem"/>.</summary>
    public int Id { get; }

    /// <summary>Gets the planet or moon display name.</summary>
    public string Name { get; }

    /// <summary>Gets the deterministic <see cref="WorldSeed"/> governing this planet's surface generation.</summary>
    public WorldSeed PlanetSeed { get; }

    /// <summary>Gets the star-system hex coordinate occupied by this body.</summary>
    public HexCoord Coord { get; }

    /// <summary>Gets the celestial classification of this body.</summary>
    public PlanetBodyKind BodyKind { get; }

    /// <summary>Gets the procedural terrain archetype used when materializing the surface map.</summary>
    public PlanetKind GenerationKind { get; }

    /// <summary>Gets the optional catalog planet archetype identifier assigned to this body.</summary>
    public string? PlanetArchetypeId => _planetArchetypeId;

    /// <summary>Gets the dimensions used when materializing <see cref="Map"/>.</summary>
    public HexMapDimensions MapDimensions { get; }

    /// <summary>Gets whether this planet is the player's starting homeworld.</summary>
    public bool IsHomeworld { get; }

    /// <summary>Gets whether this celestial body has a planetary ring system.</summary>
    public bool HasRings { get; }

    /// <summary>Gets the optional parent planet <see cref="Id"/> when this body is an orbiting moon.</summary>
    public int? ParentPlanetId { get; }

    /// <summary>Gets whether <see cref="Map"/> has already been materialized in memory.</summary>
    public bool IsMapMaterialized => Volatile.Read(ref _map) is not null;

    /// <summary>
    /// Gets the strongly-typed <see cref="PlanetWorldMap"/> for this planet, lazily generating it
    /// deterministically from <see cref="PlanetSeed"/> on first access when not pre-injected.
    /// </summary>
    public PlanetWorldMap Map => MaterializeMap(useParallel: false, CancellationToken.None);

    /// <summary>
    /// Returns the cached <see cref="PlanetWorldMap"/> or materializes it deterministically
    /// with optional row-level <see cref="Parallel"/> acceleration.
    /// </summary>
    public PlanetWorldMap MaterializeMap(bool useParallel, CancellationToken cancellationToken = default)
    {
        PlanetWorldMap? existing = Volatile.Read(ref _map);
        if (existing is not null)
        {
            return existing;
        }

        PlanetMap generated = PlanetMapGenerator.GenerateForDescriptor(
            MapDimensions,
            GenerationKind,
            PlanetSeed,
            includeSampleBorder: IsHomeworld,
            bodyKind: BodyKind,
            useEarthTemplate: IsHomeworld,
            contentCatalog: _contentCatalog,
            planetArchetypeId: _planetArchetypeId,
            preserveLegacyKindWhenImplicit: _preserveLegacyKindWhenImplicit,
            useParallel: useParallel,
            cancellationToken: cancellationToken,
            allowImplicitCatalogArchetype: _allowImplicitCatalogArchetype);
        var wrapped = new PlanetWorldMap(generated);
        PlanetWorldMap? prior = Interlocked.CompareExchange(ref _map, wrapped, null);
        return prior ?? wrapped;
    }

    internal void AttachMaterializedMap(PlanetMap planetMap)
    {
        ArgumentNullException.ThrowIfNull(planetMap);
        if (!Equals(planetMap.Dimensions, MapDimensions))
        {
            return;
        }

        _ = Interlocked.CompareExchange(ref _map, new PlanetWorldMap(planetMap), null);
    }
}
