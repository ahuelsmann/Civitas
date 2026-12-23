using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal sealed partial class ContinuousTerrainField
{
    private static (float RiftAngle, float RiftLat, float OlympusAngle, float OlympusLat) ComputeMarsLandmarkFields(
        PlanetMap planetMap,
        PlanetBodyKind bodyKind)
    {
        if (bodyKind == PlanetBodyKind.DesertWorld && planetMap.Kind == PlanetKind.Mars)
        {
            MarsLandmarkLayoutQ30 marsLayout = PlanetMapGenerator.ComputeMarsLandmarkLayout(planetMap.Seed);
            const double twoPiQ30 = MarsLandmarkLayoutQ30.AngularPeriodQ30;
            const double oneQ30 = MarsLandmarkLayoutQ30.UnitScaleQ30;
            return (
                (float)((marsLayout.RiftCenterAngleQ30 / twoPiQ30) * Math.Tau),
                (float)(marsLayout.RiftLatNormQ30 / oneQ30),
                (float)((marsLayout.OlympusAngleQ30 / twoPiQ30) * Math.Tau),
                (float)(marsLayout.OlympusLatNormQ30 / oneQ30));
        }

        return default;
    }

    private bool TryEvaluateSpecializedPlanetField(
        float wx,
        float worldZ,
        float baseLandY,
        Color baseLandCol,
        float rollingNoise,
        float ridgeNoise,
        float hillsN,
        float mountainN,
        float volcanoN,
        float snowN,
        float dunesN,
        float tundraN,
        float nearestVolcDistSq,
        out FieldSample sample)
    {
        if (_visualTheme.Archetype is PlanetVisualArchetype.IceMoon or
            PlanetVisualArchetype.CrystalWorld or
            PlanetVisualArchetype.GasGiant or
            PlanetVisualArchetype.Jupiter or
            PlanetVisualArchetype.Saturn or
            PlanetVisualArchetype.RingedIceGiant or
            PlanetVisualArchetype.Uranus or
            PlanetVisualArchetype.Neptune)
        {
            (float exoY, Color exoCol, Color exoW0, Color exoW1, Color exoW2) = EvaluateExoticDryOrCryoField(
                wx, worldZ, baseLandY, baseLandCol, rollingNoise, ridgeNoise, hillsN, mountainN, dunesN, tundraN);
            sample = new FieldSample(exoY, exoCol, 0.0f, exoW0, exoW1, exoW2);
            return true;
        }

        if (_bodyKind == PlanetBodyKind.Moon && _visualTheme.Archetype != PlanetVisualArchetype.VolcanicMoon)
        {
            (float moonY, Color moonCol, Color moonW0, Color moonW1, Color moonW2) = EvaluateLunarField(
                wx, worldZ, baseLandY, baseLandCol, rollingNoise, hillsN, dunesN);
            sample = new FieldSample(moonY, moonCol, 0.0f, moonW0, moonW1, moonW2);
            return true;
        }

        if (_bodyKind == PlanetBodyKind.DesertWorld && _planetKind == PlanetKind.Mars)
        {
            (float marsY, Color marsCol, Color marsW0, Color marsW1, Color marsW2) = EvaluateMarsField(
                wx, worldZ, baseLandY, baseLandCol, rollingNoise, ridgeNoise, hillsN, mountainN, volcanoN, snowN, dunesN, nearestVolcDistSq);
            sample = new FieldSample(marsY, marsCol, 0.0f, marsW0, marsW1, marsW2);
            return true;
        }

        sample = default;
        return false;
    }

    private bool TryResolveExoticBiomeColor(
        TerrainKind kind,
        TerrainVariant variant,
        int col,
        int row,
        out Color result)
    {
        Color? palette = _visualTheme.Archetype switch
        {
            PlanetVisualArchetype.LavaWorld => kind switch
            {
                TerrainKind.Desert => Color.FromHtml("#2E2427"),
                TerrainKind.DesertDunes => Color.FromHtml("#442B28"),
                TerrainKind.Hills => Color.FromHtml("#6E371E"),
                TerrainKind.Mountain => Color.FromHtml("#4A2622"),
                TerrainKind.Volcano => Color.FromHtml("#B83E14"),
                _ => Color.FromHtml("#332628"),
            },
            PlanetVisualArchetype.VolcanicMoon => kind switch
            {
                TerrainKind.Desert => Color.FromHtml("#C49622"),
                TerrainKind.DesertDunes => Color.FromHtml("#734A1E"),
                TerrainKind.Hills => Color.FromHtml("#57311E"),
                TerrainKind.Mountain => Color.FromHtml("#3E221A"),
                TerrainKind.Volcano => Color.FromHtml("#CF4816"),
                _ => Color.FromHtml("#B38624"),
            },
            PlanetVisualArchetype.CrystalWorld => kind switch
            {
                TerrainKind.Desert => Color.FromHtml("#CC8B28"),
                TerrainKind.DesertDunes => Color.FromHtml("#DF9F38"),
                TerrainKind.Hills => Color.FromHtml("#7E45A6"),
                TerrainKind.Mountain => Color.FromHtml("#9D5FD6"),
                TerrainKind.Volcano => Color.FromHtml("#C452AD"),
                TerrainKind.Oasis => Color.FromHtml("#26B8A8"),
                TerrainKind.Tundra => Color.FromHtml("#9F82A6"),
                _ => Color.FromHtml("#C4842B"),
            },
            PlanetVisualArchetype.BioAlienWorld => kind switch
            {
                TerrainKind.Grassland => Color.FromHtml("#2BB884"),
                TerrainKind.Plains => Color.FromHtml("#22A38C"),
                TerrainKind.Forest => Color.FromHtml("#1D6E5E"),
                TerrainKind.Jungle => Color.FromHtml("#1AA888"),
                TerrainKind.Marsh => Color.FromHtml("#2AC9A8"),
                TerrainKind.Hills => Color.FromHtml("#368B7E"),
                TerrainKind.Mountain => Color.FromHtml("#2E5C62"),
                TerrainKind.Oasis => Color.FromHtml("#4EF2C8"),
                _ => Color.FromHtml("#269E82"),
            },
            PlanetVisualArchetype.OceanWorld => kind switch
            {
                TerrainKind.Grassland => Color.FromHtml("#58D062"),
                TerrainKind.Forest => Color.FromHtml("#2B8A4E"),
                TerrainKind.Jungle => Color.FromHtml("#1D9A62"),
                TerrainKind.Marsh => Color.FromHtml("#3AA67C"),
                TerrainKind.Hills => Color.FromHtml("#5CB254"),
                TerrainKind.Mountain => Color.FromHtml("#627B78"),
                TerrainKind.Volcano => Color.FromHtml("#5A423C"),
                TerrainKind.Snow => Color.FromHtml("#ECF6FA"),
                TerrainKind.Glacier => Color.FromHtml("#8CD0E4"),
                _ => Color.FromHtml("#4AC468"),
            },
            PlanetVisualArchetype.GasGiant or PlanetVisualArchetype.Jupiter or PlanetVisualArchetype.Saturn => kind switch
            {
                TerrainKind.Plains => Color.FromHtml("#E6BA6E"),
                TerrainKind.Desert => Color.FromHtml("#D48A42"),
                TerrainKind.DesertDunes => Color.FromHtml("#B86228"),
                TerrainKind.Hills => Color.FromHtml("#9E4B20"),
                TerrainKind.Mountain => Color.FromHtml("#CF5B24"),
                TerrainKind.Volcano => Color.FromHtml("#E87228"),
                _ => Color.FromHtml("#D48A42"),
            },
            PlanetVisualArchetype.RingedIceGiant or PlanetVisualArchetype.Uranus or PlanetVisualArchetype.Neptune => kind switch
            {
                TerrainKind.Snow => Color.FromHtml("#C6EEFC"),
                TerrainKind.Glacier => Color.FromHtml("#50B2DE"),
                TerrainKind.Tundra => Color.FromHtml("#2F7FA8"),
                TerrainKind.Plains => Color.FromHtml("#8CD8F5"),
                TerrainKind.Hills => Color.FromHtml("#489CC8"),
                TerrainKind.Mountain => Color.FromHtml("#2A6894"),
                _ => Color.FromHtml("#7AC8EB"),
            },
            PlanetVisualArchetype.IceMoon => kind switch
            {
                TerrainKind.Snow => Color.FromHtml("#DCEEF8"),
                TerrainKind.Glacier => Color.FromHtml("#8CCAE8"),
                TerrainKind.Tundra => Color.FromHtml("#3C86B8"),
                TerrainKind.Hills => Color.FromHtml("#A6D6F0"),
                _ => Color.FromHtml("#CCE6F5"),
            },
            PlanetVisualArchetype.BasaltMoon => kind switch
            {
                TerrainKind.DesertDunes => Color.FromHtml("#222834"),
                TerrainKind.Hills => Color.FromHtml("#6F7A8C"),
                TerrainKind.Mountain => Color.FromHtml("#98A4B8"),
                _ => Color.FromHtml("#414B5C"),
            },
            PlanetVisualArchetype.DesertMoon => kind switch
            {
                TerrainKind.DesertDunes => Color.FromHtml("#C47D3F"),
                TerrainKind.Hills => Color.FromHtml("#8F502A"),
                TerrainKind.Oasis => Color.FromHtml("#3EA698"),
                _ => Color.FromHtml("#AE6736"),
            },
            _ => null,
        };

        if (palette is not { } baseCol)
        {
            result = default;
            return false;
        }

        uint h = unchecked((uint)((col * 73856093) ^ (row * 19349663) ^ (variant.Index * 7919)));
        float shift = (((h & 0x1F) / 31.0f) - 0.5f) * 0.05f;
        result = new Color(
            Math.Clamp(baseCol.R + shift, 0.03f, 0.95f),
            Math.Clamp(baseCol.G + shift, 0.03f, 0.95f),
            Math.Clamp(baseCol.B + (shift * 0.8f), 0.03f, 0.95f),
            1.0f);
        return true;
    }

    private (float BedY, Color Color, Color Weights0, Color Weights1, Color Weights2) EvaluateExoticDryOrCryoField(
        float wx,
        float wz,
        float baseLandY,
        Color baseLandCol,
        float rollingNoise,
        float ridgeNoise,
        float hillsN,
        float mountainN,
        float dunesN,
        float tundraN)
    {
        float heightWorld = MathF.Max(1.0f, (_dimensions.Height - 1) * _rowSpacing);
        float latNorm = ((2.0f * wz) / heightWorld) - 1.0f;

        if (_visualTheme.Archetype is PlanetVisualArchetype.BasaltMoon or PlanetVisualArchetype.DesertMoon)
        {
            (float moonY, Color moonCol, Color w0, Color w1, Color w2) = EvaluateLunarField(
                wx, wz, baseLandY, baseLandCol, rollingNoise, hillsN, dunesN);
            return (moonY, moonCol, w0, w1, w2);
        }

        float bedY = baseLandY + ((rollingNoise - 0.45f) * 0.12f) + (hillsN * (0.14f + (0.28f * ridgeNoise))) + (mountainN * (0.34f + (0.50f * ridgeNoise)));
        Color finalColor = baseLandCol;

        if (_visualTheme.Archetype == PlanetVisualArchetype.IceMoon)
        {
            // Carve sapphire cryo-rifts across smooth Europa glacier sheets.
            float angle = _wrapPeriodX > 0.01f ? (wx / _wrapPeriodX) * MathF.Tau : wx * 0.2f;
            float riftWave = MathF.Abs(MathF.Sin((angle * 2.0f) + (latNorm * 3.0f)));
            float riftMask = (1.0f - SmoothStep(0.06f, 0.24f, riftWave)) + (tundraN * 0.65f);
            float clampedRift = Math.Clamp(riftMask, 0.0f, 1.0f);
            bedY = MathF.Max(0.05f, baseLandY + (hillsN * 0.16f) - (clampedRift * 0.10f));
            finalColor = finalColor.Lerp(Color.FromHtml("#2E7CB8"), clampedRift * 0.72f);
        }
        else if (_visualTheme.Archetype == PlanetVisualArchetype.CrystalWorld)
        {
            // Sharp faceted amethyst crystal terraces rising from amber sulfur dunes.
            float facet = MathF.Floor(ridgeNoise * 5.0f) / 5.0f;
            bedY += (hillsN + (mountainN * 1.3f)) * (0.12f + (0.28f * facet));
            float crystalGlow = SmoothStep(0.45f, 0.85f, hillsN + (mountainN * 1.4f));
            finalColor = finalColor.Lerp(Color.FromHtml("#9854D4"), crystalGlow * 0.55f);
        }
        else if (_visualTheme.Archetype is PlanetVisualArchetype.GasGiant or
                 PlanetVisualArchetype.Jupiter or
                 PlanetVisualArchetype.Saturn or
                 PlanetVisualArchetype.RingedIceGiant or
                 PlanetVisualArchetype.Uranus or
                 PlanetVisualArchetype.Neptune)
        {
            // Sweeping zonal atmospheric deck bands across latitude.
            float bandWave = 0.5f + (0.5f * MathF.Sin((latNorm * 14.0f) + ((rollingNoise - 0.5f) * 2.2f)));
            bedY = baseLandY + (bandWave * 0.11f) + (hillsN * 0.16f) + (mountainN * 0.26f);
            Color bandAccent = _visualTheme.Archetype is PlanetVisualArchetype.GasGiant or PlanetVisualArchetype.Jupiter or PlanetVisualArchetype.Saturn
                ? Color.FromHtml("#E6AC58")
                : Color.FromHtml("#64C6EA");
            finalColor = finalColor.Lerp(bandAccent, bandWave * 0.42f);
        }

        if (_visualTheme.ApplicationProfile is { MacroTerrain: { } macro } &&
            (macro.EnableCanyons || macro.EnableImpactCraters || macro.EnableTerracedPlateaus || macro.EnableHighContrastBasins))
        {
            float lonNorm = _wrapPeriodX > 0.01f
                ? WrapWorldX(wx) / _wrapPeriodX
                : Math.Clamp(wx / MathF.Max(1.0f, _dimensions.Width * _colSpacing), 0.0f, 0.9999f);
            AlienMacroGeographySample geo = AlienMacroGeographyCalculator.Evaluate(
                _planetSeed,
                macro,
                lonNorm,
                latNorm,
                rollingNoise,
                ridgeNoise,
                hillsN,
                mountainN);
            bedY += geo.ElevationDelta;
            if (geo.BasinContrastMask > 0.01f)
            {
                finalColor = finalColor.Lerp(macro.BasinContrastColor.ToGodotColor(), geo.BasinContrastMask * 0.58f);
            }

            if (geo.RimContrastMask > 0.01f)
            {
                finalColor = finalColor.Lerp(macro.RidgeContrastColor.ToGodotColor(), geo.RimContrastMask * 0.52f);
            }

            if (geo.AnomalyGlowMask > 0.01f)
            {
                finalColor = finalColor.Lerp(macro.AnomalyAccentColor.ToGodotColor(), geo.AnomalyGlowMask * 0.42f);
            }
        }

        var weights = default(BiomeWeightAccumulator);
        if (_visualTheme.Archetype == PlanetVisualArchetype.CrystalWorld)
        {
            weights.BlendTowards(BiomePbrLayer.Desert, 0.42f);
            weights.BlendTowards(BiomePbrLayer.CrystalTerrain, Math.Clamp(0.46f + (hillsN * 0.45f) + (mountainN * 0.65f), 0.46f, 0.92f));
            weights.BlendTowards(BiomePbrLayer.Rocky, Math.Clamp(hillsN * 0.25f + mountainN * 0.35f, 0.0f, 0.35f));
        }
        else if (_visualTheme.Archetype is PlanetVisualArchetype.IceMoon or PlanetVisualArchetype.RingedIceGiant or PlanetVisualArchetype.Uranus or PlanetVisualArchetype.Neptune)
        {
            weights.BlendTowards(BiomePbrLayer.SnowIce, 0.82f);
            weights.BlendTowards(BiomePbrLayer.CrystalTerrain, 0.12f);
            weights.BlendTowards(BiomePbrLayer.Rocky, Math.Clamp((hillsN + mountainN) * 0.55f, 0.0f, 0.55f));
        }
        else
        {
            weights.BlendTowards(BiomePbrLayer.Desert, 0.52f);
            weights.BlendTowards(BiomePbrLayer.MarsRegolith, 0.26f);
            weights.BlendTowards(BiomePbrLayer.Rocky, Math.Clamp(hillsN + mountainN, 0.0f, 0.85f));
        }

        (Color bw0, Color bw1, Color bw2) = weights.ToNormalizedColors();
        return (MathF.Max(0.05f, bedY), finalColor, bw0, bw1, bw2);
    }

    private void ApplyAlienMacroGeographyToWetPlanet(
        float wx,
        float wz,
        float rollingNoise,
        float ridgeNoise,
        float hillsN,
        float mountainN,
        float interiorMask,
        ref float fullLandY,
        ref Color finalColor,
        ref BiomeWeightAccumulator biomeWeights)
    {
        if (_visualTheme.Archetype == PlanetVisualArchetype.Earth ||
            _visualTheme.ApplicationProfile is not { MacroTerrain: { } macro } ||
            (!macro.EnableCanyons && !macro.EnableImpactCraters && !macro.EnableTerracedPlateaus && !macro.EnableHighContrastBasins))
        {
            return;
        }

        float heightWorld = MathF.Max(1.0f, (_dimensions.Height - 1) * _rowSpacing);
        float latNorm = ((2.0f * wz) / heightWorld) - 1.0f;
        float lonNorm = _wrapPeriodX > 0.01f
            ? WrapWorldX(wx) / _wrapPeriodX
            : Math.Clamp(wx / MathF.Max(1.0f, _dimensions.Width * _colSpacing), 0.0f, 0.9999f);

        AlienMacroGeographySample geo = AlienMacroGeographyCalculator.Evaluate(
            _planetSeed,
            macro,
            lonNorm,
            latNorm,
            rollingNoise,
            ridgeNoise,
            hillsN,
            mountainN);

        fullLandY = MathF.Max(0.08f, fullLandY + (geo.ElevationDelta * interiorMask));
        if (interiorMask > 0.08f)
        {
            if (geo.BasinContrastMask > 0.01f)
            {
                finalColor = finalColor.Lerp(macro.BasinContrastColor.ToGodotColor(), geo.BasinContrastMask * interiorMask * 0.62f);
                if (_visualTheme.Archetype == PlanetVisualArchetype.LavaWorld)
                {
                    biomeWeights.BlendTowards(BiomePbrLayer.LunarMare, geo.BasinContrastMask * 0.45f);
                }
                else if (_visualTheme.Archetype == PlanetVisualArchetype.BioAlienWorld)
                {
                    biomeWeights.BlendTowards(BiomePbrLayer.BioAlienFloor, geo.BasinContrastMask * 0.45f);
                }
            }

            if (geo.RimContrastMask > 0.01f)
            {
                finalColor = finalColor.Lerp(macro.RidgeContrastColor.ToGodotColor(), geo.RimContrastMask * interiorMask * 0.50f);
                biomeWeights.BlendTowards(BiomePbrLayer.Rocky, geo.RimContrastMask * 0.35f);
            }

            if (geo.AnomalyGlowMask > 0.01f)
            {
                finalColor = finalColor.Lerp(macro.AnomalyAccentColor.ToGodotColor(), geo.AnomalyGlowMask * interiorMask * 0.38f);
            }
        }
    }
}
