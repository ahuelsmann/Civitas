using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// Root strongly-typed OOP domain aggregate representing the entire playable universe:
/// <c>Universe -&gt; StarSystems -&gt; Suns &amp; Planets -&gt; PlanetWorldMap -&gt; HexFields</c>.
/// </summary>
[CLSCompliant(false)]
[SuppressMessage(
    "Naming",
    "CA1724:Type names should not match namespaces",
    Justification = "Domain root type Universe intentionally resides in Civitas.Core.Universe.")]
public sealed class Universe
{
    private readonly StarSystem[] _starSystems;
    private readonly IReadOnlyList<StarSystem> _readOnlyStarSystems;
    private readonly Dictionary<HexCoord, StarSystem> _starSystemsByCoord;

    /// <summary>
    /// Initializes a validated <see cref="Universe"/> root aggregate.
    /// </summary>
    public Universe(
        string name,
        WorldSeed seed,
        GalaxyMap galaxyMap,
        IReadOnlyList<StarSystem> starSystems,
        StarSystem homeStarSystem,
        Planet homePlanet,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(galaxyMap);
        ArgumentNullException.ThrowIfNull(starSystems);
        ArgumentNullException.ThrowIfNull(homeStarSystem);
        ArgumentNullException.ThrowIfNull(homePlanet);

        if (starSystems.Count == 0)
        {
            throw new ArgumentException("Universe must contain at least one StarSystem.", nameof(starSystems));
        }

        _starSystems = [.. starSystems];
        var usedSystemIds = new HashSet<int>(_starSystems.Length);
        var starSystemsByCoord = new Dictionary<HexCoord, StarSystem>(_starSystems.Length);
        bool containsHomeSystem = false;
        foreach (StarSystem system in _starSystems)
        {
            ArgumentNullException.ThrowIfNull(system, nameof(starSystems));
            if (!usedSystemIds.Add(system.Id))
            {
                throw new ArgumentException(
                    $"Each StarSystem in a Universe must have a unique Id (duplicate {system.Id}).",
                    nameof(starSystems));
            }

            IReadOnlyList<HexCoord> mapFootprint = galaxyMap.GetStarSystemFootprint(system.Coord);
            if (!galaxyMap.TryResolveStarSystemAnchor(system.Coord, out HexCoord mapAnchor) ||
                mapAnchor != system.Coord ||
                mapFootprint.Count != system.FootprintTiles.Count)
            {
                throw new ArgumentException(
                    $"StarSystem '{system.Name}' at {system.Coord} does not match a valid GalaxyMap star-system footprint.",
                    nameof(starSystems));
            }

            foreach (HexCoord tileCoord in system.FootprintTiles)
            {
                if (!galaxyMap.TryResolveStarSystemAnchor(tileCoord, out HexCoord tileAnchor) ||
                    tileAnchor != system.Coord)
                {
                    throw new ArgumentException(
                        $"StarSystem '{system.Name}' footprint tile {tileCoord} does not belong to anchor {system.Coord} on GalaxyMap.",
                        nameof(starSystems));
                }

                if (!starSystemsByCoord.TryAdd(tileCoord, system))
                {
                    throw new ArgumentException(
                        $"Each StarSystem in a Universe must occupy a distinct HexCoord (duplicate {tileCoord}).",
                        nameof(starSystems));
                }
            }

            if (ReferenceEquals(system, homeStarSystem))
            {
                containsHomeSystem = true;
            }
        }

        if (!containsHomeSystem)
        {
            throw new ArgumentException("HomeStarSystem must be present in StarSystems.", nameof(homeStarSystem));
        }

        bool containsHomePlanet = false;
        foreach (Planet planet in homeStarSystem.Planets)
        {
            if (ReferenceEquals(planet, homePlanet))
            {
                containsHomePlanet = true;
                break;
            }
        }

        if (!containsHomePlanet)
        {
            throw new ArgumentException("HomePlanet must belong to HomeStarSystem.", nameof(homePlanet));
        }

        _readOnlyStarSystems = Array.AsReadOnly(_starSystems);
        _starSystemsByCoord = starSystemsByCoord;
        Name = name;
        Seed = seed;
        GalaxyMap = galaxyMap;
        HomeStarSystem = homeStarSystem;
        HomePlanet = homePlanet;
        ContentCatalog = contentCatalog;
    }

    /// <summary>Gets the sector/universe name.</summary>
    public string Name { get; }

    /// <summary>Gets the root deterministic <see cref="WorldSeed"/>.</summary>
    public WorldSeed Seed { get; }

    /// <summary>Gets the galactic sector spatial map.</summary>
    public GalaxyMap GalaxyMap { get; }

    /// <summary>Gets all star systems in this galactic sector.</summary>
    public IReadOnlyList<StarSystem> StarSystems => _readOnlyStarSystems;

    /// <summary>Gets the player's starting home star system (Sol).</summary>
    public StarSystem HomeStarSystem { get; }

    /// <summary>Gets the player's starting home planet (Earth).</summary>
    public Planet HomePlanet { get; }

    /// <summary>Gets the optional data-driven content catalog used when generating outer systems in this universe.</summary>
    public IGameContentCatalog? ContentCatalog { get; }

    /// <summary>
    /// Finds the <see cref="StarSystem"/> located at galactic coordinate <paramref name="galaxyCoord"/>
    /// (matching any tile of a multi-tile Red Supergiant), if any.
    /// </summary>
    public StarSystem? FindStarSystem(HexCoord galaxyCoord)
    {
        if (!GalaxyMap.Dimensions.TryResolveAxialIndex(galaxyCoord, out _, out HexCoord canonical))
        {
            return null;
        }

        return _starSystemsByCoord.GetValueOrDefault(canonical);
    }

    /// <summary>
    /// Finds the <see cref="StarSystem"/> with identifier <paramref name="systemId"/>, if present.
    /// </summary>
    public StarSystem? FindStarSystemById(int systemId)
    {
        foreach (StarSystem system in _starSystems)
        {
            if (system.Id == systemId)
            {
                return system;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds a <see cref="Planet"/> across all star systems by its deterministic <see cref="Planet.PlanetSeed"/>.
    /// </summary>
    public Planet? FindPlanetBySeed(WorldSeed planetSeed)
    {
        foreach (StarSystem system in _starSystems)
        {
            foreach (Planet planet in system.Planets)
            {
                if (planet.PlanetSeed == planetSeed)
                {
                    return planet;
                }
            }
        }

        return null;
    }
}
