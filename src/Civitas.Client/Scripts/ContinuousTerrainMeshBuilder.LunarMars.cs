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
        float craterFloorMask = 0.0f;
        float craterRimMask = 0.0f;
        float ejectaMask = 0.0f;

        // Three periodic cellular crater layers: large basin craters, medium Copernicus-style craters, and small pockmarks.
        SampleCellularCraterLayer(wx, wz, targetCellSize: 7.4f * _hexRadius, depthScale: 0.28f, rimScale: 0.15f, spawnChance: 0.62f, allowCentralPeak: true, mareSuppress: 0.38f, ejectaStrength: 0.0f, layerSalt: 0x101u, ref craterDeltaY, ref craterTint, ref craterFloorMask, ref craterRimMask, ref ejectaMask);
        SampleCellularCraterLayer(wx, wz, targetCellSize: 3.7f * _hexRadius, depthScale: 0.17f, rimScale: 0.095f, spawnChance: 0.64f, allowCentralPeak: true, mareSuppress: 0.38f, ejectaStrength: 0.0f, layerSalt: 0x202u, ref craterDeltaY, ref craterTint, ref craterFloorMask, ref craterRimMask, ref ejectaMask);
        SampleCellularCraterLayer(wx, wz, targetCellSize: 1.85f * _hexRadius, depthScale: 0.09f, rimScale: 0.050f, spawnChance: 0.50f, allowCentralPeak: false, mareSuppress: 0.38f, ejectaStrength: 0.0f, layerSalt: 0x303u, ref craterDeltaY, ref craterTint, ref craterFloorMask, ref craterRimMask, ref ejectaMask);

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

    private void SampleCellularCraterLayer(
        float wx,
        float wz,
        float targetCellSize,
        float depthScale,
        float rimScale,
        float spawnChance,
        bool allowCentralPeak,
        float mareSuppress,
        float ejectaStrength,
        uint layerSalt,
        ref float deltaY,
        ref float tint,
        ref float floorMask,
        ref float rimMask,
        ref float ejectaMask)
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

                float jx = 0.22f + (0.56f * (((h >> 8) & 0xFF) / 255.0f));
                float jz = 0.22f + (0.56f * (((h >> 16) & 0xFF) / 255.0f));
                float centerX = (cx + jx) * cellW;
                float centerZ = (cz + jz) * cellH;

                float prob = (h & 0xFF) / 255.0f;
                if (prob > spawnChance)
                {
                    continue;
                }

                float radiusJitter = 0.29f + (0.14f * (((h >> 24) & 0xFF) / 255.0f));
                float maxRadiusBound = MathF.Min(cellW, cellH) * radiusJitter;
                float ejectaMult = ejectaStrength > 0.001f ? 1.95f : 1.40f;
                float maxBoundR = maxRadiusBound * ejectaMult;
                float ddx = wx - centerX;
                float ddz = wz - centerZ;
                float distSq = (ddx * ddx) + (ddz * ddz);
                if (distSq >= maxBoundR * maxBoundR)
                {
                    continue;
                }

                float centerMare = mareSuppress > 0.001f ? SampleMareFactorAt(WrapWorldX(centerX), centerZ) : 0.0f;
                float effectiveChance = spawnChance * (1.0f - (mareSuppress * centerMare));
                if (prob > effectiveChance)
                {
                    continue;
                }

                float radius = maxRadiusBound * (1.0f - (0.18f * centerMare));
                float maxR = radius * ejectaMult;
                if (distSq >= maxR * maxR)
                {
                    continue;
                }

                float d = MathF.Sqrt(distSq) / radius;
                float craterDepth = depthScale * (0.78f + (0.35f * (((h >> 4) & 0xF) / 15.0f)));
                float rimHeight = rimScale * (0.82f + (0.30f * (((h >> 12) & 0xF) / 15.0f)));

                if (d < 1.0f)
                {
                    // Flat-bottomed bowl profile (d^4 - 1) characteristic of impact craters.
                    float d2 = d * d;
                    float bowl = ((d2 * d2) - 1.0f) * craterDepth;
                    deltaY += bowl;
                    tint -= (1.0f - d2) * 0.055f;
                    floorMask = MathF.Max(floorMask, SmoothStep(0.95f, 0.25f, d));

                    if (allowCentralPeak && ((h >> 20) & 3u) == 0u && d < 0.24f)
                    {
                        float p = 1.0f - (d / 0.24f);
                        deltaY += p * p * (craterDepth * 0.44f);
                        tint += p * 0.05f;
                    }
                }

                if (d > 0.72f && d < 1.38f)
                {
                    float rimDelta = (d - 0.99f) / 0.16f;
                    float rimEnvelope = MathF.Exp(-rimDelta * rimDelta) * SmoothStep(0.72f, 0.84f, d) * SmoothStep(1.38f, 1.24f, d);
                    float rim = rimEnvelope * rimHeight;
                    deltaY += rim;
                    tint += rim * 0.95f;
                    rimMask = MathF.Max(rimMask, rimEnvelope);
                }

                if (ejectaStrength > 0.001f && d >= 0.92f && d < 1.95f)
                {
                    float angle = MathF.Atan2(ddz, ddx);
                    float rayCount = 5.0f + ((h >> 2) & 3u);
                    float rayPhase = ((h >> 6) & 0xFu) * 0.42f;
                    float ray = MathF.Pow(0.5f + (0.5f * MathF.Cos((angle * rayCount) + rayPhase)), 1.6f);
                    float falloff = SmoothStep(0.92f, 1.18f, d) * SmoothStep(1.95f, 1.18f, d);
                    ejectaMask = MathF.Max(ejectaMask, falloff * ray * ejectaStrength * 6.5f);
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
        float heightWorld = MathF.Max(1.0f, (_dimensions.Height - 1) * _rowSpacing);
        float latNorm = ((2.0f * wz) / heightWorld) - 1.0f;

        // True macro geological provinces spanning 10-25+ hexes across Mars:
        // dark volcanic basalt maria vs bright sunlit ochre dust highlands vs rust-crimson stratified plateaus.
        float provinceField = StretchFbm01(PeriodicFbm(wx, wz, scale: 0.042f, octaves: 3, seedOff: 61.3f));
        float provinceDetail = StretchFbm01(PeriodicFbm(wx, wz, scale: 0.082f, octaves: 2, seedOff: 127.9f));
        float basaltMariaMask = SmoothStep(0.42f, 0.16f, provinceField) * (1.0f - SmoothStep(0.32f, 0.76f, hillsN + mountainN));
        float ochreHighlandMask = SmoothStep(0.54f, 0.84f, provinceField) * (1.0f - Math.Clamp(mountainN * 1.15f, 0.0f, 0.85f));
        float crimsonPlateauMask = SmoothStep(0.52f, 0.80f, (provinceDetail * 0.62f) + (hillsN * 0.45f) + (mountainN * 0.55f)) *
            (1.0f - (basaltMariaMask * 0.85f));

        float plainUndulation = (rollingNoise - 0.46f) * (0.20f * (1.0f - (0.65f * basaltMariaMask)));
        float mariaDepress = basaltMariaMask * 0.22f;
        float highlandLift = ochreHighlandMask * 0.16f;

        // Terraced mesas and rust-crimson stratified plateaus with crisp cliff steps.
        float mesaMask = MathF.Max(SmoothStep(0.16f, 0.54f, hillsN + (mountainN * 1.22f)), crimsonPlateauMask * 0.78f);
        float mesaStepA = SmoothStep(0.34f, 0.45f, rollingNoise);
        float mesaStepB = SmoothStep(0.58f, 0.70f, ridgeNoise);
        float mesaLift = mesaMask * (0.30f + (0.36f * mesaStepA) + (0.34f * mesaStepB));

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

        // Valles Marineris + macro tectonic canyon/chasma fracture systems carving across the overview map.
        (float vallesCut, float vallesRim, float vallesWall) = isSolMars
            ? EvaluateVallesMarinerisRift(wx, wz)
            : (0.0f, 0.0f, 0.0f);
        (float netCut, float netRim, float netWall) = EvaluateMarsCanyonNetwork(wx, wz);
        float canyonCut = MathF.Max(vallesCut, netCut);
        float canyonRimLift = MathF.Max(vallesRim, netRim);
        float canyonWallMask = MathF.Max(vallesWall, netWall);

        // Uncrowded, unmistakable multi-hex impact ring craters leaving sweeping maria & plains between them.
        float craterDeltaY = 0.0f;
        float craterTint = 0.0f;
        float craterFloorMask = 0.0f;
        float craterRimMask = 0.0f;
        float craterEjectaMask = 0.0f;
        float craterCanyonDamp = 1.0f - Math.Clamp((canyonCut * 1.5f) + (basaltMariaMask * 0.72f), 0.0f, 0.88f);
        SampleCellularCraterLayer(wx, wz, targetCellSize: 21.0f * _hexRadius, depthScale: 0.44f * craterCanyonDamp, rimScale: 0.36f * craterCanyonDamp, spawnChance: 0.54f, allowCentralPeak: true, mareSuppress: 0.68f, ejectaStrength: 0.16f, layerSalt: 0x401u, ref craterDeltaY, ref craterTint, ref craterFloorMask, ref craterRimMask, ref craterEjectaMask);
        SampleCellularCraterLayer(wx, wz, targetCellSize: 10.5f * _hexRadius, depthScale: 0.24f * craterCanyonDamp, rimScale: 0.18f * craterCanyonDamp, spawnChance: 0.36f, allowCentralPeak: true, mareSuppress: 0.72f, ejectaStrength: 0.08f, layerSalt: 0x502u, ref craterDeltaY, ref craterTint, ref craterFloorMask, ref craterRimMask, ref craterEjectaMask);
        SampleCellularCraterLayer(wx, wz, targetCellSize: 4.5f * _hexRadius, depthScale: 0.10f * craterCanyonDamp, rimScale: 0.06f * craterCanyonDamp, spawnChance: 0.24f, allowCentralPeak: false, mareSuppress: 0.72f, ejectaStrength: 0.0f, layerSalt: 0x603u, ref craterDeltaY, ref craterTint, ref craterFloorMask, ref craterRimMask, ref craterEjectaMask);

        // Sculpted wind-blown erg dune waves in sandy highland basins & crater floors.
        float duneZone = Math.Clamp((ochreHighlandMask * 0.88f) + (dunesN * 0.90f), 0.0f, 1.0f) *
            (1.0f - Math.Clamp((canyonCut * 1.8f) + (mesaMask * 0.68f) + (basaltMariaMask * 0.65f), 0.0f, 0.94f));
        float period = _wrapPeriodX > 0.01f ? _wrapPeriodX : 277.128f;
        float kxCycles = MathF.Max(1.0f, MathF.Round((period * 1.40f) / MathF.Tau));
        float kx = (kxCycles * MathF.Tau) / period;
        float duneWarp = (PeriodicFbm(wx, wz, scale: 0.16f, octaves: 2, seedOff: 43.2f) - 0.5f) * 5.0f;
        float dunePhase = (kx * wx) + (1.05f * wz) + duneWarp;
        float duneU = (dunePhase / MathF.Tau) - MathF.Floor(dunePhase / MathF.Tau);
        float duneWave = duneU < 0.73f ? SmoothStep(0.0f, 0.73f, duneU) : 1.0f - SmoothStep(0.73f, 1.0f, duneU);
        float dunesLift = duneZone * (0.04f + (0.28f * duneWave));

        float macroElevDelta = 0.0f;
        float macroBasinMask = 0.0f;
        float macroRimMask = 0.0f;
        float macroAnomalyMask = 0.0f;
        if (_visualTheme.ApplicationProfile is { MacroTerrain: { } macro } &&
            (macro.EnableCanyons || macro.EnableImpactCraters || macro.EnableTerracedPlateaus || macro.EnableHighContrastBasins))
        {
            float lonNorm = _wrapPeriodX > 0.01f
                ? WrapWorldX(wx) / _wrapPeriodX
                : Math.Clamp(wx / MathF.Max(1.0f, _dimensions.Width * _colSpacing), 0.0f, 0.9999f);
            Civitas.Application.Presentation.AlienMacroGeographySample geo =
                Civitas.Application.Presentation.AlienMacroGeographyCalculator.Evaluate(
                    _planetSeed, macro, lonNorm, latNorm, rollingNoise, ridgeNoise, hillsN, mountainN);
            macroElevDelta = geo.ElevationDelta * 2.15f;
            macroBasinMask = geo.BasinContrastMask;
            macroRimMask = geo.RimContrastMask;
            macroAnomalyMask = geo.AnomalyGlowMask;
        }

        float polarIceLift = snowN * 0.22f;
        float bedY = MathF.Max(
            0.05f,
            baseLandY + 0.56f + plainUndulation - mariaDepress + highlandLift + dunesLift + mesaLift + shieldLift + canyonRimLift - canyonCut + craterDeltaY + macroElevDelta + polarIceLift);

        // Bold geological color synthesis across provinces, craters, canyons, dunes & frost rims.
        Color finalColor = baseLandCol;
        Color ochreBright = Color.FromHtml("#E6A468").Lerp(Color.FromHtml("#F4C48C"), duneWave * duneZone);
        Color basaltMaria = Color.FromHtml("#261310").Lerp(Color.FromHtml("#3C1E18"), rollingNoise);
        Color crimsonPlateau = Color.FromHtml("#9C3A22").Lerp(Color.FromHtml("#C05432"), mesaStepA);

        finalColor = finalColor.Lerp(ochreBright, ochreHighlandMask * 0.88f);
        finalColor = finalColor.Lerp(basaltMaria, basaltMariaMask * 0.92f);
        finalColor = finalColor.Lerp(crimsonPlateau, crimsonPlateauMask * 0.82f);

        if (duneZone > 0.05f)
        {
            Color duneTrough = Color.FromHtml("#A64C2C");
            Color duneCrest = Color.FromHtml("#F2BF86");
            finalColor = finalColor.Lerp(duneTrough.Lerp(duneCrest, duneWave), duneZone * 0.58f);
        }

        float mesaRockMask = mesaMask * (0.42f + (0.58f * mesaStepA));
        finalColor = finalColor.Lerp(Color.FromHtml("#4A211A"), Math.Clamp(mesaRockMask * 0.58f, 0.0f, 0.64f));

        if (craterEjectaMask > 0.01f)
        {
            finalColor = finalColor.Lerp(Color.FromHtml("#EEB880"), Math.Clamp(craterEjectaMask * 0.52f, 0.0f, 0.52f));
        }

        if (craterFloorMask > 0.01f || macroBasinMask > 0.01f)
        {
            float combinedFloor = MathF.Max(craterFloorMask * 0.92f, macroBasinMask * 0.72f);
            finalColor = finalColor.Lerp(Color.FromHtml("#281310"), combinedFloor);
        }

        if (craterRimMask > 0.01f || macroRimMask > 0.01f)
        {
            float combinedRim = MathF.Max(craterRimMask * 0.86f, macroRimMask * 0.50f);
            finalColor = finalColor.Lerp(Color.FromHtml("#EFBA84"), combinedRim);
        }

        if (macroAnomalyMask > 0.01f)
        {
            finalColor = finalColor.Lerp(Color.FromHtml("#4CA89E"), macroAnomalyMask * 0.22f);
        }

        if (canyonCut > 0.01f || canyonWallMask > 0.01f)
        {
            Color canyonFloor = Color.FromHtml("#29110E");
            Color canyonWall = Color.FromHtml("#1F0C0A");
            finalColor = finalColor.Lerp(canyonFloor, Math.Clamp(canyonCut * 1.55f, 0.0f, 0.90f));
            finalColor = finalColor.Lerp(canyonWall, Math.Clamp(canyonWallMask * 0.94f, 0.0f, 0.95f));
        }

        if (volcanoN > 0.12f || shieldLift > 0.08f)
        {
            float volcBlend = Math.Clamp(MathF.Max(volcanoN * 1.10f, shieldLift * 0.72f), 0.0f, 0.86f);
            finalColor = finalColor.Lerp(Color.FromHtml("#361A15"), volcBlend);
        }

        // Subtle pale frost / CO2-ice dusting strictly on highest volcano/mountain crests and polar latitudes.
        float highPeakFrost = SmoothStep(2.25f, 2.85f, bedY) * SmoothStep(0.45f, 0.80f, ridgeNoise) * 0.58f;
        float polarFrost = SmoothStep(0.78f, 0.96f, MathF.Abs(latNorm)) * SmoothStep(0.38f, 0.74f, rollingNoise) * 0.56f;
        float frostMask = MathF.Max(SmoothStep(0.22f, 0.74f, snowN), MathF.Max(highPeakFrost, polarFrost));
        if (frostMask > 0.04f)
        {
            finalColor = finalColor.Lerp(Color.FromHtml("#ECE6E0"), Math.Clamp(frostMask, 0.0f, 0.84f));
        }

        float grain = ((rollingNoise - 0.5f) * 0.075f) + (craterTint * 0.40f);
        finalColor = new Color(
            Math.Clamp(finalColor.R + grain, 0.04f, 0.92f),
            Math.Clamp(finalColor.G + (grain * 0.78f), 0.04f, 0.90f),
            Math.Clamp(finalColor.B + (grain * 0.60f), 0.04f, 0.90f),
            1.0f);

        (Color w0, Color w1, Color w2) = BuildMarsBiomeWeights(
            MathF.Max(dunesN, MathF.Max(ochreHighlandMask * 0.80f, craterEjectaMask)),
            MathF.Max(mesaMask, MathF.Max(craterRimMask * 0.70f, macroRimMask * 0.75f)),
            canyonWallMask,
            volcanoN,
            shieldLift,
            MathF.Max(snowN, frostMask),
            MathF.Max(basaltMariaMask, craterFloorMask * 0.90f));
        return (bedY, finalColor, w0, w1, w2);
    }

    private (float Cut, float RimLift, float WallMask) EvaluateMarsCanyonNetwork(float wx, float wz)
    {
        float warpX = (StretchFbm01(PeriodicFbm(wx, wz, scale: 0.064f, octaves: 2, seedOff: 311.2f)) - 0.5f) * 14.0f;
        float warpZ = (StretchFbm01(PeriodicFbm(wx, wz, scale: 0.064f, octaves: 2, seedOff: 419.8f)) - 0.5f) * 14.0f;

        float regionA = SmoothStep(0.32f, 0.58f, StretchFbm01(PeriodicFbm(wx, wz, scale: 0.032f, octaves: 2, seedOff: 277.4f)));
        float chasmaA = StretchFbm01(PeriodicFbm(wx + warpX, wz + warpZ, scale: 0.044f, octaves: 2, seedOff: 503.1f));
        float dA = MathF.Abs(chasmaA - 0.5f);

        float regionB = SmoothStep(0.38f, 0.64f, StretchFbm01(PeriodicFbm(wx, wz, scale: 0.038f, octaves: 2, seedOff: 389.9f)));
        float chasmaB = StretchFbm01(PeriodicFbm(wx - (warpZ * 0.75f), wz + (warpX * 0.75f), scale: 0.062f, octaves: 2, seedOff: 617.5f));
        float dB = MathF.Abs(chasmaB - 0.5f);

        float cutA = SmoothStep(0.085f, 0.020f, dA) * 0.72f * regionA;
        float wallA = SmoothStep(0.016f, 0.056f, dA) * SmoothStep(0.115f, 0.064f, dA) * regionA;
        float rimA = SmoothStep(0.060f, 0.092f, dA) * SmoothStep(0.145f, 0.100f, dA) * 0.24f * regionA;

        float cutB = SmoothStep(0.068f, 0.016f, dB) * 0.52f * regionB;
        float wallB = SmoothStep(0.014f, 0.046f, dB) * SmoothStep(0.095f, 0.052f, dB) * regionB;
        float rimB = SmoothStep(0.050f, 0.078f, dB) * SmoothStep(0.122f, 0.084f, dB) * 0.18f * regionB;

        return (MathF.Max(cutA, cutB), MathF.Max(rimA, rimB), MathF.Max(wallA, wallB));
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
