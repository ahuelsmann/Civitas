using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Deterministic Martian landmark coordinates in Q30 cylindrical units shared between Core generation
/// and Client continuous terrain rendering.
/// </summary>
public readonly record struct MarsLandmarkLayoutQ30(
    long RiftCenterAngleQ30,
    long RiftLatNormQ30,
    long OlympusAngleQ30,
    long OlympusLatNormQ30)
{
    /// <summary>Q30 fixed-point unit scale (<c>2^30</c>).</summary>
    public const long UnitScaleQ30 = DeterministicNoise.One;

    /// <summary>Q30 fixed-point <c>2π</c> angular period.</summary>
    public const long AngularPeriodQ30 = DeterministicNoise.TwoPiQ30;
}

public static partial class PlanetMapGenerator
{
    /// <summary>
    /// Computes deterministic Valles Marineris and Olympus Mons landmark coordinates for <paramref name="planetSeed"/>.
    /// </summary>
    [CLSCompliant(false)]
    public static MarsLandmarkLayoutQ30 ComputeMarsLandmarkLayout(WorldSeed planetSeed)
    {
        WorldSeed elevationSeed = planetSeed.Derive(0xA1B2_C3D4_E5F6_0101UL);
        long riftCenterAngleQ30 = (elevationSeed.NextInt(701UL, 360) * DeterministicNoise.TwoPiQ30) / 360L;
        long riftLatNormQ30 = PctQ30(10); // ~9 deg S (row 0 = North, row H-1 = South)
        long olympusAngleQ30 = WrapAngle0ToTwoPiQ30(riftCenterAngleQ30 - ((115L * DeterministicNoise.TwoPiQ30) / 360L));
        long olympusLatNormQ30 = -PctQ30(20); // ~18 deg N
        return new MarsLandmarkLayoutQ30(riftCenterAngleQ30, riftLatNormQ30, olympusAngleQ30, olympusLatNormQ30);
    }

    private static long ShapeMarsV4ElevationQ30(
        MarsLandmarkLayoutQ30 landmarks,
        long angleQ30,
        long latNormQ30,
        long combinedElevQ30,
        long polarPenaltyQ30,
        ref long ridgedQ30)
    {
        long adjustedElev = combinedElevQ30 - (polarPenaltyQ30 / 2L);
        ridgedQ30 = (ridgedQ30 * 74L) / 100L;

        long dAngleRift = WrapSignedAngleQ30(angleQ30 - landmarks.RiftCenterAngleQ30);
        long riftHalfSpanQ30 = (55L * DeterministicNoise.TwoPiQ30) / 360L;

        // Valles Marineris equatorial rift canyon + terraced escarpment walls.
        long absAngleRift = Math.Abs(dAngleRift);
        if (absAngleRift < riftHalfSpanQ30)
        {
            long lonTaperQ30 = One - ((absAngleRift * One) / riftHalfSpanQ30);
            long canyonCenterLatQ30 = landmarks.RiftLatNormQ30 + ((DeterministicNoise.SinQ30(dAngleRift * 3L) * 4L) / 100L);
            long dLat = Math.Abs(latNormQ30 - canyonCenterLatQ30);

            if (dLat < PctQ30(8) && lonTaperQ30 > PctQ30(18))
            {
                long depthFactorQ30 = DeterministicNoise.MulQ30(
                    One - ((dLat * One) / PctQ30(8)),
                    Math.Min(One, lonTaperQ30 * 2L));
                long floorTargetQ30 = PctQ30(18);
                adjustedElev -= DeterministicNoise.MulQ30(Math.Max(0L, adjustedElev - floorTargetQ30), depthFactorQ30);
                ridgedQ30 = DeterministicNoise.MulQ30(ridgedQ30, One - ((depthFactorQ30 * 75L) / 100L));
            }
            else if (dLat >= PctQ30(8) && dLat < PctQ30(14) && lonTaperQ30 > PctQ30(25))
            {
                long rimDistQ30 = Math.Abs(dLat - PctQ30(11));
                long rimFactorQ30 = Math.Max(0L, One - ((rimDistQ30 * One) / PctQ30(3)));
                adjustedElev += DeterministicNoise.MulQ30(PctQ30(20), DeterministicNoise.MulQ30(rimFactorQ30, lonTaperQ30));
            }
        }

        // Broad Tharsis / Olympus Mons shield dome (~115 deg west of Valles Marineris).
        long dLonOlympus = WrapSignedAngleQ30(angleQ30 - landmarks.OlympusAngleQ30);
        long dLatOlympus = latNormQ30 - landmarks.OlympusLatNormQ30;
        long maxLonRadiusQ30 = (18L * DeterministicNoise.TwoPiQ30) / 360L;
        long maxLatRadiusQ30 = PctQ30(18);

        if (Math.Abs(dLonOlympus) < maxLonRadiusQ30 && Math.Abs(dLatOlympus) < maxLatRadiusQ30)
        {
            long uQ16 = (dLonOlympus << 16) / maxLonRadiusQ30;
            long vQ16 = (dLatOlympus << 16) / maxLatRadiusQ30;
            long distSqQ32 = (uQ16 * uQ16) + (vQ16 * vQ16);
            if (distSqQ32 < (1L << 32))
            {
                long distQ30 = DeterministicNoise.IntegerSqrt(distSqQ32) << 14;
                long falloffQ30 = One - distQ30;
                long shieldQ30 = DeterministicNoise.MulQ30(falloffQ30, falloffQ30);
                adjustedElev = Math.Max(adjustedElev, PctQ30(48) + ((shieldQ30 * 44L) / 100L));
                if (distQ30 < PctQ30(35))
                {
                    ridgedQ30 = Math.Max(ridgedQ30, PctQ30(90));
                }
            }
        }

        return Math.Clamp(adjustedElev, 0L, One);
    }

    /// <summary>
    /// Places a single Olympus Mons <see cref="TerrainKind.Volcano"/> on the land tile closest to the
    /// deterministic Tharsis landmark when the map has no volcano yet.
    /// </summary>
    private static void PlaceOlympusMonsVolcano(
        HexMapDimensions dimensions,
        bool[] isLand,
        TerrainKind[] terrain,
        MarsLandmarkLayoutQ30 landmarks)
    {
        if (Array.Exists(terrain, static t => t == TerrainKind.Volcano))
        {
            return;
        }

        long heightSpan = Math.Max(1, dimensions.Height - 1);
        int bestOlympusIdx = -1;
        long bestOlympusDist = long.MaxValue;
        for (int row = 1; row < dimensions.Height - 1; row++)
        {
            long latNormQ30 = (((2L * row) - heightSpan) * One) / heightSpan;
            long dLat = Math.Abs(latNormQ30 - landmarks.OlympusLatNormQ30);
            for (int col = 0; col < dimensions.Width; col++)
            {
                int idx = (row * dimensions.Width) + col;
                if (!isLand[idx] || !IsOlympusCandidateTerrain(terrain[idx]))
                {
                    continue;
                }

                long angleQ30 = (long)(((Int128)DeterministicNoise.TwoPiQ30 * ((2L * col) + (row & 1))) / (2L * dimensions.Width));
                long dist = Math.Abs(WrapSignedAngleQ30(angleQ30 - landmarks.OlympusAngleQ30)) + (dLat * 3L);
                if (dist < bestOlympusDist)
                {
                    bestOlympusDist = dist;
                    bestOlympusIdx = idx;
                }
            }
        }

        if (bestOlympusIdx >= 0)
        {
            terrain[bestOlympusIdx] = TerrainKind.Volcano;
        }
    }

    private static bool IsOlympusCandidateTerrain(TerrainKind terrain) =>
        terrain is TerrainKind.Mountain or TerrainKind.Hills or TerrainKind.Desert or TerrainKind.DesertDunes;

    private static long WrapAngle0ToTwoPiQ30(long angleQ30)
    {
        long wrapped = angleQ30 % DeterministicNoise.TwoPiQ30;
        return wrapped < 0L ? wrapped + DeterministicNoise.TwoPiQ30 : wrapped;
    }

    private static long WrapSignedAngleQ30(long angleQ30)
    {
        long halfPiTwo = DeterministicNoise.TwoPiQ30 / 2L;
        long wrapped = angleQ30 % DeterministicNoise.TwoPiQ30;
        if (wrapped >= halfPiTwo)
        {
            wrapped -= DeterministicNoise.TwoPiQ30;
        }
        else if (wrapped < -halfPiTwo)
        {
            wrapped += DeterministicNoise.TwoPiQ30;
        }

        return wrapped;
    }
}
