using System.Globalization;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class DayNightWeatherController
{
    private void UpdateCyclePhase(float dt)
    {
        if (_mode == TimeOfDayMode.AutoCycle)
        {
            _cyclePhase = (_cyclePhase + (dt / FullCycleSeconds)) % 1.0f;
            return;
        }

        float target = _mode switch
        {
            TimeOfDayMode.Day => DayPhase,
            TimeOfDayMode.Dusk => DuskPhase,
            _ => NightPhase,
        };

        float diff = target - _cyclePhase;
        if (diff > 0.5f) diff -= 1.0f;
        if (diff < -0.5f) diff += 1.0f;

        float blend = 1.0f - MathF.Exp(-4.5f * dt);
        _cyclePhase = (_cyclePhase + (diff * blend) + 1.0f) % 1.0f;
    }

    private void ApplyLightingAndEnvironment(
        bool isSpaceScale,
        VisualSkin3DProfile skin,
        DirectionalLight3D? sunLight,
        DirectionalLight3D? fillLight,
        Godot.Environment? worldEnvironment)
    {
        if (isSpaceScale)
        {
            _nightLightFactor = 0.0f;
            if (sunLight is not null)
            {
                sunLight.LightColor = skin.SunLightColor;
                sunLight.LightEnergy = skin.SunLightEnergy;
                sunLight.RotationDegrees = skin.SunRotationDegrees;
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
                worldEnvironment.AdjustmentBrightness = skin.AdjustmentBrightness;
                worldEnvironment.AdjustmentContrast = skin.AdjustmentContrast;
                worldEnvironment.AdjustmentSaturation = skin.AdjustmentSaturation;
                worldEnvironment.GlowIntensity = skin.GlowIntensity;
                worldEnvironment.GlowBloom = skin.GlowBloom;
                worldEnvironment.GlowHdrThreshold = skin.GlowHdrThreshold;
            }

            return;
        }

        // Compute smooth Dawn -> Day -> Dusk -> Night weights across _cyclePhase [0, 1).
        float duskWeight = EvaluatePhaseBell(_cyclePhase, center: 0.54f, halfWidth: 0.13f);
        float nightWeight = EvaluatePhaseBell(_cyclePhase, center: 0.80f, halfWidth: 0.17f);
        float dawnWeight = EvaluatePhaseBell(_cyclePhase, center: 0.03f, halfWidth: 0.10f);
        float dayWeight = Math.Max(0.0f, 1.0f - Math.Min(1.0f, duskWeight + nightWeight + dawnWeight));
        float total = dayWeight + duskWeight + nightWeight + dawnWeight;
        dayWeight /= total;
        duskWeight /= total;
        nightWeight /= total;
        dawnWeight /= total;

        _nightLightFactor = Mathf.Clamp((duskWeight * 0.55f) + nightWeight + (dawnWeight * 0.25f), 0.0f, 1.0f);

        Color sunCol = (skin.SunLightColor * dayWeight)
            + (DuskSunColor * duskWeight)
            + (NightMoonColor * nightWeight)
            + (DawnSunColor * dawnWeight);
        float sunEnergy = (skin.SunLightEnergy * dayWeight)
            + (0.82f * duskWeight)
            + (0.34f * nightWeight)
            + (0.76f * dawnWeight);

        Vector3 sunRot = new(
            (skin.SunRotationDegrees.X * dayWeight) + (-20.0f * duskWeight) + (-52.0f * nightWeight) + (-22.0f * dawnWeight),
            (skin.SunRotationDegrees.Y * dayWeight) + (88.0f * duskWeight) + (-125.0f * nightWeight) + (-68.0f * dawnWeight),
            0.0f);

        if (sunLight is not null)
        {
            sunLight.LightColor = sunCol;
            sunLight.LightEnergy = sunEnergy;
            sunLight.RotationDegrees = sunRot;
        }

        if (fillLight is not null)
        {
            fillLight.LightColor = (skin.FillLightColor * dayWeight)
                + (Color.FromHtml("#7B60A8") * duskWeight)
                + (Color.FromHtml("#1D3366") * nightWeight)
                + (Color.FromHtml("#7CA2DC") * dawnWeight);
            fillLight.LightEnergy = (skin.FillLightEnergy * dayWeight)
                + (0.22f * duskWeight)
                + (0.16f * nightWeight)
                + (0.22f * dawnWeight);
        }

        if (worldEnvironment is not null)
        {
            worldEnvironment.BackgroundColor = (skin.PlanetBackgroundColor * dayWeight)
                + (DuskBackgroundColor * duskWeight)
                + (NightBackgroundColor * nightWeight)
                + (Color.FromHtml("#192140") * dawnWeight);
            worldEnvironment.AmbientLightColor = (skin.AmbientColorPlanet * dayWeight)
                + (DuskAmbientColor * duskWeight)
                + (NightAmbientColor * nightWeight)
                + (Color.FromHtml("#3A3852") * dawnWeight);
            worldEnvironment.AmbientLightEnergy = (skin.AmbientEnergyPlanet * dayWeight)
                + (0.30f * duskWeight)
                + (0.24f * nightWeight)
                + (0.32f * dawnWeight);
            worldEnvironment.TonemapMode = Godot.Environment.ToneMapper.Agx;
            worldEnvironment.TonemapExposure = skin.TonemapExposure;
            worldEnvironment.TonemapWhite = skin.TonemapWhite;
            worldEnvironment.TonemapAgxWhite = skin.TonemapWhite;
            worldEnvironment.TonemapAgxContrast = skin.TonemapAgxContrast;
            worldEnvironment.SsaoEnabled = true;
            worldEnvironment.AdjustmentBrightness = skin.AdjustmentBrightness;
            worldEnvironment.AdjustmentContrast = skin.AdjustmentContrast;
            worldEnvironment.AdjustmentSaturation = skin.AdjustmentSaturation + (nightWeight * 0.06f);
            worldEnvironment.GlowIntensity = skin.GlowIntensity + (_nightLightFactor * 0.14f);
            worldEnvironment.GlowBloom = skin.GlowBloom + (_nightLightFactor * 0.03f);
            worldEnvironment.GlowHdrThreshold = MathF.Max(1.08f, skin.GlowHdrThreshold - (_nightLightFactor * 0.10f));
        }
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

    private static float EvaluatePhaseBell(float phase, float center, float halfWidth)
    {
        float dist = MathF.Abs(phase - center);
        if (dist > 0.5f)
        {
            dist = 1.0f - dist;
        }

        if (dist >= halfWidth)
        {
            return 0.0f;
        }

        float t = 1.0f - (dist / halfWidth);
        return t * t * (3.0f - (2.0f * t));
    }

    private static float ComputeCoordPhase(int q, int r)
    {
        uint hash = unchecked((uint)((q * 73856093) ^ (r * 19349663)));
        return (hash & 0xFF) / 255.0f * MathF.Tau;
    }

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
