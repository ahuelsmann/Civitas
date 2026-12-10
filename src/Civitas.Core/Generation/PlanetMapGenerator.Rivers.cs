using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private static (bool[] RiverTiles, IReadOnlyList<RiverPath> RiverPaths) PopulateRivers(
        HexMapDimensions dimensions,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        long[] elevation,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed riverSeed,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV2)
    {
        var riverTiles = new bool[dimensions.TotalTiles];
        PlanetBodyKind effectiveBody = bodyKind ?? PlanetBodyKind.Terrestrial;
        if (generationVersion < WorldGenerationVersion.CurrentV2 ||
            !effectiveBody.SupportsRivers(kind) ||
            dimensions.TotalTiles < 120 ||
            dimensions.Height < 6)
        {
            return (riverTiles, []);
        }

        int landCount = 0;
        for (int i = 0; i < isLand.Length; i++)
        {
            if (isLand[i])
            {
                landCount++;
            }
        }

        if (landCount < 24)
        {
            return (riverTiles, []);
        }

        bool[] oceanConnectedWater = BuildOceanConnectedWaterMask(dimensions, terrain);
        bool hasOceanMouth = false;
        for (int i = 0; i < oceanConnectedWater.Length; i++)
        {
            if (oceanConnectedWater[i])
            {
                hasOceanMouth = true;
                break;
            }
        }

        if (!hasOceanMouth)
        {
            return (riverTiles, []);
        }

        WorldSeed sourceSeed = riverSeed.Derive(0x5249_565F_5352_4301UL);
        WorldSeed meanderSeed = riverSeed.Derive(0x5249_565F_4D45_4102UL);
        var riverElev = BuildRiverElevationField(dimensions, elevation, terrain);
        List<(int Index, long Score)> sources = CollectRiverSourceCandidates(dimensions, isLand, terrain, riverElev, sourceSeed);
        if (sources.Count == 0)
        {
            return (riverTiles, []);
        }

        int targetRivers = Math.Clamp(landCount / 90, 1, 18);
        var riverPaths = new List<RiverPath>(targetRivers);
        var sourceCoords = new List<HexCoord>(targetRivers);

        foreach ((int sourceIdx, _) in sources)
        {
            if (riverPaths.Count >= targetRivers)
            {
                break;
            }

            HexCoord sourceCoord = HexCoord.FromOffset(sourceIdx % dimensions.Width, sourceIdx / dimensions.Width);
            if (!IsSourceWellSpaced(dimensions, sourceCoord, sourceCoords, minSpacing: 5))
            {
                continue;
            }

            if (TryTraceRiverToSea(dimensions, sourceIdx, terrain, oceanConnectedWater, riverElev, riverTiles, meanderSeed, out RiverPath? path) &&
                path is not null)
            {
                foreach (HexCoord tile in path.LandTiles)
                {
                    int idx = dimensions.ResolveAxialIndex(tile, out _);
                    riverTiles[idx] = true;
                }

                riverPaths.Add(path);
                sourceCoords.Add(sourceCoord);
            }
        }

        return (riverTiles, riverPaths);
    }

    private static bool[] BuildOceanConnectedWaterMask(HexMapDimensions dimensions, TerrainKind[] terrain)
    {
        var connected = new bool[dimensions.TotalTiles];
        var queue = new Queue<int>();

        // Seed from polar ocean borders (or any Ocean tile if polar water isn't present).
        for (int col = 0; col < dimensions.Width; col++)
        {
            int topIdx = col;
            if (terrain[topIdx].IsWaterTerrain() && !connected[topIdx])
            {
                connected[topIdx] = true;
                queue.Enqueue(topIdx);
            }

            int botIdx = ((dimensions.Height - 1) * dimensions.Width) + col;
            if (terrain[botIdx].IsWaterTerrain() && !connected[botIdx])
            {
                connected[botIdx] = true;
                queue.Enqueue(botIdx);
            }
        }

        if (queue.Count == 0)
        {
            for (int i = 0; i < terrain.Length; i++)
            {
                if (terrain[i] == TerrainKind.Ocean)
                {
                    connected[i] = true;
                    queue.Enqueue(i);
                }
            }
        }

        while (queue.Count > 0)
        {
            int curIdx = queue.Dequeue();
            HexCoord curCoord = HexCoord.FromOffset(curIdx % dimensions.Width, curIdx / dimensions.Width);
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (dimensions.TryResolveNeighbor(curCoord, dir, out HexCoord nextCoord))
                {
                    int nextIdx = dimensions.ResolveAxialIndex(nextCoord, out _);
                    if (!connected[nextIdx] && terrain[nextIdx].IsWaterTerrain())
                    {
                        connected[nextIdx] = true;
                        queue.Enqueue(nextIdx);
                    }
                }
            }
        }

        return connected;
    }

    internal static long[] BuildRiverElevationField(
        HexMapDimensions dimensions,
        long[] elevation,
        TerrainKind[] terrain)
    {
        var result = new long[dimensions.TotalTiles];
        for (int i = 0; i < result.Length; i++)
        {
            long bias = terrain[i] switch
            {
                TerrainKind.Mountain => PctQ30(40),
                TerrainKind.Volcano => PctQ30(55),
                TerrainKind.Hills => PctQ30(22),
                TerrainKind.Forest or TerrainKind.Jungle => PctQ30(6),
                TerrainKind.Marsh => -PctQ30(6),
                TerrainKind.Ocean or TerrainKind.Coast or TerrainKind.CoralReef => -One,
                _ => PctQ30(4),
            };
            result[i] = elevation[i] + bias;
        }

        return result;
    }

    private static List<(int Index, long Score)> CollectRiverSourceCandidates(
        HexMapDimensions dimensions,
        bool[] isLand,
        TerrainKind[] terrain,
        long[] riverElev,
        WorldSeed sourceSeed)
    {
        var candidates = new List<(int Index, long Score)>();
        for (int row = 2; row < dimensions.Height - 2; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int idx = (row * dimensions.Width) + col;
                if (!isLand[idx])
                {
                    continue;
                }

                TerrainKind t = terrain[idx];
                if (t is not (TerrainKind.Mountain or TerrainKind.Hills or TerrainKind.Forest or TerrainKind.Tundra))
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                if (HasAdjacentWater(dimensions, terrain, coord))
                {
                    continue;
                }

                long terrainBonus = t switch
                {
                    TerrainKind.Mountain => PctQ30(30),
                    TerrainKind.Hills => PctQ30(18),
                    _ => 0L,
                };
                long jitter = (long)(sourceSeed.NextInt((ulong)idx + 100UL, 1000) * (One / 10_000L));
                candidates.Add((idx, riverElev[idx] + terrainBonus + jitter));
            }
        }

        candidates.Sort(static (a, b) =>
        {
            int cmp = b.Score.CompareTo(a.Score);
            return cmp != 0 ? cmp : a.Index.CompareTo(b.Index);
        });
        return candidates;
    }

    private static bool HasAdjacentWater(HexMapDimensions dimensions, TerrainKind[] terrain, HexCoord coord)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                terrain[dimensions.ResolveAxialIndex(neighbor, out _)].IsWaterTerrain())
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSourceWellSpaced(
        HexMapDimensions dimensions,
        HexCoord candidate,
        List<HexCoord> existingSources,
        int minSpacing)
    {
        foreach (HexCoord existing in existingSources)
        {
            if (GetCylindricalDistance(dimensions, candidate, existing) < minSpacing)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryTraceRiverToSea(
        HexMapDimensions dimensions,
        int sourceIdx,
        TerrainKind[] terrain,
        bool[] oceanConnectedWater,
        long[] riverElev,
        bool[] existingRiverTiles,
        WorldSeed meanderSeed,
        out RiverPath? riverPath)
    {
        int total = dimensions.TotalTiles;
        var bestCost = new long[total];
        var parent = new int[total];
        Array.Fill(bestCost, long.MaxValue);
        Array.Fill(parent, -1);

        var queue = new PriorityQueue<int, long>();
        bestCost[sourceIdx] = 0L;
        queue.Enqueue(sourceIdx, (uint)sourceIdx);

        int goalWaterIdx = -1;
        int maxSteps = Math.Min(total, 640);
        int expanded = 0;

        while (queue.Count > 0 && expanded < maxSteps)
        {
            int curIdx = queue.Dequeue();
            expanded++;

            if (oceanConnectedWater[curIdx])
            {
                goalWaterIdx = curIdx;
                break;
            }

            if (terrain[curIdx].IsWaterTerrain())
            {
                continue;
            }

            HexCoord curCoord = HexCoord.FromOffset(curIdx % dimensions.Width, curIdx / dimensions.Width);
            long curCost = bestCost[curIdx];
            long curElev = riverElev[curIdx];

            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!dimensions.TryResolveNeighbor(curCoord, dir, out HexCoord nextCoord))
                {
                    continue;
                }

                int nextIdx = dimensions.ResolveAxialIndex(nextCoord, out _);
                TerrainKind nextTerrain = terrain[nextIdx];
                if (nextTerrain == TerrainKind.Volcano ||
                    (nextTerrain.IsWaterTerrain() && !oceanConnectedWater[nextIdx]))
                {
                    continue;
                }

                (_, int nextRow) = nextCoord.ToOffset();
                if (!nextTerrain.IsWaterTerrain() && (nextRow <= 0 || nextRow >= dimensions.Height - 1))
                {
                    continue;
                }

                long stepCost;
                if (oceanConnectedWater[nextIdx])
                {
                    stepCost = 8L;
                }
                else
                {
                    long delta = riverElev[nextIdx] - curElev;
                    if (delta > 0L)
                    {
                        continue;
                    }

                    long dropPenalty = Math.Max(0L, 6L - ((-delta * 6L) / One));
                    long terrainPenalty = nextTerrain switch
                    {
                        TerrainKind.Mountain => 55L,
                        TerrainKind.Hills => 20L,
                        TerrainKind.Snow or TerrainKind.Glacier => 22L,
                        _ => 0L,
                    };
                    long existingRiverPenalty = existingRiverTiles[nextIdx] ? 18L : 0L;
                    long meander = meanderSeed.NextInt((ulong)((curIdx * 31) + nextIdx + 100), 12);
                    stepCost = 10L + dropPenalty + terrainPenalty + existingRiverPenalty + meander;
                }

                long nextCost = curCost + stepCost;
                if (nextCost < bestCost[nextIdx])
                {
                    bestCost[nextIdx] = nextCost;
                    parent[nextIdx] = curIdx;
                    long tiePriority = (nextCost << 16) | (uint)nextIdx;
                    queue.Enqueue(nextIdx, tiePriority);
                }
            }
        }

        if (goalWaterIdx < 0)
        {
            riverPath = null;
            return false;
        }

        var landChain = new List<HexCoord>();
        int trace = parent[goalWaterIdx];
        while (trace >= 0)
        {
            if (!terrain[trace].IsWaterTerrain())
            {
                landChain.Add(HexCoord.FromOffset(trace % dimensions.Width, trace / dimensions.Width));
            }

            trace = parent[trace];
        }

        landChain.Reverse();
        if (landChain.Count < 3)
        {
            riverPath = null;
            return false;
        }

        HexCoord mouthCoord = HexCoord.FromOffset(goalWaterIdx % dimensions.Width, goalWaterIdx / dimensions.Width);
        riverPath = new RiverPath(landChain, mouthCoord);
        return true;
    }
}
