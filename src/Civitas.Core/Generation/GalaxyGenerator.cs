using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Deterministic Galaxy sector generator initializing Turn-1 Fog so only the home star system
/// at center is visible while rival systems, nebulae, and jump-gate corridors start unexplored.
/// </summary>
[CLSCompliant(false)]
public static class GalaxyGenerator
{
    /// <summary>
    /// Generates a deterministic <see cref="GalaxyMap"/> for <paramref name="dimensions"/> and <paramref name="seed"/>.
    /// </summary>
    public static GalaxyMap Generate(HexMapDimensions dimensions, WorldSeed seed)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        WorldSeed galaxySeed = seed.Derive(0x4741_4C41_5859_4701UL);
        var objects = new SpaceObjectKind[dimensions.TotalTiles];
        var fog = new FogGrid(dimensions);

        HexCoord homeSystemCoord = HexCoord.FromOffset(dimensions.Width / 2, dimensions.Height / 2);
        objects[dimensions.ResolveAxialIndex(homeSystemCoord, out _)] = SpaceObjectKind.StarSystem;

        // Turn-1 invariant: only the Home Star System is visible at campaign start.
        fog.RevealRadius(homeSystemCoord, 0);

        PopulateGalacticSector(dimensions, galaxySeed, homeSystemCoord, objects);

        return new GalaxyMap(dimensions, seed, objects, fog, homeSystemCoord);
    }

    private static void PopulateGalacticSector(
        HexMapDimensions dimensions,
        WorldSeed galaxySeed,
        HexCoord homeSystemCoord,
        SpaceObjectKind[] objects)
    {
        var candidates = new List<(HexCoord Coord, int Index, ulong Hash)>();
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (objects[index] != SpaceObjectKind.Empty)
                {
                    continue;
                }

                candidates.Add((
                    HexCoord.FromOffset(col, row),
                    index,
                    galaxySeed.NextUInt64((ulong)index + 500UL)));
            }
        }

        candidates.Sort(static (a, b) => a.Hash.CompareTo(b.Hash));

        var starSystems = new List<HexCoord> { homeSystemCoord };
        int targetSystems = Math.Min(12, dimensions.TotalTiles / 16);
        int minSpacing = dimensions.Width >= 9 && dimensions.Height >= 7 ? 3 : 2;

        foreach ((HexCoord coord, int index, _) in candidates)
        {
            if (starSystems.Count - 1 >= targetSystems)
            {
                break;
            }

            if (IsFarEnoughFromAll(coord, starSystems, minSpacing))
            {
                objects[index] = SpaceObjectKind.StarSystem;
                starSystems.Add(coord);
            }
        }

        // Place JumpGate corridor nodes midway toward neighboring star systems.
        int gatesPlaced = 0;
        foreach (HexCoord system in starSystems)
        {
            if (system == homeSystemCoord)
            {
                continue;
            }

            HexCoord midpoint = HexCoord.FromOffset(
                ((system.ToOffset().Column + homeSystemCoord.ToOffset().Column) / 2),
                ((system.ToOffset().Row + homeSystemCoord.ToOffset().Row) / 2));

            if (dimensions.TryResolveAxialIndex(midpoint, out int midIdx, out _) &&
                objects[midIdx] == SpaceObjectKind.Empty)
            {
                objects[midIdx] = SpaceObjectKind.JumpGate;
                gatesPlaced++;
                if (gatesPlaced >= 4)
                {
                    break;
                }
            }
        }

        // Place deep-space Nebula clouds across remaining empty tiles.
        foreach ((_, int index, ulong hash) in candidates)
        {
            if (objects[index] != SpaceObjectKind.Empty)
            {
                continue;
            }

            int rollPermille = (int)(((hash >> 32) * 1000UL) >> 32);
            if (rollPermille < 140)
            {
                objects[index] = SpaceObjectKind.Nebula;
            }
        }
    }

    private static bool IsFarEnoughFromAll(HexCoord candidate, List<HexCoord> existing, int minSpacing)
    {
        foreach (HexCoord other in existing)
        {
            if (candidate.DistanceTo(other) < minSpacing)
            {
                return false;
            }
        }

        return true;
    }
}
