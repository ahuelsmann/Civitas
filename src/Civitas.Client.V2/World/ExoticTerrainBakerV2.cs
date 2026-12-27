using Godot;

namespace Civitas.Client.V2.World;

internal static class ExoticTerrainBakerV2
{
    private readonly record struct CraterSpec(float U, float V, float RadiusWorld, float Depth, float RimHeight, bool HasCentralPeak);

    // Organic, non-grid impact craters with wide radius & depth variety (zero waffle-grid repetition!)
    private static readonly CraterSpec[] MarsCraters =
    [
        new(0.24f, 0.34f, 11.5f, 0.95f, 0.85f, false),
        new(0.68f, 0.28f, 14.0f, 1.15f, 0.95f, true),
        new(0.76f, 0.64f, 9.5f,  0.80f, 0.72f, false),
        new(0.32f, 0.72f, 12.8f, 1.05f, 0.88f, true),
        new(0.14f, 0.54f, 8.2f,  0.68f, 0.62f, false),
        new(0.86f, 0.40f, 10.4f, 0.82f, 0.74f, false),
        new(0.46f, 0.24f, 7.6f,  0.62f, 0.58f, false),
        new(0.58f, 0.78f, 11.0f, 0.88f, 0.78f, false),
    ];

    private static readonly CraterSpec[] MoonCraters =
    [
        new(0.26f, 0.32f, 15.5f, 1.55f, 1.45f, true),
        new(0.70f, 0.36f, 18.0f, 1.75f, 1.65f, true),
        new(0.44f, 0.68f, 14.2f, 1.40f, 1.35f, true),
        new(0.82f, 0.66f, 11.5f, 1.15f, 1.10f, false),
        new(0.18f, 0.66f, 10.0f, 1.05f, 0.98f, false),
        new(0.60f, 0.22f, 9.2f,  0.95f, 0.90f, false),
        new(0.36f, 0.26f, 8.4f,  0.85f, 0.82f, false),
        new(0.74f, 0.78f, 13.0f, 1.25f, 1.18f, true),
    ];

    public static void BakeExoticWorldMacroRegions(
        WorldThemeV2 theme,
        int width,
        int height,
        float worldMinX,
        float worldMaxX,
        float worldMinZ,
        float worldMaxZ,
        Vector2 startXZ,
        float[] heights,
        Color[] biomeWeights0,
        Color[] biomeWeights1)
    {
        switch (theme)
        {
            case WorldThemeV2.Mars:
                BakeMarsMacroRegions(width, height, worldMinX, worldMaxX, worldMinZ, worldMaxZ, startXZ, heights, biomeWeights0, biomeWeights1);
                break;
            case WorldThemeV2.Moon:
                BakeMoonMacroRegions(width, height, worldMinX, worldMaxX, worldMinZ, worldMaxZ, startXZ, heights, biomeWeights0, biomeWeights1);
                break;
            case WorldThemeV2.Exoplanet:
                BakeExoplanetMacroRegions(width, height, worldMinX, worldMaxX, worldMinZ, worldMaxZ, startXZ, heights, biomeWeights0, biomeWeights1);
                break;
        }
    }

    private static void BakeMarsMacroRegions(
        int width,
        int height,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        Vector2 startXZ,
        float[] heights,
        Color[] bw0,
        Color[] bw1)
    {
        // Mars macro-region weights encoded in bw0:
        // R = Bright Ochre Dust Plains, G = Dark Basaltic Plains (Syrtis Major),
        // B = Layered Red Sandstone Mesas/Plateaus, A = Crisp White Polar Ice Caps.
        // bw1.R = Valles Marineris Canyon Rift mask, bw1.G = Rim/cliff highlight.
        Parallel.For(0, height, gz =>
        {
            float v = gz / (float)(height - 1);
            float z = Mathf.Lerp(minZ, maxZ, v);

            for (int gx = 0; gx < width; gx++)
            {
                float u = gx / (float)(width - 1);
                float x = Mathf.Lerp(minX, maxX, u);
                int idx = (gz * width) + gx;

                float dStart = new Vector2(x - startXZ.X, z - startXZ.Y).Length();

                // 1. Broad Dark Basaltic Plains (Syrtis Major): sweeping low-frequency volcanic patches
                // plus a guaranteed Syrtis Major dark basalt lobe west/southwest of the colony for Strategic drama
                float basaltNoise = Fbm((x * 0.026f) + 2.4f, (z * 0.028f) - 1.8f);
                float syrtisLobe = 1.0f - Smoothstep(10.0f, 26.0f, new Vector2(x - (startXZ.X - 24.0f), z - (startXZ.Y + 8.0f)).Length());
                float basaltMask = MathF.Max(Smoothstep(0.46f, 0.64f, basaltNoise), syrtisLobe * 0.92f);

                // 2. Layered Red Sandstone Mesas & Plateaus: flat-topped terraced highlands
                float mesaRaw = Fbm((x * 0.032f) - 7.1f, (z * 0.032f) + 5.3f);
                float eastMesa = 1.0f - Smoothstep(6.0f, 15.0f, new Vector2(x - (startXZ.X + 24.0f), z - (startXZ.Y + 4.0f)).Length());
                float mesaMask = MathF.Max(Smoothstep(0.52f, 0.68f, mesaRaw) * (1.0f - (basaltMask * 0.75f)), eastMesa * 0.90f);
                // Stepped flat-top terrace profile
                float terrace1 = Smoothstep(0.52f, 0.58f, MathF.Max(mesaRaw, eastMesa * 0.75f)) * 2.15f;
                float terrace2 = Smoothstep(0.64f, 0.70f, MathF.Max(mesaRaw, eastMesa * 0.75f)) * 1.75f;
                float mesaElevation = terrace1 + terrace2;

                // 3. Deep Valles Marineris Canyon Rift sweeping gracefully past the colony (visible in Strategic zoom!)
                float canyonCenterZ = startXZ.Y - 19.5f + (MathF.Sin((x - startXZ.X) * 0.042f) * 8.5f) + ((Fbm(x * 0.035f, 1.3f) - 0.5f) * 6.0f);
                float canyonDist = MathF.Abs(z - canyonCenterZ);
                float canyonWidth = 5.4f + (Fbm(x * 0.05f, 4.7f) * 3.8f);
                float canyonT = 1.0f - Smoothstep(canyonWidth * 0.25f, canyonWidth, canyonDist);
                // Keep canyon clear of the immediate colony pad
                float canyonSafe = Smoothstep(10.0f, 16.5f, dStart);
                float canyonMask = canyonT * canyonSafe;

                // 4. Crisp White Polar Ice Caps at North & South latitudes (also a visible northern frost shelf)
                float polarEdge = MathF.Abs(v - 0.5f) * 2.0f; // 0 at equator, 1 at poles
                float polarWarp = (Fbm((x * 0.045f) + 9.2f, (z * 0.045f) - 3.6f) - 0.5f) * 0.14f;
                float polarCapMask = Smoothstep(0.68f, 0.80f, polarEdge + polarWarp);

                // Base undulating ochre plains + organic macro elevation
                float dunes = (Fbm((x * 0.09f) + 4.1f, (z * 0.09f) + 8.3f) - 0.5f) * 0.75f;
                float h = 1.65f + dunes + mesaElevation - (basaltMask * 0.45f) - (canyonMask * 3.15f) + (polarCapMask * 0.55f);

                // Varied organic impact craters (skipping immediate colony clearing)
                if (dStart > 9.5f)
                {
                    h += SampleCraterCluster(x, z, minX, maxX, minZ, maxZ, MarsCraters);
                }

                // Gentle sunlit landing basin for the Mars colony compound
                if (dStart < 13.5f)
                {
                    float flatT = 1.0f - Smoothstep(6.0f, 13.5f, dStart);
                    h = Mathf.Lerp(h, 1.75f, flatT * 0.90f);
                    mesaMask *= 1.0f - (flatT * 0.85f);
                }

                heights[idx] = MathF.Max(-1.85f, h);

                float ochre = MathF.Max(0.05f, 1.0f - basaltMask - (mesaMask * 0.7f) - polarCapMask);
                float sum = ochre + basaltMask + mesaMask + polarCapMask;
                bw0[idx] = new Color(ochre / sum, basaltMask / sum, mesaMask / sum, polarCapMask / sum);
                bw1[idx] = new Color(canyonMask, Smoothstep(2.2f, 4.4f, h), 0f, 1f);
            }
        });
    }

    private static void BakeMoonMacroRegions(
        int width,
        int height,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        Vector2 startXZ,
        float[] heights,
        Color[] bw0,
        Color[] bw1)
    {
        // Moon macro-region weights in bw0:
        // R = Bright Silver Crater Highlands, G = Dark Basaltic Maria (Mare Tranquillitatis),
        // B = Ejecta Rays / Bright Rim Dust, A = Deep Shadowed Crater Floor.
        Parallel.For(0, height, gz =>
        {
            float v = gz / (float)(height - 1);
            float z = Mathf.Lerp(minZ, maxZ, v);

            for (int gx = 0; gx < width; gx++)
            {
                float u = gx / (float)(width - 1);
                float x = Mathf.Lerp(minX, maxX, u);
                int idx = (gz * width) + gx;

                float dStart = new Vector2(x - startXZ.X, z - startXZ.Y).Length();

                // Large dark basaltic Maria basins
                float mariaNoise = Fbm((x * 0.020f) + 6.2f, (z * 0.022f) - 4.1f);
                float mariaMask = Smoothstep(0.46f, 0.63f, mariaNoise);

                float highlandDetail = (Fbm((x * 0.075f) - 2.3f, (z * 0.075f) + 9.4f) - 0.5f) * 1.15f;
                float h = Mathf.Lerp(2.65f + highlandDetail, 1.10f + (highlandDetail * 0.22f), mariaMask);

                float craterDelta = dStart > 9.5f
                    ? SampleCraterCluster(x, z, minX, maxX, minZ, maxZ, MoonCraters)
                    : 0f;
                h += craterDelta;

                if (dStart < 12.5f)
                {
                    float flatT = 1.0f - Smoothstep(5.5f, 12.5f, dStart);
                    h = Mathf.Lerp(h, 1.55f, flatT * 0.88f);
                }

                heights[idx] = MathF.Max(0.25f, h);

                float ejecta = Smoothstep(0.35f, 1.10f, craterDelta);
                float highland = MathF.Max(0.05f, 1.0f - mariaMask);
                float sum = highland + mariaMask + (ejecta * 0.6f);
                bw0[idx] = new Color(highland / sum, mariaMask / sum, (ejecta * 0.6f) / sum, Smoothstep(0.8f, 0.35f, h));
                bw1[idx] = new Color(ejecta, 0f, 0f, 1f);
            }
        });
    }

    private static void BakeExoplanetMacroRegions(
        int width,
        int height,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        Vector2 startXZ,
        float[] heights,
        Color[] bw0,
        Color[] bw1)
    {
        // Exoplanet 4 contrasting alien biomes in bw0:
        // R = Bioluminescent Turquoise Spore-Coasts,
        // G = Amethyst / Magenta Crystal Highlands,
        // B = Dark Obsidian Volcanic Ridges,
        // A = Warm Golden-Amber Thermal / Coral Plains.
        Parallel.For(0, height, gz =>
        {
            float v = gz / (float)(height - 1);
            float z = Mathf.Lerp(minZ, maxZ, v);

            for (int gx = 0; gx < width; gx++)
            {
                float u = gx / (float)(width - 1);
                float x = Mathf.Lerp(minX, maxX, u);
                int idx = (gz * width) + gx;

                float h = heights[idx];
                float dStart = new Vector2(x - startXZ.X, z - startXZ.Y).Length();

                float ridgeN = Fbm((x * 0.028f) + 3.7f, (z * 0.028f) - 6.1f);
                float obsidianN = Fbm((x * 0.024f) - 8.4f, (z * 0.024f) + 4.9f);
                float thermalN = Fbm((x * 0.022f) + 12.1f, (z * 0.022f) + 7.3f);

                float amethystMask = Smoothstep(0.52f, 0.68f, ridgeN) * Smoothstep(0.75f, 1.80f, h);
                float obsidianMask = Smoothstep(0.54f, 0.72f, obsidianN) * Smoothstep(1.35f, 2.85f, h);
                float thermalMask = Smoothstep(0.50f, 0.67f, thermalN) * (1.0f - (amethystMask * 0.65f)) * (1.0f - (obsidianMask * 0.70f));

                if (amethystMask > 0.05f && dStart > 14.5f)
                {
                    h += amethystMask * 1.45f;
                }

                // Generous flat coastal clearing around all 3 colony domes (zero mountain-slope clipping!)
                if (dStart < 14.5f)
                {
                    float flatT = 1.0f - Smoothstep(7.5f, 14.5f, dStart);
                    h = Mathf.Lerp(h, 1.42f, flatT * 0.94f);
                    amethystMask *= 1.0f - (flatT * 0.85f);
                    obsidianMask *= 1.0f - (flatT * 0.90f);
                }

                heights[idx] = h;

                float turquoise = MathF.Max(0.08f, 1.0f - (amethystMask * 0.78f) - (obsidianMask * 0.78f) - (thermalMask * 0.82f));
                float sum = turquoise + amethystMask + obsidianMask + thermalMask;
                bw0[idx] = new Color(turquoise / sum, amethystMask / sum, obsidianMask / sum, thermalMask / sum);
                bw1[idx] = new Color(amethystMask, thermalMask, 0f, 1f);
            }
        });
    }

    private static float SampleCraterCluster(
        float x,
        float z,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        CraterSpec[] craters)
    {
        float delta = 0f;
        for (int i = 0; i < craters.Length; i++)
        {
            CraterSpec c = craters[i];
            float cx = Mathf.Lerp(minX, maxX, c.U);
            float cz = Mathf.Lerp(minZ, maxZ, c.V);
            float dx = x - cx;
            float dz = z - cz;
            float distSq = (dx * dx) + (dz * dz);
            float outer = c.RadiusWorld * 1.35f;
            if (distSq > outer * outer) continue;

            float r = MathF.Sqrt(distSq);
            float t = r / c.RadiusWorld;
            float rim = MathF.Exp(-MathF.Pow((t - 0.92f) / 0.19f, 2f)) * c.RimHeight;
            float bowl = (1f - Smoothstep(0.0f, 0.85f, t)) * c.Depth;
            float peak = c.HasCentralPeak ? MathF.Exp(-MathF.Pow(t / 0.16f, 2f)) * (c.Depth * 0.55f) : 0f;
            delta += rim - bowl + peak;
        }

        return delta;
    }

    private static float Smoothstep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    private static float Fbm(float x, float z)
    {
        float v = 0f;
        v += 0.55f * ValueNoise(x, z);
        v += 0.28f * ValueNoise((x * 2.04f) + 13.7f, (z * 2.04f) - 8.2f);
        v += 0.17f * ValueNoise((x * 4.09f) - 5.1f, (z * 4.09f) + 19.4f);
        return v;
    }

    private static float ValueNoise(float x, float z)
    {
        int ix = (int)MathF.Floor(x);
        int iz = (int)MathF.Floor(z);
        float fx = x - ix;
        float fz = z - iz;
        fx = fx * fx * (3f - (2f * fx));
        fz = fz * fz * (3f - (2f * fz));

        float a = Hash(ix, iz);
        float b = Hash(ix + 1, iz);
        float c = Hash(ix, iz + 1);
        float d = Hash(ix + 1, iz + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
    }

    private static float Hash(int x, int z)
    {
        uint h = (uint)((x * 374761393) + (z * 668265263));
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777216f;
    }
}
