using Civitas.Core.Simulation;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    /// <summary>
    /// Classifies a non-polar, non-tundra, non-mountain land tile on non-Mars worlds into temperate or
    /// equatorial biomes. Split out of <see cref="ClassifyLandTiles"/> to keep each method's dataflow small.
    /// </summary>
    private static TerrainKind ClassifyTemperateOrEquatorialTile(
        PlanetKind kind,
        BiomeProfile profile,
        long elev,
        long ridge,
        long moisture,
        long absLat,
        int roll,
        bool useLargeWorldBiomes)
    {
        bool isEquatorialBelt = kind == PlanetKind.AridMars
            ? absLat <= PctQ30(68)
            : absLat <= (useLargeWorldBiomes ? PctQ30(40) : PctQ30(35));
        if (!isEquatorialBelt)
        {
            return ClassifyTemperateTile(kind, profile, elev, moisture);
        }

        return useLargeWorldBiomes
            ? ClassifyLargeWorldEquatorialTile(kind, profile, elev, ridge, moisture, absLat, roll)
            : ClassifyStandardEquatorialTile(kind, profile, elev, ridge, moisture, roll);
    }

    // Temperate mid-latitudes: cohesive Grassland, Plains, Forest groves, occasional Hills, rare Marsh.
    private static TerrainKind ClassifyTemperateTile(PlanetKind kind, BiomeProfile profile, long elev, long moisture)
    {
        if (elev >= profile.HillThresholdQ30)
        {
            return TerrainKind.Hills;
        }

        if (moisture >= PctQ30(74) && elev <= PctQ30(51))
        {
            return TerrainKind.Marsh;
        }

        bool isArid = kind == PlanetKind.AridMars;
        if (!isArid && moisture >= profile.ForestMoistureThresholdQ30 && elev <= profile.ForestElevationCeilingQ30)
        {
            return TerrainKind.Forest;
        }

        if (isArid && moisture < PctQ30(48))
        {
            return moisture < PctQ30(32) ? TerrainKind.DesertDunes : TerrainKind.Desert;
        }

        return moisture < PctQ30(44) ? TerrainKind.Plains : TerrainKind.Grassland;
    }

    // Standard <= 40x28 warm subtropical & equatorial belt (preserves golden hashes & tests).
    private static TerrainKind ClassifyStandardEquatorialTile(
        PlanetKind kind,
        BiomeProfile profile,
        long elev,
        long ridge,
        long moisture,
        int roll)
    {
        if (elev >= profile.HillThresholdQ30)
        {
            return moisture < PctQ30(28) ? TerrainKind.DesertDunes : TerrainKind.Hills;
        }

        bool isArid = kind == PlanetKind.AridMars;
        if (!isArid && moisture >= PctQ30(68) && elev <= profile.ForestElevationCeilingQ30)
        {
            return moisture >= PctQ30(79) && elev <= PctQ30(50) ? TerrainKind.Marsh : TerrainKind.Jungle;
        }

        if (!isArid && moisture >= PctQ30(57) && elev <= profile.ForestElevationCeilingQ30)
        {
            return TerrainKind.Forest;
        }

        if (!isArid && moisture >= PctQ30(29))
        {
            return moisture < PctQ30(43) ? TerrainKind.Plains : TerrainKind.Grassland;
        }

        return ClassifyAridTile(ridge, moisture, roll, PctQ30(58), PctQ30(25));
    }

    // Large worlds (> 1200 tiles): lush equatorial Jungle belt & subtropical arid/savanna belt.
    private static TerrainKind ClassifyLargeWorldEquatorialTile(
        PlanetKind kind,
        BiomeProfile profile,
        long elev,
        long ridge,
        long moisture,
        long absLat,
        int roll)
    {
        if (elev >= profile.HillThresholdQ30)
        {
            return moisture < PctQ30(30) ? TerrainKind.DesertDunes : TerrainKind.Hills;
        }

        bool isArid = kind == PlanetKind.AridMars;
        bool isDeepTropics = absLat <= PctQ30(22) && !isArid;
        bool belowForestCeiling = elev <= profile.ForestElevationCeilingQ30;
        bool isJungle = isDeepTropics
            ? moisture >= PctQ30(54) && belowForestCeiling
            : !isArid && moisture >= PctQ30(68) && belowForestCeiling;
        if (isJungle)
        {
            return moisture >= PctQ30(80) && elev <= PctQ30(50) ? TerrainKind.Marsh : TerrainKind.Jungle;
        }

        if (!isArid && moisture >= PctQ30(54) && belowForestCeiling)
        {
            return TerrainKind.Forest;
        }

        if (!isArid && moisture >= PctQ30(33))
        {
            return moisture < (isDeepTropics ? PctQ30(43) : PctQ30(50)) ? TerrainKind.Plains : TerrainKind.Grassland;
        }

        return ClassifyAridTile(ridge, moisture, roll, PctQ30(60), PctQ30(24));
    }

    private static TerrainKind ClassifyAridTile(long ridge, long moisture, int roll, long duneRidgeQ30, long duneMoistureQ30)
    {
        if (roll < 12)
        {
            return TerrainKind.Oasis;
        }

        return ridge >= duneRidgeQ30 || moisture < duneMoistureQ30 ? TerrainKind.DesertDunes : TerrainKind.Desert;
    }

    private static TerrainKind ClassifyMoonTileTerrain(long elev, long ridge, long moisture, WorldGenerationVersion generationVersion)
    {
        if (generationVersion >= WorldGenerationVersion.CurrentV4)
        {
            // V4 Luna: no spiky mountains; undulating regolith highlands, dark basalt maria and plains.
            if (elev >= PctQ30(63))
            {
                return TerrainKind.Hills;
            }

            return elev < PctQ30(49) ? TerrainKind.DesertDunes : TerrainKind.Desert;
        }

        if (ridge >= PctQ30(82) && elev >= PctQ30(50))
        {
            return TerrainKind.Mountain;
        }

        if (elev >= PctQ30(58) || ridge >= PctQ30(72))
        {
            return TerrainKind.Hills;
        }

        return moisture < PctQ30(36) ? TerrainKind.DesertDunes : TerrainKind.Desert;
    }

    private static TerrainKind ClassifyMarsTileTerrain(
        long elev,
        long ridge,
        long moisture,
        BiomeProfile profile,
        WorldGenerationVersion generationVersion)
    {
        long marsHillThreshold = generationVersion >= WorldGenerationVersion.CurrentV4
            ? PctQ30(65)
            : profile.HillThresholdQ30;
        if (elev >= marsHillThreshold)
        {
            return TerrainKind.Hills;
        }

        return ridge >= PctQ30(56) || moisture < PctQ30(28) ? TerrainKind.DesertDunes : TerrainKind.Desert;
    }

    /// <summary>
    /// Enforces the 70/30 visual-calm Mountain budget (~7% of land on EarthLike; ~8% on V4 Mars) by demoting excess peaks to Hills.
    /// </summary>
    private static void ApplyMountainBudget(
        PlanetKind kind,
        bool isMoonSurface,
        int landCount,
        List<(int Index, long Score)> mountainCandidates,
        TerrainKind[] terrain,
        WorldGenerationVersion generationVersion)
    {
        bool isV4 = generationVersion >= WorldGenerationVersion.CurrentV4;
        bool enforceMountainCap = !isMoonSurface && landCount > 0 &&
            (kind == PlanetKind.EarthLike || (kind == PlanetKind.Mars && isV4));
        if (!enforceMountainCap)
        {
            return;
        }

        int capPercent = kind == PlanetKind.Mars ? 8 : 7;
        int maxMountains = Math.Max(2, (landCount * capPercent) / 100);
        if (mountainCandidates.Count <= maxMountains)
        {
            return;
        }

        if (isV4)
        {
            mountainCandidates.Sort(static (a, b) =>
            {
                int cmp = b.Score.CompareTo(a.Score);
                return cmp != 0 ? cmp : a.Index.CompareTo(b.Index);
            });
        }
        else
        {
            // Preserve the exact pre-V4 ordering so V1-V3 saves regenerate identical terrain.
            mountainCandidates.Sort(static (a, b) => b.Score.CompareTo(a.Score));
        }

        for (int k = maxMountains; k < mountainCandidates.Count; k++)
        {
            terrain[mountainCandidates[k].Index] = TerrainKind.Hills;
        }

        mountainCandidates.RemoveRange(maxMountains, mountainCandidates.Count - maxMountains);
    }
}
