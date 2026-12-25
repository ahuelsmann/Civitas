using Godot;

namespace Civitas.Client;

internal static partial class CelestialBodyPbrTextureFactory
{
    private readonly record struct BodyTexel(Color Albedo, float Height, float Roughness, Color Emission);

    private static BodyTexel SampleEarthTexel(float sx, float sy, float sz, uint seed)
    {
        float pShift = (seed & 0xFFu) * 0.037f;
        float qx = (sx * 2.35f) + pShift;
        float qy = (sy * 2.35f) - (pShift * 0.6f);
        float qz = (sz * 2.35f) + (pShift * 0.4f);

        float wx = Fbm3D(qx + 1.7f, qy + 9.2f, qz + 3.4f, 2, seed ^ 0x1111u) - 0.5f;
        float wy = Fbm3D(qx + 8.3f, qy + 2.8f, qz + 6.1f, 2, seed ^ 0x2222u) - 0.5f;
        float wz = Fbm3D(qx + 4.9f, qy + 5.7f, qz + 1.3f, 2, seed ^ 0x3333u) - 0.5f;

        float macro = Fbm3D(qx + (wx * 1.15f), qy + (wy * 1.15f), qz + (wz * 1.15f), 4, seed ^ 0x4444u);
        float detail = Fbm3D((sx * 8.5f) + 3.1f, (sy * 8.5f) + 7.4f, (sz * 8.5f) + 2.2f, 3, seed ^ 0x5555u);
        float ridge = Ridged3D((sx * 6.2f) + (wx * 1.4f), (sy * 6.2f) + (wy * 1.4f), (sz * 6.2f) + (wz * 1.4f), 3, seed ^ 0x6666u);
        float moisture = Fbm3D((sx * 3.8f) + 12.1f, (sy * 3.8f) + 4.7f, (sz * 3.8f) + 9.3f, 2, seed ^ 0x7777u);

        float elev = (macro * 0.78f) + (detail * 0.22f);
        float absLat = MathF.Abs(sy);
        float polarLine = 0.885f + ((detail - 0.5f) * 0.07f);
        bool isPolarIce = absLat > polarLine;

        Color deepOcean = Color.FromHtml("#0B2E6B");
        Color midOcean = Color.FromHtml("#154C9C");
        Color shelfTurquoise = Color.FromHtml("#189CB8");
        Color sandCoast = Color.FromHtml("#D8C38A");
        Color lushForest = Color.FromHtml("#237E42");
        Color savannaOlive = Color.FromHtml("#6E9B3A");
        Color desertOchre = Color.FromHtml("#C7A35B");
        Color mountainRock = Color.FromHtml("#7C7469");
        Color snowPeak = Color.FromHtml("#F2F7FC");

        if (isPolarIce)
        {
            float iceEdge = SmoothStep(polarLine, polarLine + 0.06f, absLat);
            Color iceCol = LerpColor(Color.FromHtml("#CBE6F8"), snowPeak, iceEdge);
            return new BodyTexel(iceCol, 0.52f + (detail * 0.08f), 0.36f, Colors.Black);
        }

        const float seaLevel = 0.515f;
        if (elev < seaLevel)
        {
            float shelfT = SmoothStep(seaLevel - 0.08f, seaLevel, elev);
            float midT = SmoothStep(seaLevel - 0.22f, seaLevel - 0.04f, elev);
            Color oceanCol = LerpColor(deepOcean, midOcean, midT);
            oceanCol = LerpColor(oceanCol, shelfTurquoise, shelfT * 0.92f);
            float waveMicro = (detail - 0.5f) * 0.004f;
            float rough = 0.21f + (shelfT * 0.12f);
            return new BodyTexel(oceanCol, 0.45f + waveMicro, rough, Colors.Black);
        }

        float landHeight = Math.Clamp((elev - seaLevel) / (1.0f - seaLevel), 0.0f, 1.0f);
        float mountainFactor = SmoothStep(0.30f, 0.72f, landHeight + (ridge * 0.35f));
        float aridBelt = MathF.Exp(-MathF.Pow((absLat - 0.34f) / 0.19f, 2.0f)) * SmoothStep(0.42f, 0.68f, 1.0f - moisture);

        Color biome = LerpColor(lushForest, savannaOlive, SmoothStep(0.38f, 0.72f, moisture));
        biome = LerpColor(biome, desertOchre, aridBelt * 0.88f);
        float beachMask = 1.0f - SmoothStep(0.0f, 0.055f, landHeight);
        biome = LerpColor(biome, sandCoast, beachMask * 0.72f);

        Color rocky = LerpColor(biome, mountainRock, mountainFactor * 0.85f);
        float snowLine = SmoothStep(0.64f, 0.86f, (landHeight * 0.75f) + (ridge * 0.45f) + (absLat * 0.24f));
        Color finalAlbedo = LerpColor(rocky, snowPeak, snowLine);

        float finalHeight = 0.47f + (landHeight * 0.28f) + (mountainFactor * ridge * 0.22f);
        float finalRough = 0.76f + (mountainFactor * 0.14f) - (snowLine * 0.38f);
        return new BodyTexel(finalAlbedo, finalHeight, Math.Clamp(finalRough, 0.25f, 0.94f), Colors.Black);
    }

    private static BodyTexel SampleMoonTexel(float sx, float sy, float sz, uint seed, CraterSpec[] craters)
    {
        float mareNoise = Fbm3D((sx * 2.1f) + 3.2f, (sy * 2.1f) + 6.8f, (sz * 2.1f) + 1.4f, 4, seed ^ 0x1A2Bu);
        float detail = Fbm3D((sx * 11.0f) + 4.4f, (sy * 11.0f) + 9.1f, (sz * 11.0f) + 2.7f, 4, seed ^ 0x3C4Du);
        float micro = Ridged3D((sx * 22.0f) + 1.1f, (sy * 22.0f) + 5.5f, (sz * 22.0f) + 8.9f, 3, seed ^ 0x5E6Fu);

        (float craterH, float rimHighlight, float ejectaRay) = EvaluateCraterField(sx, sy, sz, craters);

        float highlandMask = SmoothStep(0.42f, 0.62f, mareNoise + ((detail - 0.5f) * 0.12f));
        Color mareDark = Color.FromHtml("#4A5260");
        Color mareMid = Color.FromHtml("#646E7E");
        Color highlandMid = Color.FromHtml("#B3BCC9");
        Color highlandBright = Color.FromHtml("#DFE5EE");

        Color baseCol = LerpColor(
            LerpColor(mareDark, mareMid, detail),
            LerpColor(highlandMid, highlandBright, (detail * 0.6f) + (micro * 0.4f)),
            highlandMask);

        // Darken deep crater floors subtly, brighten raised rims and ray ejecta.
        float bowlShade = Math.Clamp(-craterH * 2.4f, 0.0f, 1.0f);
        baseCol = LerpColor(baseCol, mareDark, bowlShade * 0.42f);
        baseCol = LerpColor(baseCol, Color.FromHtml("#EEF3FA"), Math.Clamp((rimHighlight * 0.55f) + (ejectaRay * 0.48f), 0.0f, 0.85f));

        float height = 0.50f + (highlandMask * 0.08f) + (craterH * 0.42f) + ((detail - 0.5f) * 0.05f) + ((micro - 0.5f) * 0.035f);
        float rough = 0.78f + (highlandMask * 0.12f) + (rimHighlight * 0.06f);
        return new BodyTexel(baseCol, height, Math.Clamp(rough, 0.72f, 0.96f), Colors.Black);
    }

    private static BodyTexel SampleMarsTexel(float sx, float sy, float sz, uint seed, CraterSpec[] craters)
    {
        float basalt = Fbm3D((sx * 2.5f) + 4.1f, (sy * 2.5f) + 2.3f, (sz * 2.5f) + 7.7f, 4, seed ^ 0xA11u);
        float dust = Fbm3D((sx * 8.2f) + 1.9f, (sy * 8.2f) + 6.4f, (sz * 8.2f) + 3.8f, 4, seed ^ 0xB22u);
        float ridge = Ridged3D((sx * 5.6f) + 7.2f, (sy * 5.6f) + 3.1f, (sz * 5.6f) + 9.4f, 3, seed ^ 0xC33u);
        (float craterH, float rimHighlight, _) = EvaluateCraterField(sx, sy, sz, craters);

        // Equatorial Marineris-style canyon scar.
        float canyonBand = MathF.Exp(-MathF.Pow((sy + (0.08f * MathF.Sin(sx * 4.0f))) / 0.085f, 2.0f)) *
                           SmoothStep(0.15f, 0.65f, sx);
        float canyonTrench = canyonBand * SmoothStep(0.38f, 0.68f, ridge);

        Color rustLight = Color.FromHtml("#E4824E");
        Color rustMid = Color.FromHtml("#C45229");
        Color syrtisDark = Color.FromHtml("#6E2D1E");
        Color iceCap = Color.FromHtml("#F4F7FA");

        Color col = LerpColor(syrtisDark, rustMid, SmoothStep(0.34f, 0.66f, basalt));
        col = LerpColor(col, rustLight, SmoothStep(0.45f, 0.85f, dust));
        col = LerpColor(col, Color.FromHtml("#8F3B22"), Math.Clamp(canyonTrench * 0.85f, 0.0f, 1.0f));
        col = LerpColor(col, Color.FromHtml("#EDA87E"), rimHighlight * 0.35f);

        float polar = SmoothStep(0.89f, 0.945f, MathF.Abs(sy) + ((dust - 0.5f) * 0.05f));
        col = LerpColor(col, iceCap, polar);

        float height = 0.50f + (dust * 0.12f) + (ridge * 0.12f) + (craterH * 0.34f) - (canyonTrench * 0.24f);
        float rough = 0.88f - (polar * 0.44f);
        return new BodyTexel(col, height, rough, Colors.Black);
    }

    private static BodyTexel SampleGasOrIceGiantTexel(
        float sx,
        float sy,
        float sz,
        uint seed,
        int modeVariant,
        bool hasRings)
    {
        float swirl = Fbm3D((sx * 3.4f) + 2.1f, (sy * 7.5f) + 4.3f, (sz * 3.4f) + 6.7f, 4, seed ^ 0x9911u);
        float fine = Fbm3D((sx * 9.0f) + 5.2f, (sy * 14.0f) + 1.8f, (sz * 9.0f) + 8.4f, 3, seed ^ 0x9922u);
        float eddy = Ridged3D((sx * 6.5f) + (swirl * 1.6f), (sy * 10.5f), (sz * 6.5f) + (fine * 1.2f), 3, seed ^ 0x9933u);

        float warpedLat = sy + ((swirl - 0.5f) * 0.11f) + ((fine - 0.5f) * 0.035f);

        if (modeVariant == 2)
        {
            // Uranus: silky pale cyan-aquamarine bands
            float band = 0.5f + (0.5f * MathF.Sin(warpedLat * 14.0f));
            Color cA = Color.FromHtml("#C8FAFE");
            Color cB = Color.FromHtml("#62DBE8");
            Color cC = Color.FromHtml("#1B96B2");
            Color col = LerpColor(cC, cB, band);
            col = LerpColor(col, cA, SmoothStep(0.52f, 0.92f, (band * 0.6f) + (MathF.Abs(sy) * 0.45f)));
            return new BodyTexel(col, 0.50f + (swirl * 0.02f), 0.46f, Colors.Black);
        }

        if (modeVariant == 5)
        {
            // Neptune: deep cobalt supersonic belts + bright methane cirrus streaks + dark vortex
            float band = 0.5f + (0.5f * MathF.Sin(warpedLat * 19.0f));
            float cirrus = SmoothStep(0.68f, 0.88f, fine + (eddy * 0.25f)) * (1.0f - MathF.Abs(sy));
            float spotD = MathF.Sqrt(((sx - 0.72f) * (sx - 0.72f)) + ((sy + 0.22f) * (sy + 0.22f) * 2.2f) + ((sz - 0.65f) * (sz - 0.65f)));
            float darkSpot = 1.0f - SmoothStep(0.08f, 0.22f, spotD);

            Color col = LerpColor(Color.FromHtml("#1A357E"), Color.FromHtml("#2B66E8"), band);
            col = LerpColor(col, Color.FromHtml("#68ACFC"), SmoothStep(0.55f, 0.95f, band * swirl * 1.6f));
            col = LerpColor(col, Color.FromHtml("#0F1D4D"), darkSpot * 0.75f);
            col = LerpColor(col, Color.FromHtml("#E0F2FE"), cirrus * 0.65f);
            return new BodyTexel(col, 0.50f + (eddy * 0.03f), 0.44f, Colors.Black);
        }

        if (hasRings)
        {
            // Saturn: pale champagne-gold & butterscotch zonal bands
            float band = 0.5f + (0.5f * MathF.Sin(warpedLat * 24.0f));
            float subBand = 0.5f + (0.5f * MathF.Cos(warpedLat * 46.0f + (fine * 2.0f)));
            Color col = LerpColor(Color.FromHtml("#B87E3C"), Color.FromHtml("#E2BA72"), band);
            col = LerpColor(col, Color.FromHtml("#FAF0CA"), SmoothStep(0.45f, 0.92f, (band * 0.65f) + (subBand * 0.35f)));
            col = LerpColor(col, Color.FromHtml("#8F6E4A"), SmoothStep(0.76f, 0.94f, MathF.Abs(sy)) * 0.55f);
            return new BodyTexel(col, 0.50f + (band * 0.025f), 0.54f, Colors.Black);
        }

        // Jupiter: multi-belt ochre/cream/sienna clouds + festoons + Great Red Spot
        float jBand = 0.5f + (0.5f * MathF.Sin(warpedLat * 22.0f));
        float jFine = 0.5f + (0.5f * MathF.Cos((warpedLat * 48.0f) - (swirl * 3.8f)));
        Color beltDark = Color.FromHtml("#8A3D1C");
        Color beltWarm = Color.FromHtml("#D88943");
        Color zoneCream = Color.FromHtml("#F5E7C8");
        Color polarSlate = Color.FromHtml("#767D87");

        Color jCol = LerpColor(beltDark, beltWarm, SmoothStep(0.15f, 0.58f, (jBand * 0.72f) + (jFine * 0.28f)));
        jCol = LerpColor(jCol, zoneCream, SmoothStep(0.54f, 0.88f, (jBand * 0.65f) + (eddy * 0.35f)));
        jCol = LerpColor(jCol, polarSlate, SmoothStep(0.72f, 0.94f, MathF.Abs(sy)) * 0.75f);

        float grsDx = sx - 0.76f;
        float grsDy = (sy + 0.25f) * 1.95f;
        float grsDz = sz - 0.59f;
        float grsDist = MathF.Sqrt((grsDx * grsDx) + (grsDy * grsDy) + (grsDz * grsDz));
        if (grsDist < 0.26f)
        {
            float spotMask = 1.0f - SmoothStep(0.06f, 0.24f, grsDist);
            float swirlRing = 0.5f + (0.5f * MathF.Sin((grsDist * 42.0f) + (swirl * 4.0f)));
            Color grsCol = LerpColor(Color.FromHtml("#B83B22"), Color.FromHtml("#E66F45"), swirlRing);
            jCol = LerpColor(jCol, grsCol, spotMask * 0.90f);
        }

        return new BodyTexel(jCol, 0.50f + (eddy * 0.03f) + (jFine * 0.015f), 0.52f, Colors.Black);
    }

    private static BodyTexel SampleThemedGasGiantTexel(
        float sx,
        float sy,
        float sz,
        uint seed,
        PlanetVisualTheme theme)
    {
        float swirl = Fbm3D((sx * 3.4f) + 2.1f, (sy * 7.5f) + 4.3f, (sz * 3.4f) + 6.7f, 4, seed ^ 0xA811u);
        float fine = Fbm3D((sx * 9.0f) + 5.2f, (sy * 14.0f) + 1.8f, (sz * 9.0f) + 8.4f, 3, seed ^ 0xA822u);
        float eddy = Ridged3D((sx * 6.5f) + (swirl * 1.6f), sy * 10.5f, (sz * 6.5f) + (fine * 1.2f), 3, seed ^ 0xA833u);

        float warpedLat = sy + ((swirl - 0.5f) * 0.12f) + ((fine - 0.5f) * 0.035f);
        float band = 0.5f + (0.5f * MathF.Sin(warpedLat * 20.0f));
        float fineBand = 0.5f + (0.5f * MathF.Cos((warpedLat * 42.0f) - (swirl * 3.2f)));

        Color col = LerpColor(theme.SphereAccent, theme.SphereSecondary, SmoothStep(0.16f, 0.56f, band));
        col = LerpColor(col, theme.SpherePrimary, SmoothStep(0.46f, 0.90f, (band * 0.68f) + (fineBand * 0.32f)));

        float sdx = sx - 0.76f;
        float sdy = (sy + 0.24f) * 1.90f;
        float sdz = sz - 0.60f;
        float spotDist = MathF.Sqrt((sdx * sdx) + (sdy * sdy) + (sdz * sdz));
        if (spotDist < 0.26f)
        {
            float spotMask = 1.0f - SmoothStep(0.06f, 0.24f, spotDist);
            col = LerpColor(col, theme.SphereGlow, spotMask * 0.75f);
        }

        return new BodyTexel(col, 0.50f + (eddy * 0.03f) + (fineBand * 0.015f), 0.50f, Colors.Black);
    }

    private static BodyTexel SampleVenusTexel(float sx, float sy, float sz, uint seed)
    {
        float chevron = (sx * 1.5f) - (MathF.Abs(sy) * 2.2f);
        float swirl = Fbm3D((sx * 3.8f) + chevron, (sy * 4.5f), (sz * 3.8f) - chevron, 4, seed ^ 0x44A1u);
        float detail = Fbm3D((sx * 8.5f) + (swirl * 1.8f), (sy * 8.5f), (sz * 8.5f) - (swirl * 1.5f), 3, seed ^ 0x44B2u);
        float band = 0.5f + (0.5f * MathF.Sin((sy * 12.0f) + (swirl * 5.0f)));

        Color amberDeep = Color.FromHtml("#9C4B16");
        Color amberMid = Color.FromHtml("#DF8E2B");
        Color creamTop = Color.FromHtml("#F9DE96");
        Color col = LerpColor(amberDeep, amberMid, SmoothStep(0.18f, 0.65f, (band * 0.55f) + (detail * 0.45f)));
        col = LerpColor(col, creamTop, SmoothStep(0.55f, 0.92f, detail));
        return new BodyTexel(col, 0.50f + (swirl * 0.04f), 0.58f, Colors.Black);
    }

    private static BodyTexel SampleSunTexel(float sx, float sy, float sz, uint seed, Color warm, Color mid, Color bright)
    {
        float cell = Ridged3D(sx * 9.5f, sy * 9.5f, sz * 9.5f, 4, seed ^ 0x7711u);
        float gran = Fbm3D(sx * 18.0f, sy * 18.0f, sz * 18.0f, 3, seed ^ 0x7722u);
        float spotNoise = Fbm3D((sx * 4.2f) + 2.5f, (sy * 4.2f) + 6.1f, (sz * 4.2f) + 3.7f, 3, seed ^ 0x7733u);

        float plasma = (cell * 0.62f) + (gran * 0.38f);
        Color col = plasma < 0.42f
            ? LerpColor(warm, mid, plasma / 0.42f)
            : LerpColor(mid, bright, (plasma - 0.42f) / 0.58f);
        float sunspot = SmoothStep(0.68f, 0.80f, spotNoise) * (1.0f - SmoothStep(0.55f, 0.85f, MathF.Abs(sy)));
        col = LerpColor(col, warm.Darkened(0.38f), sunspot * 0.55f);
        return new BodyTexel(col, 0.50f, 0.35f, col);
    }

    private static BodyTexel SampleExoticThemeTexel(
        float sx,
        float sy,
        float sz,
        uint seed,
        PlanetVisualTheme theme,
        CraterSpec[] craters)
    {
        float pShift = (seed & 0xFFu) * 0.047f;
        float px = (sx * 2.8f) + pShift;
        float py = (sy * 2.8f) + (pShift * 0.61f);
        float pz = (sz * 2.8f) - (pShift * 0.37f);

        float macro = Fbm3D(px, py, pz, 4, seed ^ 0xE11u);
        float detail = Fbm3D((px * 2.4f) + 3.1f, (py * 2.4f) + 7.9f, (pz * 2.4f) + 1.7f, 4, seed ^ 0xE22u);
        float ridge = Ridged3D((sx * 4.5f) + pShift, (sy * 4.5f) + pShift, (sz * 4.5f) - pShift, 4, seed ^ 0xE33u);

        Color primary = theme.SpherePrimary;
        Color secondary = theme.SphereSecondary;
        Color accent = theme.SphereAccent;
        Color glow = theme.SphereGlow;

        switch (theme.SphereMode)
        {
            case SphereShaderMode.GasBands:
                return SampleThemedGasGiantTexel(sx, sy, sz, seed, theme);

            case SphereShaderMode.DesertMars:
                {
                    (float craterH, float rim, _) = EvaluateCraterField(sx, sy, sz, craters);
                    float plains = Math.Clamp((macro * 0.68f) + (detail * 0.32f), 0.0f, 1.0f);
                    Color col = LerpColor(secondary, primary, SmoothStep(0.32f, 0.72f, plains));
                    col = LerpColor(col, accent, SmoothStep(0.76f, 0.90f, MathF.Abs(sy) + ((detail - 0.5f) * 0.08f)));
                    col = LerpColor(col, accent, rim * 0.28f);
                    return new BodyTexel(col, 0.50f + (detail * 0.10f) + (craterH * 0.30f), 0.88f, Colors.Black);
                }

            case SphereShaderMode.OceanArchipelago:
                {
                    float hv = (macro * 0.65f) + (detail * 0.35f);
                    float isLand = SmoothStep(0.51f, 0.58f, hv);
                    float shallow = SmoothStep(0.42f, 0.52f, hv);
                    Color sea = LerpColor(primary, glow, shallow * 0.85f);
                    Color land = LerpColor(secondary, secondary.Darkened(0.28f), SmoothStep(0.58f, 0.84f, hv));
                    Color col = LerpColor(sea, land, isLand);
                    float polar = SmoothStep(0.79f, 0.90f, MathF.Abs(sy) + ((detail - 0.5f) * 0.08f));
                    col = LerpColor(col, accent, polar);
                    float h = 0.45f + (isLand * (0.12f + (ridge * 0.18f)));
                    float rough = 0.25f + (isLand * 0.52f) - (polar * 0.25f);
                    return new BodyTexel(col, h, Math.Clamp(rough, 0.22f, 0.88f), Colors.Black);
                }

            case SphereShaderMode.LavaMagma:
                {
                    float crust = SmoothStep(0.36f, 0.56f, macro);
                    float crack = SmoothStep(0.58f, 0.86f, ridge);
                    float lavaMask = MathF.Max(1.0f - crust, crack * 0.90f);
                    Color rock = LerpColor(primary, secondary, SmoothStep(0.45f, 0.85f, detail));
                    Color magma = LerpColor(accent, glow, SmoothStep(0.50f, 0.92f, detail + (crack * 0.35f)));
                    Color col = LerpColor(rock, magma, lavaMask);
                    return new BodyTexel(col, 0.46f + (crust * 0.16f) + (ridge * 0.10f), 0.84f - (lavaMask * 0.50f), magma * (lavaMask * 1.35f));
                }

            case SphereShaderMode.CryoIceRifts:
                {
                    float riftA = 1.0f - SmoothStep(0.02f, 0.14f, MathF.Abs(MathF.Sin((sx * 5.2f) + (sy * 4.8f) + (macro * 2.6f))));
                    float riftB = 1.0f - SmoothStep(0.02f, 0.12f, MathF.Abs(MathF.Cos((sz * 6.0f) - (sy * 4.1f) + (detail * 2.4f))));
                    float fracture = Math.Clamp(MathF.Max(riftA, riftB), 0.0f, 1.0f);
                    Color sheet = LerpColor(secondary, primary, SmoothStep(0.32f, 0.74f, macro));
                    Color col = LerpColor(sheet, accent, fracture * 0.90f);
                    return new BodyTexel(col, 0.54f - (fracture * 0.16f) + (detail * 0.04f), 0.32f + (fracture * 0.16f), glow * (fracture * 0.38f));
                }

            case SphereShaderMode.CrystalSulfur:
                {
                    float crystalBelt = SmoothStep(0.46f, 0.78f, (ridge * 0.68f) + (detail * 0.32f));
                    Color dunes = LerpColor(primary, accent * 0.85f, SmoothStep(0.30f, 0.78f, macro));
                    Color crystal = LerpColor(secondary, glow, SmoothStep(0.52f, 0.92f, detail + (ridge * 0.25f)));
                    Color col = LerpColor(dunes, crystal, crystalBelt);
                    return new BodyTexel(col, 0.48f + (crystalBelt * ridge * 0.28f), 0.76f - (crystalBelt * 0.54f), glow * (crystalBelt * 0.34f));
                }

            case SphereShaderMode.BioAlien:
                {
                    float continent = SmoothStep(0.44f, 0.54f, macro);
                    float bioSpots = SmoothStep(0.62f, 0.84f, detail) * continent;
                    Color sea = LerpColor(primary, glow * 0.85f, SmoothStep(0.32f, 0.46f, macro));
                    Color jungle = LerpColor(secondary * 0.72f, secondary, SmoothStep(0.48f, 0.82f, detail));
                    Color col = LerpColor(sea, jungle, continent);
                    col = LerpColor(col, accent, bioSpots * 0.82f);
                    float emit = (bioSpots * 1.10f) + ((1.0f - continent) * 0.14f);
                    return new BodyTexel(col, 0.46f + (continent * (0.14f + (ridge * 0.12f))), 0.30f + (continent * 0.44f), glow * emit);
                }

            case SphereShaderMode.VolcanicIo:
                {
                    float caldera = SmoothStep(0.66f, 0.88f, (ridge * 0.55f) + (detail * 0.45f));
                    Color sulfur = LerpColor(secondary, primary, SmoothStep(0.30f, 0.74f, macro));
                    Color magma = LerpColor(accent, glow, detail);
                    Color col = LerpColor(sulfur, magma, caldera);
                    return new BodyTexel(col, 0.50f + (detail * 0.12f) - (caldera * 0.10f), 0.78f - (caldera * 0.42f), accent * (caldera * 1.25f));
                }

            default:
                {
                    (float craterH, float rim, float ray) = EvaluateCraterField(sx, sy, sz, craters);
                    float mare = SmoothStep(0.36f, 0.62f, macro);
                    Color col = LerpColor(secondary, primary, mare);
                    col = LerpColor(col, accent, Math.Clamp((rim * 0.58f) + (ray * 0.40f), 0.0f, 0.85f));
                    return new BodyTexel(col, 0.50f + (detail * 0.07f) + (craterH * 0.38f), 0.88f, Colors.Black);
                }
        }
    }
}
