using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private static void ClassifyLandTiles(
        HexMapDimensions dimensions,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        BiomeProfile profile,
        long[] elevation,
        long[] ridge,
        long[] moisture,
        long[] warmth,
        bool[] isLand,
        WorldSeed climateSeed,
        TerrainKind[] terrain,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV2)
    {
        bool isMoonSurface = bodyKind == PlanetBodyKind.Moon;
        bool useLargeWorldBiomes = generationVersion >= WorldGenerationVersion.CurrentV2 && dimensions.TotalTiles > 1200;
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

            if (isMoonSurface)
            {
                if (r >= PctQ30(82) && elev >= PctQ30(50))
                {
                    terrain[i] = TerrainKind.Mountain;
                }
                else if (elev >= PctQ30(58) || r >= PctQ30(72))
                {
                    terrain[i] = TerrainKind.Hills;
                }
                else if (m < PctQ30(36))
                {
                    terrain[i] = TerrainKind.DesertDunes;
                }
                else
                {
                    terrain[i] = TerrainKind.Desert;
                }

                continue;
            }

            bool isPolarSnowBand = kind switch
            {
                PlanetKind.IceWorld => absLat >= PctQ30(38) || w <= PctQ30(28),
                PlanetKind.Mars => (dimensions.Height >= 4 && (row == 0 || row == dimensions.Height - 1)) || absLat >= PctQ30(84),
                _ => useLargeWorldBiomes
                    ? absLat >= PctQ30(82) || (absLat >= PctQ30(76) && w <= PctQ30(22))
                    : absLat >= polarLatFloor,
            };
            bool isTundraBand = !isPolarSnowBand && kind != PlanetKind.Mars && (kind == PlanetKind.IceWorld
                ? absLat >= PctQ30(18)
                : useLargeWorldBiomes
                    ? absLat >= PctQ30(68) || (absLat >= PctQ30(62) && w <= PctQ30(34))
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

            if (kind == PlanetKind.Mars)
            {
                if (elev >= profile.HillThresholdQ30)
                {
                    terrain[i] = TerrainKind.Hills;
                }
                else if (r >= PctQ30(56) || m < PctQ30(28))
                {
                    terrain[i] = TerrainKind.DesertDunes;
                }
                else
                {
                    terrain[i] = TerrainKind.Desert;
                }

                continue;
            }

            bool isEquatorialBelt = kind == PlanetKind.AridMars
                ? absLat <= PctQ30(68)
                : absLat <= (useLargeWorldBiomes ? PctQ30(40) : equatorialLatCeiling);

            if (!isEquatorialBelt)
            {
                // Temperate mid-latitudes: cohesive Grassland, Plains, Forest groves, occasional Hills, rare Marsh.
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

            if (!useLargeWorldBiomes)
            {
                // Standard <= 40x28 warm subtropical & equatorial belt (preserves golden hashes & tests).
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

                continue;
            }

            // Large worlds (> 1200 tiles, e.g. 72x46): lush equatorial Jungle belt & subtropical arid/savanna belt.
            bool isDeepTropics = absLat <= PctQ30(22) && kind != PlanetKind.AridMars;
            if (elev >= profile.HillThresholdQ30)
            {
                terrain[i] = m < PctQ30(30) ? TerrainKind.DesertDunes : TerrainKind.Hills;
            }
            else if (isDeepTropics && m >= PctQ30(54) && elev <= profile.ForestElevationCeilingQ30)
            {
                terrain[i] = m >= PctQ30(80) && elev <= PctQ30(50)
                    ? TerrainKind.Marsh
                    : TerrainKind.Jungle;
            }
            else if (!isDeepTropics && m >= PctQ30(68) && elev <= profile.ForestElevationCeilingQ30 && kind != PlanetKind.AridMars)
            {
                terrain[i] = m >= PctQ30(80) && elev <= PctQ30(50)
                    ? TerrainKind.Marsh
                    : TerrainKind.Jungle;
            }
            else if (m >= PctQ30(54) && elev <= profile.ForestElevationCeilingQ30 && kind != PlanetKind.AridMars)
            {
                terrain[i] = TerrainKind.Forest;
            }
            else if (m >= PctQ30(33) && kind != PlanetKind.AridMars)
            {
                terrain[i] = m < (isDeepTropics ? PctQ30(43) : PctQ30(50)) ? TerrainKind.Plains : TerrainKind.Grassland;
            }
            else if (roll < 12)
            {
                terrain[i] = TerrainKind.Oasis;
            }
            else if (r >= PctQ30(60) || m < PctQ30(24))
            {
                terrain[i] = TerrainKind.DesertDunes;
            }
            else
            {
                terrain[i] = TerrainKind.Desert;
            }
        }

        // Enforce 70/30 visual-calm Mountain budget (~5-7% of land on EarthLike) by demoting excess peaks to Hills.
        if (!isMoonSurface && kind == PlanetKind.EarthLike && landCount > 0)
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
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed seed)
    {
        TerrainKind startTerrain = kind == PlanetKind.Mars || bodyKind == PlanetBodyKind.Moon
            ? TerrainKind.Desert
            : TerrainKind.Grassland;
        if (HasValidStartingSettlerSpot(dimensions, isLand, terrain, startTerrain))
        {
            return;
        }

        int anchorRow = dimensions.Height / 2;
        int anchorCol = seed.NextInt(23UL, dimensions.Width);
        int bestIndex = (anchorRow * dimensions.Width) + anchorCol;

        isLand[bestIndex] = true;
        terrain[bestIndex] = startTerrain;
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
            terrain[nIdx] = startTerrain;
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
        PlanetBodyKind? bodyKind,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed climateSeed,
        WorldGenerationVersion generationVersion = WorldGenerationVersion.CurrentV2)
    {
        if (bodyKind == PlanetBodyKind.Moon || kind != PlanetKind.EarthLike || dimensions.TotalTiles < 250)
        {
            return;
        }

        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Volcano, [TerrainKind.Mountain, TerrainKind.Hills], minAbsLatPct: 0, maxAbsLatPct: 75, avoidPolarRows: true);
        if (generationVersion >= WorldGenerationVersion.CurrentV2 && dimensions.TotalTiles > 1200)
        {
            EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Desert, [TerrainKind.DesertDunes, TerrainKind.Plains, TerrainKind.Grassland], minAbsLatPct: 12, maxAbsLatPct: 40, avoidPolarRows: true);
        }
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Oasis, [TerrainKind.Desert, TerrainKind.DesertDunes, TerrainKind.Plains], minAbsLatPct: 0, maxAbsLatPct: 35, avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.CoralReef, [TerrainKind.Coast], minAbsLatPct: 0, maxAbsLatPct: 55, avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Glacier, [TerrainKind.Snow], minAbsLatPct: 86, maxAbsLatPct: 100, avoidPolarRows: false);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Tundra, [TerrainKind.Hills, TerrainKind.Mountain], minAbsLatPct: 76, maxAbsLatPct: 85, avoidPolarRows: false);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Marsh, [TerrainKind.Jungle, TerrainKind.Forest, TerrainKind.Plains], minAbsLatPct: 0, maxAbsLatPct: 75, avoidPolarRows: true);
    }

    private static void EnsureMarsLandmarks(
        HexMapDimensions dimensions,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        bool[] isLand,
        TerrainKind[] terrain,
        WorldSeed climateSeed)
    {
        if (bodyKind == PlanetBodyKind.Moon || kind != PlanetKind.Mars || dimensions.TotalTiles < 100)
        {
            return;
        }

        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Volcano, [TerrainKind.Mountain, TerrainKind.Hills], minAbsLatPct: 0, maxAbsLatPct: 75, avoidPolarRows: true);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.Glacier, [TerrainKind.Snow], minAbsLatPct: 84, maxAbsLatPct: 100, avoidPolarRows: false);
        EnsureTerrainPresent(dimensions, isLand, terrain, climateSeed, TerrainKind.DesertDunes, [TerrainKind.Desert], minAbsLatPct: 0, maxAbsLatPct: 75, avoidPolarRows: true);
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

    private static bool HasValidStartingSettlerSpot(HexMapDimensions dimensions, bool[] isLand, TerrainKind[] terrain, TerrainKind startTerrain)
    {
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (!isLand[index] || terrain[index] != startTerrain)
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
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        TerrainKind[] terrain,
        WorldSeed seed)
    {
        TerrainKind startTerrain = kind == PlanetKind.Mars || bodyKind == PlanetBodyKind.Moon
            ? TerrainKind.Desert
            : TerrainKind.Grassland;
        HexCoord bestCoord = default;
        int bestScore = int.MinValue;
        ulong bestTieBreaker = ulong.MaxValue;

        int maxRowSpan = Math.Max(1, dimensions.Height - 1);
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (terrain[index] != startTerrain)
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
}
