namespace Civitas.Application.Presentation;

/// <summary>
/// Evaluated macro-geography displacement and surface-contrast masks for a normalized cylindrical coordinate.
/// </summary>
public readonly record struct AlienMacroGeographySample(
    float ElevationDelta,
    float BasinContrastMask,
    float RimContrastMask,
    float AnomalyGlowMask);

/// <summary>
/// Pure deterministic macro-geography evaluator creating large multi-hex (5-10 tiles wide)
/// alien landforms: deep meandering rift canyons, large impact craters with ringwalls,
/// terraced plateaus, and high-contrast mineral/basalt/salt basins.
/// </summary>
[CLSCompliant(false)]
public static class AlienMacroGeographyCalculator
{
    /// <summary>
    /// Evaluates macro-geography displacement and contrast masks at normalized longitude
    /// <paramref name="lonNormalized"/> in <c>[0, 1)</c> and latitude <paramref name="latNormalized"/> in <c>[-1, 1]</c>.
    /// </summary>
    public static AlienMacroGeographySample Evaluate(
        ulong planetSeed,
        AlienMacroTerrainSpec spec,
        float lonNormalized,
        float latNormalized,
        float rollingNoise,
        float ridgeNoise,
        float hillsWeight,
        float mountainWeight)
    {
        ArgumentNullException.ThrowIfNull(spec);

        float lonRad = lonNormalized * MathF.Tau;
        float elevDelta = 0.0f;
        float basinMask = 0.0f;
        float rimMask = 0.0f;
        float anomalyMask = 0.0f;

        if (spec.EnableCanyons)
        {
            (float canyonCut, float canyonRim, float wallMask) = EvaluateMultiHexCanyon(
                planetSeed,
                lonRad,
                latNormalized,
                spec.CanyonDepth,
                spec.CanyonRimLift,
                spec.CanyonWidthFactor);
            elevDelta += canyonRim - canyonCut;
            basinMask = MathF.Max(basinMask, canyonCut > 0.01f ? Math.Clamp(canyonCut / MathF.Max(0.05f, spec.CanyonDepth), 0.0f, 1.0f) : 0.0f);
            rimMask = MathF.Max(rimMask, wallMask);
            anomalyMask = MathF.Max(anomalyMask, SmoothStep(0.65f, 0.96f, basinMask) * 0.72f);
        }

        if (spec.EnableImpactCraters)
        {
            (float craterDelta, float craterFloor, float craterRim) = EvaluateMacroCraters(
                planetSeed,
                lonRad,
                latNormalized,
                spec.CraterDepth,
                spec.CraterRimHeight);
            elevDelta += craterDelta;
            basinMask = MathF.Max(basinMask, craterFloor);
            rimMask = MathF.Max(rimMask, craterRim);
        }

        if (spec.EnableTerracedPlateaus)
        {
            int steps = Math.Max(1, spec.PlateauSteps);
            float rawMask = SmoothStep(0.24f, 0.68f, (hillsWeight * 0.85f) + (mountainWeight * 1.1f) + ((ridgeNoise - 0.5f) * 0.25f));
            float stepped = MathF.Floor(rawMask * steps) / steps;
            float smoothTerrace = rawMask + ((stepped - rawMask) * 0.58f);
            elevDelta += smoothTerrace * spec.PlateauLift;
            rimMask = MathF.Max(rimMask, SmoothStep(0.45f, 0.88f, smoothTerrace) * 0.65f);
        }

        if (spec.EnableHighContrastBasins)
        {
            // Calm broad salt/basalt/obsidian basins alternating with elevated ridges (avoids salt-and-pepper noise).
            float macroWave = 0.5f + (0.5f * MathF.Sin((lonRad * 2.0f) + ((planetSeed & 0xFFUL) * 0.025f)) * MathF.Cos(latNormalized * 2.6f));
            float calmFlatMask = SmoothStep(0.58f, 0.86f, macroWave) * (1.0f - Math.Clamp(hillsWeight + mountainWeight, 0.0f, 1.0f));
            float quietBasin = calmFlatMask * SmoothStep(0.32f, 0.68f, rollingNoise);
            basinMask = MathF.Max(basinMask, quietBasin * 0.85f);
        }

        return new AlienMacroGeographySample(
            elevDelta,
            Math.Clamp(basinMask, 0.0f, 1.0f),
            Math.Clamp(rimMask, 0.0f, 1.0f),
            Math.Clamp(anomalyMask, 0.0f, 1.0f));
    }

    private static (float Cut, float RimLift, float WallMask) EvaluateMultiHexCanyon(
        ulong seed,
        float lonRad,
        float latNorm,
        float maxDepth,
        float maxRimLift,
        float widthFactor)
    {
        float phaseA = ((seed & 0x3FFUL) / 1024.0f) * MathF.Tau;
        float centerLat = (((seed >> 10) & 0xFFUL) / 255.0f - 0.5f) * 0.62f;
        float dAngle = WrapAngleRad(lonRad - phaseA);
        float halfSpan = 0.76f;
        float absAngle = MathF.Abs(dAngle);
        if (absAngle >= halfSpan)
        {
            return (0.0f, 0.0f, 0.0f);
        }

        float lonTaper = SmoothStep(halfSpan, halfSpan * 0.22f, absAngle);
        float meander = (MathF.Sin(dAngle * 4.2f) * 0.055f) + (MathF.Cos(dAngle * 7.5f) * 0.022f);
        float dLat = MathF.Abs(latNorm - (centerLat + meander));
        float w = MathF.Max(0.5f, widthFactor);

        float cut = SmoothStep(0.082f * w, 0.026f * w, dLat) * maxDepth * lonTaper;
        float wall = SmoothStep(0.024f * w, 0.058f * w, dLat) * SmoothStep(0.118f * w, 0.072f * w, dLat) * lonTaper;
        float rim = SmoothStep(0.058f * w, 0.092f * w, dLat) * SmoothStep(0.138f * w, 0.100f * w, dLat) * maxRimLift * lonTaper;
        return (cut, rim, wall);
    }

    private static (float DeltaY, float FloorMask, float RimMask) EvaluateMacroCraters(
        ulong seed,
        float lonRad,
        float latNorm,
        float depth,
        float rimHeight)
    {
        float totalDelta = 0.0f;
        float maxFloor = 0.0f;
        float maxRim = 0.0f;

        for (int i = 0; i < 3; i++)
        {
            ulong h = Mix64(seed ^ (0x9E37_79B9_7F4A_7C15UL * (ulong)(i + 1)));
            float centerLon = ((h & 0xFFFFUL) / 65535.0f) * MathF.Tau;
            float centerLat = (((h >> 16) & 0xFFFFUL) / 65535.0f - 0.5f) * 1.15f;
            float radiusRad = 0.12f + (((h >> 32) & 0xFFUL) / 255.0f * 0.08f);

            float dLon = WrapAngleRad(lonRad - centerLon) * 0.85f;
            float dLat = (latNorm - centerLat) * 0.95f;
            float dist = MathF.Sqrt((dLon * dLon) + (dLat * dLat)) / radiusRad;
            if (dist >= 1.38f)
            {
                continue;
            }

            if (dist < 1.0f)
            {
                float d2 = dist * dist;
                totalDelta += ((d2 * d2) - 1.0f) * depth;
                maxFloor = MathF.Max(maxFloor, 1.0f - d2);
                if (dist < 0.22f)
                {
                    float peak = 1.0f - (dist / 0.22f);
                    totalDelta += peak * peak * depth * 0.36f;
                }
            }

            if (dist > 0.72f)
            {
                float rimDelta = (dist - 1.0f) / 0.16f;
                float rim = MathF.Exp(-rimDelta * rimDelta);
                totalDelta += rim * rimHeight;
                maxRim = MathF.Max(maxRim, rim);
            }
        }

        return (totalDelta, maxFloor, maxRim);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        if (MathF.Abs(edge1 - edge0) < 1e-6f)
        {
            return x >= edge1 ? 1.0f : 0.0f;
        }

        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - (2.0f * t));
    }

    private static float WrapAngleRad(float angle)
    {
        float wrapped = angle % MathF.Tau;
        if (wrapped >= MathF.PI)
        {
            wrapped -= MathF.Tau;
        }
        else if (wrapped < -MathF.PI)
        {
            wrapped += MathF.Tau;
        }

        return wrapped;
    }

    private static ulong Mix64(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D0_49BB_1331_11EBUL;
        return z ^ (z >> 31);
    }
}
