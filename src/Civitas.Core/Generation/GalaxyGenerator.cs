using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Deterministic Galaxy sector generator initializing Turn-1 Fog so only the home star system
/// along an outer spiral arm is visible while rival systems, nebulae, and jump-gate corridors start unexplored.
/// </summary>
[CLSCompliant(false)]
public static class GalaxyGenerator
{
    /// <summary>
    /// Generates a deterministic <see cref="GalaxyMap"/> for <paramref name="dimensions"/> and <paramref name="seed"/>.
    /// </summary>
    public static GalaxyMap Generate(
        HexMapDimensions dimensions,
        WorldSeed seed)
    {
        ArgumentNullException.ThrowIfNull(dimensions);

        WorldSeed galaxySeed = seed.Derive(0x4741_4C41_5859_4701UL);
        var objects = new SpaceObjectKind[dimensions.TotalTiles];
        var fog = new FogGrid(dimensions);

        HexCoord homeSystemCoord = PickHomeSystemCoord(dimensions, galaxySeed);
        objects[dimensions.ResolveAxialIndex(homeSystemCoord, out _)] = SpaceObjectKind.StarSystem;

        // Turn-1 invariant: only the Home Star System is visible at campaign start.
        fog.RevealRadius(homeSystemCoord, 0);

        Dictionary<HexCoord, HexCoord[]> footprints = PopulateGalacticSector(dimensions, galaxySeed, homeSystemCoord, objects);

        return new GalaxyMap(dimensions, seed, objects, fog, homeSystemCoord, footprints);
    }

    private static Dictionary<HexCoord, HexCoord[]> PopulateGalacticSector(
        HexMapDimensions dimensions,
        WorldSeed galaxySeed,
        HexCoord homeSystemCoord,
        SpaceObjectKind[] objects)
    {
        var candidates = new List<(HexCoord Coord, int Index, ulong Hash, long ArmScore)>();
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (objects[index] != SpaceObjectKind.Empty)
                {
                    continue;
                }

                ulong hash = galaxySeed.NextUInt64((ulong)index + 500UL);
                long armScore = ComputeSpiralArmPlacementScore(dimensions, col, row, hash);
                candidates.Add((
                    HexCoord.FromOffset(col, row),
                    index,
                    hash,
                    armScore));
            }
        }

        candidates.Sort(static (a, b) =>
        {
            int cmp = a.ArmScore.CompareTo(b.ArmScore);
            return cmp != 0 ? cmp : a.Index.CompareTo(b.Index);
        });

        var starSystems = new List<HexCoord> { homeSystemCoord };
        var occupiedSystemTiles = new List<HexCoord> { homeSystemCoord };
        var supergiantTiles = new List<HexCoord>();
        var footprints = new Dictionary<HexCoord, HexCoord[]>();

        int targetSystems = ResolveTargetSystemCount(dimensions);
        int minSpacing = ResolveMinSystemSpacing(dimensions);
        int targetSupergiants = dimensions.Width >= 20 && dimensions.Height >= 16
            ? Math.Clamp(targetSystems / 8, 1, 6)
            : 0;
        int supergiantSpacing = dimensions.Width >= 40 ? minSpacing + 4 : minSpacing;
        int supergiantMargin = dimensions.Width >= 24 && dimensions.Height >= 18 ? 1 : 0;

        if (targetSupergiants > 0)
        {
            int placedSupergiants = 0;
            foreach ((HexCoord anchor, _, _, _) in candidates)
            {
                if (placedSupergiants >= targetSupergiants)
                {
                    break;
                }

                if (!TryBuildSupergiantFootprint(
                        dimensions,
                        anchor,
                        supergiantMargin,
                        objects,
                        occupiedSystemTiles,
                        supergiantTiles,
                        minSpacing,
                        supergiantSpacing,
                        out HexCoord[] footprint))
                {
                    continue;
                }

                foreach (HexCoord tile in footprint)
                {
                    objects[dimensions.ResolveAxialIndex(tile, out _)] = SpaceObjectKind.StarSystem;
                    occupiedSystemTiles.Add(tile);
                    supergiantTiles.Add(tile);
                }

                starSystems.Add(anchor);
                footprints[anchor] = footprint;
                placedSupergiants++;
            }
        }

        foreach ((HexCoord coord, int index, _, _) in candidates)
        {
            if (starSystems.Count - 1 >= targetSystems)
            {
                break;
            }

            if (objects[index] == SpaceObjectKind.Empty &&
                IsFarEnoughFromAll(coord, occupiedSystemTiles, minSpacing))
            {
                objects[index] = SpaceObjectKind.StarSystem;
                occupiedSystemTiles.Add(coord);
                starSystems.Add(coord);
            }
        }

        // Place JumpGate corridor nodes midway toward neighboring star systems.
        int maxGates = dimensions.TotalTiles >= 2000 ? 8 : 4;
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
                if (gatesPlaced >= maxGates)
                {
                    break;
                }
            }
        }

        // Place deep-space Nebula clouds across remaining empty tiles.
        foreach ((_, int index, ulong hash, _) in candidates)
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

        return footprints;
    }

    private static int ResolveTargetSystemCount(HexMapDimensions dimensions)
    {
        if (dimensions.TotalTiles >= 2000)
        {
            return Math.Min(64, Math.Max(48, dimensions.TotalTiles / 48));
        }

        return dimensions.TotalTiles >= 500
            ? Math.Min(22, dimensions.TotalTiles / 32)
            : Math.Min(12, dimensions.TotalTiles / 16);
    }

    private static int ResolveMinSystemSpacing(HexMapDimensions dimensions)
    {
        if (dimensions.TotalTiles >= 2000)
        {
            return 4;
        }

        return dimensions.Width >= 9 && dimensions.Height >= 7 ? 3 : 2;
    }

    private static bool TryBuildSupergiantFootprint(
        HexMapDimensions dimensions,
        HexCoord anchor,
        int margin,
        SpaceObjectKind[] objects,
        List<HexCoord> occupiedSystemTiles,
        List<HexCoord> supergiantTiles,
        int minSpacing,
        int supergiantSpacing,
        out HexCoord[] footprint)
    {
        (int col, int row) = anchor.ToOffset();
        if (col < margin ||
            row < margin ||
            col + 1 > dimensions.Width - 1 - margin ||
            row + 1 > dimensions.Height - 1 - margin)
        {
            footprint = [];
            return false;
        }

        HexCoord[] tiles =
        [
            anchor,
            HexCoord.FromOffset(col + 1, row),
            HexCoord.FromOffset(col, row + 1),
            HexCoord.FromOffset(col + 1, row + 1),
        ];

        foreach (HexCoord tile in tiles)
        {
            int idx = dimensions.ResolveAxialIndex(tile, out _);
            if (objects[idx] != SpaceObjectKind.Empty ||
                !IsFarEnoughFromAll(tile, occupiedSystemTiles, minSpacing) ||
                !IsFarEnoughFromAll(tile, supergiantTiles, supergiantSpacing))
            {
                footprint = [];
                return false;
            }
        }

        footprint = tiles;
        return true;
    }

    private static long ComputeSpiralArmPlacementScore(HexMapDimensions dimensions, int col, int row, ulong hash)
    {
        if (dimensions.Width < 16 || dimensions.Height < 12)
        {
            return unchecked((long)(hash >> 1));
        }

        const long q16 = 65_536L;
        const long sqrt3Q16 = 113_512L;
        const long lnFiveEighthsQ30 = -504_662_552L;
        static (long Px, long Pz) ToPlaneQ16(int c, int r) =>
            ((sqrt3Q16 * ((c * 2L) + (r & 1))) / 2L, (3L * q16 * r) / 2L);

        long maxX = Math.Max(ToPlaneQ16(dimensions.Width - 1, 0).Px, ToPlaneQ16(dimensions.Width - 1, 1).Px);
        long maxZ = ToPlaneQ16(dimensions.Width - 1, dimensions.Height - 1).Pz;
        long centerX = maxX / 2L;
        long centerZ = maxZ / 2L;
        long halfW = Math.Max(q16, centerX);
        long halfH = Math.Max(q16, centerZ);

        (long px, long pz) = ToPlaneQ16(col, row);
        long dxQ16 = ((px - centerX) * q16) / halfW;
        long dzQ16 = ((pz - centerZ) * q16) / halfH;
        long rSqQ32 = (dxQ16 * dxQ16) + (dzQ16 * dzQ16);
        if (rSqQ32 < (15L * 15L * q16 * q16) / 10_000L || rSqQ32 > (88L * 88L * q16 * q16) / 10_000L)
        {
            return long.MaxValue / 2L + (long)((hash >> 16) & 0xFFFF_FFFFUL);
        }

        long rQ16 = IntegerSqrt(rSqQ32);
        long r0Q16 = (5L * q16) / 8L;
        long rForLogQ16 = Math.Clamp(rQ16, q16 / 4L, q16);
        long uQ16 = ((rForLogQ16 - r0Q16) * 8L) / 5L;
        long u2Q16 = (uQ16 * uQ16) / q16;
        long u3Q16 = (u2Q16 * uQ16) / q16;
        long u4Q16 = (u2Q16 * u2Q16) / q16;
        long lnRQ30 = lnFiveEighthsQ30 + ((uQ16 - (u2Q16 / 2L) + (u3Q16 / 3L) - (u4Q16 / 4L)) * (DeterministicNoise.One / q16));

        long bestPenalty = long.MaxValue;
        for (int arm = 0; arm < 4; arm++)
        {
            long armThetaQ30 = ((arm * DeterministicNoise.PiQ30) / 2L) + ((245L * lnRQ30) / 100L);
            long armCosQ16 = DeterministicNoise.CosQ30(armThetaQ30) >> 14;
            long armSinQ16 = DeterministicNoise.SinQ30(armThetaQ30) >> 14;
            long projQ16 = ((dxQ16 * armCosQ16) + (dzQ16 * armSinQ16)) / q16;
            long penalty = Math.Max(0L, rQ16 - projQ16);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
            }
        }

        long jitter = (long)((hash >> 32) & 0x7FFFUL);
        return (bestPenalty * 16L) + jitter;
    }

    private static HexCoord PickHomeSystemCoord(HexMapDimensions dimensions, WorldSeed galaxySeed)
    {
        if (dimensions.Width < 5 || dimensions.Height < 5)
        {
            return HexCoord.FromOffset(dimensions.Width / 2, dimensions.Height / 2);
        }

        const long q16 = 65_536L;
        const long sqrt3Q16 = 113_512L;
        const long lnFiveEighthsQ30 = -504_662_552L;
        const long minRSqQ32 = (55L * 55L * q16 * q16) / 10_000L;
        const long maxRSqQ32 = (70L * 70L * q16 * q16) / 10_000L;

        static (long Px, long Pz) ToPlaneQ16(int col, int row) =>
            ((sqrt3Q16 * ((col * 2L) + (row & 1))) / 2L, (3L * q16 * row) / 2L);

        (long minX, long _) = ToPlaneQ16(0, 0);
        long maxX = dimensions.Height > 1
            ? Math.Max(ToPlaneQ16(dimensions.Width - 1, 0).Px, ToPlaneQ16(dimensions.Width - 1, 1).Px)
            : ToPlaneQ16(dimensions.Width - 1, 0).Px;
        long maxZ = ToPlaneQ16(dimensions.Width - 1, dimensions.Height - 1).Pz;
        long centerX = (minX + maxX) / 2L;
        long centerZ = maxZ / 2L;
        long halfW = Math.Max(q16, (maxX - minX) / 2L);
        long halfH = Math.Max(q16, maxZ / 2L);

        int armIndex = galaxySeed.NextInt(17UL, 4);
        long targetPermille = 550L + galaxySeed.NextInt(29UL, 151);
        long targetRadiusQ16 = (targetPermille * q16) / 1000L;
        long r0Q16 = (5L * q16) / 8L;

        int marginX = dimensions.Width >= 9 ? 2 : 1;
        int marginY = dimensions.Height >= 7 ? 2 : 1;

        HexCoord? bestInBand = null;
        long bestBandScore = long.MaxValue;
        HexCoord? bestFallback = null;
        long bestFallbackScore = long.MaxValue;

        for (int row = marginY; row <= dimensions.Height - 1 - marginY; row++)
        {
            for (int col = marginX; col <= dimensions.Width - 1 - marginX; col++)
            {
                (long px, long pz) = ToPlaneQ16(col, row);
                long dxQ16 = ((px - centerX) * q16) / halfW;
                long dzQ16 = ((pz - centerZ) * q16) / halfH;
                long rSqQ32 = (dxQ16 * dxQ16) + (dzQ16 * dzQ16);
                if (rSqQ32 < 100L)
                {
                    continue;
                }

                long rQ16 = IntegerSqrt(rSqQ32);

                // Evaluate spiral arm angle at this candidate's actual radius via Q30 4-term Taylor series around r0 = 5/8,
                // matching the shader's 4 * (theta - 2.45 * ln(r)) curve with 100% integer math.
                long rForLogQ16 = Math.Clamp(rQ16, q16 / 4L, q16);
                long uQ16 = ((rForLogQ16 - r0Q16) * 8L) / 5L;
                long u2Q16 = (uQ16 * uQ16) / q16;
                long u3Q16 = (u2Q16 * uQ16) / q16;
                long u4Q16 = (u2Q16 * u2Q16) / q16;
                long lnRQ30 = lnFiveEighthsQ30 + ((uQ16 - (u2Q16 / 2L) + (u3Q16 / 3L) - (u4Q16 / 4L)) * (DeterministicNoise.One / q16));
                long armThetaQ30 = ((armIndex * DeterministicNoise.PiQ30) / 2L) + ((245L * lnRQ30) / 100L);
                long armCosQ16 = DeterministicNoise.CosQ30(armThetaQ30) >> 14;
                long armSinQ16 = DeterministicNoise.SinQ30(armThetaQ30) >> 14;

                long projQ16 = ((dxQ16 * armCosQ16) + (dzQ16 * armSinQ16)) / q16;
                long anglePenaltyQ16 = Math.Max(0L, rQ16 - projQ16);
                long drQ16 = Math.Abs(rQ16 - targetRadiusQ16);

                long jitter = galaxySeed.NextInt(unchecked((ulong)((row * dimensions.Width) + col + 2000)), 1024);
                long score = (((anglePenaltyQ16 * 32L) + ((drQ16 * drQ16) / q16)) * 1024L) + jitter;

                HexCoord candidate = HexCoord.FromOffset(col, row);
                if (rSqQ32 is >= minRSqQ32 and <= maxRSqQ32)
                {
                    if (score < bestBandScore)
                    {
                        bestBandScore = score;
                        bestInBand = candidate;
                    }
                }
                else if (score < bestFallbackScore)
                {
                    bestFallbackScore = score;
                    bestFallback = candidate;
                }
            }
        }

        return bestInBand ?? bestFallback ?? HexCoord.FromOffset(dimensions.Width / 2, dimensions.Height / 2);
    }

    private static long IntegerSqrt(long value)
    {
        if (value <= 0L)
        {
            return 0L;
        }

        long x = value;
        long y = (x + 1L) >> 1;
        while (y < x)
        {
            x = y;
            y = (x + (value / x)) >> 1;
        }

        return x;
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
