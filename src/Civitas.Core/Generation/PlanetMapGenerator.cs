using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Deterministic procedural planet generator producing seamless cylindrical Pointy-Top hex terrain,
/// latitude-based climate biomes, realistic coastlines and coral reefs, volcanic peaks,
/// rich biome-matched natural deposits, starter borders, and a valid Settler spawn.
/// </summary>
[CLSCompliant(false)]
public static class PlanetMapGenerator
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
        bool includeSampleBorder = true)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        BiomeProfile profile = GetBiomeProfile(kind);
        WorldSeed elevationSeed = seed.Derive(0xA1B2_C3D4_E5F6_0101UL);
        WorldSeed ridgeSeed = seed.Derive(0xB2C3_D4E5_F601_0202UL);
        WorldSeed moistureSeed = seed.Derive(0xC3D4_E5F6_0102_0303UL);
        WorldSeed climateSeed = seed.Derive(0xF601_0203_0405_0606UL);
        WorldSeed placementSeed = seed.Derive(0xD4E5_F601_0203_0404UL);
        WorldSeed depositSeed = seed.Derive(0xE5F6_0102_0304_0505UL);

        int total = dimensions.TotalTiles;
        var elevation = new long[total];
        var ridge = new long[total];
        var moisture = new long[total];
        var warmth = new long[total];
        var isLand = new bool[total];

        long cylinderRadiusQ30 = Math.Max((12L * One) / 10L, (dimensions.Width * One) / 15L);
        long verticalScaleQ30 = Math.Max((12L * One) / 10L, (dimensions.Height * One) / 9L);
        long ridgeRadiusQ30 = (cylinderRadiusQ30 * 185L) / 100L;
        long ridgeVerticalQ30 = (verticalScaleQ30 * 185L) / 100L;
        long moistRadiusQ30 = (cylinderRadiusQ30 * 115L) / 100L;
        long moistVerticalQ30 = (verticalScaleQ30 * 115L) / 100L;
        long climateRadiusQ30 = (cylinderRadiusQ30 * 105L) / 100L;
        long climateVerticalQ30 = (verticalScaleQ30 * 105L) / 100L;
        bool enforcePolarWater = dimensions.Height >= 4;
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
                long adjustedElev = elev - polarPenaltyQ30;
                long latWarmth = One - absLatQ30;
                long tempJitter = ((tempNoise - (One / 2L)) * 12L) / 100L;
                long tileWarmth = Math.Clamp(latWarmth + tempJitter + profile.TemperatureBiasQ30, 0L, One);

                elevation[index] = adjustedElev;
                ridge[index] = ridged;
                moisture[index] = moist;
                warmth[index] = tileWarmth;

                if (enforcePolarWater && (row == 0 || row == dimensions.Height - 1))
                {
                    isLand[index] = false;
                }
                else
                {
                    isLand[index] = adjustedElev >= profile.SeaLevelQ30;
                }
            }
        }

        SmoothLandWaterMask(dimensions, isLand, enforcePolarWater, passes: 2);

        var terrain = new TerrainKind[total];
        ClassifyLandTiles(dimensions, kind, profile, elevation, ridge, moisture, warmth, isLand, climateSeed, terrain);
        EnsureAtLeastOneValidSettlerSpot(dimensions, isLand, terrain, placementSeed);
        ClassifyWaterTiles(dimensions, kind, profile, isLand, warmth, climateSeed, terrain);
        EnsureEarthLikeBiomeDiversity(dimensions, kind, isLand, terrain, climateSeed);

        HexCoord startingSettlerCoord = PickStartingSettlerCoord(dimensions, terrain, placementSeed);
        var borderGrid = new BorderGrid(dimensions);
        HexCoord? sampleCrossingCoord = includeSampleBorder
            ? PopulateSampleBorderLine(dimensions, terrain, borderGrid, startingSettlerCoord)
            : null;
        TileResourceDeposit?[] deposits = PopulateResourceDeposits(
            dimensions,
            terrain,
            borderGrid,
            startingSettlerCoord,
            depositSeed);

        return new PlanetMap(
            dimensions,
            kind,
            seed,
            terrain,
            borderGrid,
            deposits,
            startingSettlerCoord,
            sampleCrossingCoord);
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

    private static long ComputeAbsLatitudeQ30(int row, int height)
    {
        long heightSpan = Math.Max(1, height - 1);
        long latNormQ30 = (((2L * row) - heightSpan) * One) / heightSpan;
        return Math.Abs(latNormQ30);
    }

    private static void ClassifyLandTiles(
        HexMapDimensions dimensions,
        PlanetKind kind,
        BiomeProfile profile,
        long[] elevation,
        long[] ridge,
        long[] moisture,
        long[] warmth,
        bool[] isLand,
        WorldSeed climateSeed,
        TerrainKind[] terrain)
    {
        long polarLatFloor = PctQ30(86);
        long tundraLatFloor = PctQ30(76);
        long equatorialLatCeiling = PctQ30(35);
        long volcanoRidgeThreshold = PctQ30(profile.VolcanoThresholdPercent);

        int landCount = 0;
        for (int i = 0; i < isLand.Length; i++)
        {
            if (isLand[i])
            {
                landCount++;
            }
        }

        int maxVolcanoes = kind == PlanetKind.VolcanicToxic
            ? Math.Max(2, landCount / 22)
            : (dimensions.TotalTiles >= 400 ? 2 : 1);
        var volcanoCandidates = new List<(int Index, long Score)>();
        var mountainCandidates = new List<(int Index, long Score)>();

        for (int i = 0; i < dimensions.TotalTiles; i++)
        {
            if (!isLand[i])
            {
                continue;
            }

            int row = i / dimensions.Width;
            long absLat = ComputeAbsLatitudeQ30(row, dimensions.Height);
            long elev = elevation[i];
            long r = ridge[i];
            long m = moisture[i];
            long w = warmth[i];
            int roll = (int)(((climateSeed.NextUInt64((ulong)i + 5000UL) >> 32) * 100UL) >> 32);

            bool isPolarSnowBand = kind == PlanetKind.IceWorld
                ? (absLat >= PctQ30(38) || w <= PctQ30(28))
                : absLat >= polarLatFloor;
            bool isTundraBand = !isPolarSnowBand && (kind == PlanetKind.IceWorld
                ? absLat >= PctQ30(18)
                : absLat >= tundraLatFloor);

            if (isPolarSnowBand)
            {
                bool highPeak = (r >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                    || elev >= profile.HillThresholdQ30;
                terrain[i] = highPeak ? TerrainKind.Glacier : TerrainKind.Snow;
                continue;
            }

            if (isTundraBand)
            {
                if (r >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
                {
                    terrain[i] = TerrainKind.Mountain;
                    mountainCandidates.Add((i, r + elev));
                }
                else if (elev >= profile.HillThresholdQ30)
                {
                    terrain[i] = TerrainKind.Hills;
                }
                else
                {
                    terrain[i] = TerrainKind.Tundra;
                }

                continue;
            }

            if (r >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
            {
                terrain[i] = TerrainKind.Mountain;
                mountainCandidates.Add((i, r + elev));
                if (r >= volcanoRidgeThreshold && (kind == PlanetKind.VolcanicToxic ? roll < 42 : roll < 24))
                {
                    volcanoCandidates.Add((i, r + elev));
                }

                continue;
            }

            bool isEquatorialBelt = kind == PlanetKind.AridMars
                ? absLat <= PctQ30(68)
                : absLat <= equatorialLatCeiling;

            if (!isEquatorialBelt)
            {
                // Temperate mid-latitudes (0.35..0.76): calm, cohesive Grassland, Plains, Forest groves, occasional Hills, rare Marsh.
                if (elev >= profile.HillThresholdQ30)
                {
                    terrain[i] = TerrainKind.Hills;
                }
                else if (m >= PctQ30(74) && elev <= PctQ30(51))
                {
                    terrain[i] = TerrainKind.Marsh;
                }
                else if (m >= profile.ForestMoistureThresholdQ30 && elev <= profile.ForestElevationCeilingQ30 && kind != PlanetKind.AridMars)
                {
                    terrain[i] = TerrainKind.Forest;
                }
                else if (kind == PlanetKind.AridMars && m < PctQ30(48))
                {
                    terrain[i] = m < PctQ30(32) ? TerrainKind.DesertDunes : TerrainKind.Desert;
                }
                else
                {
                    terrain[i] = m < PctQ30(44) ? TerrainKind.Plains : TerrainKind.Grassland;
                }

                continue;
            }

            // Warm subtropical & equatorial belt (latitude <= 0.35).
            if (elev >= profile.HillThresholdQ30)
            {
                terrain[i] = m < PctQ30(28) ? TerrainKind.DesertDunes : TerrainKind.Hills;
            }
            else if (m >= PctQ30(68) && elev <= profile.ForestElevationCeilingQ30 && kind != PlanetKind.AridMars)
            {
                terrain[i] = m >= PctQ30(79) && elev <= PctQ30(50)
                    ? TerrainKind.Marsh
                    : TerrainKind.Jungle;
            }
            else if (m >= PctQ30(57) && elev <= profile.ForestElevationCeilingQ30 && kind != PlanetKind.AridMars)
            {
                terrain[i] = TerrainKind.Forest;
            }
            else if (m >= PctQ30(29) && kind != PlanetKind.AridMars)
            {
                terrain[i] = m < PctQ30(43) ? TerrainKind.Plains : TerrainKind.Grassland;
            }
            else if (roll < 12)
            {
                terrain[i] = TerrainKind.Oasis;
            }
            else if (r >= PctQ30(58) || m < PctQ30(25))
            {
                terrain[i] = TerrainKind.DesertDunes;
            }
            else
            {
                terrain[i] = TerrainKind.Desert;
            }
        }

        // Enforce 70/30 visual-calm Mountain budget (~5-7% of land on EarthLike) by demoting excess peaks to Hills.
        if (kind == PlanetKind.EarthLike && landCount > 0)
        {
            int maxMountains = Math.Max(2, (landCount * 7) / 100);
            if (mountainCandidates.Count > maxMountains)
            {
                mountainCandidates.Sort((a, b) => b.Score.CompareTo(a.Score));
                for (int k = maxMountains; k < mountainCandidates.Count; k++)
                {
                    terrain[mountainCandidates[k].Index] = TerrainKind.Hills;
                }

                mountainCandidates.RemoveRange(maxMountains, mountainCandidates.Count - maxMountains);
            }
        }

        // Place rare spaced Volcanoes (capped at 1-2 on normal planets, never adjacent to each other).
        if (volcanoCandidates.Count > 0 && maxVolcanoes > 0)
        {
            volcanoCandidates.Sort((a, b) => b.Score.CompareTo(a.Score));
            int minSpacing = kind == PlanetKind.VolcanicToxic ? 2 : 5;
            var placedVolcanoCoords = new List<HexCoord>(maxVolcanoes);
            foreach ((int idx, _) in volcanoCandidates)
            {
                if (placedVolcanoCoords.Count >= maxVolcanoes)
                {
                    break;
                }

                if (terrain[idx] != TerrainKind.Mountain)
                {
                    continue;
                }

                HexCoord candidateCoord = HexCoord.FromOffset(idx % dimensions.Width, idx / dimensions.Width);
                bool tooClose = false;
                foreach (HexCoord existing in placedVolcanoCoords)
                {
                    if (GetCylindricalDistance(dimensions, candidateCoord, existing) < minSpacing)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (!tooClose)
                {
                    terrain[idx] = TerrainKind.Volcano;
                    placedVolcanoCoords.Add(candidateCoord);
                }
            }
        }
    }

    private static void EnsureAtLeastOneValidSettlerSpot(
        HexMapDimensions dimensions,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed seed)
    {
        if (HasValidStartingSettlerSpot(dimensions, isLand, terrain))
        {
            return;
        }

        int anchorRow = dimensions.Height / 2;
        int anchorCol = seed.NextInt(23UL, dimensions.Width);
        int bestIndex = (anchorRow * dimensions.Width) + anchorCol;

        isLand[bestIndex] = true;
        terrain[bestIndex] = TerrainKind.Grassland;
        HexCoord anchor = HexCoord.FromOffset(anchorCol, anchorRow);
        int converted = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!dimensions.TryResolveNeighbor(anchor, dir, out HexCoord neighbor))
            {
                continue;
            }

            (_, int nRow) = neighbor.ToOffset();
            if (dimensions.Height >= 4 && (nRow == 0 || nRow == dimensions.Height - 1))
            {
                continue;
            }

            int nIdx = dimensions.ResolveAxialIndex(neighbor, out _);
            isLand[nIdx] = true;
            terrain[nIdx] = TerrainKind.Grassland;
            converted++;
            if (converted >= 2)
            {
                break;
            }
        }
    }

    private static void ClassifyWaterTiles(
        HexMapDimensions dimensions,
        PlanetKind kind,
        BiomeProfile profile,
        bool[] isLand,
        long[] warmth,
        WorldSeed climateSeed,
        TerrainKind[] terrain)
    {
        bool enforcePolarWater = dimensions.Height >= 4;
        long coralWarmthFloor = PctQ30(38);

        for (int row = 0; row < dimensions.Height; row++)
        {
            bool isPolarRow = enforcePolarWater && (row == 0 || row == dimensions.Height - 1);
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (isLand[index])
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                bool touchesLand = false;
                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                        isLand[dimensions.ResolveAxialIndex(neighbor, out _)])
                    {
                        touchesLand = true;
                        break;
                    }
                }

                if (!touchesLand)
                {
                    terrain[index] = TerrainKind.Ocean;
                    continue;
                }

                int reefRoll = (int)(((climateSeed.NextUInt64((ulong)index + 9000UL) >> 32) * 100UL) >> 32);
                bool allowReef = !isPolarRow &&
                                 kind != PlanetKind.IceWorld &&
                                 warmth[index] >= coralWarmthFloor &&
                                 reefRoll < profile.CoralReefPercent;
                terrain[index] = allowReef ? TerrainKind.CoralReef : TerrainKind.Coast;
            }
        }
    }

    private static void EnsureEarthLikeBiomeDiversity(
        HexMapDimensions dimensions,
        PlanetKind kind,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed climateSeed)
    {
        if (kind != PlanetKind.EarthLike || dimensions.TotalTiles < 250)
        {
            return;
        }

        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Volcano, [TerrainKind.Mountain, TerrainKind.Hills], minAbsLatPct: 0, maxAbsLatPct: 75, avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Oasis, [TerrainKind.Desert, TerrainKind.DesertDunes, TerrainKind.Plains], minAbsLatPct: 0, maxAbsLatPct: 35, avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.CoralReef, [TerrainKind.Coast], minAbsLatPct: 0, maxAbsLatPct: 55, avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Glacier, [TerrainKind.Snow], minAbsLatPct: 86, maxAbsLatPct: 100, avoidPolarRows: false);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Tundra, [TerrainKind.Hills, TerrainKind.Mountain], minAbsLatPct: 76, maxAbsLatPct: 85, avoidPolarRows: false);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Marsh, [TerrainKind.Jungle, TerrainKind.Forest, TerrainKind.Plains], minAbsLatPct: 0, maxAbsLatPct: 75, avoidPolarRows: true);
    }

    private static void EnsureTerrainPresent(
        HexMapDimensions dimensions,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed climateSeed,
        TerrainKind desired,
        ReadOnlySpan<TerrainKind> donors,
        int minAbsLatPct,
        int maxAbsLatPct,
        bool avoidPolarRows)
    {
        for (int i = 0; i < terrain.Length; i++)
        {
            if (terrain[i] == desired)
            {
                return;
            }
        }

        int bestIdx = -1;
        ulong bestTie = ulong.MaxValue;
        bool wantWater = desired.IsWaterTerrain();
        long minLatQ30 = PctQ30(minAbsLatPct);
        long maxLatQ30 = PctQ30(maxAbsLatPct);

        for (int row = 0; row < dimensions.Height; row++)
        {
            if (avoidPolarRows && dimensions.Height >= 4 && (row == 0 || row == dimensions.Height - 1))
            {
                continue;
            }

            long absLatQ30 = ComputeAbsLatitudeQ30(row, dimensions.Height);
            if (absLatQ30 < minLatQ30 || absLatQ30 > maxLatQ30)
            {
                continue;
            }

            for (int col = 0; col < dimensions.Width; col++)
            {
                int idx = (row * dimensions.Width) + col;
                if (isLand[idx] == wantWater)
                {
                    continue;
                }

                TerrainKind current = terrain[idx];
                bool matchesDonor = false;
                foreach (TerrainKind donor in donors)
                {
                    if (current == donor)
                    {
                        matchesDonor = true;
                        break;
                    }
                }

                if (!matchesDonor)
                {
                    continue;
                }

                ulong tie = climateSeed.NextUInt64((ulong)idx + ((ulong)desired * 1009UL));
                if (tie < bestTie)
                {
                    bestTie = tie;
                    bestIdx = idx;
                }
            }
        }

        if (bestIdx >= 0)
        {
            terrain[bestIdx] = desired;
        }
    }

    private static bool HasValidStartingSettlerSpot(HexMapDimensions dimensions, bool[] isLand, TerrainKind[] terrain)
    {
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (!isLand[index] || terrain[index] != TerrainKind.Grassland)
                {
                    continue;
                }

                if (CountPassableLandNeighbors(dimensions, HexCoord.FromOffset(col, row), isLand, terrain) >= 2)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int CountPassableLandNeighbors(HexMapDimensions dimensions, HexCoord coord, bool[] isLand, TerrainKind[] terrain)
    {
        var seen = new HashSet<HexCoord>();
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                seen.Add(neighbor))
            {
                int nIdx = dimensions.ResolveAxialIndex(neighbor, out _);
                if (isLand[nIdx] && terrain[nIdx].IsPassableByLandUnit())
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static HexCoord PickStartingSettlerCoord(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        WorldSeed seed)
    {
        HexCoord bestCoord = default;
        int bestScore = int.MinValue;
        ulong bestTieBreaker = ulong.MaxValue;

        int maxRowSpan = Math.Max(1, dimensions.Height - 1);
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (terrain[index] != TerrainKind.Grassland)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                int passableNeighbors = CountPassableNeighbors(dimensions, coord, terrain);
                if (passableNeighbors < 2)
                {
                    continue;
                }

                int varietyBonus = CountDistinctNeighborTerrains(dimensions, coord, terrain);
                int equatorialBonus = ((maxRowSpan - Math.Abs((2 * row) - maxRowSpan)) * 6) / maxRowSpan;
                int score = (passableNeighbors * 10) + (varietyBonus * 3) + equatorialBonus;
                ulong tieBreaker = seed.NextUInt64((ulong)index + 1000UL);

                if (score > bestScore || (score == bestScore && tieBreaker < bestTieBreaker))
                {
                    bestScore = score;
                    bestTieBreaker = tieBreaker;
                    bestCoord = coord;
                }
            }
        }

        return bestCoord;
    }

    internal static HexCoord? PopulateSampleBorderLine(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        BorderGrid borderGrid,
        HexCoord startingSettlerCoord)
    {
        List<HexCoord>? bestChain = null;

        // First prefer anchors 2..5 tiles away from the Settler (wrapping East-West cleanly across the seam).
        var candidates = new List<(HexCoord Coord, int Dist)>();
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (coord == startingSettlerCoord || !IsPassable(dimensions, terrain, coord))
                {
                    continue;
                }

                int dist = GetCylindricalDistance(dimensions, startingSettlerCoord, coord);
                if (dist is >= 1 and <= 6)
                {
                    candidates.Add((coord, dist));
                }
            }
        }

        (int sCol, int sRow) = startingSettlerCoord.ToOffset();
        int halfWidth = dimensions.Width / 2;

        // Order candidates: prefer distance 2..3 (especially Eastward along the cylinder), with total canonical tie-break.
        candidates.Sort((a, b) =>
        {
            int scoreA = a.Dist == 2 ? 0 : Math.Abs(a.Dist - 2) + 1;
            int scoreB = b.Dist == 2 ? 0 : Math.Abs(b.Dist - 2) + 1;
            int cmp = scoreA.CompareTo(scoreB);
            if (cmp != 0)
            {
                return cmp;
            }

            (int colA, int rowA) = a.Coord.ToOffset();
            (int colB, int rowB) = b.Coord.ToOffset();
            int eastBiasA = GetEastwardBias(dimensions, sCol, colA, halfWidth);
            int eastBiasB = GetEastwardBias(dimensions, sCol, colB, halfWidth);
            cmp = eastBiasA.CompareTo(eastBiasB);
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = Math.Abs(rowA - sRow).CompareTo(Math.Abs(rowB - sRow));
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = rowA.CompareTo(rowB);
            return cmp != 0 ? cmp : colA.CompareTo(colB);
        });

        foreach ((HexCoord anchor, _) in candidates)
        {
            List<HexCoord> chain = BuildBorderChain(dimensions, terrain, startingSettlerCoord, anchor, maxTiles: 7);
            if (chain.Count >= 5)
            {
                bestChain = chain;
                break;
            }

            if (chain.Count >= 3 && (bestChain is null || chain.Count > bestChain.Count))
            {
                bestChain = chain;
            }
        }

        if (bestChain is null)
        {
            return null;
        }

        int crossingIdx = bestChain.Count / 2;
        for (int i = 0; i < bestChain.Count; i++)
        {
            if (i == crossingIdx)
            {
                borderGrid.SetTile(bestChain[i], TileBorderState.ForCrossing(BorderCrossingRegime.Customs));
                continue;
            }

            int distFromCrossing = Math.Abs(i - crossingIdx);
            BorderTileKind kind = distFromCrossing switch
            {
                1 => BorderTileKind.FortifiedLine,
                2 => BorderTileKind.Wall,
                _ => BorderTileKind.Fence,
            };
            borderGrid.SetTile(bestChain[i], TileBorderState.ForStructure(kind));
        }

        return bestChain[crossingIdx];
    }

    private static List<HexCoord> BuildBorderChain(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        HexCoord startingSettlerCoord,
        HexCoord anchor,
        int maxTiles)
    {
        var chain = new List<HexCoord>(maxTiles) { anchor };
        var visited = new HashSet<HexCoord> { startingSettlerCoord, anchor };

        ExtendDirection(dimensions, terrain, visited, chain, anchor, HexDirection.NorthWest, HexDirection.NorthEast, prepend: true, maxHalf: (maxTiles - 1) / 2);
        ExtendDirection(dimensions, terrain, visited, chain, anchor, HexDirection.SouthEast, HexDirection.SouthWest, prepend: false, maxHalf: maxTiles - chain.Count);

        return chain;
    }

    private static void ExtendDirection(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        HashSet<HexCoord> visited,
        List<HexCoord> chain,
        HexCoord start,
        HexDirection primary,
        HexDirection secondary,
        bool prepend,
        int maxHalf)
    {
        HexCoord current = start;
        for (int step = 0; step < maxHalf; step++)
        {
            HexDirection preferred = (step & 1) == 0 ? primary : secondary;
            HexDirection fallback = (step & 1) == 0 ? secondary : primary;

            if (!TryPickPassableNeighbor(dimensions, terrain, visited, current, preferred, fallback, out HexCoord next))
            {
                break;
            }

            visited.Add(next);
            if (prepend)
            {
                chain.Insert(0, next);
            }
            else
            {
                chain.Add(next);
            }

            current = next;
        }
    }

    private static bool TryPickPassableNeighbor(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        HashSet<HexCoord> visited,
        HexCoord origin,
        HexDirection preferred,
        HexDirection fallback,
        out HexCoord next)
    {
        foreach (HexDirection dir in new[] { preferred, fallback, HexDirection.East, HexDirection.West })
        {
            if (dimensions.TryResolveNeighbor(origin, dir, out HexCoord candidate) &&
                !visited.Contains(candidate) &&
                IsPassable(dimensions, terrain, candidate))
            {
                next = candidate;
                return true;
            }
        }

        next = default;
        return false;
    }

    private static int GetCylindricalDistance(HexMapDimensions dimensions, HexCoord a, HexCoord b)
    {
        int direct = a.DistanceTo(b);
        if (!dimensions.WrapsEastWest)
        {
            return direct;
        }

        (int bCol, int bRow) = b.ToOffset();
        int eastWrap = a.DistanceTo(HexCoord.FromOffset(bCol + dimensions.Width, bRow));
        int westWrap = a.DistanceTo(HexCoord.FromOffset(bCol - dimensions.Width, bRow));
        return Math.Min(direct, Math.Min(eastWrap, westWrap));
    }

    private static int GetEastwardBias(HexMapDimensions dimensions, int startCol, int targetCol, int halfWidth)
    {
        if (dimensions.WrapsEastWest)
        {
            int wrappedDelta = dimensions.WrapOffsetColumn(targetCol - startCol);
            return wrappedDelta <= halfWidth ? 0 : 1;
        }

        return targetCol >= startCol ? 0 : 1;
    }

    private static bool IsPassable(HexMapDimensions dimensions, TerrainKind[] terrain, HexCoord coord) =>
        terrain[dimensions.ResolveAxialIndex(coord, out _)].IsPassableByLandUnit();

    private static int CountPassableNeighbors(HexMapDimensions dimensions, HexCoord coord, TerrainKind[] terrain)
    {
        var seen = new HashSet<HexCoord>();
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                seen.Add(neighbor) &&
                terrain[dimensions.ResolveAxialIndex(neighbor, out _)].IsPassableByLandUnit())
            {
                count++;
            }
        }

        return count;
    }

    private static int CountDistinctNeighborTerrains(HexMapDimensions dimensions, HexCoord coord, TerrainKind[] terrain)
    {
        var kinds = new HashSet<TerrainKind>();
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
            {
                kinds.Add(terrain[dimensions.ResolveAxialIndex(neighbor, out _)]);
            }
        }

        return kinds.Count;
    }

    private static TileResourceDeposit?[] PopulateResourceDeposits(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        BorderGrid borderGrid,
        HexCoord startingSettlerCoord,
        WorldSeed depositSeed)
    {
        var deposits = new TileResourceDeposit?[dimensions.TotalTiles];
        ReadOnlySpan<TileBorderState> borderTiles = borderGrid.Tiles;
        var seaLifeCoords = new List<HexCoord>();

        for (int i = 0; i < terrain.Length; i++)
        {
            if (borderTiles[i].IsBorderTile)
            {
                continue;
            }

            int roll = (int)(((depositSeed.NextUInt64((ulong)i + 3000UL) >> 32) * 1000UL) >> 32);
            bool adjVolcano = terrain[i] == TerrainKind.Hills && HasAdjacentTerrain(dimensions, terrain, i, TerrainKind.Volcano);
            TileResourceDeposit? candidate = ResolveBiomeDeposit(terrain[i], roll, adjVolcano);
            if (candidate.HasValue && IsSpacedSeaLifeFlavor(candidate.Value.Flavor))
            {
                HexCoord coord = HexCoord.FromOffset(i % dimensions.Width, i / dimensions.Width);
                bool tooClose = false;
                foreach (HexCoord existing in seaLifeCoords)
                {
                    if (GetCylindricalDistance(dimensions, coord, existing) < 4)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                {
                    continue;
                }

                seaLifeCoords.Add(coord);
            }

            deposits[i] = candidate;
        }

        EnsureStartingAreaDeposit(dimensions, terrain, borderTiles, deposits, startingSettlerCoord);
        return deposits;
    }

    private static bool IsSpacedSeaLifeFlavor(ResourceDepositFlavor flavor) =>
        flavor is ResourceDepositFlavor.Whales or ResourceDepositFlavor.Sharks or ResourceDepositFlavor.TunaSchools;

    private static TileResourceDeposit? ResolveBiomeDeposit(TerrainKind terrain, int roll, bool adjacentToVolcano)
    {
        if (adjacentToVolcano && roll < 240)
        {
            return new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.GeothermalVent);
        }

        return terrain switch
        {
            TerrainKind.Grassland when roll < 45 => new TileResourceDeposit(ResourceKind.Food, roll < 16 ? 3 : 2, flavor: ResourceDepositFlavor.Wheat),
            TerrainKind.Grassland when roll < 88 => new TileResourceDeposit(ResourceKind.Food, roll < 60 ? 3 : 2, flavor: ResourceDepositFlavor.Cattle),
            TerrainKind.Plains when roll < 42 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Wheat),
            TerrainKind.Plains when roll < 70 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Cattle),
            TerrainKind.Plains when roll < 96 => new TileResourceDeposit(ResourceKind.Credits, roll < 80 ? 3 : 2, flavor: ResourceDepositFlavor.Grapes),
            TerrainKind.Forest when roll < 92 => new TileResourceDeposit(ResourceKind.Materials, roll < 30 ? 3 : 2, flavor: ResourceDepositFlavor.Hardwood),
            TerrainKind.Forest when roll < 115 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Jungle when roll < 45 => new TileResourceDeposit(ResourceKind.Food, roll < 18 ? 3 : 2, flavor: ResourceDepositFlavor.Bananas),
            TerrainKind.Jungle when roll < 75 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Jungle when roll < 100 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gems),
            TerrainKind.Jungle when roll < 120 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Hardwood),
            TerrainKind.Jungle when roll < 142 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.Marsh when roll < 38 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Marsh when roll < 64 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Marsh when roll < 125 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.Desert when roll < 42 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Desert when roll < 68 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Desert when roll < 125 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.DesertDunes when roll < 44 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.DesertDunes when roll < 70 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.DesertDunes when roll < 125 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.Oasis when roll < 420 => new TileResourceDeposit(ResourceKind.Food, 3, flavor: ResourceDepositFlavor.Dates),
            TerrainKind.Oasis when roll < 580 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Hills when roll < 52 => new TileResourceDeposit(ResourceKind.Materials, roll < 20 ? 3 : 2, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Hills when roll < 88 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Stone),
            TerrainKind.Hills when roll < 106 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Hills when roll < 120 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Hills when roll < 132 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Grapes),
            TerrainKind.Mountain when roll < 54 => new TileResourceDeposit(ResourceKind.Materials, 3, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Mountain when roll < 76 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Mountain when roll < 96 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gems),
            TerrainKind.Mountain when roll < 112 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Tundra when roll < 40 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Tundra when roll < 70 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Tundra when roll < 95 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Snow when roll < 48 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Snow when roll < 82 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Coast when roll < 38 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Fish),
            TerrainKind.Coast when roll < 56 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.Coast when roll < 68 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
            TerrainKind.Coast when roll < 92 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.CoralReef when roll < 460 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Pearls),
            TerrainKind.CoralReef when roll < 510 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.CoralReef when roll < 550 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
            TerrainKind.Ocean when roll < 30 => new TileResourceDeposit(
                ResourceKind.Food,
                2,
                flavor: ResourceDepositFlavor.Whales,
                secondaryKind: ResourceKind.Credits,
                secondaryYieldPerTurn: 1),
            TerrainKind.Ocean when roll < 56 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.Ocean when roll < 78 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
            _ => null,
        };
    }

    private static bool HasAdjacentTerrain(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        int index,
        TerrainKind target)
    {
        HexCoord center = HexCoord.FromOffset(index % dimensions.Width, index / dimensions.Width);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                terrain[dimensions.ResolveAxialIndex(neighbor, out _)] == target)
            {
                return true;
            }
        }

        return false;
    }

    private static void EnsureStartingAreaDeposit(
        HexMapDimensions dimensions,
        TerrainKind[] terrain,
        ReadOnlySpan<TileBorderState> borderTiles,
        TileResourceDeposit?[] deposits,
        HexCoord startingSettlerCoord)
    {
        int startIndex = dimensions.ResolveAxialIndex(startingSettlerCoord, out _);
        if (deposits[startIndex].HasValue)
        {
            return;
        }

        int fallbackGrasslandIndex = startIndex;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!dimensions.TryResolveNeighbor(startingSettlerCoord, dir, out HexCoord neighbor))
            {
                continue;
            }

            int neighborIndex = dimensions.ResolveAxialIndex(neighbor, out _);
            if (deposits[neighborIndex].HasValue)
            {
                return;
            }

            if (fallbackGrasslandIndex == startIndex &&
                !borderTiles[neighborIndex].IsBorderTile &&
                terrain[neighborIndex] == TerrainKind.Grassland)
            {
                fallbackGrasslandIndex = neighborIndex;
            }
        }

        deposits[fallbackGrasslandIndex] = new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Wheat);
    }
}
