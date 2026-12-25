using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class ContinuousTerrainField
{
    private (float BedY, Color Color, Color Weights0, Color Weights1, Color Weights2) EvaluateLunarField(
        float wx,
        float wz,
        float baseLandY,
        Color baseLandCol,
        float rollingNoise,
        float hillsN,
        float dunesN)
    {
        // Smooth dark basalt Maria basins (~45%) vs undulating bright silver-grey Regolith highlands (~45%) & uplands (~10%).
        float mareMask = SmoothStep(0.28f, 0.78f, dunesN);
        float highlandRolling = (rollingNoise - 0.48f) * (0.20f * (1.0f - (0.72f * mareMask)));
        float mareBasinDip = mareMask * 0.16f;
        float uplandLift = hillsN * 0.24f;

        float craterDeltaY = 0.0f;
        float craterTint = 0.0f;

        // Three periodic cellular crater layers: large basin craters, medium Copernicus-style craters, and small pockmarks.
        SampleLunarCraterLayer(wx, wz, targetCellSize: 7.4f * _hexRadius, depthScale: 0.28f, rimScale: 0.15f, spawnChance: 0.62f, allowCentralPeak: true, layerSalt: 0x101u, ref craterDeltaY, ref craterTint);
        SampleLunarCraterLayer(wx, wz, targetCellSize: 3.7f * _hexRadius, depthScale: 0.17f, rimScale: 0.095f, spawnChance: 0.64f, allowCentralPeak: true, layerSalt: 0x202u, ref craterDeltaY, ref craterTint);
        SampleLunarCraterLayer(wx, wz, targetCellSize: 1.85f * _hexRadius, depthScale: 0.09f, rimScale: 0.050f, spawnChance: 0.50f, allowCentralPeak: false, layerSalt: 0x303u, ref craterDeltaY, ref craterTint);

        float bedY = MathF.Max(0.06f, baseLandY + 0.32f + highlandRolling - mareBasinDip + uplandLift + craterDeltaY);

        Color mareColor = _visualTheme.Archetype switch
        {
            PlanetVisualArchetype.DesertMoon => Color.FromHtml("#9E5B2E"),
            PlanetVisualArchetype.BasaltMoon => Color.FromHtml("#1E2430"),
            _ => Color.FromHtml("#3C4452"),
        };
        Color highlandColor = _visualTheme.Archetype switch
        {
            PlanetVisualArchetype.DesertMoon => Color.FromHtml("#D49556"),
            PlanetVisualArchetype.BasaltMoon => Color.FromHtml("#828E9E"),
            _ => Color.FromHtml("#A5ADB9"),
        };
        Color blendedColor = baseLandCol.Lerp(mareColor, mareMask * 0.65f);
        blendedColor = blendedColor.Lerp(highlandColor, SmoothStep(0.25f, 0.80f, hillsN) * 0.40f);

        float grain = (rollingNoise - 0.5f) * 0.055f;
        float shift = grain + craterTint;
        Color finalColor = new(
            Math.Clamp(blendedColor.R + shift, 0.06f, 0.90f),
            Math.Clamp(blendedColor.G + shift, 0.06f, 0.90f),
            Math.Clamp(blendedColor.B + (shift * 1.03f), 0.07f, 0.92f),
            1.0f);

        (Color w0, Color w1, Color w2) = BuildLunarBiomeWeights(_visualTheme.Archetype, hillsN, mareMask, craterTint);
        return (bedY, finalColor, w0, w1, w2);
    }

    private void SampleLunarCraterLayer(
        float wx,
        float wz,
        float targetCellSize,
        float depthScale,
        float rimScale,
        float spawnChance,
        bool allowCentralPeak,
        uint layerSalt,
        ref float deltaY,
        ref float tint)
    {
        float cellW = targetCellSize;
        int cellsX = 0;
        if (_wrapPeriodX > 0.01f)
        {
            cellsX = Math.Max(4, (int)MathF.Round(_wrapPeriodX / targetCellSize));
            cellW = _wrapPeriodX / cellsX;
        }

        float cellH = targetCellSize;
        int baseCx = (int)MathF.Floor(wx / cellW);
        int baseCz = (int)MathF.Floor(wz / cellH);
        uint seedMix = unchecked((uint)(_planetSeed ^ (_planetSeed >> 32)));

        for (int dz = -1; dz <= 1; dz++)
        {
            int cz = baseCz + dz;
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = baseCx + dx;
                int wrappedCx = cellsX > 0 ? Mod(cx, cellsX) : cx;
                uint h = HashCell(wrappedCx, cz, layerSalt ^ seedMix);

                float jx = 0.20f + (0.60f * (((h >> 8) & 0xFF) / 255.0f));
                float jz = 0.20f + (0.60f * (((h >> 16) & 0xFF) / 255.0f));
                float centerX = (cx + jx) * cellW;
                float centerZ = (cz + jz) * cellH;

                // Evaluate Maria mask at the crater center so every crater has a single consistent spawn decision & radius.
                float centerMare = SampleMareFactorAt(WrapWorldX(centerX), centerZ);
                float prob = (h & 0xFF) / 255.0f;
                float effectiveChance = spawnChance * (1.0f - (0.38f * centerMare));
                if (prob > effectiveChance)
                {
                    continue;
                }

                float radiusJitter = 0.29f + (0.14f * (((h >> 24) & 0xFF) / 255.0f));
                float radius = MathF.Min(cellW, cellH) * radiusJitter * (1.0f - (0.18f * centerMare));
                float ddx = wx - centerX;
                float ddz = wz - centerZ;
                float distSq = (ddx * ddx) + (ddz * ddz);
                float maxR = radius * 1.40f;
                if (distSq >= maxR * maxR)
                {
                    continue;
                }

                float d = MathF.Sqrt(distSq) / radius;
                float craterDepth = depthScale * (0.78f + (0.35f * (((h >> 4) & 0xF) / 15.0f)));
                float rimHeight = rimScale * (0.82f + (0.30f * (((h >> 12) & 0xF) / 15.0f)));

                if (d < 1.0f)
                {
                    // Flat-bottomed bowl profile (d^4 - 1) characteristic of lunar impact craters.
                    float d2 = d * d;
                    float bowl = ((d2 * d2) - 1.0f) * craterDepth;
                    deltaY += bowl;
                    tint -= (1.0f - d2) * 0.055f;

                    if (allowCentralPeak && ((h >> 20) & 3u) == 0u && d < 0.24f)
                    {
                        float p = 1.0f - (d / 0.24f);
                        deltaY += p * p * (craterDepth * 0.44f);
                        tint += p * 0.05f;
                    }
                }

                if (d > 0.70f && d < 1.38f)
                {
                    float rimDelta = (d - 0.99f) / 0.16f;
                    float rim = MathF.Exp(-rimDelta * rimDelta) * rimHeight;
                    deltaY += rim;
                    tint += rim * 0.95f;
                }
            }
        }
    }

    private float SampleMareFactorAt(float wx, float wz)
    {
        HexCoord centerHex = HexGridLayout.WorldToHex(new Vector3(wx, 0.0f, wz), _hexRadius);
        float mareWeight = SampleHexTile(centerHex).Kind == TerrainKind.DesertDunes ? 1.0f : 0.0f;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            mareWeight += SampleHexTile(centerHex.Neighbor(dir)).Kind == TerrainKind.DesertDunes ? 0.5f : 0.0f;
        }

        return Math.Clamp(mareWeight / 4.0f, 0.0f, 1.0f);
    }

    private (float BedY, Color Color, Color Weights0, Color Weights1, Color Weights2) EvaluateMarsField(
        float wx,
        float wz,
        float baseLandY,
        Color baseLandCol,
        float rollingNoise,
        float ridgeNoise,
        float hillsN,
        float mountainN,
        float volcanoN,
        float snowN,
        float dunesN,
        float nearestVolcDistSq)
    {
        // Broad sweeping Martian plains, pale wind-blown sand seas, and dark ironstone regolith basins.
        float macroSandSea = PeriodicFbm(wx, wz, scale: 0.22f, octaves: 2, seedOff: 61.3f);
        float plainUndulation = (rollingNoise - 0.46f) * 0.22f;
        float duneRidge = PeriodicRidgedFbm(wx, wz, scale: 0.88f, seedOff: 43.2f);
        float dunesLift = dunesN * (0.08f + (0.28f * duneRidge));

        // Terraced mesas and rocky plateaus with crisp cliff steps.
        float mesaMask = SmoothStep(0.14f, 0.54f, hillsN + (mountainN * 1.22f));
        float mesaStepA = SmoothStep(0.32f, 0.44f, rollingNoise);
        float mesaStepB = SmoothStep(0.58f, 0.70f, ridgeNoise);
        float mesaLift = mesaMask * (0.42f + (0.48f * mesaStepA) + (0.44f * mesaStepB));

        // Broad Olympus Mons shield dome & Valles Marineris rift apply strictly to Sol Mars
        // (procedural AridMars worlds use AlienMacroGeographyCalculator instead of hardcoded coordinates).
        bool isSolMars = _planetKind == PlanetKind.Mars;
        float shieldLift = isSolMars ? EvaluateOlympusMonsShieldDome(wx, wz) : 0.0f;
        if (nearestVolcDistSq < 1.80f * 1.80f * _hexRadius * _hexRadius)
        {
            float vr = MathF.Sqrt(nearestVolcDistSq) / _hexRadius;
            float secondaryDome = SmoothStep(1.75f, 0.40f, vr) * 0.95f;
            float secondaryCaldera = SmoothStep(0.36f, 0.06f, vr) * 0.28f;
            shieldLift = MathF.Max(shieldLift, MathF.Max(0.0f, secondaryDome - secondaryCaldera));
        }

        // Valles Marineris equatorial rift canyon matched to PlanetMapGenerator.MarsV4.
        (float canyonCut, float canyonRimLift, float canyonWallMask) = isSolMars
            ? EvaluateVallesMarinerisRift(wx, wz)
            : (0.0f, 0.0f, 0.0f);

        float macroElevDelta = 0.0f;
        float macroBasinMask = 0.0f;
        float macroRimMask = 0.0f;
        float macroAnomalyMask = 0.0f;
        if (_visualTheme.ApplicationProfile is { MacroTerrain: { } macro } &&
            (macro.EnableCanyons || macro.EnableImpactCraters || macro.EnableTerracedPlateaus || macro.EnableHighContrastBasins))
        {
            float heightWorld = MathF.Max(1.0f, (_dimensions.Height - 1) * _rowSpacing);
            float latNorm = ((2.0f * wz) / heightWorld) - 1.0f;
            float lonNorm = _wrapPeriodX > 0.01f
                ? WrapWorldX(wx) / _wrapPeriodX
                : Math.Clamp(wx / MathF.Max(1.0f, _dimensions.Width * _colSpacing), 0.0f, 0.9999f);
            Civitas.Application.Presentation.AlienMacroGeographySample geo =
                Civitas.Application.Presentation.AlienMacroGeographyCalculator.Evaluate(
                    _planetSeed, macro, lonNorm, latNorm, rollingNoise, ridgeNoise, hillsN, mountainN);
            macroElevDelta = geo.ElevationDelta * 2.45f;
            macroBasinMask = geo.BasinContrastMask;
            macroRimMask = geo.RimContrastMask;
            macroAnomalyMask = geo.AnomalyGlowMask;
        }

        float polarIceLift = snowN * 0.20f;
        float bedY = MathF.Max(
            0.05f,
            baseLandY + 0.52f + plainUndulation + dunesLift + mesaLift + shieldLift + canyonRimLift - canyonCut + macroElevDelta + polarIceLift);

        Color finalColor = baseLandCol;
        float sandPatch = SmoothStep(0.50f, 0.78f, macroSandSea) * (1.0f - Math.Clamp(mesaMask * 1.2f, 0.0f, 1.0f));
        float darkRegolithPatch = SmoothStep(0.46f, 0.20f, macroSandSea) * (1.0f - Math.Clamp(dunesN, 0.0f, 1.0f));
        finalColor = finalColor.Lerp(Color.FromHtml("#EBB880"), sandPatch * 0.64f);
        finalColor = finalColor.Lerp(Color.FromHtml("#4A221B"), darkRegolithPatch * 0.66f);

        float mesaRockMask = mesaMask * (0.46f + (0.54f * mesaStepA));
        finalColor = finalColor.Lerp(Color.FromHtml("#441E18"), Math.Clamp(mesaRockMask * 0.84f, 0.0f, 0.88f));

        if (macroBasinMask > 0.01f)
        {
            // Deep dark basaltic impact/crater basins vs sunlit ochre rims
            finalColor = finalColor.Lerp(Color.FromHtml("#341814"), macroBasinMask * 0.74f);
        }

        if (macroRimMask > 0.01f)
        {
            finalColor = finalColor.Lerp(Color.FromHtml("#E6AC74"), macroRimMask * 0.52f);
        }

        if (macroAnomalyMask > 0.01f)
        {
            finalColor = finalColor.Lerp(Color.FromHtml("#4CA89E"), macroAnomalyMask * 0.28f);
        }

        if (canyonCut > 0.01f || canyonWallMask > 0.01f)
        {
            Color canyonFloor = Color.FromHtml("#381A17");
            Color canyonWall = Color.FromHtml("#291311");
            finalColor = finalColor.Lerp(canyonFloor, Math.Clamp(canyonCut * 1.8f, 0.0f, 0.82f));
            finalColor = finalColor.Lerp(canyonWall, Math.Clamp(canyonWallMask * 0.92f, 0.0f, 0.94f));
        }

        if (volcanoN > 0.12f || shieldLift > 0.08f)
        {
            float volcBlend = Math.Clamp(MathF.Max(volcanoN * 1.15f, shieldLift * 0.85f), 0.0f, 0.90f);
            finalColor = finalColor.Lerp(Color.FromHtml("#361A15"), volcBlend);
        }

        if (snowN > 0.20f)
        {
            finalColor = finalColor.Lerp(Color.FromHtml("#F0EBE6"), SmoothStep(0.20f, 0.72f, snowN));
        }

        float grain = (rollingNoise - 0.5f) * 0.085f;
        finalColor = new Color(
            Math.Clamp(finalColor.R + grain, 0.04f, 0.92f),
            Math.Clamp(finalColor.G + (grain * 0.75f), 0.04f, 0.90f),
            Math.Clamp(finalColor.B + (grain * 0.55f), 0.04f, 0.90f),
            1.0f);

        (Color w0, Color w1, Color w2) = BuildMarsBiomeWeights(
            MathF.Max(dunesN, sandPatch * 0.85f),
            MathF.Max(mesaMask, macroRimMask * 0.75f),
            canyonWallMask,
            volcanoN,
            shieldLift,
            snowN);
        return (bedY, finalColor, w0, w1, w2);
    }

    private float EvaluateOlympusMonsShieldDome(float wx, float wz)
    {
        if (_dimensions.Height < 8)
        {
            return 0.0f;
        }

        float period = MathF.Max(_wrapPeriodX, _dimensions.Width * _colSpacing);
        float angle = (wx / period) * MathF.Tau;
        float dAngle = WrapAngleRad(angle - _marsOlympusAngle);
        float heightWorld = (_dimensions.Height - 1) * _rowSpacing;
        float latNorm = ((2.0f * wz) / MathF.Max(1.0f, heightWorld)) - 1.0f;
        float dLat = latNorm - _marsOlympusLatNorm;

        float u = dAngle / (18.0f * MathF.Tau / 360.0f);
        float v = dLat / 0.18f;
        float dist = MathF.Sqrt((u * u) + (v * v));
        if (dist >= 1.0f)
        {
            return 0.0f;
        }

        float broadDome = SmoothStep(1.0f, 0.20f, dist) * 1.35f;
        float caldera = SmoothStep(0.18f, 0.03f, dist) * 0.36f;
        return MathF.Max(0.0f, broadDome - caldera);
    }

    private (float Cut, float RimLift, float WallMask) EvaluateVallesMarinerisRift(float wx, float wz)
    {
        if (_dimensions.Height < 8)
        {
            return (0.0f, 0.0f, 0.0f);
        }

        float period = MathF.Max(_wrapPeriodX, _dimensions.Width * _colSpacing);
        float angle = (wx / period) * MathF.Tau;
        float dAngle = WrapAngleRad(angle - _marsRiftCenterAngle);
        float halfSpanRad = 55.0f * MathF.Tau / 360.0f;

        float absAngle = MathF.Abs(dAngle);
        if (absAngle >= halfSpanRad)
        {
            return (0.0f, 0.0f, 0.0f);
        }

        float lonTaper = SmoothStep(halfSpanRad, halfSpanRad * 0.25f, absAngle);
        float heightWorld = (_dimensions.Height - 1) * _rowSpacing;
        float latNorm = ((2.0f * wz) / MathF.Max(1.0f, heightWorld)) - 1.0f;
        float canyonCenterLat = _marsRiftLatNorm + (MathF.Sin(dAngle * 3.0f) * 0.04f);
        float dLat = MathF.Abs(latNorm - canyonCenterLat);

        float canyonCut = SmoothStep(0.095f, 0.032f, dLat) * 0.82f * lonTaper;
        float wallBand = SmoothStep(0.024f, 0.068f, dLat) * SmoothStep(0.132f, 0.078f, dLat) * lonTaper;
        float rimBand = SmoothStep(0.068f, 0.105f, dLat) * SmoothStep(0.155f, 0.110f, dLat) * lonTaper;
        return (canyonCut, rimBand * 0.36f, wallBand);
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

    private static uint HashCell(int x, int z, uint salt)
    {
        uint h = unchecked((uint)((x * 374761393) + (z * 668265263)) ^ salt);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return h;
    }
}
