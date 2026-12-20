using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// Strongly-typed star system domain entity containing 1 to 3 <see cref="Suns"/> on distinct hex coordinates,
/// a deterministic <see cref="PrimarySun"/> representing the system on the <see cref="GalaxyMap"/>,
/// orbiting <see cref="Planets"/>, and optional/lazy <see cref="StarSystemMap"/> spatial data.
/// </summary>
[CLSCompliant(false)]
public sealed class StarSystem
{
    /// <summary>Minimum number of stars in a valid <see cref="StarSystem"/>.</summary>
    public const int MinSuns = 1;

    /// <summary>Maximum number of stars in a valid <see cref="StarSystem"/> (single, binary, or trinary).</summary>
    public const int MaxSuns = 3;

    private readonly Sun[] _suns;
    private readonly Planet[] _planets;
    private readonly HexCoord[] _footprintTiles;
    private readonly IReadOnlyList<Sun> _readOnlySuns;
    private readonly IReadOnlyList<Planet> _readOnlyPlanets;
    private readonly IReadOnlyList<HexCoord> _readOnlyFootprintTiles;
    private StarSystemMap? _spatialMap;

    /// <summary>
    /// Initializes a validated <see cref="StarSystem"/> domain object with 1 to 3 suns on distinct coordinates.
    /// </summary>
    public StarSystem(
        int id,
        string name,
        WorldSeed systemSeed,
        HexCoord coord,
        IReadOnlyList<Sun> suns,
        IReadOnlyList<Planet> planets,
        StarSystemMap? spatialMap = null,
        bool isHomeSystem = false,
        GalacticQuadrant quadrant = GalacticQuadrant.Alpha,
        IReadOnlyList<HexCoord>? footprintTiles = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(suns);
        ArgumentNullException.ThrowIfNull(planets);
        if (!Enum.IsDefined(quadrant))
        {
            throw new ArgumentOutOfRangeException(nameof(quadrant), quadrant, "GalacticQuadrant must be a defined enum value.");
        }

        if (suns.Count is < MinSuns or > MaxSuns)
        {
            throw new ArgumentException(
                $"StarSystem must contain between {MinSuns} and {MaxSuns} suns (got {suns.Count}).",
                nameof(suns));
        }

        _suns = [.. suns];
        var usedSunIds = new HashSet<int>(_suns.Length);
        var usedSunCoords = new HashSet<HexCoord>(_suns.Length);
        foreach (Sun sun in _suns)
        {
            ArgumentNullException.ThrowIfNull(sun, nameof(suns));
            if (!usedSunIds.Add(sun.Id))
            {
                throw new ArgumentException(
                    $"Each Sun in a StarSystem must have a unique Id (duplicate {sun.Id}).",
                    nameof(suns));
            }

            if (!usedSunCoords.Add(sun.Coord))
            {
                throw new ArgumentException(
                    $"Each Sun in a StarSystem must occupy a distinct HexCoord (duplicate {sun.Coord}).",
                    nameof(suns));
            }
        }

        PrimarySun = SelectPrimarySun(_suns);
        _footprintTiles = ResolveValidatedFootprintTiles(coord, footprintTiles, PrimarySun.FootprintSize);

        _planets = [.. planets];
        var usedPlanetIds = new HashSet<int>(_planets.Length);
        var usedPlanetCoords = new HashSet<HexCoord>(_planets.Length);
        foreach (Planet planet in _planets)
        {
            ArgumentNullException.ThrowIfNull(planet, nameof(planets));
            if (!usedPlanetIds.Add(planet.Id))
            {
                throw new ArgumentException(
                    $"Each Planet in a StarSystem must have a unique Id (duplicate {planet.Id}).",
                    nameof(planets));
            }

            if (!usedPlanetCoords.Add(planet.Coord))
            {
                throw new ArgumentException(
                    $"Each Planet in a StarSystem must occupy a distinct HexCoord (duplicate {planet.Coord}).",
                    nameof(planets));
            }
        }

        _readOnlySuns = Array.AsReadOnly(_suns);
        _readOnlyPlanets = Array.AsReadOnly(_planets);
        _readOnlyFootprintTiles = Array.AsReadOnly(_footprintTiles);
        _spatialMap = spatialMap;

        Id = id;
        Name = name;
        SystemSeed = systemSeed;
        Coord = coord;
        IsHomeSystem = isHomeSystem;
        Quadrant = quadrant;
    }

    /// <summary>Gets the star system identifier within the <see cref="Universe"/>.</summary>
    public int Id { get; }

    /// <summary>Gets the star system name (for example <c>"Sol"</c> or <c>"Alpha Centauri"</c>).</summary>
    public string Name { get; }

    /// <summary>Gets the deterministic <see cref="WorldSeed"/> governing this star system.</summary>
    public WorldSeed SystemSeed { get; }

    /// <summary>Gets the galactic hex coordinate of this star system.</summary>
    public HexCoord Coord { get; }

    /// <summary>Gets all galactic hex coordinates occupied by this star system (<c>4</c> tiles for a Red Supergiant, <c>1</c> otherwise).</summary>
    public IReadOnlyList<HexCoord> FootprintTiles => _readOnlyFootprintTiles;

    /// <summary>Gets the number of galactic hex tiles occupied by this star system.</summary>
    public int FootprintSize => _footprintTiles.Length;

    /// <summary>Gets whether this star system occupies multiple galactic hex tiles (a 4-tile Red Supergiant).</summary>
    public bool IsMultiTile => _footprintTiles.Length > 1;

    /// <summary>Gets the <see cref="GalacticQuadrant"/> in which this star system resides.</summary>
    public GalacticQuadrant Quadrant { get; }

    /// <summary>Gets all stars in this system (1 for single-star, 2 for binary, 3 for trinary), each on a distinct <see cref="HexCoord"/>.</summary>
    public IReadOnlyList<Sun> Suns => _readOnlySuns;

    /// <summary>
    /// Gets the largest <see cref="Sun"/> in <see cref="Suns"/> (breaking ties deterministically)
    /// that represents this star system on the <see cref="GalaxyMap"/>.
    /// </summary>
    public Sun PrimarySun { get; }

    /// <summary>Gets all planets and moons belonging to this star system.</summary>
    public IReadOnlyList<Planet> Planets => _readOnlyPlanets;

    /// <summary>Gets the materialized spatial <see cref="StarSystemMap"/>, or <see langword="null"/> if unvisited.</summary>
    public StarSystemMap? SpatialMap => Volatile.Read(ref _spatialMap);

    /// <summary>Gets whether this system is the player's starting home star system.</summary>
    public bool IsHomeSystem { get; }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="galaxyCoord"/> is part of this star system's footprint.
    /// </summary>
    public bool ContainsGalaxyCoord(HexCoord galaxyCoord)
    {
        foreach (HexCoord tile in _footprintTiles)
        {
            if (tile == galaxyCoord)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Finds the <see cref="Planet"/> at star-system coordinate <paramref name="systemCoord"/>, if any.
    /// </summary>
    public Planet? FindPlanetAt(HexCoord systemCoord)
    {
        foreach (Planet planet in _planets)
        {
            if (planet.Coord == systemCoord)
            {
                return planet;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the <see cref="Planet"/> with identifier <paramref name="planetId"/>, if present.
    /// </summary>
    public Planet? FindPlanetById(int planetId)
    {
        foreach (Planet planet in _planets)
        {
            if (planet.Id == planetId)
            {
                return planet;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the homeworld <see cref="Planet"/> inside this system, if present.
    /// </summary>
    public Planet? FindHomeworld()
    {
        foreach (Planet planet in _planets)
        {
            if (planet.IsHomeworld)
            {
                return planet;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns all moons orbiting the planet with identifier <paramref name="planetId"/>.
    /// </summary>
    public IReadOnlyList<Planet> GetMoonsOf(int planetId)
    {
        var moons = new List<Planet>();
        foreach (Planet body in _planets)
        {
            if (body.ParentPlanetId == planetId)
            {
                moons.Add(body);
            }
        }

        return moons;
    }

    internal void AttachSpatialMap(StarSystemMap spatialMap)
    {
        ArgumentNullException.ThrowIfNull(spatialMap);
        _ = Interlocked.CompareExchange(ref _spatialMap, spatialMap, null);
    }

    private static Sun SelectPrimarySun(Sun[] suns)
    {
        Sun best = suns[0];
        for (int i = 1; i < suns.Length; i++)
        {
            Sun candidate = suns[i];
            if (CompareSunPriority(candidate, best) > 0)
            {
                best = candidate;
            }
        }

        return best;
    }

    private static int CompareSunPriority(Sun candidate, Sun current)
    {
        int sizeCmp = ((int)candidate.Size).CompareTo((int)current.Size);
        if (sizeCmp != 0)
        {
            return sizeCmp;
        }

        int radiusCmp = candidate.RadiusScale.CompareTo(current.RadiusScale);
        if (radiusCmp != 0)
        {
            return radiusCmp;
        }

        int lumCmp = candidate.Luminosity.CompareTo(current.Luminosity);
        if (lumCmp != 0)
        {
            return lumCmp;
        }

        return current.Id.CompareTo(candidate.Id);
    }

    private static HexCoord[] ResolveValidatedFootprintTiles(HexCoord anchorCoord, IReadOnlyList<HexCoord>? footprintTiles, int expectedFootprintSize)
    {
        if (footprintTiles is null)
        {
            return expectedFootprintSize == 1
                ? [anchorCoord]
                : throw new ArgumentException(
                    $"FootprintTiles must supply {expectedFootprintSize} connected coordinates for this primary star.",
                    nameof(footprintTiles));
        }

        if (footprintTiles.Count != expectedFootprintSize)
        {
            throw new ArgumentException(
                $"FootprintTiles must contain {expectedFootprintSize} coordinates (got {footprintTiles.Count}).",
                nameof(footprintTiles));
        }

        HexCoord[] copy = [.. footprintTiles];
        var seen = new HashSet<HexCoord>(copy.Length);
        bool containsAnchor = false;
        foreach (HexCoord tile in copy)
        {
            if (!seen.Add(tile))
            {
                throw new ArgumentException($"FootprintTiles must not contain duplicate coordinates ({tile}).", nameof(footprintTiles));
            }

            if (tile == anchorCoord)
            {
                containsAnchor = true;
            }
        }

        if (!containsAnchor)
        {
            throw new ArgumentException($"FootprintTiles must contain anchor coordinate {anchorCoord}.", nameof(footprintTiles));
        }

        if (copy.Length > 1)
        {
            var visited = new HashSet<HexCoord> { anchorCoord };
            var queue = new Queue<HexCoord>();
            queue.Enqueue(anchorCoord);
            while (queue.Count > 0)
            {
                HexCoord current = queue.Dequeue();
                foreach (HexCoord candidate in copy)
                {
                    if (!visited.Contains(candidate) && current.DistanceTo(candidate) == 1)
                    {
                        visited.Add(candidate);
                        queue.Enqueue(candidate);
                    }
                }
            }

            if (visited.Count != copy.Length)
            {
                throw new ArgumentException("FootprintTiles must form a connected cluster containing anchor coordinate.", nameof(footprintTiles));
            }
        }

        return copy;
    }
}
