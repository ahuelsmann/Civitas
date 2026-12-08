using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Deterministic Star System hex generator initializing Turn-1 Fog so only Sun, Earth, and Moon
/// are visible while surrounding planets, asteroid belts, nebulae, and jump gates await discovery.
/// </summary>
[CLSCompliant(false)]
public static class StarSystemGenerator
{
    private static readonly string[] OuterPlanetNames =
    [
        "Ares Prime",
        "Borealis IV",
        "Pyros V",
        "Hyperion VI",
        "Vespera VII",
        "Kronos VIII",
    ];

    /// <summary>
    /// Generates a deterministic <see cref="StarSystemMap"/> for <paramref name="dimensions"/> and <paramref name="seed"/>.
    /// </summary>
    public static StarSystemMap Generate(HexMapDimensions dimensions, WorldSeed seed)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        WorldSeed systemSeed = seed.Derive(0x5354_4152_5359_5301UL);
        var objects = new SpaceObjectKind[dimensions.TotalTiles];
        var fog = new FogGrid(dimensions);

        HexCoord sunCoord = HexCoord.FromOffset(dimensions.Width / 2, dimensions.Height / 2);
        objects[dimensions.ResolveAxialIndex(sunCoord, out _)] = SpaceObjectKind.Sun;

        HexCoord earthCoord = PickEarthCoord(dimensions, sunCoord, systemSeed);
        objects[dimensions.ResolveAxialIndex(earthCoord, out _)] = SpaceObjectKind.Earth;

        HexCoord moonCoord = PickMoonCoord(dimensions, sunCoord, earthCoord, systemSeed);
        objects[dimensions.ResolveAxialIndex(moonCoord, out _)] = SpaceObjectKind.Moon;

        // Turn-1 invariant: ONLY Sun, Earth, and Moon are visible; everything else starts in Unexplored Fog.
        fog.RevealRadius(sunCoord, 0);
        fog.RevealRadius(earthCoord, 0);
        fog.RevealRadius(moonCoord, 0);

        var planets = new List<PlanetDescriptor>
        {
            new(
                Id: 0,
                Name: "Earth",
                Kind: PlanetKind.EarthLike,
                SystemCoord: earthCoord,
                PlanetSeed: seed.Derive(0x4541_5254_4800_0001UL)),
        };

        PopulateUnexploredSystemObjects(dimensions, systemSeed, sunCoord, objects, planets);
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
            [.. planets]);
    }

    private static HexCoord PickEarthCoord(HexMapDimensions dimensions, HexCoord sunCoord, WorldSeed seed)
    {
        int preferredMinDist = dimensions.Width >= 7 && dimensions.Height >= 7 ? 2 : 1;
        int preferredMaxDist = Math.Max(preferredMinDist, Math.Min(dimensions.Width, dimensions.Height) / 3);

        var candidates = new List<HexCoord>();

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                HexCoord candidate = HexCoord.FromOffset(col, row);
                if (candidate == sunCoord)
                {
                    continue;
                }

                int dist = sunCoord.DistanceTo(candidate);
                if (dist >= preferredMinDist && dist <= preferredMaxDist)
                {
                    candidates.Add(candidate);
                }
            }
        }

        int chosen = seed.NextInt(17UL, candidates.Count);
        return candidates[chosen];
    }

    private static HexCoord PickMoonCoord(
        HexMapDimensions dimensions,
        HexCoord sunCoord,
        HexCoord earthCoord,
        WorldSeed seed)
    {
        var neighbors = new List<HexCoord>(6);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(earthCoord, dir, out HexCoord neighbor) &&
                neighbor != sunCoord &&
                !neighbors.Contains(neighbor))
            {
                neighbors.Add(neighbor);
            }
        }

        int chosen = seed.NextInt(29UL, neighbors.Count);
        return neighbors[chosen];
    }

    private static void PopulateUnexploredSystemObjects(
        HexMapDimensions dimensions,
        WorldSeed systemSeed,
        HexCoord sunCoord,
        SpaceObjectKind[] objects,
        List<PlanetDescriptor> planets)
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
        int maxAdditionalPlanets = Math.Min(OuterPlanetNames.Length, Math.Max(0, emptyCoords.Count / 14));
        if (emptyCoords.Count >= 6 && maxAdditionalPlanets == 0)
        {
            maxAdditionalPlanets = 1;
        }

        emptyCoords.Sort(static (a, b) => a.Hash.CompareTo(b.Hash));
        int placedPlanets = 0;
        foreach ((HexCoord coord, int dist, _) in emptyCoords)
        {
            if (placedPlanets >= maxAdditionalPlanets)
            {
                break;
            }

            if (dist < 2 && dimensions.TotalTiles > 9)
            {
                continue;
            }

            int idx = dimensions.ResolveAxialIndex(coord, out _);
            PlanetKind kind = SelectPlanetKind(placedPlanets, systemSeed);
            string name = OuterPlanetNames[placedPlanets];
            WorldSeed planetSeed = systemSeed.Derive((ulong)(placedPlanets + 1) * 0x4F55_5445_5201UL);

            objects[idx] = SpaceObjectKind.Planet;
            planets.Add(new PlanetDescriptor(
                Id: placedPlanets + 1,
                Name: name,
                Kind: kind,
                SystemCoord: coord,
                PlanetSeed: planetSeed));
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
        foreach ((HexCoord coord, int dist, ulong hash) in emptyCoords)
        {
            int idx = dimensions.ResolveAxialIndex(coord, out _);
            if (objects[idx] != SpaceObjectKind.Empty)
            {
                continue;
            }

            int rollPermille = (int)(((hash >> 32) * 1000UL) >> 32);
            if (dist >= 3 && dist <= 4 && rollPermille < 160)
            {
                objects[idx] = SpaceObjectKind.AsteroidBelt;
            }
            else if (dist >= 4 && rollPermille >= 860)
            {
                objects[idx] = SpaceObjectKind.Nebula;
            }
        }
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
