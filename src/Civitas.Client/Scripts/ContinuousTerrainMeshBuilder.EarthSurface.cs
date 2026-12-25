using Civitas.Application.Presentation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal sealed partial class ContinuousTerrainField
{
    internal readonly record struct EarthWoodlandSample(
        float ClearingMask,
        float ConiferBias,
        float AutumnBias,
        float RockBreakthroughMask);

    internal static EarthWoodlandSample EvaluateEarthWoodlandInfo(
        float wx,
        float wz,
        float wrapPeriodX,
        float worldHeight,
        float elevationY)
    {
        float clearMacro = StretchFbm01(SamplePeriodicFbm(wx, wz, wrapPeriodX, scale: 0.25f, octaves: 2, seedOff: 19.7f));
        float clearDetail = StretchFbm01(SamplePeriodicFbm(wx, wz, wrapPeriodX, scale: 0.52f, octaves: 2, seedOff: 53.3f));
        float clearScore = (clearMacro * 0.72f) + (clearDetail * 0.28f);
        float clearingMask = SmoothStep(0.56f, 0.70f, clearScore);

        float groveNoise = StretchFbm01(SamplePeriodicFbm(wx, wz, wrapPeriodX, scale: 0.16f, octaves: 2, seedOff: 37.5f));
        float latNorm = MathF.Abs(((2.0f * wz) / MathF.Max(1.0f, worldHeight)) - 1.0f);
        float latCool = SmoothStep(0.30f, 0.80f, latNorm);
        float elevCool = SmoothStep(0.34f, 0.74f, elevationY);
        float coniferBias = Math.Clamp((groveNoise * 0.62f) + (latCool * 0.20f) + (elevCool * 0.24f), 0.0f, 1.0f);

        float autumnNoise = StretchFbm01(SamplePeriodicFbm(wx, wz, wrapPeriodX, scale: 0.20f, octaves: 2, seedOff: 112.4f));
        float autumnBias = SmoothStep(0.46f, 0.72f, autumnNoise) * (1.0f - SmoothStep(0.56f, 0.84f, coniferBias));

        float rockNoise = StretchFbm01(SamplePeriodicFbm(wx, wz, wrapPeriodX, scale: 0.36f, octaves: 2, seedOff: 91.1f));
        float rockMask = SmoothStep(0.50f, 0.84f, elevationY) * SmoothStep(0.58f, 0.80f, rockNoise);

        return new EarthWoodlandSample(clearingMask, coniferBias, autumnBias, rockMask);
    }

    internal static float EvaluateEarthDesertPlateauFactor(float wx, float wz, float wrapPeriodX)
    {
        float provinceB = StretchFbm01(SamplePeriodicFbm(wx, wz, wrapPeriodX, scale: 0.15f, octaves: 2, seedOff: 19.4f));
        return SmoothStep(0.54f, 0.78f, provinceB);
    }

    internal static float StretchFbm01(float fbm) =>
        SmoothStep(0.34f, 0.66f, fbm);

    internal static float SamplePeriodicFbm(
        float wx,
        float wz,
        float wrapPeriodX,
        float scale,
        int octaves,
        float seedOff)
    {
        Vector3 p = ToCylindricalPointStatic(wx, wz, wrapPeriodX, scale, seedOff);
        float sum = 0.0f;
        float amp = 0.52f;
        float norm = 0.0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * ValueNoise3D(p);
            norm += amp;
            p = (p * 2.07f) + new Vector3(7.3f, 13.1f, 5.7f);
            amp *= 0.48f;
        }

        return sum / MathF.Max(norm, 1e-4f);
    }

    private static Vector3 ToCylindricalPointStatic(
        float wx,
        float wz,
        float wrapPeriodX,
        float scale,
        float seedOff)
    {
        if (wrapPeriodX > 0.01f)
        {
            float angle = wx * (MathF.Tau / wrapPeriodX);
            float cylR = (wrapPeriodX * scale) / MathF.Tau;
            return new Vector3(
                (MathF.Cos(angle) * cylR) + seedOff,
                (wz * scale) + (seedOff * 0.61f),
                (MathF.Sin(angle) * cylR) - (seedOff * 0.37f));
        }

        return new Vector3((wx * scale) + seedOff, (wz * scale) + (seedOff * 0.61f), seedOff * 0.37f);
    }

    private void ApplyEarthDesertAndForestVariety(
        float wx,
        float wz,
        float rollingNoise,
        float ridgeNoise,
        float hillsN,
        float mountainN,
        float desertN,
        float dunesN,
        float oasisN,
        float forestN,
        float jungleN,
        float interiorMask,
        ref float fullLandY,
        ref Color landColor,
        ref BiomeWeightAccumulator biomeWeights)
    {
        if (_bodyKind != PlanetBodyKind.Terrestrial ||
            _visualTheme.Archetype is not (PlanetVisualArchetype.Earth or PlanetVisualArchetype.OceanWorld))
        {
            return;
        }

        if (desertN > 0.04f && interiorMask > 0.05f)
        {
            float desertActive = SmoothStep(0.06f, 0.40f, desertN) *
                interiorMask *
                (1.0f - Math.Clamp((mountainN * 1.35f) + (oasisN * 1.65f), 0.0f, 0.92f));

            if (desertActive > 0.01f)
            {
                float provinceA = StretchFbm01(PeriodicFbm(wx, wz, scale: 0.11f, octaves: 3, seedOff: 71.3f));
                float provinceB = StretchFbm01(PeriodicFbm(wx, wz, scale: 0.15f, octaves: 2, seedOff: 19.4f));

                float hamadaMask = SmoothStep(0.54f, 0.78f, provinceB) * (1.0f - Math.Clamp(dunesN * 0.55f, 0.0f, 0.55f));
                float ergMask = Math.Clamp(
                    SmoothStep(0.28f, 0.62f, provinceA + (dunesN * 0.30f)) * (1.0f - (hamadaMask * 0.88f)),
                    0.0f,
                    1.0f);
                float gravelMask = Math.Clamp(1.0f - ergMask - hamadaMask, 0.0f, 1.0f);

                // Bold sculpted macro-scale erg dune ridges oriented obliquely to the (+X, +Z) sun.
                float period = _wrapPeriodX > 0.01f ? _wrapPeriodX : 277.128f;
                float kxCycles = MathF.Max(1.0f, MathF.Round((period * 1.38f) / MathF.Tau));
                float kx = (kxCycles * MathF.Tau) / period;
                float kz = 1.04f;
                float waveWarp = (PeriodicFbm(wx, wz, scale: 0.16f, octaves: 2, seedOff: 83.1f) - 0.5f) * 5.4f;
                float phase = (kx * wx) + (kz * wz) + waveWarp;
                float u = (phase / MathF.Tau) - MathF.Floor(phase / MathF.Tau);
                float duneProfile = u < 0.74f
                    ? SmoothStep(0.0f, 0.74f, u)
                    : 1.0f - SmoothStep(0.74f, 1.0f, u);
                float crestEnvelope = 0.78f + (0.28f * PeriodicFbm(wx, wz, scale: 0.32f, octaves: 2, seedOff: 44.1f));
                float duneHeight = ergMask * (0.35f + (0.15f * dunesN)) * MathF.Pow(duneProfile, 0.78f) * crestEnvelope;

                // Terraced Tassili/Hoggar-style terracotta hamada mesas & rocky badlands.
                float stepA = SmoothStep(0.54f, 0.64f, provinceB);
                float stepB = SmoothStep(0.72f, 0.82f, provinceB);
                float plateauHeight = hamadaMask * ((stepA * 0.25f) + (stepB * 0.28f) + ((ridgeNoise - 0.42f) * 0.14f));
                float gravelUndulation = gravelMask * (rollingNoise - 0.5f) * 0.10f;

                fullLandY += desertActive * (duneHeight + plateauHeight + gravelUndulation);

                Color ergTrough = Color.FromHtml("#BD8942");
                Color ergCrest = Color.FromHtml("#F2D994");
                Color ergColor = ergTrough.Lerp(ergCrest, SmoothStep(0.15f, 0.92f, duneProfile));

                Color gravelWarm = Color.FromHtml("#C99658").Lerp(Color.FromHtml("#AA743E"), rollingNoise);
                float steppeFringe = SmoothStep(0.55f, 0.15f, desertN) * (1.0f - Math.Clamp(dunesN, 0.0f, 1.0f));
                Color gravelOrSteppe = gravelWarm.Lerp(Color.FromHtml("#AEA058"), steppeFringe * 0.62f);

                Color terracottaTop = Color.FromHtml("#AA5434");
                Color badlandDark = Color.FromHtml("#7B3922");
                Color sandstoneEdge = Color.FromHtml("#C77244");
                Color hamadaColor = sandstoneEdge.Lerp(terracottaTop, stepA);
                hamadaColor = hamadaColor.Lerp(badlandDark, stepB * (0.45f + (0.55f * ridgeNoise)));

                Color desertTarget = (ergColor * ergMask) + (hamadaColor * hamadaMask) + (gravelOrSteppe * gravelMask);
                landColor = landColor.Lerp(desertTarget, Math.Clamp(desertActive * 0.88f, 0.0f, 0.90f));

                float rockyBlend = Math.Clamp(desertActive * hamadaMask * (0.42f + (stepA * 0.42f)), 0.0f, 0.78f);
                if (rockyBlend > 0.01f)
                {
                    biomeWeights.BlendTowards(BiomePbrLayer.Rocky, rockyBlend);
                }
            }
        }

        float woodlandN = forestN + jungleN;
        if (woodlandN > 0.06f && interiorMask > 0.05f)
        {
            float woodlandActive = SmoothStep(0.08f, 0.45f, woodlandN) * interiorMask * (1.0f - Math.Clamp(mountainN * 1.4f, 0.0f, 0.85f));
            if (woodlandActive > 0.01f)
            {
                float worldHeight = MathF.Max(1.0f, (_dimensions.Height - 1) * _rowSpacing);
                EarthWoodlandSample wInfo = EvaluateEarthWoodlandInfo(wx, wz, _wrapPeriodX, worldHeight, fullLandY);

                // Sunlit meadow glades inside large forest blocks.
                if (wInfo.ClearingMask > 0.02f)
                {
                    Color meadowFloor = Color.FromHtml("#83C03B").Lerp(Color.FromHtml("#A2C84E"), rollingNoise);
                    float clearBlend = Math.Clamp(wInfo.ClearingMask * woodlandActive * 0.86f, 0.0f, 0.88f);
                    landColor = landColor.Lerp(meadowFloor, clearBlend);
                    biomeWeights.BlendTowards(BiomePbrLayer.Grassland, clearBlend * 0.82f);
                }

                // Deep mossy spruce/pine needle floor under conifer ridges vs warm leaf litter in autumn groves.
                float canopyDensity = 1.0f - wInfo.ClearingMask;
                if (wInfo.ConiferBias > 0.35f && canopyDensity > 0.10f)
                {
                    float pineBlend = Math.Clamp((wInfo.ConiferBias - 0.35f) * 1.1f * canopyDensity * woodlandActive * 0.62f, 0.0f, 0.62f);
                    landColor = landColor.Lerp(Color.FromHtml("#284F22"), pineBlend);
                }

                if (wInfo.AutumnBias > 0.10f && canopyDensity > 0.10f)
                {
                    float autumnBlend = Math.Clamp(wInfo.AutumnBias * canopyDensity * woodlandActive * 0.44f, 0.0f, 0.44f);
                    landColor = landColor.Lerp(Color.FromHtml("#6B7E2D"), autumnBlend);
                }

                if (wInfo.RockBreakthroughMask > 0.04f)
                {
                    float rockLift = wInfo.RockBreakthroughMask * woodlandActive * (0.14f + (0.14f * ridgeNoise));
                    fullLandY += rockLift;
                    float rockBlend = Math.Clamp(wInfo.RockBreakthroughMask * woodlandActive * 0.72f, 0.0f, 0.72f);
                    landColor = landColor.Lerp(Color.FromHtml("#736B5E"), rockBlend);
                    biomeWeights.BlendTowards(BiomePbrLayer.Rocky, rockBlend * 0.75f);
                }
            }
        }
    }
}
