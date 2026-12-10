using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Deterministic procedural planet generator producing seamless cylindrical Pointy-Top hex terrain,
/// latitude-based climate biomes, realistic coastlines and coral reefs, volcanic peaks,
/// rich biome-matched natural deposits, starter borders, and a valid Settler spawn.
/// </summary>
[CLSCompliant(false)]
public static partial class PlanetMapGenerator
{
    private const long One = DeterministicNoise.One;

    private readonly record struct BiomeProfile(
        long SeaLevelQ30,
        long PolarFalloffQ30,
        long MountainRidgeThresholdQ30,
        long MountainElevationThresholdQ30,
        long HillThresholdQ30,
        long ForestMoistureThresholdQ30,
        long ForestElevationCeilingQ30,
        long TemperatureBiasQ30,
        int CoralReefPercent,
        int VolcanoThresholdPercent);

    /// <summary>
    /// Generates a deterministic <see cref="PlanetMap"/> for <paramref name="dimensions"/>,
    /// <paramref name="kind"/>, and <paramref name="seed"/>.
    /// </summary>
    public static PlanetMap Generate(
        HexMapDimensions dimensions,
        PlanetKind kind,
        WorldSeed seed,
        bool includeSampleBorder = true,
        PlanetBodyKind? bodyKind = null,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV3,
        bool useEarthTemplate = false)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        BiomeProfile profile = GetBiomeProfile(kind);
        WorldSeed elevationSeed = seed.Derive(0xA1B2_C3D4_E5F6_0101UL);
        WorldSeed archipelagoSeed = seed.Derive(0xA7C9_1133_5577_0909UL);
        WorldSeed ridgeSeed = seed.Derive(0xB2C3_D4E5_F601_0202UL);
        WorldSeed moistureSeed = seed.Derive(0xC3D4_E5F6_0102_0303UL);
        WorldSeed climateSeed = seed.Derive(0xF601_0203_0405_0606UL);
        WorldSeed placementSeed = seed.Derive(0xD4E5_F601_0203_0404UL);
        WorldSeed depositSeed = seed.Derive(0xE5F6_0102_0304_0505UL);
        WorldSeed riverSeed = seed.Derive(0x5249_5645_5253_0707UL);

        int total = dimensions.TotalTiles;
        var elevation = new long[total];
        var ridge = new long[total];
        var moisture = new long[total];
        var warmth = new long[total];
        var isLand = new bool[total];

        bool useLargeWorldShaping = generationVersion >= WorldGenerationVersion.CurrentV2 && dimensions.TotalTiles > 1200;
        bool useEarthContinents = ShouldUseEarthContinentShaping(dimensions, kind, bodyKind, generationVersion, useEarthTemplate);
        long cylinderRadiusQ30 = useLargeWorldShaping
            ? Math.Clamp((dimensions.Width * One) / 28L, (14L * One) / 10L, (34L * One) / 10L)
            : Math.Max((12L * One) / 10L, (dimensions.Width * One) / 15L);
        long verticalScaleQ30 = useLargeWorldShaping
            ? Math.Clamp((dimensions.Height * One) / 16L, (14L * One) / 10L, (30L * One) / 10L)
            : Math.Max((12L * One) / 10L, (dimensions.Height * One) / 9L);
        long phase5Q30 = useLargeWorldShaping
            ? (elevationSeed.NextInt(9001UL, 360) * DeterministicNoise.TwoPiQ30) / 360L
            : 0L;
        long phase4Q30 = useLargeWorldShaping
            ? (elevationSeed.NextInt(9002UL, 360) * DeterministicNoise.TwoPiQ30) / 360L
            : 0L;
        long archipelagoRadiusQ30 = (cylinderRadiusQ30 * 235L) / 100L;
        long archipelagoVerticalQ30 = (verticalScaleQ30 * 235L) / 100L;
        long ridgeRadiusQ30 = (cylinderRadiusQ30 * 185L) / 100L;
        long ridgeVerticalQ30 = (verticalScaleQ30 * 185L) / 100L;
        long moistRadiusQ30 = useLargeWorldShaping
            ? (cylinderRadiusQ30 * 125L) / 100L
            : (cylinderRadiusQ30 * 115L) / 100L;
        long moistVerticalQ30 = useLargeWorldShaping
            ? (verticalScaleQ30 * 125L) / 100L
            : (verticalScaleQ30 * 115L) / 100L;
        long climateRadiusQ30 = useLargeWorldShaping
            ? (cylinderRadiusQ30 * 110L) / 100L
            : (cylinderRadiusQ30 * 105L) / 100L;
        long climateVerticalQ30 = useLargeWorldShaping
            ? (verticalScaleQ30 * 110L) / 100L
            : (verticalScaleQ30 * 105L) / 100L;
        bool isMarsSurface = kind == PlanetKind.Mars;
        bool isMoonSurface = bodyKind == PlanetBodyKind.Moon;
        bool isAirlessLandWorld = isMarsSurface || isMoonSurface;
        bool enforcePolarWater = !isAirlessLandWorld && dimensions.Height >= 4;
        long heightSpan = Math.Max(1, dimensions.Height - 1);

        for (int row = 0; row < dimensions.Height; row++)
        {
            long latNormQ30 = (((2L * row) - heightSpan) * One) / heightSpan;
            long absLatQ30 = Math.Abs(latNormQ30);
            long polarPenaltyQ30 = DeterministicNoise.MulQ30(
                profile.PolarFalloffQ30,
                DeterministicNoise.MulQ30(latNormQ30, latNormQ30));

            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                long angleQ30 = (long)(((Int128)DeterministicNoise.TwoPiQ30 * ((2L * col) + (row & 1))) / (2L * dimensions.Width));

                long elev = DeterministicNoise.SampleCylinderFbmQ30(
                    elevationSeed,
                    angleQ30,
                    latNormQ30,
                    cylinderRadiusQ30,
                    verticalScaleQ30,
                    octaves: 3);
                long archElev = useLargeWorldShaping
                    ? DeterministicNoise.SampleCylinderFbmQ30(
                        archipelagoSeed,
                        angleQ30,
                        latNormQ30,
                        archipelagoRadiusQ30,
                        archipelagoVerticalQ30,
                        octaves: 2)
                    : elev;
                long continentHarmonic = 0L;
                if (useLargeWorldShaping)
                {
                    long wave5 = DeterministicNoise.CosQ30((angleQ30 * 5L) + phase5Q30);
                    long wave3 = DeterministicNoise.CosQ30((angleQ30 * 3L) + phase4Q30);
                    long latEnvelopeQ30 = Math.Max(0L, One - DeterministicNoise.MulQ30(latNormQ30, latNormQ30));
                    long combinedWave = ((wave5 * 74L) + (wave3 * 26L)) / 100L;
                    continentHarmonic = DeterministicNoise.MulQ30((combinedWave * 105L) / 1000L, latEnvelopeQ30);
                }

                long combinedElev = useLargeWorldShaping
                    ? (((elev * 68L) + (archElev * 32L)) / 100L) + continentHarmonic
                    : elev;
                long ridgeSample = DeterministicNoise.SampleCylinderFbmQ30(
                    ridgeSeed,
                    angleQ30,
                    latNormQ30,
                    ridgeRadiusQ30,
                    ridgeVerticalQ30,
                    octaves: 3);
                long moist = DeterministicNoise.SampleCylinderFbmQ30(
                    moistureSeed,
                    angleQ30,
                    latNormQ30,
                    moistRadiusQ30,
                    moistVerticalQ30,
                    octaves: 3);
                long tempNoise = DeterministicNoise.SampleCylinderFbmQ30(
                    climateSeed,
                    angleQ30,
                    latNormQ30,
                    climateRadiusQ30,
                    climateVerticalQ30,
                    octaves: 3);

                long ridged = One - Math.Abs((2L * ridgeSample) - One);
                long adjustedElev = useEarthContinents
                    ? EvaluateEarthContinentElevationQ30(col, row, dimensions, elev, archElev, angleQ30, latNormQ30, elevationSeed, ref ridged, ref moist)
                    : combinedElev - polarPenaltyQ30;
                if (useEarthContinents)
                {
                    adjustedElev -= polarPenaltyQ30 / 3L;
                }
                long latWarmth = One - absLatQ30;
                long tempJitter = ((tempNoise - (One / 2L)) * 12L) / 100L;
                long tileWarmth = Math.Clamp(latWarmth + tempJitter + profile.TemperatureBiasQ30, 0L, One);

                elevation[index] = adjustedElev;
                ridge[index] = ridged;
                moisture[index] = moist;
                warmth[index] = tileWarmth;

                if (isAirlessLandWorld)
                {
                    isLand[index] = true;
                }
                else if (enforcePolarWater && (row == 0 || row == dimensions.Height - 1))
                {
                    isLand[index] = false;
                }
                else
                {
                    isLand[index] = adjustedElev >= profile.SeaLevelQ30;
                }
            }
        }

        if (!isAirlessLandWorld)
        {
            SmoothLandWaterMask(dimensions, isLand, enforcePolarWater, passes: 2);
            if (!useEarthContinents && useLargeWorldShaping && kind == PlanetKind.EarthLike && generationVersion >= WorldGenerationVersion.CurrentV2)
            {
                EnsureLargeContinentCount(dimensions, isLand, elevation, enforcePolarWater, minContinentTiles: 30, minContinents: 4, maxContinents: 6);
            }
        }

        var terrain = new TerrainKind[total];
        ClassifyLandTiles(dimensions, kind, bodyKind, profile, elevation, ridge, moisture, warmth, isLand, climateSeed, terrain, generationVersion);
        EnsureAtLeastOneValidSettlerSpot(dimensions, kind, bodyKind, isLand, terrain, placementSeed);
        ClassifyWaterTiles(dimensions, kind, profile, isLand, warmth, climateSeed, terrain);
        EnsureEarthLikeBiomeDiversity(dimensions, kind, bodyKind, isLand, terrain, climateSeed, generationVersion);
        EnsureMarsLandmarks(dimensions, kind, bodyKind, isLand, terrain, climateSeed);

        HexCoord startingSettlerCoord = PickStartingSettlerCoord(dimensions, kind, bodyKind, terrain, placementSeed);
        (bool[] riverTiles, IReadOnlyList<RiverPath> riverPaths) = PopulateRivers(
            dimensions,
            kind,
            bodyKind,
            elevation,
            isLand,
            terrain,
            riverSeed,
            generationVersion);
        var borderGrid = new BorderGrid(dimensions);
        HexCoord? sampleCrossingCoord = includeSampleBorder
            ? PopulateSampleBorderLine(dimensions, terrain, borderGrid, startingSettlerCoord)
            : null;
        TileResourceDeposit?[] deposits = PopulateResourceDeposits(
            dimensions,
            kind,
            terrain,
            borderGrid,
            startingSettlerCoord,
            depositSeed,
            bodyKind,
            generationVersion);
        TerrainVariant[] variants = PopulateTerrainVariants(dimensions, kind, bodyKind, terrain, seed);

        return new PlanetMap(
            dimensions,
            kind,
            seed,
            terrain,
            variants,
            borderGrid,
            deposits,
            startingSettlerCoord,
            sampleCrossingCoord,
            riverTiles,
            riverPaths);
    }

    /// <summary>
    /// Deterministically derives a <see cref="TerrainVariant"/> in <c>[0, variantCount)</c> from
    /// <paramref name="seed"/> and canonical axial <paramref name="canonicalCoord"/>.
    /// </summary>
    public static TerrainVariant ComputeTerrainVariant(
        WorldSeed seed,
        HexCoord canonicalCoord,
        int variantCount = TerrainVariantCatalog.DefaultVariantCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(variantCount, 1);
        WorldSeed variantSeed = seed.Derive(0x5641_5249_414E_5401UL);
        return ComputeTerrainVariantFromDerivedSeed(variantSeed, canonicalCoord, variantCount);
    }

    private static TerrainVariant ComputeTerrainVariantFromDerivedSeed(
        WorldSeed variantSeed,
        HexCoord canonicalCoord,
        int variantCount)
    {
        ulong coordKey = unchecked(((ulong)(uint)canonicalCoord.Q << 32) | (uint)canonicalCoord.R);
        return new TerrainVariant(variantSeed.NextInt(coordKey, variantCount));
    }

    private static TerrainVariant[] PopulateTerrainVariants(
        HexMapDimensions dimensions,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        TerrainKind[] terrain,
        WorldSeed seed)
    {
        WorldSeed variantSeed = seed.Derive(0x5641_5249_414E_5401UL);
        var variants = new TerrainVariant[dimensions.TotalTiles];
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                int variantCount = bodyKind.HasValue
                    ? TerrainVariantCatalog.GetVariantCount(bodyKind.Value, terrain[index])
                    : TerrainVariantCatalog.GetVariantCount(kind, terrain[index]);
                variants[index] = ComputeTerrainVariantFromDerivedSeed(
                    variantSeed,
                    HexCoord.FromOffset(col, row),
                    variantCount);
            }
        }

        return variants;
    }

    private static long PctQ30(int percent) => (percent * One) / 100L;

    private static BiomeProfile GetBiomeProfile(PlanetKind kind) =>
        kind switch
        {
            PlanetKind.EarthLike => new BiomeProfile(
                SeaLevelQ30: PctQ30(48),
                PolarFalloffQ30: PctQ30(14),
                MountainRidgeThresholdQ30: PctQ30(88),
                MountainElevationThresholdQ30: PctQ30(56),
                HillThresholdQ30: PctQ30(71),
                ForestMoistureThresholdQ30: PctQ30(56),
                ForestElevationCeilingQ30: PctQ30(68),
                TemperatureBiasQ30: 0L,
                CoralReefPercent: 5,
                VolcanoThresholdPercent: 93),
            PlanetKind.AridMars => new BiomeProfile(
                SeaLevelQ30: PctQ30(32),
                PolarFalloffQ30: PctQ30(10),
                MountainRidgeThresholdQ30: PctQ30(82),
                MountainElevationThresholdQ30: PctQ30(48),
                HillThresholdQ30: PctQ30(52),
                ForestMoistureThresholdQ30: PctQ30(72),
                ForestElevationCeilingQ30: PctQ30(58),
                TemperatureBiasQ30: PctQ30(28),
                CoralReefPercent: 5,
                VolcanoThresholdPercent: 90),
            PlanetKind.IceWorld => new BiomeProfile(
                SeaLevelQ30: PctQ30(49),
                PolarFalloffQ30: PctQ30(20),
                MountainRidgeThresholdQ30: PctQ30(82),
                MountainElevationThresholdQ30: PctQ30(54),
                HillThresholdQ30: PctQ30(58),
                ForestMoistureThresholdQ30: PctQ30(58),
                ForestElevationCeilingQ30: PctQ30(62),
                TemperatureBiasQ30: -PctQ30(48),
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 94),
            PlanetKind.VolcanicToxic => new BiomeProfile(
                SeaLevelQ30: PctQ30(40),
                PolarFalloffQ30: PctQ30(12),
                MountainRidgeThresholdQ30: PctQ30(70),
                MountainElevationThresholdQ30: PctQ30(46),
                HillThresholdQ30: PctQ30(50),
                ForestMoistureThresholdQ30: PctQ30(70),
                ForestElevationCeilingQ30: PctQ30(56),
                TemperatureBiasQ30: PctQ30(22),
                CoralReefPercent: 4,
                VolcanoThresholdPercent: 78),
            PlanetKind.Mars => new BiomeProfile(
                SeaLevelQ30: -One,
                PolarFalloffQ30: PctQ30(8),
                MountainRidgeThresholdQ30: PctQ30(80),
                MountainElevationThresholdQ30: PctQ30(46),
                HillThresholdQ30: PctQ30(62),
                ForestMoistureThresholdQ30: PctQ30(95),
                ForestElevationCeilingQ30: PctQ30(40),
                TemperatureBiasQ30: -PctQ30(12),
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 86),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "PlanetKind must be a defined enum value."),
        };

    private static void SmoothLandWaterMask(
        HexMapDimensions dimensions,
        bool[] isLand,
        bool enforcePolarWater,
        int passes)
    {
        var next = new bool[isLand.Length];
        for (int pass = 0; pass < passes; pass++)
        {
            Array.Copy(isLand, next, isLand.Length);
            for (int row = 0; row < dimensions.Height; row++)
            {
                if (enforcePolarWater && (row == 0 || row == dimensions.Height - 1))
                {
                    continue;
                }

                for (int col = 0; col < dimensions.Width; col++)
                {
                    int index = (row * dimensions.Width) + col;
                    HexCoord coord = HexCoord.FromOffset(col, row);
                    int landNeighbors = 0;
                    int waterNeighbors = 0;
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (!dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
                        {
                            continue;
                        }

                        int nIdx = dimensions.ResolveAxialIndex(neighbor, out _);
                        if (isLand[nIdx])
                        {
                            landNeighbors++;
                        }
                        else
                        {
                            waterNeighbors++;
                        }
                    }

                    if (!isLand[index] && landNeighbors >= 4)
                    {
                        next[index] = true;
                    }
                    else if (isLand[index] && waterNeighbors >= 5)
                    {
                        next[index] = false;
                    }
                }
            }

            Array.Copy(next, isLand, isLand.Length);
        }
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

    private static long ComputeAbsLatitudeQ30(int row, int height)
    {
        long heightSpan = Math.Max(1, height - 1);
        long latNormQ30 = (((2L * row) - heightSpan) * One) / heightSpan;
        return Math.Abs(latNormQ30);
    }
}
