using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private readonly record struct TileElevationShaping(
        HexMapDimensions Dimensions,
        WorldSeed ElevationSeed,
        WorldGenerationVersion GenerationVersion,
        bool UseEarthContinents,
        bool IsMarsSurface,
        bool IsMoonSurface,
        MarsLandmarkLayoutQ30 MarsLandmarks);

    private static long EvaluateTileElevationQ30(
        in TileElevationShaping shaping,
        int col,
        int row,
        long elev,
        long archElev,
        long combinedElev,
        long angleQ30,
        long latNormQ30,
        long polarPenaltyQ30,
        ref long ridged,
        ref long moist,
        out long warmthBiasQ30)
    {
        warmthBiasQ30 = 0L;
        bool isV4 = shaping.GenerationVersion >= WorldGenerationVersion.CurrentV4;
        if (shaping.UseEarthContinents)
        {
            if (isV4)
            {
                return EvaluateEarthTemplateV4Q30(
                    col,
                    row,
                    shaping.Dimensions,
                    elev,
                    archElev,
                    angleQ30,
                    latNormQ30,
                    shaping.ElevationSeed,
                    ref ridged,
                    ref moist,
                    out warmthBiasQ30);
            }

            long legacyElev = EvaluateEarthContinentElevationQ30(
                col,
                row,
                shaping.Dimensions,
                elev,
                archElev,
                angleQ30,
                latNormQ30,
                shaping.ElevationSeed,
                ref ridged,
                ref moist);
            return legacyElev - (polarPenaltyQ30 / 3L);
        }

        if (isV4 && shaping.IsMoonSurface)
        {
            return combinedElev;
        }

        if (isV4 && shaping.IsMarsSurface)
        {
            return ShapeMarsV4ElevationQ30(
                shaping.MarsLandmarks,
                angleQ30,
                latNormQ30,
                combinedElev,
                polarPenaltyQ30,
                ref ridged);
        }

        return combinedElev - polarPenaltyQ30;
    }

    internal static void EnsureLargeContinentCount(
        HexMapDimensions dimensions,
        bool[] isLand,
        long[] elevation,
        bool enforcePolarWater,
        int minContinentTiles,
        int minContinents,
        int maxContinents)
    {
        for (int iteration = 0; iteration < 12; iteration++)
        {
            List<List<int>> components = FindLandComponents(dimensions, isLand);
            int largeCount = 0;
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i].Count >= minContinentTiles)
                {
                    largeCount++;
                }
            }

            if (largeCount >= minContinents && largeCount <= maxContinents)
            {
                return;
            }

            if (largeCount > maxContinents)
            {
                // Trim excess mid-sized continents below minContinentTiles into small archipelago islands.
                List<int> excess = components[largeCount - 1];
                excess.Sort((a, b) =>
                {
                    int cmp = elevation[a].CompareTo(elevation[b]);
                    return cmp != 0 ? cmp : a.CompareTo(b);
                });
                int toSink = Math.Max(1, excess.Count - (minContinentTiles - 6));
                for (int k = 0; k < toSink && k < excess.Count; k++)
                {
                    isLand[excess[k]] = false;
                }
            }
            else if (components.Count > 0 && components[0].Count >= minContinentTiles * 2)
            {
                // Split the largest mega-continent cleanly along its lowest-elevation N-S seam channel.
                if (!TryCarveLowestElevationChannel(dimensions, isLand, elevation, enforcePolarWater, components[0]))
                {
                    return;
                }
            }
            else
            {
                return;
            }
        }
    }

    private static List<List<int>> FindLandComponents(HexMapDimensions dimensions, bool[] isLand)
    {
        var visited = new bool[isLand.Length];
        var components = new List<List<int>>();
        var queue = new Queue<int>();

        for (int i = 0; i < isLand.Length; i++)
        {
            if (!isLand[i] || visited[i])
            {
                continue;
            }

            var comp = new List<int>();
            visited[i] = true;
            queue.Enqueue(i);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                comp.Add(cur);
                HexCoord coord = HexCoord.FromOffset(cur % dimensions.Width, cur / dimensions.Width);
                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord next))
                    {
                        int nIdx = dimensions.ResolveAxialIndex(next, out _);
                        if (isLand[nIdx] && !visited[nIdx])
                        {
                            visited[nIdx] = true;
                            queue.Enqueue(nIdx);
                        }
                    }
                }
            }

            components.Add(comp);
        }

        components.Sort(static (a, b) =>
        {
            int cmp = b.Count.CompareTo(a.Count);
            return cmp != 0 ? cmp : a[0].CompareTo(b[0]);
        });
        return components;
    }

    private static bool TryCarveLowestElevationChannel(
        HexMapDimensions dimensions,
        bool[] isLand,
        long[] elevation,
        bool enforcePolarWater,
        List<int> continent)
    {
        var inContinent = new HashSet<int>(continent);
        int width = dimensions.Width;
        int height = dimensions.Height;
        int bestCol = -1;
        long bestColCost = long.MaxValue;

        var colCounts = new int[width];
        var colElevSum = new long[width];
        var rowCounts = new int[height];
        var rowElevSum = new long[height];
        foreach (int idx in continent)
        {
            int col = idx % width;
            int row = idx / width;
            colCounts[col]++;
            colElevSum[col] += elevation[idx];
            rowCounts[row]++;
            rowElevSum[row] += elevation[idx];
        }

        int halfW = Math.Max(1, (width / 2) - 2);
        for (int c = 0; c < width; c++)
        {
            if (colCounts[c] == 0)
            {
                continue;
            }

            int westCount = 0;
            int eastCount = 0;
            for (int d = 1; d <= halfW; d++)
            {
                westCount += colCounts[(c - d + width) % width];
                eastCount += colCounts[(c + d) % width];
            }

            if (westCount < 36 || eastCount < 36)
            {
                continue;
            }

            long avgElev = colElevSum[c] / Math.Max(1, colCounts[c]);
            long score = avgElev + (colCounts[c] * (One / 16L));
            if (score < bestColCost)
            {
                bestColCost = score;
                bestCol = c;
            }
        }

        if (bestCol >= 0)
        {
            bool carvedAny = false;
            int minRow = enforcePolarWater ? 1 : 0;
            int maxRow = enforcePolarWater ? height - 2 : height - 1;
            int[] offsets = [0, 1, 2];
            for (int row = minRow; row <= maxRow; row++)
            {
                int wobble = (row / 3) % 2;
                foreach (int off in offsets)
                {
                    int col = (bestCol + wobble + off) % width;
                    int idx = (row * width) + col;
                    if (inContinent.Contains(idx) && isLand[idx])
                    {
                        isLand[idx] = false;
                        carvedAny = true;
                    }
                }
            }

            if (carvedAny)
            {
                return true;
            }
        }

        // Fallback for North-South-spanning supercontinents or closed rings: carve a 2-row latitudinal channel.
        int bestRow = -1;
        long bestRowCost = long.MaxValue;
        for (int r = 2; r < height - 2; r++)
        {
            if (rowCounts[r] == 0)
            {
                continue;
            }

            int northCount = 0;
            for (int nr = 0; nr < r - 1; nr++)
            {
                northCount += rowCounts[nr];
            }

            int southCount = 0;
            for (int sr = r + 2; sr < height; sr++)
            {
                southCount += rowCounts[sr];
            }

            if (northCount < 34 || southCount < 34)
            {
                continue;
            }

            long avgElev = rowElevSum[r] / Math.Max(1, rowCounts[r]);
            long score = avgElev + (rowCounts[r] * (One / 16L));
            if (score < bestRowCost)
            {
                bestRowCost = score;
                bestRow = r;
            }
        }

        if (bestRow < 0)
        {
            return false;
        }

        bool carvedLat = false;
        for (int r = bestRow; r <= Math.Min(height - 2, bestRow + 1); r++)
        {
            for (int col = 0; col < width; col++)
            {
                int idx = (r * width) + col;
                if (inContinent.Contains(idx) && isLand[idx])
                {
                    isLand[idx] = false;
                    carvedLat = true;
                }
            }
        }

        return carvedLat;
    }
}
