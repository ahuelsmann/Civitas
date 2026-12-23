using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Procedural Star System hex map with Turn-1 Fog of War revealing only Sun, Earth, and Moon,
/// space resource deposits, plus lazy <see cref="PlanetDescriptor"/> entries for on-demand planetary generation.
/// </summary>
[CLSCompliant(false)]
public sealed class StarSystemMap
{
    private readonly SpaceObjectKind[] _objects;
    private readonly TileResourceDeposit?[] _deposits;
    private readonly PlanetDescriptor[] _planets;
    private readonly PlanetDescriptor[] _moons;
    private readonly HexCoord[] _sunCoords;

    internal StarSystemMap(
        HexMapDimensions dimensions,
        WorldSeed seed,
        SpaceObjectKind[] objects,
        TileResourceDeposit?[] deposits,
        FogGrid fog,
        HexCoord sunCoord,
        HexCoord earthCoord,
        HexCoord moonCoord,
        PlanetDescriptor[] planets)
        : this(dimensions, seed, objects, deposits, fog, sunCoord, earthCoord, moonCoord, planets, marsCoord: null, sunCoords: [sunCoord], moonDescriptor: null, moons: null)
    {
    }

    internal StarSystemMap(
        HexMapDimensions dimensions,
        WorldSeed seed,
        SpaceObjectKind[] objects,
        TileResourceDeposit?[] deposits,
        FogGrid fog,
        HexCoord sunCoord,
        HexCoord earthCoord,
        HexCoord moonCoord,
        PlanetDescriptor[] planets,
        HexCoord? marsCoord,
        HexCoord[] sunCoords,
        PlanetDescriptor? moonDescriptor = null,
        PlanetDescriptor[]? moons = null)
    {
        Dimensions = dimensions;
        Seed = seed;
        _objects = objects;
        _deposits = deposits;
        Fog = fog;
        SunCoord = sunCoord;
        EarthCoord = earthCoord;
        MoonCoord = moonCoord;
        _planets = planets;
        _moons = moons ?? (moonDescriptor is not null ? [moonDescriptor] : []);
        MarsCoord = marsCoord;
        _sunCoords = sunCoords;
        MoonDescriptor = moonDescriptor;
    }

    /// <summary>
    /// Gets the map dimensions for this star system.
    /// </summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>
    /// Gets the deterministic <see cref="WorldSeed"/> that generated this star system.
    /// </summary>
    public WorldSeed Seed { get; }

    /// <summary>
    /// Gets a read-only span over all <see cref="SpaceObjectKind"/> tiles in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<SpaceObjectKind> Objects => _objects;

    /// <summary>
    /// Gets the Turn-1 fog-of-war visibility grid (only Sun, Earth, and Moon visible initially).
    /// </summary>
    public FogGrid Fog { get; }

    /// <summary>
    /// Gets the hex coordinate of the central star (<see cref="SpaceObjectKind.Sun"/>).
    /// </summary>
    public HexCoord SunCoord { get; }

    /// <summary>
    /// Gets all star coordinates (1 to 3 suns) present in this star system.
    /// </summary>
    public IReadOnlyList<HexCoord> SunCoords => _sunCoords;

    /// <summary>
    /// Gets the hex coordinate of Earth's neighbor planet Mars in the home star system, if present.
    /// </summary>
    public HexCoord? MarsCoord { get; }

    /// <summary>
    /// Gets the hex coordinate of the home planet (<see cref="SpaceObjectKind.Earth"/>).
    /// </summary>
    public HexCoord EarthCoord { get; }

    /// <summary>
    /// Gets the hex coordinate of Earth's orbiting moon (<see cref="SpaceObjectKind.Moon"/>).
    /// </summary>
    public HexCoord MoonCoord { get; }

    /// <summary>
    /// Gets the optional explicit <see cref="PlanetDescriptor"/> for the system's moon.
    /// </summary>
    public PlanetDescriptor? MoonDescriptor { get; }

    /// <summary>
    /// Gets all planet descriptors (Earth and outer unexplored planets) for lazy map generation.
    /// </summary>
    public IReadOnlyList<PlanetDescriptor> Planets => _planets;

    /// <summary>
    /// Gets all explicit moon descriptors (such as Luna, Io, Europa, Ganymede, Titan, Enceladus, and Triton)
    /// placed inside this star system.
    /// </summary>
    public IReadOnlyList<PlanetDescriptor> Moons => _moons;

    /// <summary>
    /// Gets a read-only span over all <see cref="TileResourceDeposit"/> slots in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<TileResourceDeposit?> ResourceDeposits => _deposits;

    /// <summary>
    /// Gets the <see cref="SpaceObjectKind"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public SpaceObjectKind GetObject(int col, int row) =>
        _objects[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the <see cref="SpaceObjectKind"/> at axial coordinate <paramref name="coord"/>.
    /// </summary>
    public SpaceObjectKind GetObject(HexCoord coord) =>
        _objects[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Gets the <see cref="TileResourceDeposit"/> at canonical offset coordinates <c>(col, row)</c>, or <see langword="null"/> if absent.
    /// </summary>
    public TileResourceDeposit? GetResourceDeposit(int col, int row) =>
        _deposits[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the <see cref="TileResourceDeposit"/> at axial coordinate <paramref name="coord"/>, or <see langword="null"/> if absent.
    /// </summary>
    public TileResourceDeposit? GetResourceDeposit(HexCoord coord) =>
        _deposits[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Returns a fresh defensive copy of the row-major <see cref="SpaceObjectKind"/> buffer.
    /// </summary>
    public SpaceObjectKind[] ToObjectArray() => [.. _objects];

    /// <summary>
    /// Returns a fresh defensive copy of the row-major <see cref="TileResourceDeposit"/> buffer.
    /// </summary>
    public TileResourceDeposit?[] ToResourceDepositArray() => [.. _deposits];

    /// <summary>
    /// Counts star system tiles containing a <see cref="TileResourceDeposit"/> of <paramref name="kind"/>.
    /// </summary>
    public int CountResourceDeposits(ResourceKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "ResourceKind must be a defined enum value.");
        }

        int count = 0;
        foreach (TileResourceDeposit? deposit in _deposits)
        {
            if (deposit.HasValue && deposit.Value.Kind == kind)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Finds the <see cref="PlanetDescriptor"/> at <paramref name="systemCoord"/>, if any.
    /// </summary>
    public PlanetDescriptor? FindPlanetAt(HexCoord systemCoord)
    {
        if (!Dimensions.TryResolveAxialIndex(systemCoord, out _, out HexCoord canonical))
        {
            return null;
        }

        foreach (PlanetDescriptor planet in _planets)
        {
            if (planet.SystemCoord == canonical)
            {
                return planet;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the moon <see cref="PlanetDescriptor"/> at <paramref name="systemCoord"/>, if any.
    /// </summary>
    public PlanetDescriptor? FindMoonAt(HexCoord systemCoord)
    {
        if (!Dimensions.TryResolveAxialIndex(systemCoord, out _, out HexCoord canonical))
        {
            return null;
        }

        foreach (PlanetDescriptor moon in _moons)
        {
            if (moon.SystemCoord == canonical)
            {
                return moon;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the <see cref="PlanetDescriptor"/> for Mars in this system, if present.
    /// </summary>
    public PlanetDescriptor? FindMars() =>
        MarsCoord.HasValue ? FindPlanetAt(MarsCoord.Value) : null;
}
