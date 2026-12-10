using System.Numerics;

namespace Civitas.Core.Generation;

/// <summary>
/// Cross-platform deterministic periodic trigonometry and 3D lattice value noise using pure 64/128-bit
/// Q30 fixed-point integer arithmetic and SplitMix64 hashing so cylindrical planet generation is bit-identical everywhere.
/// </summary>
internal static class DeterministicNoise
{
    public const int FractionalBits = 30;
    public const long One = 1L << FractionalBits;

    public const long PiQ30 = 3_373_259_426L;
    public const long HalfPiQ30 = 1_686_629_713L;
    public const long TwoPiQ30 = 6_746_518_852L;

    public static long MulQ30(long a, long b) => (long)(((Int128)a * b) >> FractionalBits);

    public static long SinQ30(long radiansQ30) => CosQ30(radiansQ30 - HalfPiQ30);

    public static long CosQ30(long radiansQ30)
    {
        long wrapped = radiansQ30 % TwoPiQ30;
        if (wrapped < 0)
        {
            wrapped += TwoPiQ30;
        }

        if (wrapped > PiQ30)
        {
            wrapped -= TwoPiQ30;
        }

        long sign = 1L;
        if (wrapped > HalfPiQ30)
        {
            wrapped = PiQ30 - wrapped;
            sign = -1L;
        }
        else if (wrapped < -HalfPiQ30)
        {
            wrapped = -PiQ30 - wrapped;
            sign = -1L;
        }

        long x2 = MulQ30(wrapped, wrapped);
        // 12th-order Maclaurin series in Q30 on [-pi/2, pi/2] (max error < 2e-8, pure integer arithmetic).
        long poly = One + MulQ30(x2, -536_870_912L
            + MulQ30(x2, 44_739_243L
            + MulQ30(x2, -1_491_308L
            + MulQ30(x2, 26_631L
            + MulQ30(x2, -296L
            + MulQ30(x2, 2L))))));
        return sign * poly;
    }

    public static long SampleCylinderFbmQ30(
        WorldSeed seed,
        long angleQ30,
        long latitudeNormalizedQ30,
        long cylinderRadiusQ30,
        long verticalScaleQ30,
        int octaves)
    {
        long total = 0L;
        long amplitude = One;
        long amplitudeSum = 0L;

        long baseX = MulQ30(cylinderRadiusQ30, CosQ30(angleQ30));
        long baseZ = MulQ30(cylinderRadiusQ30, SinQ30(angleQ30));
        long baseY = MulQ30(latitudeNormalizedQ30, verticalScaleQ30);

        for (int octave = 0; octave < octaves; octave++)
        {
            WorldSeed octaveSeed = seed.Derive((ulong)(octave + 1) * 0x9E37_79B9UL);
            long sample = SampleValue3DQ30(
                octaveSeed,
                baseX << octave,
                baseY << octave,
                baseZ << octave);
            total += MulQ30(sample, amplitude);
            amplitudeSum += amplitude;
            amplitude >>= 1;
        }

        return (long)(((Int128)total << FractionalBits) / amplitudeSum);
    }

    public static long SampleValue3DQ30(WorldSeed seed, long xQ30, long yQ30, long zQ30)
    {
        int x0 = (int)(xQ30 >> FractionalBits);
        int y0 = (int)(yQ30 >> FractionalBits);
        int z0 = (int)(zQ30 >> FractionalBits);

        long fx = SmoothStepQ30(xQ30 - ((long)x0 << FractionalBits));
        long fy = SmoothStepQ30(yQ30 - ((long)y0 << FractionalBits));
        long fz = SmoothStepQ30(zQ30 - ((long)z0 << FractionalBits));

        long c000 = HashLatticeQ30(seed, x0, y0, z0);
        long c100 = HashLatticeQ30(seed, x0 + 1, y0, z0);
        long c010 = HashLatticeQ30(seed, x0, y0 + 1, z0);
        long c110 = HashLatticeQ30(seed, x0 + 1, y0 + 1, z0);
        long c001 = HashLatticeQ30(seed, x0, y0, z0 + 1);
        long c101 = HashLatticeQ30(seed, x0 + 1, y0, z0 + 1);
        long c011 = HashLatticeQ30(seed, x0, y0 + 1, z0 + 1);
        long c111 = HashLatticeQ30(seed, x0 + 1, y0 + 1, z0 + 1);

        long x00 = LerpQ30(c000, c100, fx);
        long x10 = LerpQ30(c010, c110, fx);
        long x01 = LerpQ30(c001, c101, fx);
        long x11 = LerpQ30(c011, c111, fx);

        long y0Val = LerpQ30(x00, x10, fy);
        long y1Val = LerpQ30(x01, x11, fy);

        return LerpQ30(y0Val, y1Val, fz);
    }

    private static long SmoothStepQ30(long tQ30) =>
        MulQ30(MulQ30(tQ30, tQ30), (3L * One) - (2L * tQ30));

    private static long LerpQ30(long a, long b, long tQ30) => a + MulQ30(b - a, tQ30);

    public static long IntegerSqrt(long value)
    {
        if (value <= 0L)
        {
            return 0L;
        }

        int shift = (64 - BitOperations.LeadingZeroCount((ulong)value) + 1) >> 1;
        long x = 1L << shift;
        for (int iter = 0; iter < 12 && x > 0L; iter++)
        {
            long next = (x + (value / x)) >> 1;
            if (next >= x)
            {
                return x;
            }

            x = next;
        }

        return x;
    }

    private static long HashLatticeQ30(WorldSeed seed, int x, int y, int z)
    {
        ulong h = seed.Value;
        h = WorldSeed.SplitMix64(unchecked(h ^ (ulong)(uint)x));
        h = WorldSeed.SplitMix64(unchecked(h ^ ((ulong)(uint)y * 0x517C_C1B7_2722_0A95UL)));
        h = WorldSeed.SplitMix64(unchecked(h ^ ((ulong)(uint)z * 0x9E37_79B9_7F4A_7C15UL)));
        return (long)((h >> 34) & 0x3FFF_FFFFUL);
    }
}
