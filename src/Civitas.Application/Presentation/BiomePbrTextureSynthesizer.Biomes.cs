namespace Civitas.Application.Presentation;

public static partial class BiomePbrTextureSynthesizer
{
    private static float ResolveNormalStrength(BiomePbrLayer layer) =>
        layer switch
        {
            BiomePbrLayer.Grassland => 3.5f,
            BiomePbrLayer.Plains => 3.2f,
            BiomePbrLayer.Desert => 4.2f,
            BiomePbrLayer.JungleFloor => 4.0f,
            BiomePbrLayer.SnowIce => 3.6f,
            BiomePbrLayer.Rocky => 4.9f,
            BiomePbrLayer.MarsRegolith => 3.9f,
            BiomePbrLayer.LunarRegolith => 4.4f,
            BiomePbrLayer.LunarMare => 2.6f,
            BiomePbrLayer.VolcanicLava => 4.2f,
            BiomePbrLayer.CrystalTerrain => 4.4f,
            BiomePbrLayer.BioAlienFloor => 4.0f,
            _ => 3.4f,
        };

    private static BiomeSample SampleBiomeTexel(
        BiomePbrLayer layer,
        float u,
        float v,
        int px,
        int py,
        int size) =>
        layer switch
        {
            BiomePbrLayer.Grassland => SampleGrassland(u, v),
            BiomePbrLayer.Plains => SamplePlains(u, v),
            BiomePbrLayer.Desert => SampleDesert(u, v, px, py, size),
            BiomePbrLayer.JungleFloor => SampleJungleFloor(u, v),
            BiomePbrLayer.SnowIce => SampleSnowIce(u, v, px, py, size),
            BiomePbrLayer.Rocky => SampleRocky(u, v, px, py, size),
            BiomePbrLayer.MarsRegolith => SampleMarsRegolith(u, v),
            BiomePbrLayer.LunarRegolith => SampleLunarRegolith(u, v),
            BiomePbrLayer.LunarMare => SampleLunarMare(u, v),
            BiomePbrLayer.VolcanicLava => SampleVolcanicLava(u, v),
            BiomePbrLayer.CrystalTerrain => SampleCrystalTerrain(u, v, px, py, size),
            BiomePbrLayer.BioAlienFloor => SampleBioAlienFloor(u, v),
            _ => SampleGrassland(u, v),
        };

    private static BiomeSample SampleGrassland(float u, float v)
    {
        float loam = SamplePeriodicFbm(u, v, 6, 6, 3, 101u);
        float bladesA = SamplePeriodicNoise(u, v, 24, 72, 113u);
        float bladesB = SamplePeriodicNoise(u, v, 56, 22, 127u);
        float bladeTips = SamplePeriodicNoise(u, v, 64, 64, 139u);
        CellularSample tuft = SamplePeriodicCellular(u, v, 14, 14, 149u);

        float clumpMask = SmoothStep(0.68f, 0.22f, tuft.F1);
        float bladeHeight = (bladesA * 0.42f) + (bladesB * 0.34f) + (bladeTips * 0.24f);
        float height = (loam * 0.34f) + (bladeHeight * 0.50f) + (clumpMask * 0.16f);

        float baseLuma = 0.50f + ((height - 0.50f) * 0.44f);
        float lushShift = (clumpMask - 0.45f) * 0.04f;
        float loamDip = (1.0f - SmoothStep(0.30f, 0.56f, height)) * 0.05f;
        float r = Math.Clamp(baseLuma - (lushShift * 0.4f) - loamDip, 0.26f, 0.72f);
        float g = Math.Clamp(baseLuma + (lushShift * 0.7f) - (loamDip * 0.7f), 0.28f, 0.74f);
        float b = Math.Clamp(baseLuma - (lushShift * 0.6f) - (loamDip * 1.1f), 0.24f, 0.68f);

        float roughness = Math.Clamp(0.87f - (bladeHeight * 0.14f) - (clumpMask * 0.04f) + (loamDip * 0.8f), 0.70f, 0.90f);
        float microAo = Math.Clamp(0.76f + (height * 0.28f), 0.76f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, 0.0f, microAo);
    }

    private static BiomeSample SamplePlains(float u, float v)
    {
        float soil = SamplePeriodicFbm(u, v, 8, 8, 3, 201u);
        float warp = (soil - 0.5f) * 1.8f;
        float striations = SamplePeriodicNoise(u, v, 14, 48, 211u);
        float fineStraw = SamplePeriodicNoise(u, v, 36, 96, 223u);
        float windSweep = SamplePeriodicWave(u, v, 3, 8, warp);
        CellularSample clods = SamplePeriodicCellular(u, v, 18, 18, 233u);

        float strawMask = (striations * 0.48f) + (fineStraw * 0.32f) + (windSweep * 0.20f);
        float pebble = SmoothStep(0.32f, 0.08f, clods.F1) * 0.14f;
        float height = (soil * 0.36f) + (strawMask * 0.50f) + pebble;

        float baseLuma = 0.50f + ((height - 0.50f) * 0.40f);
        float goldenShift = (strawMask - 0.50f) * 0.07f;
        float r = Math.Clamp(baseLuma + goldenShift, 0.30f, 0.72f);
        float g = Math.Clamp(baseLuma + (goldenShift * 0.65f), 0.30f, 0.70f);
        float b = Math.Clamp(baseLuma - (goldenShift * 0.95f), 0.24f, 0.64f);

        float roughness = Math.Clamp(0.91f - (strawMask * 0.09f) - (pebble * 0.18f), 0.79f, 0.94f);
        float microAo = Math.Clamp(0.80f + (height * 0.24f), 0.80f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, 0.0f, microAo);
    }

    private static BiomeSample SampleDesert(float u, float v, int px, int py, int size)
    {
        float macroSweep = SamplePeriodicFbm(u, v, 4, 4, 2, 301u);
        float warp = (macroSweep - 0.5f) * 2.8f;
        float mainRipple = SampleAsymmetricRipple(u, v, 10, 14, warp);
        float subRipple = SampleAsymmetricRipple(u, v, 20, 26, warp * 1.4f);
        float sandGrain = SamplePeriodicNoise(u, v, 128, 128, 331u);

        float height = (macroSweep * 0.26f) + (mainRipple * 0.52f) + (subRipple * 0.15f) + (sandGrain * 0.07f);

        // Sparse deterministic quartz sparkle facets (~2.5% of texels).
        uint glintHash = Hash2Raw(px % size, py % size, 347u);
        float glintRoll = (glintHash & 0xFFFFu) / 65535.0f;
        float sparkle = glintRoll > 0.975f
            ? 0.64f + (0.36f * (((glintHash >> 16) & 0xFFu) / 255.0f))
            : 0.0f;

        float baseLuma = 0.50f + ((height - 0.50f) * 0.36f);
        float warmShift = (mainRipple - 0.50f) * 0.06f;
        float r = Math.Clamp(baseLuma + warmShift, 0.32f, 0.74f);
        float g = Math.Clamp(baseLuma + (warmShift * 0.45f), 0.31f, 0.72f);
        float b = Math.Clamp(baseLuma - (warmShift * 0.75f), 0.28f, 0.68f);

        float matteRough = 0.93f - (mainRipple * 0.07f) + ((sandGrain - 0.5f) * 0.04f);
        float roughness = sparkle > 0.0f
            ? Math.Clamp(0.40f - (sparkle * 0.16f), 0.22f, 0.42f)
            : Math.Clamp(matteRough, 0.84f, 0.96f);
        float microAo = Math.Clamp(0.84f + (mainRipple * 0.18f), 0.84f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, sparkle, microAo);
    }

    private static BiomeSample SampleJungleFloor(float u, float v)
    {
        float moss = SamplePeriodicFbm(u, v, 8, 8, 3, 401u);
        CellularSample leavesA = SamplePeriodicCellular(u, v, 16, 16, 419u);
        CellularSample leavesB = SamplePeriodicCellular(u, v, 28, 28, 431u);
        float rootlets = SamplePeriodicRidged(u, v, 8, 8, 2, 443u);
        float fineLitter = SamplePeriodicNoise(u, v, 72, 72, 457u);

        float leafPlateA = SmoothStep(0.06f, 0.36f, leavesA.EdgeDist) * (0.65f + (0.35f * leavesA.CellHash));
        float leafPlateB = SmoothStep(0.05f, 0.34f, leavesB.EdgeDist) * (0.65f + (0.35f * leavesB.CellHash));
        float height = (moss * 0.34f) + (leafPlateA * 0.26f) + (leafPlateB * 0.20f) + (rootlets * 0.14f) + (fineLitter * 0.06f);

        float baseLuma = 0.48f + ((height - 0.50f) * 0.46f);
        float leafWarm = (leavesA.CellHash - 0.5f) * 0.09f;
        float mossCool = (moss - 0.5f) * 0.06f;
        float r = Math.Clamp(baseLuma + leafWarm - (mossCool * 0.4f), 0.24f, 0.68f);
        float g = Math.Clamp(baseLuma + (mossCool * 0.8f) + (leafWarm * 0.2f), 0.27f, 0.72f);
        float b = Math.Clamp(baseLuma - (leafWarm * 0.8f) - (mossCool * 0.3f), 0.20f, 0.64f);

        // Damp waxy leaf litter & mossy humus: noticeably lower roughness than dry grasslands.
        float dampWaxy = (leafPlateA * 0.55f) + (leafPlateB * 0.45f);
        float roughness = Math.Clamp(0.80f - (dampWaxy * 0.22f) - (moss * 0.05f), 0.55f, 0.82f);
        float microAo = Math.Clamp(0.66f + (height * 0.38f), 0.66f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, 0.0f, microAo);
    }

    private static BiomeSample SampleSnowIce(float u, float v, int px, int py, int size)
    {
        float driftBase = SamplePeriodicFbm(u, v, 5, 5, 2, 501u);
        float sastrugi = SamplePeriodicRidged(u, v, 6, 14, 2, 509u);
        float windCrust = SampleAsymmetricRipple(u, v, 6, 8, (driftBase - 0.5f) * 2.2f);
        float crispGranules = SamplePeriodicNoise(u, v, 48, 48, 521u);
        float microFrost = SamplePeriodicNoise(u, v, 96, 96, 541u);

        float height = (driftBase * 0.26f) + (sastrugi * 0.34f) + (windCrust * 0.24f) + (crispGranules * 0.10f) + (microFrost * 0.06f);

        // Sparse deterministic ice crystal glints (~3.5% of texels).
        uint iceHash = Hash2Raw(px % size, py % size, 557u);
        float iceRoll = (iceHash & 0xFFFFu) / 65535.0f;
        float sparkle = iceRoll > 0.965f
            ? 0.68f + (0.32f * (((iceHash >> 16) & 0xFFu) / 255.0f))
            : 0.0f;

        float baseLuma = 0.51f + ((height - 0.50f) * 0.30f);
        float coolTint = (1.0f - windCrust) * 0.04f;
        float r = Math.Clamp(baseLuma - coolTint, 0.36f, 0.76f);
        float g = Math.Clamp(baseLuma - (coolTint * 0.35f), 0.38f, 0.78f);
        float b = Math.Clamp(baseLuma + (coolTint * 0.85f), 0.40f, 0.82f);

        float packedSnowRough = 0.83f - (sastrugi * 0.16f) - (windCrust * 0.05f);
        float roughness = sparkle > 0.0f
            ? Math.Clamp(0.32f - (sparkle * 0.14f), 0.16f, 0.34f)
            : Math.Clamp(packedSnowRough, 0.62f, 0.86f);
        float microAo = Math.Clamp(0.86f + (height * 0.16f), 0.86f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, sparkle, microAo);
    }

    private static BiomeSample SampleRocky(float u, float v, int px, int py, int size)
    {
        float strataWarp = SamplePeriodicFbm(u, v, 4, 4, 2, 601u);
        float strata = SamplePeriodicWave(u, v, 4, 12, (strataWarp - 0.5f) * 3.1f);
        CellularSample fractures = SamplePeriodicCellular(u, v, 10, 10, 613u);
        CellularSample scree = SamplePeriodicCellular(u, v, 24, 24, 631u);
        float ridged = SamplePeriodicRidged(u, v, 16, 16, 2, 641u);
        float grit = SamplePeriodicNoise(u, v, 96, 96, 653u);

        float crackMask = 1.0f - SmoothStep(0.03f, 0.16f, fractures.EdgeDist);
        float slabStep = SmoothStep(0.28f, 0.76f, strata) * 0.24f;
        float screeBump = SmoothStep(0.45f, 0.08f, scree.F1) * 0.18f;
        float height = Math.Clamp((strataWarp * 0.22f) + slabStep + (ridged * 0.26f) + screeBump + (grit * 0.10f) - (crackMask * 0.28f), 0.0f, 1.0f);

        // Subtle sparse mica flecks (~0.6% of texels).
        uint micaHash = Hash2Raw(px % size, py % size, 661u);
        float micaRoll = (micaHash & 0xFFFFu) / 65535.0f;
        float sparkle = micaRoll > 0.994f && crackMask < 0.2f ? 0.38f : 0.0f;

        float baseLuma = 0.49f + ((height - 0.50f) * 0.50f) - (crackMask * 0.10f);
        float mineralWarm = (fractures.CellHash - 0.5f) * 0.07f;
        float r = Math.Clamp(baseLuma + mineralWarm, 0.22f, 0.74f);
        float g = Math.Clamp(baseLuma + (mineralWarm * 0.35f), 0.22f, 0.73f);
        float b = Math.Clamp(baseLuma - (mineralWarm * 0.65f), 0.21f, 0.72f);

        float roughness = Math.Clamp(0.76f + (crackMask * 0.14f) - (slabStep * 0.38f) - (sparkle * 0.45f), 0.56f, 0.90f);
        float microAo = Math.Clamp(0.60f + (height * 0.42f) - (crackMask * 0.18f), 0.58f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, sparkle, microAo);
    }

    private static BiomeSample SampleMarsRegolith(float u, float v)
    {
        float dustBase = SamplePeriodicFbm(u, v, 8, 8, 3, 701u);
        float ripples = SampleAsymmetricRipple(u, v, 8, 12, (dustBase - 0.5f) * 2.4f);
        CellularSample pebbles = SamplePeriodicCellular(u, v, 22, 22, 719u);
        float microPits = SamplePeriodicMicroCraters(u, v, 8, 8, 0.46f, 733u);
        float fineDust = SamplePeriodicNoise(u, v, 96, 96, 743u);

        float pebbleBump = SmoothStep(0.28f, 0.05f, pebbles.F1) * 0.16f;
        float height = Math.Clamp((dustBase * 0.34f) + (ripples * 0.38f) + pebbleBump + (fineDust * 0.12f) + (microPits * 0.42f), 0.0f, 1.0f);

        float baseLuma = 0.50f + ((height - 0.50f) * 0.40f);
        float oxideShift = (ripples - 0.5f) * 0.07f;
        float basaltDrop = pebbleBump * 0.25f;
        float r = Math.Clamp(baseLuma + oxideShift - (basaltDrop * 0.4f), 0.28f, 0.74f);
        float g = Math.Clamp(baseLuma - (oxideShift * 0.25f) - basaltDrop, 0.25f, 0.68f);
        float b = Math.Clamp(baseLuma - (oxideShift * 0.85f) - (basaltDrop * 1.1f), 0.21f, 0.62f);

        float roughness = Math.Clamp(0.92f - (pebbleBump * 0.72f) - (ripples * 0.05f), 0.76f, 0.96f);
        float microAo = Math.Clamp(0.76f + (height * 0.26f), 0.76f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, 0.0f, microAo);
    }

    private static BiomeSample SampleLunarRegolith(float u, float v)
    {
        float basePowder = SamplePeriodicFbm(u, v, 10, 10, 3, 809u);
        float medCraters = SamplePeriodicMicroCraters(u, v, 6, 6, 0.72f, 823u);
        float fineCraters = SamplePeriodicMicroCraters(u, v, 14, 14, 0.65f, 839u);
        float angularGrit = SamplePeriodicNoise(u, v, 96, 96, 853u);

        float craterSignal = (medCraters * 0.65f) + (fineCraters * 0.48f);
        float height = Math.Clamp(0.46f + ((basePowder - 0.50f) * 0.26f) + (craterSignal * 0.55f) + ((angularGrit - 0.50f) * 0.14f), 0.0f, 1.0f);

        float ejectaHighlight = MathF.Max(0.0f, craterSignal) * 0.36f;
        float bowlShadow = MathF.Max(0.0f, -craterSignal) * 0.28f;
        float baseLuma = 0.50f + ((height - 0.50f) * 0.44f) + ejectaHighlight - bowlShadow;
        float r = Math.Clamp(baseLuma - 0.01f, 0.24f, 0.74f);
        float g = Math.Clamp(baseLuma, 0.25f, 0.75f);
        float b = Math.Clamp(baseLuma + 0.02f, 0.26f, 0.77f);

        float roughness = Math.Clamp(0.94f - (ejectaHighlight * 0.16f) - (angularGrit * 0.04f), 0.83f, 0.97f);
        float microAo = Math.Clamp(0.70f + (height * 0.34f) - (bowlShadow * 0.24f), 0.68f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, 0.0f, microAo);
    }

    private static BiomeSample SampleLunarMare(float u, float v)
    {
        float flowBase = SamplePeriodicFbm(u, v, 5, 5, 3, 907u);
        float wrinkleRidge = SamplePeriodicRidged(u, v, 4, 8, 2, 919u);
        float sparsePits = SamplePeriodicMicroCraters(u, v, 5, 5, 0.34f, 929u);
        float basaltGrain = SamplePeriodicNoise(u, v, 80, 80, 941u);

        float height = Math.Clamp(
            0.48f + ((flowBase - 0.50f) * 0.24f) + ((wrinkleRidge - 0.35f) * 0.22f) + (sparsePits * 0.36f) + ((basaltGrain - 0.50f) * 0.10f),
            0.0f,
            1.0f);

        float baseLuma = 0.49f + ((height - 0.50f) * 0.30f);
        float r = Math.Clamp(baseLuma - 0.015f, 0.28f, 0.68f);
        float g = Math.Clamp(baseLuma - 0.005f, 0.29f, 0.69f);
        float b = Math.Clamp(baseLuma + 0.02f, 0.31f, 0.72f);

        // Cooled flood-basalt lava plains: noticeably smoother than powdery highland regolith.
        float roughness = Math.Clamp(0.84f - (wrinkleRidge * 0.10f) - (basaltGrain * 0.04f), 0.70f, 0.88f);
        float microAo = Math.Clamp(0.80f + (height * 0.22f), 0.78f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, 0.0f, microAo);
    }

    private static BiomeSample SampleVolcanicLava(float u, float v)
    {
        float crustWarp = SamplePeriodicFbm(u, v, 4, 4, 3, 1009u);
        CellularSample plates = SamplePeriodicCellular(u, v, 10, 10, 1021u);
        float grit = SamplePeriodicNoise(u, v, 64, 64, 1033u);

        float fissureMask = 1.0f - SmoothStep(0.03f, 0.18f, plates.EdgeDist);
        float height = Math.Clamp(0.45f + (crustWarp * 0.28f) + (grit * 0.10f) - (fissureMask * 0.26f), 0.0f, 1.0f);

        float luma = 0.40f + ((height - 0.45f) * 0.35f);
        float r = Math.Clamp(luma + (fissureMask * 0.45f), 0.20f, 0.92f);
        float g = Math.Clamp(luma + (fissureMask * 0.14f), 0.18f, 0.65f);
        float b = Math.Clamp(luma - (fissureMask * 0.08f), 0.16f, 0.55f);

        float roughness = Math.Clamp(0.88f - (fissureMask * 0.46f) - (crustWarp * 0.12f), 0.38f, 0.92f);
        float microAo = Math.Clamp(0.62f + (height * 0.38f), 0.58f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, fissureMask, microAo);
    }

    private static BiomeSample SampleCrystalTerrain(float u, float v, int px, int py, int size)
    {
        CellularSample facets = SamplePeriodicCellular(u, v, 10, 10, 1103u);
        float veins = SamplePeriodicRidged(u, v, 8, 8, 2, 1117u);
        float micro = SamplePeriodicNoise(u, v, 64, 64, 1129u);

        float facetPlane = SmoothStep(0.04f, 0.38f, facets.EdgeDist);
        float height = Math.Clamp((facetPlane * 0.42f) + (veins * 0.44f) + (micro * 0.10f), 0.0f, 1.0f);

        uint glintHash = Hash2Raw(px % size, py % size, 1151u);
        float glintRoll = (glintHash & 0xFFFFu) / 65535.0f;
        float ridgeGlint = SmoothStep(0.62f, 0.95f, veins);
        float sparkle = Math.Clamp(MathF.Max(ridgeGlint, glintRoll > 0.95f ? 0.85f : 0.0f), 0.0f, 1.0f);

        float baseLuma = 0.52f + ((height - 0.50f) * 0.42f);
        float tint = (facets.CellHash - 0.5f) * 0.12f;
        float r = Math.Clamp(baseLuma + tint, 0.28f, 0.86f);
        float g = Math.Clamp(baseLuma - (tint * 0.3f), 0.28f, 0.84f);
        float b = Math.Clamp(baseLuma + (tint * 0.8f) + 0.04f, 0.32f, 0.90f);

        float roughness = Math.Clamp(0.46f - (sparkle * 0.26f), 0.16f, 0.52f);
        float microAo = Math.Clamp(0.68f + (height * 0.32f), 0.65f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, sparkle, microAo);
    }

    private static BiomeSample SampleBioAlienFloor(float u, float v)
    {
        float sponge = SamplePeriodicFbm(u, v, 7, 7, 3, 1201u);
        CellularSample polyps = SamplePeriodicCellular(u, v, 14, 14, 1213u);
        float veins = SamplePeriodicRidged(u, v, 6, 6, 2, 1229u);

        float poreRing = SmoothStep(0.18f, 0.44f, polyps.F1) * (1.0f - SmoothStep(0.44f, 0.65f, polyps.F1));
        float height = Math.Clamp((sponge * 0.38f) + (poreRing * 0.36f) + (veins * 0.26f), 0.0f, 1.0f);

        float bioGlow = Math.Clamp((poreRing * 0.75f) + (SmoothStep(0.65f, 0.92f, veins) * 0.55f), 0.0f, 1.0f);
        float baseLuma = 0.50f + ((height - 0.50f) * 0.40f);
        float r = Math.Clamp(baseLuma - 0.04f, 0.24f, 0.72f);
        float g = Math.Clamp(baseLuma + (bioGlow * 0.10f) + 0.04f, 0.32f, 0.86f);
        float b = Math.Clamp(baseLuma + (bioGlow * 0.08f), 0.28f, 0.82f);

        float roughness = Math.Clamp(0.66f - (bioGlow * 0.28f) - (sponge * 0.08f), 0.32f, 0.72f);
        float microAo = Math.Clamp(0.64f + (height * 0.36f), 0.64f, 1.0f);
        return new BiomeSample(height, r, g, b, roughness, bioGlow, microAo);
    }
}
