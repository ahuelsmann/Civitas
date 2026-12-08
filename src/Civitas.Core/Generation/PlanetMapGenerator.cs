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

        long cylinderRadiusQ30 = Math.Max((16L * One) / 10L, (dimensions.Width * One) / 8L);
        long verticalScaleQ30 = Math.Max((16L * One) / 10L, (dimensions.Height * One) / 5L);
        long ridgeRadiusQ30 = (cylinderRadiusQ30 * 145L) / 100L;
        long ridgeVerticalQ30 = (verticalScaleQ30 * 145L) / 100L;
        long moistRadiusQ30 = (cylinderRadiusQ30 * 130L) / 100L;
        long moistVerticalQ30 = (verticalScaleQ30 * 130L) / 100L;
        long climateRadiusQ30 = (cylinderRadiusQ30 * 115L) / 100L;
        long climateVerticalQ30 = (verticalScaleQ30 * 115L) / 100L;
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
                    octaves: 4);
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
                long tempJitter = ((tempNoise - (One / 2L)) * 36L) / 100L;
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
                SeaLevelQ30: PctQ30(43),
                PolarFalloffQ30: PctQ30(22),
                MountainRidgeThresholdQ30: PctQ30(72),
                MountainElevationThresholdQ30: PctQ30(50),
                HillThresholdQ30: PctQ30(56),
                ForestMoistureThresholdQ30: PctQ30(50),
                ForestElevationCeilingQ30: PctQ30(62),
                TemperatureBiasQ30: 0L,
                CoralReefPercent: 22,
                VolcanoThresholdPercent: 86),
            PlanetKind.AridMars => new BiomeProfile(
                SeaLevelQ30: PctQ30(30),
                PolarFalloffQ30: PctQ30(14),
                MountainRidgeThresholdQ30: PctQ30(68),
                MountainElevationThresholdQ30: PctQ30(43),
                HillThresholdQ30: PctQ30(46),
                ForestMoistureThresholdQ30: PctQ30(66),
                ForestElevationCeilingQ30: PctQ30(56),
                TemperatureBiasQ30: PctQ30(26),
                CoralReefPercent: 18,
                VolcanoThresholdPercent: 84),
            PlanetKind.IceWorld => new BiomeProfile(
                SeaLevelQ30: PctQ30(49),
                PolarFalloffQ30: PctQ30(26),
                MountainRidgeThresholdQ30: PctQ30(69),
                MountainElevationThresholdQ30: PctQ30(51),
                HillThresholdQ30: PctQ30(54),
                ForestMoistureThresholdQ30: PctQ30(54),
                ForestElevationCeilingQ30: PctQ30(60),
                TemperatureBiasQ30: -PctQ30(42),
                CoralReefPercent: 0,
                VolcanoThresholdPercent: 92),
            PlanetKind.VolcanicToxic => new BiomeProfile(
                SeaLevelQ30: PctQ30(38),
                PolarFalloffQ30: PctQ30(16),
                MountainRidgeThresholdQ30: PctQ30(61),
                MountainElevationThresholdQ30: PctQ30(44),
                HillThresholdQ30: PctQ30(47),
                ForestMoistureThresholdQ30: PctQ30(67),
                ForestElevationCeilingQ30: PctQ30(55),
                TemperatureBiasQ30: PctQ30(22),
                CoralReefPercent: 8,
                VolcanoThresholdPercent: 70),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "PlanetKind must be a defined enum value."),
        };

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
        long polarTempCeiling = PctQ30(25);
        long subPolarTempCeiling = PctQ30(42);
        long temperateTempCeiling = PctQ30(66);
        long volcanoRidgeThreshold = PctQ30(profile.VolcanoThresholdPercent);

        for (int i = 0; i < dimensions.TotalTiles; i++)
        {
            if (!isLand[i])
            {
                continue;
            }

            long elev = elevation[i];
            long r = ridge[i];
            long m = moisture[i];
            long w = warmth[i];
            int roll = (int)(((climateSeed.NextUInt64((ulong)i + 5000UL) >> 32) * 100UL) >> 32);

            if (r >= profile.MountainRidgeThresholdQ30 && elev >= profile.MountainElevationThresholdQ30)
            {
                if (w <= polarTempCeiling)
                {
                    terrain[i] = TerrainKind.Glacier;
                }
                else if (r >= volcanoRidgeThreshold && (kind == PlanetKind.VolcanicToxic ? roll < 36 : roll < 14))
                {
                    terrain[i] = TerrainKind.Volcano;
                }
                else
                {
                    terrain[i] = TerrainKind.Mountain;
                }

                continue;
            }

            if (w <= polarTempCeiling)
            {
                terrain[i] = elev >= profile.HillThresholdQ30 ? TerrainKind.Glacier : TerrainKind.Snow;
                continue;
            }

            if (w <= subPolarTempCeiling)
            {
                if (elev >= profile.HillThresholdQ30)
                {
                    terrain[i] = TerrainKind.Hills;
                }
                else if (m >= profile.ForestMoistureThresholdQ30 && elev <= profile.ForestElevationCeilingQ30)
                {
                    terrain[i] = TerrainKind.Forest;
                }
                else if (m < PctQ30(36) || roll < 22)
                {
                    terrain[i] = TerrainKind.Snow;
                }
                else
                {
                    terrain[i] = TerrainKind.Tundra;
                }

                continue;
            }

            if (w <= temperateTempCeiling)
            {
                if (elev >= profile.HillThresholdQ30)
                {
                    terrain[i] = TerrainKind.Hills;
                }
                else if (m >= PctQ30(68) && elev <= PctQ30(53))
                {
                    terrain[i] = TerrainKind.Marsh;
                }
                else if (m >= profile.ForestMoistureThresholdQ30 && elev <= profile.ForestElevationCeilingQ30)
                {
                    terrain[i] = TerrainKind.Forest;
                }
                else if (kind == PlanetKind.AridMars && m < PctQ30(46))
                {
                    terrain[i] = roll < 28 ? TerrainKind.DesertDunes : TerrainKind.Desert;
                }
                else
                {
                    terrain[i] = m < PctQ30(40) || roll < 42 ? TerrainKind.Plains : TerrainKind.Grassland;
                }

                continue;
            }

            // Warm subtropical & equatorial belt.
            if (elev >= profile.HillThresholdQ30)
            {
                terrain[i] = m < PctQ30(38) ? TerrainKind.DesertDunes : TerrainKind.Hills;
            }
            else if (m >= PctQ30(53) && elev <= profile.ForestElevationCeilingQ30 && kind != PlanetKind.AridMars)
            {
                terrain[i] = m >= PctQ30(74) && elev <= PctQ30(50)
                    ? TerrainKind.Marsh
                    : TerrainKind.Jungle;
            }
            else if (m >= PctQ30(40) && kind != PlanetKind.AridMars)
            {
                terrain[i] = (roll & 1) == 0 ? TerrainKind.Plains : TerrainKind.Grassland;
            }
            else if (roll < 11)
            {
                terrain[i] = TerrainKind.Oasis;
            }
            else if (r >= PctQ30(55) || m < PctQ30(28) || roll < 45)
            {
                terrain[i] = TerrainKind.DesertDunes;
            }
            else
            {
                terrain[i] = TerrainKind.Desert;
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

        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Volcano, [TerrainKind.Mountain, TerrainKind.Hills], avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Oasis, [TerrainKind.Desert, TerrainKind.DesertDunes, TerrainKind.Plains], avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.CoralReef, [TerrainKind.Coast], avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Glacier, [TerrainKind.Snow, TerrainKind.Mountain], avoidPolarRows: false);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Tundra, [TerrainKind.Snow, TerrainKind.Hills], avoidPolarRows: false);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Marsh, [TerrainKind.Jungle, TerrainKind.Forest, TerrainKind.Plains], avoidPolarRows: true);
    }

    private static void EnsureTerrainPresent(
        HexMapDimensions dimensions,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed climateSeed,
        TerrainKind desired,
        ReadOnlySpan<TerrainKind> donors,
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

        for (int row = 0; row < dimensions.Height; row++)
        {
            if (avoidPolarRows && dimensions.Height >= 4 && (row == 0 || row == dimensions.Height - 1))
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

        for (int i = 0; i < terrain.Length; i++)
        {
            if (borderTiles[i].IsBorderTile)
            {
                continue;
            }

            int roll = (int)(((depositSeed.NextUInt64((ulong)i + 3000UL) >> 32) * 1000UL) >> 32);
            bool adjVolcano = terrain[i] == TerrainKind.Hills && HasAdjacentTerrain(dimensions, terrain, i, TerrainKind.Volcano);
            deposits[i] = ResolveBiomeDeposit(terrain[i], roll, adjVolcano);
        }

        EnsureStartingAreaDeposit(dimensions, terrain, borderTiles, deposits, startingSettlerCoord);
        return deposits;
    }

    private static TileResourceDeposit? ResolveBiomeDeposit(TerrainKind terrain, int roll, bool adjacentToVolcano)
    {
        if (adjacentToVolcano && roll < 340)
        {
            return new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.GeothermalVent);
        }

        return terrain switch
        {
            TerrainKind.Grassland when roll < 130 => new TileResourceDeposit(ResourceKind.Food, roll < 45 ? 3 : 2, flavor: ResourceDepositFlavor.Wheat),
            TerrainKind.Grassland when roll < 250 => new TileResourceDeposit(ResourceKind.Food, roll < 175 ? 3 : 2, flavor: ResourceDepositFlavor.Cattle),
            TerrainKind.Plains when roll < 120 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Wheat),
            TerrainKind.Plains when roll < 200 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Cattle),
            TerrainKind.Plains when roll < 280 => new TileResourceDeposit(ResourceKind.Credits, roll < 230 ? 3 : 2, flavor: ResourceDepositFlavor.Grapes),
            TerrainKind.Forest when roll < 210 => new TileResourceDeposit(ResourceKind.Materials, roll < 65 ? 3 : 2, flavor: ResourceDepositFlavor.Hardwood),
            TerrainKind.Forest when roll < 290 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Jungle when roll < 150 => new TileResourceDeposit(ResourceKind.Food, roll < 55 ? 3 : 2, flavor: ResourceDepositFlavor.Bananas),
            TerrainKind.Jungle when roll < 235 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Jungle when roll < 295 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gems),
            TerrainKind.Jungle when roll < 345 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Hardwood),
            TerrainKind.Marsh when roll < 130 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Marsh when roll < 210 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Marsh when roll < 265 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.Desert when roll < 150 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Desert when roll < 235 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Desert when roll < 285 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.DesertDunes when roll < 160 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.DesertDunes when roll < 235 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.DesertDunes when roll < 285 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.AncientRuins),
            TerrainKind.Oasis when roll < 650 => new TileResourceDeposit(ResourceKind.Food, 3, flavor: ResourceDepositFlavor.Dates),
            TerrainKind.Oasis when roll < 850 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Spices),
            TerrainKind.Hills when roll < 130 => new TileResourceDeposit(ResourceKind.Materials, roll < 50 ? 3 : 2, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Hills when roll < 210 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Stone),
            TerrainKind.Hills when roll < 285 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Coal),
            TerrainKind.Hills when roll < 345 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Hills when roll < 395 => new TileResourceDeposit(ResourceKind.Credits, 2, flavor: ResourceDepositFlavor.Grapes),
            TerrainKind.Mountain when roll < 120 => new TileResourceDeposit(ResourceKind.Materials, 3, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Mountain when roll < 200 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gold),
            TerrainKind.Mountain when roll < 270 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Gems),
            TerrainKind.Mountain when roll < 330 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Tundra when roll < 120 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Tundra when roll < 210 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Tundra when roll < 280 => new TileResourceDeposit(ResourceKind.Materials, 2, flavor: ResourceDepositFlavor.Iron),
            TerrainKind.Snow when roll < 120 => new TileResourceDeposit(ResourceKind.Energy, 3, flavor: ResourceDepositFlavor.Uranium),
            TerrainKind.Snow when roll < 200 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.Coast when roll < 110 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.Fish),
            TerrainKind.Coast when roll < 185 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.Coast when roll < 245 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
            TerrainKind.Coast when roll < 305 => new TileResourceDeposit(ResourceKind.Energy, 2, flavor: ResourceDepositFlavor.Oil),
            TerrainKind.CoralReef when roll < 220 => new TileResourceDeposit(ResourceKind.Credits, 3, flavor: ResourceDepositFlavor.Pearls),
            TerrainKind.CoralReef when roll < 340 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.CoralReef when roll < 420 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
            TerrainKind.Ocean when roll < 70 => new TileResourceDeposit(
                ResourceKind.Food,
                2,
                flavor: ResourceDepositFlavor.Whales,
                secondaryKind: ResourceKind.Credits,
                secondaryYieldPerTurn: 1),
            TerrainKind.Ocean when roll < 130 => new TileResourceDeposit(ResourceKind.Food, 2, flavor: ResourceDepositFlavor.TunaSchools),
            TerrainKind.Ocean when roll < 180 => new TileResourceDeposit(ResourceKind.Food, 1, flavor: ResourceDepositFlavor.Sharks),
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
