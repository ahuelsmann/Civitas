using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class DayNightWeatherController
{
    private static readonly Color CloudDayLit = Color.FromHtml("#F6FAFF");
    private static readonly Color CloudDawnLit = Color.FromHtml("#FFD0AC");
    private static readonly Color CloudDuskLit = Color.FromHtml("#FFBD88");
    private static readonly Color CloudNightLit = Color.FromHtml("#8AA6D4");

    private static readonly Color CloudDayMid = Color.FromHtml("#D4E3F3");
    private static readonly Color CloudDawnMid = Color.FromHtml("#CA92A4");
    private static readonly Color CloudDuskMid = Color.FromHtml("#B6717C");
    private static readonly Color CloudNightMid = Color.FromHtml("#34476D");

    private static readonly Color CloudDayShadow = Color.FromHtml("#738CAB");
    private static readonly Color CloudDawnShadow = Color.FromHtml("#4B5478");
    private static readonly Color CloudDuskShadow = Color.FromHtml("#3C3558");
    private static readonly Color CloudNightShadow = Color.FromHtml("#141F38");

    private static readonly Color CloudDayRim = Color.FromHtml("#FFFDF8");
    private static readonly Color CloudDawnRim = Color.FromHtml("#FFA374");
    private static readonly Color CloudDuskRim = Color.FromHtml("#FF835B");
    private static readonly Color CloudNightRim = Color.FromHtml("#A6BFE8");

    private static readonly Color CloudDayHaze = Color.FromHtml("#7FA2C9");
    private static readonly Color CloudDawnHaze = Color.FromHtml("#7B6F93");
    private static readonly Color CloudDuskHaze = Color.FromHtml("#6B587E");
    private static readonly Color CloudNightHaze = Color.FromHtml("#1B2B4B");

    private void UpdateCyclePhase(double deltaSeconds)
    {
        double total = _durations.TotalSeconds;
        if (_mode == TimeOfDayMode.AutoCycle)
        {
            _cycleElapsedSeconds = DayNightCyclePhaseCalculator.WrapElapsedSeconds(_cycleElapsedSeconds + deltaSeconds, total);
        }
        else
        {
            // Interpolate in uniform 4-phase space [0, 4) so asymmetric phase durations never skip twilight phases.
            double currentCoord = DayNightCyclePhaseCalculator.GetPhaseCoordinate(_cycleElapsedSeconds, _durations);
            double targetCoord = (int)ResolveTargetPhase(_mode) + 0.5;
            double diff = targetCoord - currentCoord;
            if (diff > 2.0)
            {
                diff -= 4.0;
            }
            else if (diff <= -2.0)
            {
                diff += 4.0;
            }

            float clampedDt = (float)Math.Clamp(deltaSeconds, 0.0, 1.0);
            float blend = 1.0f - MathF.Exp(-4.5f * clampedDt);
            _cycleElapsedSeconds = DayNightCyclePhaseCalculator.FromPhaseCoordinate(currentCoord + (diff * blend), _durations);
        }

        _cycleState = DayNightCyclePhaseCalculator.Evaluate(_cycleElapsedSeconds, _durations);
        _nightLightFactor = _cycleState.NightIntensity;
    }

    internal static void ConfigureDirectionalShadowQuality(DirectionalLight3D sunLight)
    {
        sunLight.DirectionalShadowSplit1 = 0.09f;
        sunLight.DirectionalShadowSplit2 = 0.24f;
        sunLight.DirectionalShadowSplit3 = 0.52f;
        sunLight.DirectionalShadowBlendSplits = true;
        sunLight.DirectionalShadowPancakeSize = 12.0f;
        sunLight.ShadowBias = 0.008f;
        sunLight.ShadowNormalBias = 0.35f;
        sunLight.ShadowBlur = 1.15f;
    }

    private void ApplyLightingAndEnvironment(
        MapScale activeScale,
        bool isSpaceScale,
        bool isSymbolic2DMode,
        VisualSkin3DProfile skin,
        DirectionalLight3D? sunLight,
        DirectionalLight3D? fillLight,
        Godot.Environment? worldEnvironment,
        float orthoSize)
    {
        if (isSpaceScale)
        {
            _nightLightFactor = 0.0f;
            if (sunLight is not null)
            {
                sunLight.LightColor = skin.SunLightColor;
                sunLight.LightEnergy = skin.SunLightEnergy;
                sunLight.RotationDegrees = skin.SunRotationDegrees;
                sunLight.DirectionalShadowMaxDistance = 520.0f;
                sunLight.ShadowOpacity = 0.72f;
            }

            if (fillLight is not null)
            {
                fillLight.LightColor = skin.FillLightColor;
                fillLight.LightEnergy = skin.FillLightEnergy;
            }

            if (worldEnvironment is not null)
            {
                worldEnvironment.BackgroundColor = skin.SpaceBackgroundColor;
                worldEnvironment.AmbientLightColor = skin.AmbientColorSpace;
                worldEnvironment.AmbientLightEnergy = skin.AmbientEnergySpace;
                worldEnvironment.TonemapMode = Godot.Environment.ToneMapper.Agx;
                worldEnvironment.TonemapExposure = skin.TonemapExposure;
                worldEnvironment.TonemapWhite = skin.TonemapWhite;
                worldEnvironment.TonemapAgxWhite = skin.TonemapWhite;
                worldEnvironment.TonemapAgxContrast = skin.TonemapAgxContrast;
                worldEnvironment.SsaoEnabled = false;
                worldEnvironment.FogEnabled = false;
                worldEnvironment.FogDensity = 0.0f;
                worldEnvironment.FogAerialPerspective = 0.0f;
                worldEnvironment.FogSkyAffect = 0.0f;
                worldEnvironment.AdjustmentBrightness = skin.AdjustmentBrightness;
                worldEnvironment.AdjustmentContrast = skin.AdjustmentContrast;
                worldEnvironment.AdjustmentSaturation = skin.AdjustmentSaturation;
                worldEnvironment.GlowIntensity = skin.GlowIntensity;
                worldEnvironment.GlowBloom = skin.GlowBloom;
                worldEnvironment.GlowHdrThreshold = skin.GlowHdrThreshold;
            }

            return;
        }

        DayNightCycleState state = _cycleState;
        float dayWeight = state.DayWeight;
        float duskWeight = state.DuskWeight;
        float nightWeight = state.NightWeight;
        float dawnWeight = state.DawnWeight;

        _nightLightFactor = state.NightIntensity;

        bool isCityScale = activeScale == MapScale.City;
        AlienAtmosphereMoodProfile? mood = _activePlanetTheme?.ApplicationProfile?.Atmosphere;
        bool allowExoticPlanetMood = !isCityScale && _activePlanetTheme?.Archetype != PlanetVisualArchetype.Earth;
        bool useExoticMood = allowExoticPlanetMood && mood is { IsExoticAtmosphere: true };

        Color daySunCol = useExoticMood
            ? skin.SunLightColor.Lerp(mood!.SunDayColor.ToGodotColor(), mood.DaySunTintBlend)
            : (allowExoticPlanetMood && _activePlanetTheme is { Archetype: not PlanetVisualArchetype.Earth } exoThemeSun
                ? skin.SunLightColor.Lerp(exoThemeSun.SunDayTint, 0.55f)
                : skin.SunLightColor);
        Color duskSunCol = useExoticMood
            ? DuskSunColor.Lerp(mood!.SunDuskColor.ToGodotColor(), 0.78f)
            : DuskSunColor;
        Color nightSunCol = useExoticMood
            ? NightMoonColor.Lerp(mood!.SunNightColor.ToGodotColor(), 0.82f)
            : NightMoonColor;
        Color dawnSunCol = useExoticMood
            ? DawnSunColor.Lerp(mood!.SunDawnColor.ToGodotColor(), 0.78f)
            : DawnSunColor;

        Color sunCol = (daySunCol * dayWeight)
            + (duskSunCol * duskWeight)
            + (nightSunCol * nightWeight)
            + (dawnSunCol * dawnWeight);
        bool isCalmMars = _activePlanetTheme?.Archetype == PlanetVisualArchetype.Mars;
        bool isMarsLighting = _activePlanetTheme?.Archetype is PlanetVisualArchetype.Mars or PlanetVisualArchetype.AridFrontier;
        float baseSunDayEnergy = useExoticMood
            ? (isCalmMars ? 1.66f : (isMarsLighting ? MathF.Max(mood!.SunDayEnergy, 2.12f) : MathF.Max(mood!.SunDayEnergy, 1.88f)))
            : skin.SunLightEnergy;
        float sunEnergy = (baseSunDayEnergy * dayWeight)
            + (0.95f * duskWeight)
            + (0.38f * nightWeight)
            + (0.88f * dawnWeight);

        Vector3 sunRot = new(
            (skin.SunRotationDegrees.X * dayWeight) + (-20.0f * duskWeight) + (-52.0f * nightWeight) + (-22.0f * dawnWeight),
            (skin.SunRotationDegrees.Y * dayWeight) + (88.0f * duskWeight) + (-125.0f * nightWeight) + (-68.0f * dawnWeight),
            0.0f);

        if (sunLight is not null)
        {
            sunLight.LightColor = sunCol;
            sunLight.LightEnergy = sunEnergy;
            sunLight.RotationDegrees = sunRot;
            float armDistance = AlienPlanetFogCalculator.ComputeCameraArmDistance(MathF.Max(1.0f, orthoSize));
            sunLight.DirectionalShadowMaxDistance = Math.Clamp(
                armDistance + MathF.Max(130.0f, orthoSize * 2.2f),
                200.0f,
                760.0f);
            sunLight.ShadowOpacity = (0.82f * dayWeight)
                + (0.72f * duskWeight)
                + (0.54f * nightWeight)
                + (0.72f * dawnWeight);
        }

        if (fillLight is not null)
        {
            Color dayFillCol = useExoticMood
                ? (isCalmMars
                    ? Color.FromHtml("#A6B4CE")
                    : (isMarsLighting
                        ? Color.FromHtml("#6D7AA8")
                        : skin.FillLightColor.Lerp(mood!.FillDayColor.ToGodotColor(), 0.42f)))
                : skin.FillLightColor;
            float dayFillEnergy = useExoticMood
                ? (isCalmMars ? 0.38f : MathF.Min(mood!.FillDayEnergy, 0.25f))
                : skin.FillLightEnergy;
            fillLight.LightColor = (dayFillCol * dayWeight)
                + (Color.FromHtml("#7B60A8") * duskWeight)
                + (Color.FromHtml("#1D3366") * nightWeight)
                + (Color.FromHtml("#7CA2DC") * dawnWeight);
            fillLight.LightEnergy = (dayFillEnergy * dayWeight)
                + (0.18f * duskWeight)
                + (0.14f * nightWeight)
                + (0.18f * dawnWeight);
        }

        if (worldEnvironment is not null)
        {
            Color dayBg = useExoticMood
                ? mood!.SkyDayColor.ToGodotColor()
                : (allowExoticPlanetMood && _activePlanetTheme is { Archetype: not PlanetVisualArchetype.Earth } exoThemeBg
                    ? exoThemeBg.SkyDayBgColor
                    : skin.PlanetBackgroundColor);
            Color duskBg = useExoticMood
                ? DuskBackgroundColor.Lerp(mood!.SkyDuskColor.ToGodotColor(), 0.85f)
                : DuskBackgroundColor;
            Color nightBg = useExoticMood
                ? NightBackgroundColor.Lerp(mood!.SkyNightColor.ToGodotColor(), 0.88f)
                : NightBackgroundColor;
            Color dawnBg = useExoticMood
                ? Color.FromHtml("#192140").Lerp(mood!.SkyDawnColor.ToGodotColor(), 0.85f)
                : Color.FromHtml("#192140");

            Color dayAmbient = useExoticMood
                ? (isCalmMars
                    ? Color.FromHtml("#9E7E70")
                    : (isMarsLighting
                        ? Color.FromHtml("#4B5170")
                        : skin.AmbientColorPlanet.Lerp(mood!.AmbientDayColor.ToGodotColor(), mood.DayAmbientBlend * 0.65f)))
                : (allowExoticPlanetMood && _activePlanetTheme is { Archetype: not PlanetVisualArchetype.Earth } exoThemeAmb
                    ? skin.AmbientColorPlanet.Lerp(exoThemeAmb.AmbientDayColor, 0.65f)
                    : skin.AmbientColorPlanet);
            Color duskAmbient = useExoticMood
                ? DuskAmbientColor.Lerp(mood!.AmbientDuskColor.ToGodotColor(), 0.78f)
                : DuskAmbientColor;
            Color nightAmbient = useExoticMood
                ? NightAmbientColor.Lerp(mood!.AmbientNightColor.ToGodotColor(), 0.85f)
                : NightAmbientColor;
            Color dawnAmbient = useExoticMood
                ? Color.FromHtml("#3A3852").Lerp(mood!.AmbientDawnColor.ToGodotColor(), 0.78f)
                : Color.FromHtml("#3A3852");

            float dayAmbEnergy = useExoticMood
                ? (isCalmMars ? 0.40f : MathF.Min(mood!.DayAmbientEnergy, 0.28f))
                : skin.AmbientEnergyPlanet;
            float nightAmbEnergy = useExoticMood
                ? MathF.Min(mood!.NightAmbientEnergy, 0.22f)
                : 0.22f;

            worldEnvironment.BackgroundColor = (dayBg * dayWeight)
                + (duskBg * duskWeight)
                + (nightBg * nightWeight)
                + (dawnBg * dawnWeight);
            worldEnvironment.AmbientLightColor = (dayAmbient * dayWeight)
                + (duskAmbient * duskWeight)
                + (nightAmbient * nightWeight)
                + (dawnAmbient * dawnWeight);
            worldEnvironment.AmbientLightEnergy = (dayAmbEnergy * dayWeight)
                + (0.24f * duskWeight)
                + (nightAmbEnergy * nightWeight)
                + (0.26f * dawnWeight);
            worldEnvironment.TonemapMode = Godot.Environment.ToneMapper.Agx;
            worldEnvironment.TonemapExposure = skin.TonemapExposure;
            worldEnvironment.TonemapWhite = skin.TonemapWhite;
            worldEnvironment.TonemapAgxWhite = skin.TonemapWhite;
            worldEnvironment.TonemapAgxContrast = skin.TonemapAgxContrast;
            worldEnvironment.SsaoEnabled = true;

            bool enablePlanetFog = !isCityScale && !isSymbolic2DMode && useExoticMood && mood!.FogEnabled;
            if (enablePlanetFog)
            {
                Color baseFog = mood!.FogLightColor.ToGodotColor();
                Color nightFog = baseFog.Lerp(nightBg, 0.45f);
                worldEnvironment.FogEnabled = true;
                worldEnvironment.FogMode = Godot.Environment.FogModeEnum.Exponential;
                worldEnvironment.FogLightColor = (baseFog * dayWeight)
                    + (baseFog.Lerp(duskBg, 0.30f) * duskWeight)
                    + (nightFog * nightWeight)
                    + (baseFog.Lerp(dawnBg, 0.25f) * dawnWeight);
                float fogScale = isMarsLighting ? 0.22f : 1.0f;
                worldEnvironment.FogDensity = AlienPlanetFogCalculator.ComputeZoomScaledFogDensity(mood.FogDensity * fogScale, orthoSize);
                // BGMode.Color has no Sky background resource, so FogAerialPerspective has no visual effect.
                worldEnvironment.FogAerialPerspective = 0.0f;
                worldEnvironment.FogSkyAffect = mood.FogSkyAffect;
            }
            else
            {
                worldEnvironment.FogEnabled = false;
                worldEnvironment.FogDensity = 0.0f;
                worldEnvironment.FogAerialPerspective = 0.0f;
                worldEnvironment.FogSkyAffect = 0.0f;
            }

            float satBoost = useExoticMood ? (isCalmMars ? 0.0f : mood!.SaturationBoost) : 0.0f;
            float contrastBoost = useExoticMood ? (isCalmMars ? 0.02f : mood!.ContrastBoost) : 0.0f;
            float glowBoost = useExoticMood ? mood!.GlowIntensityBoost : 0.0f;
            float bloomBoost = useExoticMood ? mood!.GlowBloomBoost : 0.0f;
            float hdrDelta = useExoticMood ? mood!.GlowHdrThresholdDelta : 0.0f;

            worldEnvironment.AdjustmentBrightness = skin.AdjustmentBrightness;
            worldEnvironment.AdjustmentContrast = skin.AdjustmentContrast + contrastBoost;
            worldEnvironment.AdjustmentSaturation = skin.AdjustmentSaturation + satBoost + (nightWeight * 0.06f);
            worldEnvironment.GlowIntensity = skin.GlowIntensity + glowBoost + (_nightLightFactor * 0.14f);
            worldEnvironment.GlowBloom = skin.GlowBloom + bloomBoost + (_nightLightFactor * 0.03f);
            worldEnvironment.GlowHdrThreshold = MathF.Max(0.95f, skin.GlowHdrThreshold + hdrDelta - (_nightLightFactor * 0.10f));
        }

        ApplyAtmosphericCloudTinting(dayWeight, duskWeight, nightWeight, dawnWeight, sunRot);
    }

    private bool SupportsExoticWeatherTintTheme() =>
        _activePlanetTheme?.Archetype is PlanetVisualArchetype.BioAlienWorld or
            PlanetVisualArchetype.OceanWorld or
            PlanetVisualArchetype.LavaWorld or
            PlanetVisualArchetype.VolcanicMoon or
            PlanetVisualArchetype.CrystalWorld or
            PlanetVisualArchetype.CryoWorld or
            PlanetVisualArchetype.IceWorld or
            PlanetVisualArchetype.GasGiant or
            PlanetVisualArchetype.RingedIceGiant;

    private void ApplyAtmosphericCloudTinting(
        float dayWeight,
        float duskWeight,
        float nightWeight,
        float dawnWeight,
        Vector3 sunRot)
    {
        float shaderTime = (float)_elapsedSeconds;
        float radY = Mathf.DegToRad(sunRot.Y);
        float radX = Mathf.DegToRad(sunRot.X);
        float cosX = MathF.Max(0.25f, MathF.Cos(radX));
        Vector2 sunDirXz = new Vector2(MathF.Sin(radY), MathF.Cos(radY)).Normalized();
        _sunDirXz = sunDirXz;
        Vector3 sunDir3D = new Vector3(sunDirXz.X * cosX, MathF.Max(0.28f, -MathF.Sin(radX)), sunDirXz.Y * cosX).Normalized();

        if (_activeBodyKind == PlanetBodyKind.Terrestrial)
        {
            Color litCol = (CloudDayLit * dayWeight) + (CloudDawnLit * dawnWeight) + (CloudDuskLit * duskWeight) + (CloudNightLit * nightWeight);
            Color midCol = (CloudDayMid * dayWeight) + (CloudDawnMid * dawnWeight) + (CloudDuskMid * duskWeight) + (CloudNightMid * nightWeight);
            Color shadowCol = (CloudDayShadow * dayWeight) + (CloudDawnShadow * dawnWeight) + (CloudDuskShadow * duskWeight) + (CloudNightShadow * nightWeight);
            Color rimCol = (CloudDayRim * dayWeight) + (CloudDawnRim * dawnWeight) + (CloudDuskRim * duskWeight) + (CloudNightRim * nightWeight);
            Color hazeCol = (CloudDayHaze * dayWeight) + (CloudDawnHaze * dawnWeight) + (CloudDuskHaze * duskWeight) + (CloudNightHaze * nightWeight);
            if (_activePlanetTheme?.Archetype is PlanetVisualArchetype.BioAlienWorld or PlanetVisualArchetype.OceanWorld)
            {
                litCol = litCol.Lerp(_activePlanetTheme.MistHighlightColor, 0.55f);
                midCol = midCol.Lerp(_activePlanetTheme.MistBaseColor, 0.65f);
                shadowCol = shadowCol.Lerp(_activePlanetTheme.MistShadowColor, 0.65f);
                rimCol = rimCol.Lerp(_activePlanetTheme.MistHighlightColor, 0.55f);
                hazeCol = hazeCol.Lerp(_activePlanetTheme.MistHazeColor, 0.70f);
            }

            if (_activeFog3DMaterial is not null && GodotObject.IsInstanceValid(_activeFog3DMaterial))
            {
                PlanetFogShaderFactory.ApplyEarthCloudTint(_activeFog3DMaterial, litCol, midCol, shadowCol, rimCol, hazeCol, sunDirXz, shaderTime);
            }

            if (_activeFog2DMaterial is not null && GodotObject.IsInstanceValid(_activeFog2DMaterial))
            {
                PlanetFogShaderFactory.ApplyEarthCloudTint(_activeFog2DMaterial, litCol, midCol, shadowCol, rimCol, hazeCol, sunDirXz, shaderTime);
            }
        }

        Vector3 cloudSunTint =
            (new Vector3(1.00f, 1.00f, 1.00f) * dayWeight) +
            (new Vector3(1.06f, 0.84f, 0.72f) * dawnWeight) +
            (new Vector3(1.08f, 0.76f, 0.60f) * duskWeight) +
            (new Vector3(0.64f, 0.76f, 0.98f) * nightWeight);
        Vector3 cloudRimTint =
            (new Vector3(1.00f, 0.99f, 0.96f) * dayWeight) +
            (new Vector3(1.10f, 0.74f, 0.56f) * dawnWeight) +
            (new Vector3(1.12f, 0.64f, 0.46f) * duskWeight) +
            (new Vector3(0.74f, 0.84f, 1.00f) * nightWeight);
        if (SupportsExoticWeatherTintTheme())
        {
            Color tc = _activePlanetTheme!.MistHighlightColor;
            Color tr = _activePlanetTheme.AtmosphereRimColor;
            cloudSunTint = cloudSunTint.Lerp(new Vector3(tc.R, tc.G, tc.B), 0.35f);
            cloudRimTint = cloudRimTint.Lerp(new Vector3(tr.R, tr.G, tr.B), 0.40f);
        }

        WeatherCloudShaderFactory.ApplySunTint(_rainCloudMaterial, cloudSunTint, cloudRimTint, sunDir3D, _nightLightFactor, shaderTime);
        WeatherCloudShaderFactory.ApplySunTint(_stormCloudMaterial, cloudSunTint, cloudRimTint, sunDir3D, _nightLightFactor, shaderTime);
        WeatherCloudShaderFactory.ApplySunTint(_blizzardCloudMaterial, cloudSunTint, cloudRimTint, sunDir3D, _nightLightFactor * 0.72f, shaderTime);

        _rainbowSunFactor = Mathf.Clamp((_cycleState.CloudSunTintFactor - 0.08f) / 0.92f, 0.0f, 1.0f);
        Vector3 rainbowWarmTint =
            (Vector3.One * dayWeight) +
            (new Vector3(1.05f, 0.92f, 0.84f) * dawnWeight) +
            (new Vector3(1.08f, 0.86f, 0.76f) * duskWeight) +
            (new Vector3(0.75f, 0.82f, 0.95f) * nightWeight);
        _rainbowMaterial.SetShaderParameter("sun_visibility", _rainbowSunFactor);
        _rainbowMaterial.SetShaderParameter("warm_tint", rainbowWarmTint);
        _rainbowMaterial.SetShaderParameter("shader_time", shaderTime);

        bool showRainbows = _rainbowSunFactor > 0.01f;
        for (int i = 0; i < _rainbowVisuals.Count; i++)
        {
            MeshInstance3D arc = _rainbowVisuals[i];
            if (GodotObject.IsInstanceValid(arc))
            {
                arc.Visible = showRainbows;
            }
        }

        Vector3 snowTint =
            (new Vector3(0.96f, 0.98f, 1.00f) * dayWeight) +
            (new Vector3(1.00f, 0.91f, 0.85f) * dawnWeight) +
            (new Vector3(1.00f, 0.86f, 0.78f) * duskWeight) +
            (new Vector3(0.74f, 0.84f, 0.98f) * nightWeight);
        _snowfallCurtainMaterial.SetShaderParameter("snow_tint", snowTint);
        _snowfallCurtainMaterial.SetShaderParameter("night_dim", (nightWeight * 0.80f) + (duskWeight * 0.25f));
        _snowfallCurtainMaterial.SetShaderParameter("shader_time", shaderTime);
    }

    private void UpdateEraNightLights(float nightFactor)
    {
        float t = (float)_elapsedSeconds;
        float globalFlicker = 0.92f + (0.08f * MathF.Sin(t * 9.3f)) + (0.05f * MathF.Cos(t * 17.1f));

        _ancientFlameMaterial.EmissionEnergyMultiplier = (0.18f + (nightFactor * 2.25f)) * globalFlicker;
        _streetLightGlowMaterial.EmissionEnergyMultiplier = 0.06f + (nightFactor * 2.15f);
        _modernSkylineGlowMaterial.EmissionEnergyMultiplier = 0.12f + (nightFactor * 2.05f);

        if (nightFactor > 0.02f)
        {
            UpdateFlameList(_planetFlameVisuals, t);
            UpdateFlameList(_cityFlameVisuals, t);
        }

        UpdateOmniList(_planetOmniLights, nightFactor, t);
        UpdateOmniList(_cityOmniLights, nightFactor, t);
    }

    private static void UpdateFlameList(List<FlameVisual> flames, float t)
    {
        for (int i = 0; i < flames.Count; i++)
        {
            FlameVisual fv = flames[i];
            if (!GodotObject.IsInstanceValid(fv.FlameNode))
            {
                continue;
            }

            float wave = 0.88f + (0.18f * MathF.Sin((t * 10.5f) + fv.PhaseOffset)) + (0.09f * MathF.Cos((t * 19.2f) + (fv.PhaseOffset * 1.7f)));
            fv.FlameNode.Scale = new Vector3(1.0f, wave, 1.0f);
        }
    }

    private static void UpdateOmniList(List<OmniLightEntry> entries, float nightFactor, float t)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            OmniLightEntry entry = entries[i];
            if (nightFactor <= 0.01f)
            {
                entry.Light.LightEnergy = 0.0f;
                entry.Light.Visible = false;
                continue;
            }

            entry.Light.Visible = true;
            float flicker = entry.Flickers
                ? 0.86f + (0.14f * MathF.Sin((t * 8.7f) + entry.PhaseOffset)) + (0.08f * MathF.Cos((t * 15.3f) + entry.PhaseOffset))
                : 1.0f;
            entry.Light.LightEnergy = entry.BaseEnergy * nightFactor * flicker;
        }
    }

    private static uint ComputeCoordHash(int q, int r) =>
        unchecked((uint)((q * 73856093) ^ (r * 19349663)));

    private static float ComputeCoordPhase(int q, int r) =>
        (ComputeCoordHash(q, r) & 0xFFU) / 255.0f * MathF.Tau;

    private static void ClearChildren(Node? node)
    {
        if (node is null)
        {
            return;
        }

        for (int i = node.GetChildCount() - 1; i >= 0; i--)
        {
            Node child = node.GetChild(i);
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
