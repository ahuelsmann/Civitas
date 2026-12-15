namespace Civitas.Application.Presentation;

public static partial class UnitPbrTextureSynthesizer
{
    private static float ResolveNormalStrength(UnitMaterialClass materialClass) =>
        materialClass switch
        {
            UnitMaterialClass.WeatheredWood => 3.8f,
            UnitMaterialClass.WovenCanvas => 3.4f,
            UnitMaterialClass.ForgedSteel => 3.1f,
            UnitMaterialClass.ArmoredHull => 4.4f,
            UnitMaterialClass.StealthComposite => 4.0f,
            UnitMaterialClass.UniformCloth => 3.2f,
            UnitMaterialClass.BrushedBrass => 2.9f,
            UnitMaterialClass.CarvedStone => 4.5f,
            _ => 3.5f,
        };

    private static UnitTexelSample SampleMaterialTexel(UnitMaterialClass materialClass, float u, float v) =>
        materialClass switch
        {
            UnitMaterialClass.WeatheredWood => SampleWeatheredWood(u, v),
            UnitMaterialClass.WovenCanvas => SampleWovenCanvas(u, v),
            UnitMaterialClass.ForgedSteel => SampleForgedSteel(u, v),
            UnitMaterialClass.ArmoredHull => SampleArmoredHull(u, v),
            UnitMaterialClass.StealthComposite => SampleStealthComposite(u, v),
            UnitMaterialClass.UniformCloth => SampleUniformCloth(u, v),
            UnitMaterialClass.BrushedBrass => SampleBrushedBrass(u, v),
            UnitMaterialClass.CarvedStone => SampleCarvedStone(u, v),
            _ => SampleCarvedStone(u, v),
        };

    private static UnitTexelSample SampleWeatheredWood(float u, float v)
    {
        float warp = (SamplePeriodicFbm(u, v, 3, 6, 3, 1103u) - 0.5f) * 2.2f;
        float ringWave = 0.5f + (0.5f * MathF.Sin(MathF.Tau * ((v * 10.0f) + (warp * 0.85f))));
        float fineFibers = SamplePeriodicNoise(u, v, 6, 64, 1129u);
        float microSplinter = SamplePeriodicNoise(u, v, 14, 96, 1151u);

        // Four horizontal timber plank seams across V.
        float plankPhase = v * 4.0f;
        int plankIdx = Mod((int)MathF.Floor(plankPhase), 4);
        float plankLocal = plankPhase - MathF.Floor(plankPhase);
        float plankEdge = MathF.Min(plankLocal, 1.0f - plankLocal);
        float plankGroove = 1.0f - SmoothStep(0.015f, 0.055f, plankEdge);
        float plankTone = (Hash2(plankIdx, 7, 1181u) - 0.5f) * 0.08f;

        float grain = (ringWave * 0.44f) + (fineFibers * 0.38f) + (microSplinter * 0.18f);
        float height = Math.Clamp(0.28f + (grain * 0.62f) - (plankGroove * 0.34f), 0.0f, 1.0f);

        float luma = 0.84f + ((grain - 0.5f) * 0.22f) + plankTone - (plankGroove * 0.22f);
        float r = Math.Clamp(luma + 0.03f, 0.48f, 0.96f);
        float g = Math.Clamp(luma, 0.44f, 0.93f);
        float b = Math.Clamp(luma - 0.04f, 0.38f, 0.88f);

        float ao = Math.Clamp(0.76f + (grain * 0.24f) - (plankGroove * 0.28f), 0.48f, 1.0f);
        float roughness = Math.Clamp(0.76f - (ringWave * 0.08f) + (plankGroove * 0.14f) + ((microSplinter - 0.5f) * 0.08f), 0.64f, 0.92f);
        return new UnitTexelSample(height, r, g, b, ao, roughness, Metallic: 0.0f);
    }

    private static UnitTexelSample SampleWovenCanvas(float u, float v)
    {
        float weave = SamplePeriodicWeave(u, v, 28, 28);
        float coarseFolds = SamplePeriodicFbm(u, v, 3, 4, 2, 2111u);
        float threadNoise = SamplePeriodicNoise(u, v, 64, 64, 2137u);
        float seamLine = 1.0f - SmoothStep(0.01f, 0.035f, MathF.Min(u, 1.0f - u));

        float height = Math.Clamp((weave * 0.56f) + (coarseFolds * 0.30f) + (threadNoise * 0.14f) - (seamLine * 0.18f), 0.0f, 1.0f);
        float luma = 0.88f + ((weave - 0.5f) * 0.13f) + ((coarseFolds - 0.5f) * 0.10f) - (seamLine * 0.10f);
        float r = Math.Clamp(luma + 0.02f, 0.62f, 0.99f);
        float g = Math.Clamp(luma + 0.01f, 0.60f, 0.98f);
        float b = Math.Clamp(luma - 0.02f, 0.55f, 0.94f);

        float ao = Math.Clamp(0.78f + (weave * 0.20f) - (seamLine * 0.18f), 0.58f, 1.0f);
        float roughness = Math.Clamp(0.84f - (weave * 0.06f) + ((threadNoise - 0.5f) * 0.08f), 0.74f, 0.94f);
        return new UnitTexelSample(height, r, g, b, ao, roughness, Metallic: 0.0f);
    }

    private static UnitTexelSample SampleForgedSteel(float u, float v)
    {
        float brushed = SamplePeriodicNoise(u, v, 8, 96, 3109u);
        float crossBrush = SamplePeriodicNoise(u, v, 64, 16, 3121u);
        float hammer = SamplePeriodicFbm(u, v, 6, 6, 3, 3137u);
        float pitting = SamplePeriodicNoise(u, v, 48, 48, 3163u);
        float pitDip = pitting < 0.14f ? (0.14f - pitting) * 2.2f : 0.0f;

        float grain = (brushed * 0.46f) + (crossBrush * 0.22f) + (hammer * 0.32f);
        float height = Math.Clamp(0.32f + (grain * 0.58f) - pitDip, 0.0f, 1.0f);

        float luma = 0.85f + ((grain - 0.5f) * 0.20f) - (pitDip * 0.24f);
        float r = Math.Clamp(luma - 0.01f, 0.56f, 0.97f);
        float g = Math.Clamp(luma, 0.58f, 0.98f);
        float b = Math.Clamp(luma + 0.02f, 0.60f, 0.99f);

        float ao = Math.Clamp(0.82f + (grain * 0.18f) - (pitDip * 0.30f), 0.54f, 1.0f);
        float roughness = Math.Clamp(0.31f + ((1.0f - brushed) * 0.14f) + (pitDip * 0.32f), 0.20f, 0.62f);
        float metallic = Math.Clamp(0.88f - (pitDip * 0.22f) + ((brushed - 0.5f) * 0.08f), 0.68f, 0.96f);
        return new UnitTexelSample(height, r, g, b, ao, roughness, metallic);
    }

    private static UnitTexelSample SampleArmoredHull(float u, float v)
    {
        PanelSample plates = SamplePeriodicPanels(u, v, cols: 4, rows: 4, seamWidth: 0.045f, includeRivets: true, seed: 4111u);
        float rolledSteel = SamplePeriodicFbm(u, v, 8, 24, 2, 4129u);
        float wear = SamplePeriodicNoise(u, v, 40, 40, 4153u);

        float height = Math.Clamp(
            0.48f + (plates.SurfaceMask * 0.18f) + ((rolledSteel - 0.5f) * 0.16f) + (plates.RivetBump * 0.24f) - (plates.SeamGroove * 0.42f),
            0.0f,
            1.0f);

        float grooveMask = 1.0f - plates.SeamGroove;
        float panelTone = (plates.PanelHash - 0.5f) * 0.09f * grooveMask;
        float luma = 0.85f + panelTone + (((rolledSteel - 0.5f) * 0.10f) * grooveMask) + (plates.RivetBump * 0.08f) - (plates.SeamGroove * 0.28f);
        float r = Math.Clamp(luma, 0.46f, 0.96f);
        float g = Math.Clamp(luma + 0.005f, 0.47f, 0.97f);
        float b = Math.Clamp(luma + 0.01f, 0.48f, 0.98f);

        float ao = Math.Clamp(0.90f - (plates.SeamGroove * 0.40f) + ((wear - 0.5f) * 0.08f), 0.46f, 1.0f);
        float roughness = Math.Clamp(0.44f + (plates.SeamGroove * 0.30f) - (plates.RivetBump * 0.14f) + ((wear - 0.5f) * 0.12f), 0.28f, 0.82f);
        float metallic = Math.Clamp(0.66f + (plates.RivetBump * 0.20f) - (plates.SeamGroove * 0.36f), 0.30f, 0.90f);
        return new UnitTexelSample(height, r, g, b, ao, roughness, metallic);
    }

    private static UnitTexelSample SampleStealthComposite(float u, float v)
    {
        PanelSample panels = SamplePeriodicPanels(u, v, cols: 2, rows: 4, seamWidth: 0.036f, includeRivets: true, seed: 5107u);
        float carbonTwill = SamplePeriodicTwill(u, v, freq: 24);
        float ramCoat = SamplePeriodicNoise(u, v, 56, 56, 5119u);

        float height = Math.Clamp(
            0.46f + ((carbonTwill - 0.5f) * 0.18f) + (panels.SurfaceMask * 0.12f) + (panels.RivetBump * 0.18f) - (panels.SeamGroove * 0.36f),
            0.0f,
            1.0f);

        float grooveMask = 1.0f - panels.SeamGroove;
        float panelShift = (panels.PanelHash - 0.5f) * 0.07f * grooveMask;
        float luma = 0.83f + panelShift + (((carbonTwill - 0.5f) * 0.12f) * grooveMask) + (((ramCoat - 0.5f) * 0.06f) * grooveMask) - (panels.SeamGroove * 0.24f);
        float r = Math.Clamp(luma - 0.01f, 0.46f, 0.94f);
        float g = Math.Clamp(luma, 0.47f, 0.95f);
        float b = Math.Clamp(luma + 0.02f, 0.49f, 0.97f);

        float ao = Math.Clamp(0.92f - (panels.SeamGroove * 0.34f), 0.52f, 1.0f);
        float roughness = Math.Clamp(0.56f + ((1.0f - carbonTwill) * 0.12f) + (panels.SeamGroove * 0.22f) - (panels.RivetBump * 0.16f), 0.34f, 0.80f);
        float metallic = Math.Clamp(0.24f + (panels.RivetBump * 0.34f) + ((carbonTwill - 0.5f) * 0.10f), 0.12f, 0.62f);
        return new UnitTexelSample(height, r, g, b, ao, roughness, metallic);
    }

    private static UnitTexelSample SampleUniformCloth(float u, float v)
    {
        float twill = SamplePeriodicTwill(u, v, freq: 20);
        float drape = SamplePeriodicFbm(u, v, 3, 5, 3, 6113u);
        float fibers = SamplePeriodicNoise(u, v, 72, 72, 6131u);
        float stitch = 1.0f - SmoothStep(0.012f, 0.032f, MathF.Abs(u - 0.5f));

        float height = Math.Clamp((twill * 0.42f) + (drape * 0.38f) + (fibers * 0.14f) + (stitch * 0.12f), 0.0f, 1.0f);
        float luma = 0.86f + ((twill - 0.5f) * 0.11f) + ((drape - 0.5f) * 0.14f) - (stitch * 0.06f);
        float r = Math.Clamp(luma, 0.58f, 0.96f);
        float g = Math.Clamp(luma, 0.58f, 0.96f);
        float b = Math.Clamp(luma + 0.01f, 0.59f, 0.97f);

        float ao = Math.Clamp(0.76f + (drape * 0.24f) - (stitch * 0.12f), 0.58f, 1.0f);
        float roughness = Math.Clamp(0.81f - (twill * 0.06f) + ((fibers - 0.5f) * 0.06f), 0.72f, 0.92f);
        return new UnitTexelSample(height, r, g, b, ao, roughness, Metallic: 0.0f);
    }

    private static UnitTexelSample SampleBrushedBrass(float u, float v)
    {
        float brush = SamplePeriodicNoise(u, v, 96, 10, 7103u);
        float sheen = SamplePeriodicFbm(u, v, 4, 4, 2, 7121u);
        float microPolish = SamplePeriodicNoise(u, v, 48, 48, 7151u);

        float grain = (brush * 0.58f) + (sheen * 0.28f) + (microPolish * 0.14f);
        float height = Math.Clamp(0.36f + (grain * 0.50f), 0.0f, 1.0f);

        float luma = 0.89f + ((grain - 0.5f) * 0.16f);
        float r = Math.Clamp(luma + 0.03f, 0.68f, 0.99f);
        float g = Math.Clamp(luma + 0.01f, 0.65f, 0.97f);
        float b = Math.Clamp(luma - 0.04f, 0.58f, 0.92f);

        float ao = Math.Clamp(0.84f + (grain * 0.16f), 0.76f, 1.0f);
        float roughness = Math.Clamp(0.26f + ((1.0f - brush) * 0.12f) + ((1.0f - sheen) * 0.06f), 0.18f, 0.44f);
        float metallic = Math.Clamp(0.92f + ((brush - 0.5f) * 0.08f), 0.84f, 0.98f);
        return new UnitTexelSample(height, r, g, b, ao, roughness, metallic);
    }

    private static UnitTexelSample SampleCarvedStone(float u, float v)
    {
        PanelSample blocks = SamplePeriodicPanels(u, v, cols: 3, rows: 4, seamWidth: 0.042f, includeRivets: false, seed: 8111u);
        float mineral = SamplePeriodicFbm(u, v, 8, 8, 3, 8123u);
        float chisel = SamplePeriodicNoise(u, v, 48, 48, 8147u);

        float height = Math.Clamp(
            0.40f + (mineral * 0.34f) + (chisel * 0.18f) + (blocks.SurfaceMask * 0.12f) - (blocks.SeamGroove * 0.36f),
            0.0f,
            1.0f);

        float grooveMask = 1.0f - blocks.SeamGroove;
        float blockTint = (blocks.PanelHash - 0.5f) * 0.09f * grooveMask;
        float luma = 0.84f + blockTint + (((mineral - 0.5f) * 0.18f) * grooveMask) + (((chisel - 0.5f) * 0.10f) * grooveMask) - (blocks.SeamGroove * 0.24f);
        float r = Math.Clamp(luma + 0.01f, 0.46f, 0.96f);
        float g = Math.Clamp(luma, 0.45f, 0.95f);
        float b = Math.Clamp(luma - 0.01f, 0.44f, 0.94f);

        float ao = Math.Clamp(0.84f + (mineral * 0.14f) - (blocks.SeamGroove * 0.34f), 0.48f, 1.0f);
        float roughness = Math.Clamp(0.84f + (blocks.SeamGroove * 0.10f) - (mineral * 0.08f), 0.72f, 0.96f);
        return new UnitTexelSample(height, r, g, b, ao, roughness, Metallic: 0.02f);
    }
}
