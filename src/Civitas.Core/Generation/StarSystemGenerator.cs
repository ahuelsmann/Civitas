using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Deterministic Star System hex generator initializing Turn-1 Fog so only Sun, Earth, and Moon
/// are visible while surrounding planets, asteroid belts, nebulae, and jump gates await discovery.
/// </summary>
[CLSCompliant(false)]
public static partial class StarSystemGenerator
{
    private static readonly string[] OuterPlanetNames =
    [
        "Ares Prime",
        "Borealis IV",
        "Pyros V",
        "Hyperion VI",
        "Vespera VII",
        "Kronos VIII",
        "Nyx IX",
        "Thule X",
        "Oberon XI",
    ];

    private static readonly string[] OuterInnerWorldArchetypeIds =
    [
        "planet.ocean_world",
        "planet.bio_alien_world",
        "planet.crystal_world",
        "planet.lava_world",
        "planet.earth_like",
    ];

    private static readonly string[] OuterExoticPlanetArchetypeIds =
    [
        "planet.lava_world",
        "planet.ocean_world",
        "planet.cryo_world",
        "planet.crystal_world",
        "planet.bio_alien_world",
        "planet.gas_giant",
        "planet.ringed_ice_giant",
    ];

    private static readonly (string ArchetypeId, string Name)[] OuterMoonSpecs =
    [
        ("planet.ice_moon", "Cryo Moon"),
        ("planet.volcanic_moon", "Volcanic Moon"),
        ("planet.basalt_moon", "Basalt Moon"),
        ("planet.desert_moon", "Desert Moon"),
    ];

    /// <summary>
    /// Generates a deterministic <see cref="StarSystemMap"/> for <paramref name="dimensions"/> and <paramref name="seed"/>.
    /// </summary>
    public static StarSystemMap Generate(HexMapDimensions dimensions, WorldSeed seed, IGameContentCatalog? contentCatalog = null) =>
        GenerateCore(dimensions, seed, includeMars: false, explicitSunCoords: null, isOuterSystem: false, contentCatalog, minPlanetOrbitDistance: 2);

    /// <summary>
    /// Generates the deterministic Sol home <see cref="StarSystemMap"/> containing Sun, Earth, Moon,
    /// and a revealed neighbor planet <c>Mars</c> (<see cref="PlanetKind.Mars"/>) on Turn 1.
    /// </summary>
    public static StarSystemMap GenerateHomeSystem(
        HexMapDimensions dimensions,
        WorldSeed seed,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        if (dimensions.Width >= 15 && dimensions.Height >= 11)
        {
            return GenerateRealSolSystem(dimensions, seed, contentCatalog);
        }

        return GenerateCore(dimensions, seed, includeMars: true, explicitSunCoords: null, isOuterSystem: false, contentCatalog, minPlanetOrbitDistance: 2);
    }

    /// <summary>
    /// Generates an outer <see cref="StarSystemMap"/> with 1 to 3 <paramref name="sunCoords"/>
    /// placed on distinct hexes and revealed in initial system Fog.
    /// </summary>
    public static StarSystemMap GenerateOuterSystem(
        HexMapDimensions dimensions,
        WorldSeed seed,
        IReadOnlyList<HexCoord> sunCoords,
        IGameContentCatalog? contentCatalog = null,
        int minPlanetOrbitDistance = 2)
    {
        ArgumentNullException.ThrowIfNull(sunCoords);
        ArgumentOutOfRangeException.ThrowIfLessThan(minPlanetOrbitDistance, 1);
        return GenerateCore(dimensions, seed, includeMars: false, explicitSunCoords: sunCoords, isOuterSystem: true, contentCatalog, minPlanetOrbitDistance);
    }

    private static StarSystemMap GenerateCore(
        HexMapDimensions dimensions,
        WorldSeed seed,
        bool includeMars,
        IReadOnlyList<HexCoord>? explicitSunCoords,
        bool isOuterSystem,
        IGameContentCatalog? contentCatalog,
        int minPlanetOrbitDistance)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        WorldSeed systemSeed = seed.Derive(0x5354_4152_5359_5301UL);
        var objects = new SpaceObjectKind[dimensions.TotalTiles];
        var fog = new FogGrid(dimensions);

        HexCoord primarySunCoord = HexCoord.FromOffset(dimensions.Width / 2, dimensions.Height / 2);
        var resolvedSuns = new List<HexCoord>(3);
        if (explicitSunCoords is { Count: > 0 })
        {
            foreach (HexCoord sc in explicitSunCoords)
            {
                if (dimensions.TryResolveAxialIndex(sc, out int sIdx, out HexCoord canonicalSun) &&
                    !resolvedSuns.Contains(canonicalSun))
                {
                    resolvedSuns.Add(canonicalSun);
                    objects[sIdx] = SpaceObjectKind.Sun;
                }
            }
        }

        if (resolvedSuns.Count == 0)
        {
            resolvedSuns.Add(primarySunCoord);
            objects[dimensions.ResolveAxialIndex(primarySunCoord, out _)] = SpaceObjectKind.Sun;
        }

        HexCoord sunCoord = resolvedSuns[0];
        var sunSet = new HashSet<HexCoord>(resolvedSuns);

        HexCoord earthCoord = PickEarthCoord(dimensions, sunCoord, sunSet, systemSeed, minPlanetOrbitDistance);
        objects[dimensions.ResolveAxialIndex(earthCoord, out _)] = SpaceObjectKind.Earth;

        HexCoord moonCoord = PickMoonCoord(dimensions, sunSet, earthCoord, systemSeed);
        objects[dimensions.ResolveAxialIndex(moonCoord, out _)] = SpaceObjectKind.Moon;

        foreach (HexCoord sc in resolvedSuns)
        {
            fog.RevealRadius(sc, 0);
        }

        fog.RevealRadius(earthCoord, 0);
        fog.RevealRadius(moonCoord, 0);

        string innerWorldName = isOuterSystem ? "Inner World" : "Earth";
        PlanetDescriptor innerDescriptor = BuildInnerPlanetDescriptor(earthCoord, innerWorldName, seed, systemSeed, isOuterSystem, contentCatalog);
        var planets = new List<PlanetDescriptor> { innerDescriptor };

        HexCoord? marsCoord = null;
        if (includeMars)
        {
            marsCoord = PickMarsCoord(dimensions, sunCoord, sunSet, earthCoord, moonCoord, objects, systemSeed);
            if (marsCoord.HasValue)
            {
                objects[dimensions.ResolveAxialIndex(marsCoord.Value, out _)] = SpaceObjectKind.Planet;
                fog.RevealRadius(marsCoord.Value, 0);
                planets.Add(new PlanetDescriptor(
                    Id: 1,
                    Name: "Mars",
                    Kind: PlanetKind.Mars,
                    SystemCoord: marsCoord.Value,
                    PlanetSeed: seed.Derive(0x4D41_5253_0000_0002UL)));
            }
        }

        PopulateUnexploredSystemObjects(dimensions, systemSeed, sunCoord, objects, planets, isOuterSystem, contentCatalog, minPlanetOrbitDistance);
        PlanetDescriptor? moonDescriptor = BuildSystemMoonDescriptor(planets.Count, moonCoord, seed, systemSeed, isOuterSystem, contentCatalog);
        PlanetDescriptor primaryMoonEntry = moonDescriptor ?? BuildFallbackSystemMoonDescriptor(planets.Count, moonCoord, seed, systemSeed, isOuterSystem);
        TileResourceDeposit?[] deposits = PopulateResourceDeposits(objects);

        return new StarSystemMap(
            dimensions,
            seed,
            objects,
            deposits,
            fog,
            sunCoord,
            earthCoord,
            moonCoord,
            [.. planets],
            marsCoord,
            [.. resolvedSuns],
            moonDescriptor,
            [primaryMoonEntry]);
    }

    private static HexCoord PickEarthCoord(
        HexMapDimensions dimensions,
        HexCoord sunCoord,
        HashSet<HexCoord> sunSet,
        WorldSeed seed,
        int minPlanetOrbitDistance)
    {
        int baseMinDist = dimensions.Width >= 7 && dimensions.Height >= 7 ? 2 : 1;
        int preferredMinDist = dimensions.Width >= 9 && dimensions.Height >= 9
            ? Math.Max(baseMinDist, minPlanetOrbitDistance)
            : baseMinDist;
        int preferredMaxDist = Math.Max(preferredMinDist, Math.Min(dimensions.Width, dimensions.Height) / 3);

        var candidates = new List<HexCoord>();
        var fallback = new List<HexCoord>();

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                HexCoord candidate = HexCoord.FromOffset(col, row);
                if (sunSet.Contains(candidate))
                {
                    continue;
                }

                fallback.Add(candidate);
                int dist = sunCoord.DistanceTo(candidate);
                if (dist >= preferredMinDist && dist <= preferredMaxDist)
                {
                    candidates.Add(candidate);
                }
            }
        }

        List<HexCoord> pool = candidates.Count > 0 ? candidates : fallback;
        int chosen = seed.NextInt(17UL, pool.Count);
        return pool[chosen];
    }

    private static HexCoord PickMoonCoord(
        HexMapDimensions dimensions,
        HashSet<HexCoord> sunSet,
        HexCoord earthCoord,
        WorldSeed seed)
    {
        var neighbors = new List<HexCoord>(6);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(earthCoord, dir, out HexCoord neighbor) &&
                !sunSet.Contains(neighbor) &&
                !neighbors.Contains(neighbor))
            {
                neighbors.Add(neighbor);
            }
        }

        if (neighbors.Count > 0)
        {
            int chosen = seed.NextInt(29UL, neighbors.Count);
            return neighbors[chosen];
        }

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                HexCoord candidate = HexCoord.FromOffset(col, row);
                if (candidate != earthCoord && !sunSet.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        return earthCoord;
    }

    private static HexCoord? PickMarsCoord(
        HexMapDimensions dimensions,
        HexCoord sunCoord,
        HashSet<HexCoord> sunSet,
        HexCoord earthCoord,
        HexCoord moonCoord,
        SpaceObjectKind[] objects,
        WorldSeed seed)
    {
        int earthSunDist = sunCoord.DistanceTo(earthCoord);
        var preferred = new List<HexCoord>();
        var nearEarth = new List<HexCoord>();
        var fallback = new List<HexCoord>();

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int idx = (row * dimensions.Width) + col;
                if (objects[idx] != SpaceObjectKind.Empty)
                {
                    continue;
                }

                HexCoord candidate = HexCoord.FromOffset(col, row);
                if (sunSet.Contains(candidate) || candidate == earthCoord || candidate == moonCoord)
                {
                    continue;
                }

                fallback.Add(candidate);
                int earthDist = earthCoord.DistanceTo(candidate);
                int sunDist = sunCoord.DistanceTo(candidate);
                if (earthDist is >= 1 and <= 3)
                {
                    nearEarth.Add(candidate);
                    if (earthDist == 2 && sunDist >= Math.Max(2, earthSunDist))
                    {
                        preferred.Add(candidate);
                    }
                }
            }
        }

        List<HexCoord> pool = preferred.Count > 0
            ? preferred
            : (nearEarth.Count > 0 ? nearEarth : fallback);
        if (pool.Count == 0)
        {
            return null;
        }

        int chosen = seed.NextInt(37UL, pool.Count);
        return pool[chosen];
    }

    private static void PopulateUnexploredSystemObjects(
        HexMapDimensions dimensions,
        WorldSeed systemSeed,
        HexCoord sunCoord,
        SpaceObjectKind[] objects,
        List<PlanetDescriptor> planets,
        bool isOuterSystem,
        IGameContentCatalog? contentCatalog = null,
        int minPlanetOrbitDistance = 2)
    {
        // Collect candidate empty tiles ordered by deterministic hash so placement scales cleanly for any dimensions.
        var emptyCoords = new List<(HexCoord Coord, int Dist, ulong Hash)>();
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (objects[index] != SpaceObjectKind.Empty)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                int dist = sunCoord.DistanceTo(coord);
                ulong hash = systemSeed.NextUInt64((ulong)index + 200UL);
                emptyCoords.Add((coord, dist, hash));
            }
        }

        // Place outer unexplored planets across distinct orbital distances.
        int planetNameCap = dimensions.TotalTiles >= 1600
            ? OuterPlanetNames.Length
            : Math.Min(6, OuterPlanetNames.Length);
        int maxAdditionalPlanets = Math.Min(planetNameCap, Math.Max(0, emptyCoords.Count / 14));
        if (emptyCoords.Count >= 6 && maxAdditionalPlanets == 0)
        {
            maxAdditionalPlanets = 1;
        }

        List<PlanetArchetypeDefinition>? customPlanets = CollectCustomPlanetArchetypes(contentCatalog);
        int customOffset = customPlanets is { Count: > 0 }
            ? systemSeed.NextInt(173UL, customPlanets.Count)
            : 0;
        int exoticStart = systemSeed.NextInt(181UL, OuterExoticPlanetArchetypeIds.Length);
        int exoticStride = 1 + systemSeed.NextInt(183UL, OuterExoticPlanetArchetypeIds.Length - 1);
        IGameContentCatalog catalog = contentCatalog ?? GameContentCatalog.Default;

        emptyCoords.Sort(static (a, b) => a.Hash.CompareTo(b.Hash));
        int minOrbitDist = dimensions.TotalTiles > 9 ? minPlanetOrbitDistance : 1;
        int placedPlanets = 0;
        int nextId = planets.Count;
        foreach ((HexCoord coord, int dist, _) in emptyCoords)
        {
            if (placedPlanets >= maxAdditionalPlanets)
            {
                break;
            }

            if (dist < minOrbitDist)
            {
                continue;
            }

            int idx = dimensions.ResolveAxialIndex(coord, out _);
            PlanetKind kind = SelectPlanetKind(placedPlanets, systemSeed);
            PlanetBodyKind? bodyKind = null;
            string? archetypeId = null;
            if (customPlanets is { Count: > 0 } && placedPlanets < customPlanets.Count)
            {
                PlanetArchetypeDefinition customArch = customPlanets[(customOffset + placedPlanets) % customPlanets.Count];
                kind = customArch.PlanetType;
                bodyKind = customArch.BodyKind;
                archetypeId = customArch.Id;
            }
            else if (isOuterSystem)
            {
                string exoticId = OuterExoticPlanetArchetypeIds[(exoticStart + (placedPlanets * exoticStride)) % OuterExoticPlanetArchetypeIds.Length];
                if (catalog.TryGetPlanetArchetype(exoticId, out PlanetArchetypeDefinition? exoticArch))
                {
                    kind = exoticArch.PlanetType;
                    bodyKind = exoticArch.BodyKind;
                    archetypeId = exoticArch.Id;
                }
            }

            int planetId = nextId++;
            string name = OuterPlanetNames[placedPlanets];
            WorldSeed planetSeed = systemSeed.Derive((ulong)(placedPlanets + 1) * 0x4F55_5445_5201UL);
            bool hasRings = bodyKind == PlanetBodyKind.GasGiant &&
                (kind == PlanetKind.IceWorld ||
                 string.Equals(archetypeId, "planet.ringed_ice_giant", StringComparison.Ordinal) ||
                 (planetId & 1) == 1);

            objects[idx] = SpaceObjectKind.Planet;
            planets.Add(new PlanetDescriptor(
                Id: planetId,
                Name: name,
                Kind: kind,
                SystemCoord: coord,
                PlanetSeed: planetSeed,
                BodyKind: bodyKind,
                ArchetypeId: archetypeId,
                HasRings: hasRings));
            placedPlanets++;
        }

        // Place an outer Jump Gate near the system perimeter if space allows.
        HexCoord? jumpGateCoord = null;
        int maxDist = -1;
        foreach ((HexCoord coord, int dist, ulong hash) in emptyCoords)
        {
            int idx = dimensions.ResolveAxialIndex(coord, out _);
            if (objects[idx] != SpaceObjectKind.Empty)
            {
                continue;
            }

            if (dist > maxDist || (dist == maxDist && hash % 2 == 0))
            {
                maxDist = dist;
                jumpGateCoord = coord;
            }
        }

        if (jumpGateCoord.HasValue && dimensions.TotalTiles >= 12)
        {
            objects[dimensions.ResolveAxialIndex(jumpGateCoord.Value, out _)] = SpaceObjectKind.JumpGate;
        }

        // Fill subtle AsteroidBelt and Nebula pockets in remaining empty space.
        int minBeltDist = Math.Max(3, minPlanetOrbitDistance + 1);
        int maxBeltDist = dimensions.TotalTiles >= 1600
            ? Math.Max(6, minBeltDist + 2)
            : Math.Max(4, minBeltDist + 1);
        foreach ((HexCoord coord, int dist, ulong hash) in emptyCoords)
        {
            int idx = dimensions.ResolveAxialIndex(coord, out _);
            if (objects[idx] != SpaceObjectKind.Empty)
            {
                continue;
            }

            int rollPermille = (int)(((hash >> 32) * 1000UL) >> 32);
            if (dist >= minBeltDist && dist <= maxBeltDist && rollPermille < 160)
            {
                objects[idx] = SpaceObjectKind.AsteroidBelt;
            }
            else if (dist >= maxBeltDist && rollPermille >= 860)
            {
                objects[idx] = SpaceObjectKind.Nebula;
            }
        }
    }

    private static PlanetDescriptor BuildInnerPlanetDescriptor(
        HexCoord earthCoord,
        string innerWorldName,
        WorldSeed seed,
        WorldSeed systemSeed,
        bool isOuterSystem,
        IGameContentCatalog? contentCatalog)
    {
        WorldSeed planetSeed = seed.Derive(0x4541_5254_4800_0001UL);
        if (!isOuterSystem)
        {
            return new PlanetDescriptor(0, innerWorldName, PlanetKind.EarthLike, earthCoord, planetSeed);
        }

        IGameContentCatalog catalog = contentCatalog ?? GameContentCatalog.Default;
        string candidateId = OuterInnerWorldArchetypeIds[systemSeed.NextInt(179UL, OuterInnerWorldArchetypeIds.Length)];
        if (catalog.TryGetPlanetArchetype(candidateId, out PlanetArchetypeDefinition? innerArch))
        {
            return new PlanetDescriptor(
                0,
                innerWorldName,
                innerArch.PlanetType,
                earthCoord,
                planetSeed,
                innerArch.BodyKind,
                ArchetypeId: innerArch.Id);
        }

        return new PlanetDescriptor(0, innerWorldName, PlanetKind.EarthLike, earthCoord, planetSeed);
    }

    private static PlanetDescriptor? BuildSystemMoonDescriptor(
        int moonId,
        HexCoord moonCoord,
        WorldSeed seed,
        WorldSeed systemSeed,
        bool isOuterSystem,
        IGameContentCatalog? contentCatalog)
    {
        if (!isOuterSystem)
        {
            return null;
        }

        WorldSeed moonSeed = seed.Derive(0x4D4F_4F4E_4C55_4E41UL);
        IGameContentCatalog catalog = contentCatalog ?? GameContentCatalog.Default;
        (string archetypeId, string moonName) = OuterMoonSpecs[systemSeed.NextInt(191UL, OuterMoonSpecs.Length)];
        if (catalog.TryGetPlanetArchetype(archetypeId, out PlanetArchetypeDefinition? moonArch) &&
            moonArch.BodyKind == PlanetBodyKind.Moon)
        {
            return new PlanetDescriptor(
                moonId,
                moonName,
                moonArch.PlanetType,
                moonCoord,
                moonSeed,
                PlanetBodyKind.Moon,
                ArchetypeId: moonArch.Id,
                ParentPlanetId: 0);
        }

        return null;
    }

    private static PlanetDescriptor BuildFallbackSystemMoonDescriptor(
        int moonId,
        HexCoord moonCoord,
        WorldSeed seed,
        WorldSeed systemSeed,
        bool isOuterSystem)
    {
        WorldSeed moonSeed = seed.Derive(0x4D4F_4F4E_4C55_4E41UL);
        if (!isOuterSystem)
        {
            return new PlanetDescriptor(
                moonId,
                "Luna",
                PlanetKind.AridMars,
                moonCoord,
                moonSeed,
                PlanetBodyKind.Moon,
                ArchetypeId: null,
                ParentPlanetId: 0);
        }

        (string archetypeId, string moonName) = OuterMoonSpecs[systemSeed.NextInt(191UL, OuterMoonSpecs.Length)];
        PlanetKind fallbackKind = archetypeId switch
        {
            "planet.volcanic_moon" => PlanetKind.VolcanicToxic,
            "planet.ice_moon" => PlanetKind.IceWorld,
            _ => PlanetKind.AridMars,
        };
        return new PlanetDescriptor(
            moonId,
            moonName,
            fallbackKind,
            moonCoord,
            moonSeed,
            PlanetBodyKind.Moon,
            ArchetypeId: null,
            ParentPlanetId: 0,
            AllowImplicitCatalogArchetype: false);
    }

    private static List<PlanetArchetypeDefinition>? CollectCustomPlanetArchetypes(IGameContentCatalog? contentCatalog)
    {
        if (contentCatalog is null || ReferenceEquals(contentCatalog, GameContentCatalog.Default))
        {
            return null;
        }

        List<PlanetArchetypeDefinition>? custom = null;
        foreach (PlanetArchetypeDefinition archetype in contentCatalog.PlanetArchetypes)
        {
            if (!GameContentCatalog.Default.TryGetPlanetArchetype(archetype.Id, out _))
            {
                (custom ??= []).Add(archetype);
            }
        }

        return custom;
    }

    private static PlanetKind SelectPlanetKind(int planetIndex, WorldSeed seed)
    {
        return ((planetIndex + seed.NextInt(41UL, 4)) & 3) switch
        {
            0 => PlanetKind.AridMars,
            1 => PlanetKind.IceWorld,
            2 => PlanetKind.VolcanicToxic,
            _ => PlanetKind.EarthLike,
        };
    }

    private static TileResourceDeposit?[] PopulateResourceDeposits(SpaceObjectKind[] objects)
    {
        var deposits = new TileResourceDeposit?[objects.Length];
        for (int i = 0; i < objects.Length; i++)
        {
            deposits[i] = objects[i] switch
            {
                SpaceObjectKind.Moon => new TileResourceDeposit(ResourceKind.FusionFuel, yieldPerTurn: 2, requiresSpaceport: true, ResourceDepositFlavor.Helium3Craters),
                SpaceObjectKind.AsteroidBelt => new TileResourceDeposit(ResourceKind.SpaceMetals, yieldPerTurn: 3, requiresSpaceport: true, ResourceDepositFlavor.TitaniumAsteroids),
                SpaceObjectKind.Planet => new TileResourceDeposit(ResourceKind.SpaceMetals, yieldPerTurn: 2, requiresSpaceport: true, ResourceDepositFlavor.TitaniumAsteroids),
                SpaceObjectKind.Nebula => new TileResourceDeposit(ResourceKind.Exotics, yieldPerTurn: 2, requiresSpaceport: true, ResourceDepositFlavor.AnomalyCrystals),
                SpaceObjectKind.JumpGate => new TileResourceDeposit(ResourceKind.Exotics, yieldPerTurn: 3, requiresSpaceport: true, ResourceDepositFlavor.AnomalyCrystals),
                _ => null,
            };
        }

        return deposits;
    }
}
