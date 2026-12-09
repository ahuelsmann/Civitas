using System.Globalization;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum TimeOfDayMode
{
    AutoCycle = 0,
    Day = 1,
    Dusk = 2,
    Night = 3,
}

internal static class TimeOfDayModeExtensions
{
    public static TimeOfDayMode CycleNext(this TimeOfDayMode mode) =>
        mode switch
        {
            TimeOfDayMode.AutoCycle => TimeOfDayMode.Day,
            TimeOfDayMode.Day => TimeOfDayMode.Dusk,
            TimeOfDayMode.Dusk => TimeOfDayMode.Night,
            _ => TimeOfDayMode.AutoCycle,
        };

    public static string GetButtonLabel(this TimeOfDayMode mode) =>
        mode switch
        {
            TimeOfDayMode.AutoCycle => "Cycle: Auto",
            TimeOfDayMode.Day => "Cycle: Day",
            TimeOfDayMode.Dusk => "Cycle: Dusk",
            TimeOfDayMode.Night => "Cycle: Night",
            _ => "Cycle: Auto",
        };
}

/// <summary>
/// Coordinates the smooth Day/Night lighting cycle, era-aware night illumination
/// (Ancient campfires and torches transitioning to Modern streetlights and glowing skylines),
/// and animated 3D/2D planetary tile weather (Rain Clouds, Storm Clouds with lightning, and spinning Tornadoes).
/// </summary>
internal sealed class DayNightWeatherController : IDisposable
{
    private const float FullCycleSeconds = 64.0f;
    private const float DayPhase = 0.25f;
    private const float DuskPhase = 0.54f;
    private const float NightPhase = 0.82f;
    private const int MaxPlanetOmniLights = 14;
    private const int MaxCityOmniLights = 12;
    private const int MaxStormFlashLights = 4;

    private static readonly Color CampfireColor = Color.FromHtml("#FF9436");
    private static readonly Color CampfireFlameCore = Color.FromHtml("#FFB84D");
    private static readonly Color StreetlightBulbColor = Color.FromHtml("#FDE68A");
    private static readonly Color SkylineWindowWarm = Color.FromHtml("#FEF08A");
    private static readonly Color SkylineWindowCyan = Color.FromHtml("#38BDF8");
    private static readonly Color DuskSunColor = Color.FromHtml("#FF9E5E");
    private static readonly Color NightMoonColor = Color.FromHtml("#4E74B8");
    private static readonly Color DawnSunColor = Color.FromHtml("#FFB68A");
    private static readonly Color NightAmbientColor = Color.FromHtml("#0F1A34");
    private static readonly Color DuskAmbientColor = Color.FromHtml("#3A2B48");
    private static readonly Color NightBackgroundColor = Color.FromHtml("#050A18");
    private static readonly Color DuskBackgroundColor = Color.FromHtml("#1D1938");
    private static readonly Color LightningFlashColor = Color.FromHtml("#BFDBFE");

    private readonly StandardMaterial3D _ancientFlameMaterial;
    private readonly StandardMaterial3D _streetLightGlowMaterial;
    private readonly StandardMaterial3D _modernSkylineGlowMaterial;
    private readonly StandardMaterial3D _rainCloudMaterial;
    private readonly StandardMaterial3D _rainDropMaterial;
    private readonly StandardMaterial3D _stormCloudMaterial;
    private readonly StandardMaterial3D _lightningBoltMaterial;
    private readonly StandardMaterial3D _tornadoFunnelMaterial;
    private readonly StandardMaterial3D _tornadoDebrisMaterial;
    private readonly StandardMaterial3D _nightPropShadedMaterial;

    private readonly ArrayMesh _rainCloudMesh;
    private readonly ArrayMesh _rainDropsMesh;
    private readonly ArrayMesh _stormCloudMesh;
    private readonly ArrayMesh _lightningBoltMesh;
    private readonly ArrayMesh _tornadoFunnelMesh;
    private readonly ArrayMesh _tornadoDebrisMesh;
    private readonly Dictionary<WeatherKind, ImageTexture> _weather2DTextures = [];

    private Node3D? _planetWeather3DRoot;
    private Node3D? _planetWeather2DRoot;
    private Node3D? _planetNightLights3DRoot;
    private Node3D? _cityNightLights3DRoot;

    private readonly List<RainCloudVisual> _rainVisuals = [];
    private readonly List<StormCloudVisual> _stormVisuals = [];
    private readonly List<TornadoVisual> _tornadoVisuals = [];
    private readonly List<FlameVisual> _planetFlameVisuals = [];
    private readonly List<FlameVisual> _cityFlameVisuals = [];
    private readonly List<OmniLightEntry> _planetOmniLights = [];
    private readonly List<OmniLightEntry> _cityOmniLights = [];
    private readonly List<OmniLight3D> _stormFlashPool = [];

    private TimeOfDayMode _mode = TimeOfDayMode.AutoCycle;
    private float _cyclePhase = DayPhase;
    private float _nightLightFactor;
    private double _elapsedSeconds;
    private bool _isDisposed;

    private sealed class RainCloudVisual
    {
        public required Node3D CloudNode { get; init; }
        public required Node3D DropsNode { get; init; }
        public required float BaseCloudY { get; init; }
        public required float PhaseOffset { get; init; }
    }

    private sealed class StormCloudVisual
    {
        public required Node3D CloudNode { get; init; }
        public required Node3D BoltNode { get; init; }
        public required Vector3 BoltWorldPosition { get; init; }
        public required float BaseCloudY { get; init; }
        public required float PhaseOffset { get; init; }
    }

    private sealed class TornadoVisual
    {
        public required Node3D FunnelNode { get; init; }
        public required Node3D DebrisNode { get; init; }
        public required float BaseY { get; init; }
        public required float PhaseOffset { get; init; }
    }

    private sealed class FlameVisual
    {
        public required Node3D FlameNode { get; init; }
        public required float PhaseOffset { get; init; }
    }

    private sealed class OmniLightEntry
    {
        public required OmniLight3D Light { get; init; }
        public required float BaseEnergy { get; init; }
        public required float PhaseOffset { get; init; }
        public required bool Flickers { get; init; }
    }

    public DayNightWeatherController()
    {
        _ancientFlameMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = CampfireColor,
            EmissionEnergyMultiplier = 0.25f,
        };

        _streetLightGlowMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = StreetlightBulbColor,
            EmissionEnergyMultiplier = 0.10f,
        };

        _modernSkylineGlowMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = SkylineWindowWarm,
            EmissionEnergyMultiplier = 0.15f,
        };

        _nightPropShadedMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.72f);

        _rainCloudMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.92f, transparent: true);
        _rainDropMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };

        _stormCloudMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.95f, transparent: true);
        _lightningBoltMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = LightningFlashColor,
            EmissionEnergyMultiplier = 3.60f,
        };

        _tornadoFunnelMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.86f);
        _tornadoDebrisMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.90f);

        _rainCloudMesh = BuildRainCloudMesh();
        _rainDropsMesh = BuildRainDropsMesh();
        _stormCloudMesh = BuildStormCloudMesh();
        _lightningBoltMesh = BuildLightningBoltMesh();
        _tornadoFunnelMesh = BuildTornadoFunnelMesh();
        _tornadoDebrisMesh = BuildTornadoDebrisMesh();

        _weather2DTextures[WeatherKind.RainCloud] = CreateWeatherIconTexture(WeatherKind.RainCloud);
        _weather2DTextures[WeatherKind.StormCloud] = CreateWeatherIconTexture(WeatherKind.StormCloud);
        _weather2DTextures[WeatherKind.Tornado] = CreateWeatherIconTexture(WeatherKind.Tornado);
    }

    public TimeOfDayMode Mode => _mode;

    public float CyclePhase => _cyclePhase;

    public float NightLightFactor => _nightLightFactor;

    public void CycleMode()
    {
        _mode = _mode.CycleNext();
    }

    public string GetActivePhaseLabel()
    {
        return _cyclePhase switch
        {
            >= 0.10f and < 0.44f => "Day",
            >= 0.44f and < 0.64f => "Dusk",
            >= 0.64f and < 0.94f => "Night",
            _ => "Dawn",
        };
    }

    public void AttachPlanetRoots(Node3D planetLayer)
    {
        ArgumentNullException.ThrowIfNull(planetLayer);

        _planetNightLights3DRoot = new Node3D { Name = "PlanetEraNightLights" };
        _planetWeather3DRoot = new Node3D { Name = "PlanetWeather3D" };
        _planetWeather2DRoot = new Node3D { Name = "PlanetWeather2D" };

        planetLayer.AddChild(_planetNightLights3DRoot);
        planetLayer.AddChild(_planetWeather3DRoot);
        planetLayer.AddChild(_planetWeather2DRoot);
    }

    public void AttachCityRoot(Node3D cityLayer)
    {
        ArgumentNullException.ThrowIfNull(cityLayer);
        _cityNightLights3DRoot = new Node3D { Name = "CityEraNightLights" };
        cityLayer.AddChild(_cityNightLights3DRoot);
    }

    public void ApplyPresentationVisibility(bool isSymbolic2DMode)
    {
        bool is3D = !isSymbolic2DMode;
        if (_planetNightLights3DRoot is not null)
        {
            _planetNightLights3DRoot.Visible = is3D;
        }

        if (_planetWeather3DRoot is not null)
        {
            _planetWeather3DRoot.Visible = is3D;
        }

        if (_planetWeather2DRoot is not null)
        {
            _planetWeather2DRoot.Visible = isSymbolic2DMode;
        }

        if (_cityNightLights3DRoot is not null)
        {
            _cityNightLights3DRoot.Visible = is3D;
        }
    }

    public void RefreshPlanetAtmosphere(
        PlanetTurnSession session,
        Func<HexCoord, IEnumerable<HexCoord>> wrapEnumerator,
        Func<HexCoord, Vector3> tileTopResolver,
        Func<HexCoord, VisibilityState> visualVisibilityResolver,
        HexCoord? crossingCoord,
        bool isSymbolic2DMode)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(wrapEnumerator);
        ArgumentNullException.ThrowIfNull(tileTopResolver);
        ArgumentNullException.ThrowIfNull(visualVisibilityResolver);

        RefreshPlanetNightLights(session, wrapEnumerator, tileTopResolver, visualVisibilityResolver, crossingCoord);
        RefreshPlanetWeather(session, wrapEnumerator, tileTopResolver, visualVisibilityResolver);
        ApplyPresentationVisibility(isSymbolic2DMode);
    }

    public void RefreshCityNightLights(PlanetTurnSession session, CityMap? cityMap, bool isSymbolic2DMode)
    {
        ArgumentNullException.ThrowIfNull(session);

        _cityOmniLights.Clear();
        _cityFlameVisuals.Clear();
        ClearChildren(_cityNightLights3DRoot);

        if (_cityNightLights3DRoot is null || cityMap is null)
        {
            return;
        }

        bool isModernCity = session.HasSpaceEraUnlocked()
            || cityMap.HasLandmark(CityLandmarkKind.PowerPlant)
            || cityMap.HasSpaceport;

        using var propSurf = new SurfaceTool();
        propSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var flameOrBulbSurf = new SurfaceTool();
        flameOrBulbSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var skylineSurf = new SurfaceTool();
        skylineSurf.Begin(Mesh.PrimitiveType.Triangles);

        var omniCandidates = new List<(Vector3 Pos, float Energy, float Phase, bool Flickers)>();

        for (int row = 0; row < cityMap.Dimensions.Height; row++)
        {
            for (int col = 0; col < cityMap.Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                CityTileState tile = cityMap.GetTile(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, CityMapSceneRenderer.CityHexRadius, 0.22f);
                float phase = ComputeCoordPhase(col, row);

                if (isModernCity)
                {
                    if (tile.HasRoad)
                    {
                        AddCityStreetlightPair(propSurf, flameOrBulbSurf, center, col, row);
                        if (((col + row) & 1) == 0)
                        {
                            omniCandidates.Add((center + new Vector3(0.0f, 0.56f, 0.0f), 1.35f, phase, false));
                        }
                    }

                    if (tile.Landmark != CityLandmarkKind.None)
                    {
                        omniCandidates.Add((center + new Vector3(0.0f, 0.65f, 0.0f), 1.75f, phase, false));
                    }
                    else if (tile.Zone != CityZoneKind.None && tile.DevelopmentLevel >= 2)
                    {
                        AddCitySkylineBeacons(skylineSurf, center, tile.Zone, tile.DevelopmentLevel);
                    }
                }
                else
                {
                    if (tile.Landmark == CityLandmarkKind.TownHall)
                    {
                        AddAncientTorchCluster(propSurf, flameOrBulbSurf, _cityNightLights3DRoot, _cityFlameVisuals, center, count: 4, radius: 0.64f, phase);
                        omniCandidates.Add((center + new Vector3(0.0f, 0.68f, 0.0f), 1.85f, phase, true));
                    }
                    else if (tile.Landmark != CityLandmarkKind.None)
                    {
                        AddAncientTorchCluster(propSurf, flameOrBulbSurf, _cityNightLights3DRoot, _cityFlameVisuals, center, count: 2, radius: 0.46f, phase);
                        omniCandidates.Add((center + new Vector3(0.0f, 0.50f, 0.0f), 1.35f, phase, true));
                    }
                    else if (tile.Zone != CityZoneKind.None && tile.DevelopmentLevel >= 1)
                    {
                        AddAncientCampfire(propSurf, flameOrBulbSurf, _cityNightLights3DRoot, _cityFlameVisuals, center + new Vector3(0.32f, 0.026f, 0.26f), scale: 0.72f, phase);
                        if (((col + row) & 1) == 0)
                        {
                            omniCandidates.Add((center + new Vector3(0.32f, 0.34f, 0.26f), 0.95f, phase, true));
                        }
                    }
                }
            }
        }

        _cityNightLights3DRoot.AddChild(new MeshInstance3D
        {
            Name = "CityNightLightPosts",
            Mesh = propSurf.Commit(),
            MaterialOverride = _nightPropShadedMaterial,
        });

        _cityNightLights3DRoot.AddChild(new MeshInstance3D
        {
            Name = isModernCity ? "CityStreetlightBulbs" : "CityTorchesAndFlames",
            Mesh = flameOrBulbSurf.Commit(),
            MaterialOverride = isModernCity ? _streetLightGlowMaterial : _ancientFlameMaterial,
        });

        if (isModernCity)
        {
            _cityNightLights3DRoot.AddChild(new MeshInstance3D
            {
                Name = "CitySkylineBeacons",
                Mesh = skylineSurf.Commit(),
                MaterialOverride = _modernSkylineGlowMaterial,
            });
        }

        int lightBudget = Math.Min(MaxCityOmniLights, omniCandidates.Count);
        Color lightCol = isModernCity ? StreetlightBulbColor : CampfireColor;
        for (int i = 0; i < lightBudget; i++)
        {
            (Vector3 pos, float energy, float phase, bool flickers) = omniCandidates[i];
            var omni = new OmniLight3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"CityNightOmni_{i}"),
                Position = pos,
                LightColor = lightCol,
                LightEnergy = 0.0f,
                OmniRange = isModernCity ? 3.2f : 2.8f,
                OmniAttenuation = 1.45f,
                ShadowEnabled = false,
            };
            _cityNightLights3DRoot.AddChild(omni);
            _cityOmniLights.Add(new OmniLightEntry
            {
                Light = omni,
                BaseEnergy = energy,
                PhaseOffset = phase,
                Flickers = flickers,
            });
        }

        ApplyPresentationVisibility(isSymbolic2DMode);
    }

    public void Update(
        double deltaSeconds,
        MapScale activeScale,
        VisualSkin3DProfile skin,
        DirectionalLight3D? sunLight,
        DirectionalLight3D? fillLight,
        Godot.Environment? worldEnvironment,
        CityMapSceneRenderer cityRenderer)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(cityRenderer);

        float dt = (float)Math.Clamp(deltaSeconds, 0.0, 0.1);
        _elapsedSeconds += dt;

        UpdateCyclePhase(dt);
        bool isSpaceScale = activeScale is MapScale.StarSystem or MapScale.Galaxy;
        ApplyLightingAndEnvironment(isSpaceScale, skin, sunLight, fillLight, worldEnvironment);

        float nightFactor = isSpaceScale ? 0.0f : _nightLightFactor;
        cityRenderer.UpdateNightLighting(nightFactor);
        UpdateEraNightLights(nightFactor);

        if (activeScale == MapScale.Planet)
        {
            UpdateAnimatedWeather(dt, nightFactor);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _rainVisuals.Clear();
        _stormVisuals.Clear();
        _tornadoVisuals.Clear();
        _planetFlameVisuals.Clear();
        _cityFlameVisuals.Clear();
        _planetOmniLights.Clear();
        _cityOmniLights.Clear();
        _stormFlashPool.Clear();

        foreach (ImageTexture tex in _weather2DTextures.Values)
        {
            tex.Dispose();
        }

        _weather2DTextures.Clear();

        _rainCloudMesh.Dispose();
        _rainDropsMesh.Dispose();
        _stormCloudMesh.Dispose();
        _lightningBoltMesh.Dispose();
        _tornadoFunnelMesh.Dispose();
        _tornadoDebrisMesh.Dispose();

        _ancientFlameMaterial.Dispose();
        _streetLightGlowMaterial.Dispose();
        _modernSkylineGlowMaterial.Dispose();
        _rainCloudMaterial.Dispose();
        _rainDropMaterial.Dispose();
        _stormCloudMaterial.Dispose();
        _lightningBoltMaterial.Dispose();
        _tornadoFunnelMaterial.Dispose();
        _tornadoDebrisMaterial.Dispose();
        _nightPropShadedMaterial.Dispose();
    }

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
                worldEnvironment.TonemapExposure = skin.TonemapExposure;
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
            worldEnvironment.TonemapExposure = skin.TonemapExposure;
            worldEnvironment.AdjustmentBrightness = skin.AdjustmentBrightness;
            worldEnvironment.AdjustmentContrast = skin.AdjustmentContrast;
            worldEnvironment.AdjustmentSaturation = skin.AdjustmentSaturation + (nightWeight * 0.08f);
            worldEnvironment.GlowIntensity = skin.GlowIntensity + (_nightLightFactor * 0.16f);
            worldEnvironment.GlowBloom = skin.GlowBloom + (_nightLightFactor * 0.04f);
            worldEnvironment.GlowHdrThreshold = MathF.Max(0.95f, skin.GlowHdrThreshold - (_nightLightFactor * 0.22f));
        }
    }

    private void UpdateEraNightLights(float nightFactor)
    {
        float t = (float)_elapsedSeconds;
        float globalFlicker = 0.92f + (0.08f * MathF.Sin(t * 9.3f)) + (0.05f * MathF.Cos(t * 17.1f));

        _ancientFlameMaterial.EmissionEnergyMultiplier = (0.18f + (nightFactor * 2.55f)) * globalFlicker;
        _streetLightGlowMaterial.EmissionEnergyMultiplier = 0.06f + (nightFactor * 2.50f);
        _modernSkylineGlowMaterial.EmissionEnergyMultiplier = 0.12f + (nightFactor * 2.35f);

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

    private void UpdateAnimatedWeather(float dt, float nightFactor)
    {
        float t = (float)_elapsedSeconds;

        for (int i = 0; i < _rainVisuals.Count; i++)
        {
            RainCloudVisual rain = _rainVisuals[i];
            float bob = MathF.Sin((t * 1.45f) + rain.PhaseOffset) * 0.045f;
            Vector3 cloudPos = rain.CloudNode.Position;
            rain.CloudNode.Position = new Vector3(cloudPos.X, rain.BaseCloudY + bob, cloudPos.Z);

            float dropCycle = ((t * 1.65f) + (rain.PhaseOffset * 0.25f)) % 1.0f;
            Vector3 dropPos = rain.DropsNode.Position;
            rain.DropsNode.Position = new Vector3(dropPos.X, rain.BaseCloudY - 0.14f - (dropCycle * 0.42f), dropPos.Z);
        }

        int flashLightIndex = 0;
        for (int i = 0; i < _stormFlashPool.Count; i++)
        {
            _stormFlashPool[i].Visible = false;
        }

        for (int i = 0; i < _stormVisuals.Count; i++)
        {
            StormCloudVisual storm = _stormVisuals[i];
            float bob = MathF.Sin((t * 1.85f) + storm.PhaseOffset) * 0.05f;
            Vector3 cloudPos = storm.CloudNode.Position;
            storm.CloudNode.Position = new Vector3(cloudPos.X, storm.BaseCloudY + bob, cloudPos.Z);

            // Periodic crisp double-flicker lightning flash (~every 3.4s per storm cloud).
            float cycle = ((t * 0.30f) + (storm.PhaseOffset * 0.17f)) % 1.0f;
            bool isFlashing = cycle < 0.032f || (cycle >= 0.052f && cycle < 0.078f);
            storm.BoltNode.Visible = isFlashing;
            if (isFlashing && flashLightIndex < _stormFlashPool.Count)
            {
                OmniLight3D flashLight = _stormFlashPool[flashLightIndex++];
                flashLight.Position = storm.BoltWorldPosition + new Vector3(0.0f, 0.48f, 0.0f);
                flashLight.LightEnergy = 2.6f + (nightFactor * 2.2f);
                flashLight.Visible = true;
            }
        }

        for (int i = 0; i < _tornadoVisuals.Count; i++)
        {
            TornadoVisual tornado = _tornadoVisuals[i];
            tornado.FunnelNode.RotateY(dt * 5.6f);
            tornado.DebrisNode.RotateY(-dt * 8.4f);
            float swayX = MathF.Sin((t * 2.7f) + tornado.PhaseOffset) * 0.05f;
            float swayZ = MathF.Cos((t * 2.3f) + tornado.PhaseOffset) * 0.05f;
            tornado.FunnelNode.Rotation = new Vector3(swayX, tornado.FunnelNode.Rotation.Y, swayZ);
            tornado.FunnelNode.Position = new Vector3(
                tornado.FunnelNode.Position.X,
                tornado.BaseY + (MathF.Sin((t * 3.1f) + tornado.PhaseOffset) * 0.02f),
                tornado.FunnelNode.Position.Z);
        }
    }

    private void RefreshPlanetNightLights(
        PlanetTurnSession session,
        Func<HexCoord, IEnumerable<HexCoord>> wrapEnumerator,
        Func<HexCoord, Vector3> tileTopResolver,
        Func<HexCoord, VisibilityState> visualVisibilityResolver,
        HexCoord? crossingCoord)
    {
        _planetFlameVisuals.Clear();
        _planetOmniLights.Clear();
        ClearChildren(_planetNightLights3DRoot);

        if (_planetNightLights3DRoot is null)
        {
            return;
        }

        bool isModernEra = session.HasSpaceEraUnlocked();

        using var propSurf = new SurfaceTool();
        propSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var flameOrBulbSurf = new SurfaceTool();
        flameOrBulbSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var skylineSurf = new SurfaceTool();
        skylineSurf.Begin(Mesh.PrimitiveType.Triangles);

        var omniCandidates = new List<(Vector3 Pos, float Energy, float Phase, bool Flickers)>();

        // 1. Classic player settlements (PioneerCamp & AncientCity)
        foreach ((int tileIndex, SettlementStage stage) in session.Settlements)
        {
            HexCoord canon = HexCoord.FromOffset(tileIndex % session.Dimensions.Width, tileIndex / session.Dimensions.Width);
            if (visualVisibilityResolver(canon) == VisibilityState.Unexplored)
            {
                continue;
            }

            foreach (HexCoord visual in wrapEnumerator(canon))
            {
                Vector3 top = tileTopResolver(visual);
                float phase = ComputeCoordPhase(visual.Q, visual.R);
                if (isModernEra)
                {
                    AddPlanetModernCityLights(propSurf, flameOrBulbSurf, skylineSurf, top, isLarge: stage == SettlementStage.City);
                    omniCandidates.Add((top + new Vector3(0.0f, 0.56f, 0.0f), stage == SettlementStage.City ? 1.85f : 1.35f, phase, false));
                }
                else
                {
                    int torchCount = stage == SettlementStage.City ? 4 : 2;
                    AddAncientCampfire(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top + new Vector3(0.30f, 0.0f, 0.28f), scale: 0.52f, phase);
                    AddAncientTorchCluster(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top, torchCount, radius: 0.46f, phase, scale: 0.54f);
                    omniCandidates.Add((top + new Vector3(0.0f, 0.45f, 0.0f), stage == SettlementStage.City ? 1.65f : 1.25f, phase, true));
                }
            }
        }

        // 2. Specialized sites (Outpost, SmallCity, LargeCity, BorderPost, Industrial, Military, Area 51)
        foreach (SpecializedSiteState site in session.Sites.AllSites)
        {
            if (visualVisibilityResolver(site.Position) == VisibilityState.Unexplored)
            {
                continue;
            }

            foreach (HexCoord visual in wrapEnumerator(site.Position))
            {
                Vector3 top = tileTopResolver(visual);
                float phase = ComputeCoordPhase(visual.Q, visual.R);
                if (isModernEra)
                {
                    bool isCity = site.Kind is SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity or SpecializedSiteKind.IndustrialDistrict;
                    AddPlanetModernCityLights(propSurf, flameOrBulbSurf, skylineSurf, top, isLarge: isCity);
                    omniCandidates.Add((top + new Vector3(0.0f, 0.52f, 0.0f), 1.45f, phase, false));
                }
                else
                {
                    AddAncientCampfire(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top + new Vector3(-0.28f, 0.0f, 0.24f), scale: 0.48f, phase);
                    omniCandidates.Add((top + new Vector3(0.0f, 0.42f, 0.0f), 1.15f, phase, true));
                }
            }
        }

        // 3. Settler campfires (Ancient Era)
        if (!isModernEra)
        {
            foreach (PlanetaryUnitState unit in session.Units)
            {
                if (!unit.IsAlive || unit.Kind != UnitKind.Settler)
                {
                    continue;
                }

                bool isPlayer = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
                if (!isPlayer && visualVisibilityResolver(unit.Position) != VisibilityState.Visible)
                {
                    continue;
                }

                foreach (HexCoord visual in wrapEnumerator(unit.Position))
                {
                    Vector3 top = tileTopResolver(visual);
                    float phase = ComputeCoordPhase(visual.Q, visual.R);
                    AddAncientCampfire(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top + new Vector3(0.32f, 0.0f, -0.24f), scale: 0.45f, phase);
                    omniCandidates.Add((top + new Vector3(0.32f, 0.34f, -0.24f), 0.95f, phase, true));
                }
            }
        }

        // 4. Planet Roads (Modern Era streetlights) & Border Crossing watchfires/streetlights
        if (isModernEra)
        {
            foreach (HexCoord roadCoord in session.RoadTiles)
            {
                if (visualVisibilityResolver(roadCoord) == VisibilityState.Unexplored)
                {
                    continue;
                }

                foreach (HexCoord visual in wrapEnumerator(roadCoord))
                {
                    Vector3 top = tileTopResolver(visual);
                    AddPlanetStreetlight(propSurf, flameOrBulbSurf, top + new Vector3(0.18f, 0.0f, -0.16f));
                    AddPlanetStreetlight(propSurf, flameOrBulbSurf, top + new Vector3(-0.18f, 0.0f, 0.16f));
                    if (((roadCoord.Q + roadCoord.R) & 1) == 0)
                    {
                        omniCandidates.Add((top + new Vector3(0.0f, 0.40f, 0.0f), 0.90f, ComputeCoordPhase(visual.Q, visual.R), false));
                    }
                }
            }
        }

        if (crossingCoord.HasValue && visualVisibilityResolver(crossingCoord.Value) != VisibilityState.Unexplored)
        {
            foreach (HexCoord visual in wrapEnumerator(crossingCoord.Value))
            {
                Vector3 top = tileTopResolver(visual);
                float phase = ComputeCoordPhase(visual.Q, visual.R);
                if (isModernEra)
                {
                    AddPlanetStreetlight(propSurf, flameOrBulbSurf, top + new Vector3(-0.28f, 0.0f, -0.26f));
                    AddPlanetStreetlight(propSurf, flameOrBulbSurf, top + new Vector3(0.28f, 0.0f, 0.26f));
                }
                else
                {
                    AddAncientTorchCluster(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top, count: 2, radius: 0.36f, phase, scale: 0.48f);
                }
            }
        }

        _planetNightLights3DRoot.AddChild(new MeshInstance3D
        {
            Name = "PlanetNightLightPosts",
            Mesh = propSurf.Commit(),
            MaterialOverride = _nightPropShadedMaterial,
        });

        _planetNightLights3DRoot.AddChild(new MeshInstance3D
        {
            Name = isModernEra ? "PlanetStreetlightBulbs" : "PlanetCampfiresAndTorches",
            Mesh = flameOrBulbSurf.Commit(),
            MaterialOverride = isModernEra ? _streetLightGlowMaterial : _ancientFlameMaterial,
        });

        if (isModernEra)
        {
            _planetNightLights3DRoot.AddChild(new MeshInstance3D
            {
                Name = "PlanetSkylineWindows",
                Mesh = skylineSurf.Commit(),
                MaterialOverride = _modernSkylineGlowMaterial,
            });
        }

        int lightBudget = Math.Min(MaxPlanetOmniLights, omniCandidates.Count);
        Color omniCol = isModernEra ? StreetlightBulbColor : CampfireColor;
        for (int i = 0; i < lightBudget; i++)
        {
            (Vector3 pos, float energy, float phase, bool flickers) = omniCandidates[i];
            var omni = new OmniLight3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"PlanetNightOmni_{i}"),
                Position = pos,
                LightColor = omniCol,
                LightEnergy = 0.0f,
                OmniRange = isModernEra ? 2.8f : 2.5f,
                OmniAttenuation = 1.50f,
                ShadowEnabled = false,
            };
            _planetNightLights3DRoot.AddChild(omni);
            _planetOmniLights.Add(new OmniLightEntry
            {
                Light = omni,
                BaseEnergy = energy,
                PhaseOffset = phase,
                Flickers = flickers,
            });
        }
    }

    private void RefreshPlanetWeather(
        PlanetTurnSession session,
        Func<HexCoord, IEnumerable<HexCoord>> wrapEnumerator,
        Func<HexCoord, Vector3> tileTopResolver,
        Func<HexCoord, VisibilityState> visualVisibilityResolver)
    {
        _rainVisuals.Clear();
        _stormVisuals.Clear();
        _tornadoVisuals.Clear();
        _stormFlashPool.Clear();
        ClearChildren(_planetWeather3DRoot);
        ClearChildren(_planetWeather2DRoot);

        if (_planetWeather3DRoot is null || _planetWeather2DRoot is null)
        {
            return;
        }

        IReadOnlyList<WeatherCell> activeCells = session.Weather.GetActiveCells();
        if (activeCells.Count == 0)
        {
            return;
        }

        for (int i = 0; i < MaxStormFlashLights; i++)
        {
            var flash = new OmniLight3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"StormLightningFlash_{i}"),
                LightColor = LightningFlashColor,
                LightEnergy = 0.0f,
                OmniRange = 3.6f,
                OmniAttenuation = 1.35f,
                ShadowEnabled = false,
                Visible = false,
            };
            _planetWeather3DRoot.AddChild(flash);
            _stormFlashPool.Add(flash);
        }

        for (int i = 0; i < activeCells.Count; i++)
        {
            WeatherCell cell = activeCells[i];
            if (visualVisibilityResolver(cell.Coord) != VisibilityState.Visible)
            {
                continue;
            }

            foreach (HexCoord visualCoord in wrapEnumerator(cell.Coord))
            {
                Vector3 tileTop = tileTopResolver(visualCoord);
                float phase = ComputeCoordPhase(cell.Coord.Q, cell.Coord.R);

                switch (cell.Kind)
                {
                    case WeatherKind.RainCloud:
                        {
                            float cloudY = tileTop.Y + 2.65f;
                            var cloudNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"RainCloud_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, cloudY, tileTop.Z),
                                Mesh = _rainCloudMesh,
                                MaterialOverride = _rainCloudMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            var dropsNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"RainDrops_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, cloudY - 0.16f, tileTop.Z),
                                Mesh = _rainDropsMesh,
                                MaterialOverride = _rainDropMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            _planetWeather3DRoot.AddChild(cloudNode);
                            _planetWeather3DRoot.AddChild(dropsNode);
                            _rainVisuals.Add(new RainCloudVisual
                            {
                                CloudNode = cloudNode,
                                DropsNode = dropsNode,
                                BaseCloudY = cloudY,
                                PhaseOffset = phase,
                            });
                            break;
                        }
                    case WeatherKind.StormCloud:
                        {
                            float cloudY = tileTop.Y + 2.85f;
                            var cloudNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"StormCloud_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, cloudY, tileTop.Z),
                                Mesh = _stormCloudMesh,
                                MaterialOverride = _stormCloudMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            var boltNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"StormLightning_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, tileTop.Y + 0.06f, tileTop.Z),
                                Mesh = _lightningBoltMesh,
                                MaterialOverride = _lightningBoltMaterial,
                                Visible = false,
                            };
                            _planetWeather3DRoot.AddChild(cloudNode);
                            _planetWeather3DRoot.AddChild(boltNode);
                            _stormVisuals.Add(new StormCloudVisual
                            {
                                CloudNode = cloudNode,
                                BoltNode = boltNode,
                                BoltWorldPosition = tileTop,
                                BaseCloudY = cloudY,
                                PhaseOffset = phase,
                            });
                            break;
                        }
                    case WeatherKind.Tornado:
                        {
                            float baseY = tileTop.Y + 0.04f;
                            var funnelNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"TornadoFunnel_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, baseY, tileTop.Z),
                                Mesh = _tornadoFunnelMesh,
                                MaterialOverride = _tornadoFunnelMaterial,
                            };
                            var debrisNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"TornadoDebris_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, baseY + 0.06f, tileTop.Z),
                                Mesh = _tornadoDebrisMesh,
                                MaterialOverride = _tornadoDebrisMaterial,
                            };
                            _planetWeather3DRoot.AddChild(funnelNode);
                            _planetWeather3DRoot.AddChild(debrisNode);
                            _tornadoVisuals.Add(new TornadoVisual
                            {
                                FunnelNode = funnelNode,
                                DebrisNode = debrisNode,
                                BaseY = baseY,
                                PhaseOffset = phase,
                            });
                            break;
                        }
                }

                if (_weather2DTextures.TryGetValue(cell.Kind, out ImageTexture? tex))
                {
                    var sprite = new Sprite3D
                    {
                        Name = string.Create(CultureInfo.InvariantCulture, $"Weather2D_{cell.Kind}_{visualCoord.Q}_{visualCoord.R}"),
                        Position = new Vector3(tileTop.X + 0.36f, 0.72f, tileTop.Z - 0.36f),
                        Texture = tex,
                        PixelSize = 0.0046f,
                        Centered = true,
                        Axis = Vector3.Axis.Y,
                        Billboard = BaseMaterial3D.BillboardModeEnum.Disabled,
                        Shaded = false,
                        DoubleSided = true,
                        Transparent = true,
                        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                        RenderPriority = 11,
                    };
                    _planetWeather2DRoot.AddChild(sprite);
                }
            }
        }
    }

    private void AddAncientCampfire(
        SurfaceTool propSurf,
        SurfaceTool flameSurf,
        Node3D? rootForAnim,
        List<FlameVisual> flameTarget,
        Vector3 pos,
        float scale,
        float phase)
    {
        Color log = Color.FromHtml("#5C3A21");
        Color ember = Color.FromHtml("#7C2D12");
        HexMeshBuilder.AddBox(propSurf, pos + new Vector3(0.0f, 0.03f * scale, 0.0f), new Vector3(0.24f, 0.05f, 0.07f) * scale, log, ember);
        HexMeshBuilder.AddBox(propSurf, pos + new Vector3(0.0f, 0.03f * scale, 0.0f), new Vector3(0.07f, 0.05f, 0.24f) * scale, log, ember);

        HexMeshBuilder.AddCone(flameSurf, pos + new Vector3(0.0f, 0.04f * scale, 0.0f), 0.09f * scale, 0.22f * scale, 5, CampfireColor);
        HexMeshBuilder.AddCone(flameSurf, pos + new Vector3(0.02f * scale, 0.05f * scale, -0.01f * scale), 0.05f * scale, 0.15f * scale, 4, CampfireFlameCore);

        if (rootForAnim is not null && flameTarget.Count < 48)
        {
            using var singleFlameSurf = new SurfaceTool();
            singleFlameSurf.Begin(Mesh.PrimitiveType.Triangles);
            HexMeshBuilder.AddCone(singleFlameSurf, Vector3.Zero, 0.06f * scale, 0.16f * scale, 4, CampfireFlameCore);
            var flameNode = new MeshInstance3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"FlickerTip_{flameTarget.Count}"),
                Position = pos + new Vector3(0.0f, 0.05f * scale, 0.0f),
                Mesh = singleFlameSurf.Commit(),
                MaterialOverride = _ancientFlameMaterial,
            };
            rootForAnim.AddChild(flameNode);
            flameTarget.Add(new FlameVisual { FlameNode = flameNode, PhaseOffset = phase });
        }
    }

    private void AddAncientTorchCluster(
        SurfaceTool propSurf,
        SurfaceTool flameSurf,
        Node3D rootForAnim,
        List<FlameVisual> flameTarget,
        Vector3 center,
        int count,
        float radius,
        float phase,
        float scale = 1.0f)
    {
        Color pole = Color.FromHtml("#4B3321");
        Color brazier = Color.FromHtml("#78350F");
        for (int i = 0; i < count; i++)
        {
            float angle = (MathF.Tau * i / count) + 0.35f;
            Vector3 torchPos = center + new Vector3(MathF.Cos(angle) * radius, 0.0f, MathF.Sin(angle) * radius);
            HexMeshBuilder.AddPrism(propSurf, torchPos, 0.024f * scale, 0.22f * scale, 5, pole, brazier);
            HexMeshBuilder.AddCone(flameSurf, torchPos + new Vector3(0.0f, 0.21f * scale, 0.0f), 0.055f * scale, 0.12f * scale, 4, CampfireFlameCore);

            if (i == 0 && flameTarget.Count < 48)
            {
                using var tipSurf = new SurfaceTool();
                tipSurf.Begin(Mesh.PrimitiveType.Triangles);
                HexMeshBuilder.AddCone(tipSurf, Vector3.Zero, 0.04f * scale, 0.10f * scale, 4, CampfireColor);
                var tipNode = new MeshInstance3D
                {
                    Name = string.Create(CultureInfo.InvariantCulture, $"TorchTip_{flameTarget.Count}"),
                    Position = torchPos + new Vector3(0.0f, 0.22f * scale, 0.0f),
                    Mesh = tipSurf.Commit(),
                    MaterialOverride = _ancientFlameMaterial,
                };
                rootForAnim.AddChild(tipNode);
                flameTarget.Add(new FlameVisual { FlameNode = tipNode, PhaseOffset = phase + i });
            }
        }
    }

    private static void AddPlanetStreetlight(SurfaceTool propSurf, SurfaceTool bulbSurf, Vector3 pos)
    {
        Color iron = Color.FromHtml("#1E293B");
        Color cap = Color.FromHtml("#475569");
        HexMeshBuilder.AddPrism(propSurf, pos, 0.018f, 0.24f, 5, cap, iron);
        HexMeshBuilder.AddBox(bulbSurf, pos + new Vector3(0.0f, 0.25f, 0.0f), new Vector3(0.055f, 0.045f, 0.055f), StreetlightBulbColor, StreetlightBulbColor);
    }

    private static void AddCityStreetlightPair(SurfaceTool propSurf, SurfaceTool bulbSurf, Vector3 center, int col, int row)
    {
        Color iron = Color.FromHtml("#1E293B");
        Color cap = Color.FromHtml("#64748B");
        float flip = ((col + row) & 1) == 0 ? 1.0f : -1.0f;
        ReadOnlySpan<Vector3> offsets =
        [
            new Vector3(0.28f * flip, 0.02f, -0.26f),
            new Vector3(-0.28f * flip, 0.02f, 0.26f),
        ];

        foreach (Vector3 off in offsets)
        {
            Vector3 basePos = center + off;
            HexMeshBuilder.AddPrism(propSurf, basePos, 0.022f, 0.34f, 6, cap, iron);
            HexMeshBuilder.AddBox(propSurf, basePos + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.09f, 0.025f, 0.04f), cap, iron);
            HexMeshBuilder.AddBox(bulbSurf, basePos + new Vector3(0.0f, 0.32f, 0.0f), new Vector3(0.065f, 0.045f, 0.065f), StreetlightBulbColor, StreetlightBulbColor);
        }
    }

    private static void AddPlanetModernCityLights(
        SurfaceTool propSurf,
        SurfaceTool bulbSurf,
        SurfaceTool skylineSurf,
        Vector3 center,
        bool isLarge)
    {
        AddPlanetStreetlight(propSurf, bulbSurf, center + new Vector3(-0.34f, 0.0f, 0.28f));
        AddPlanetStreetlight(propSurf, bulbSurf, center + new Vector3(0.34f, 0.0f, -0.28f));

        Color towerBody = Color.FromHtml("#334155");
        Color towerRoof = Color.FromHtml("#64748B");
        int count = isLarge ? 3 : 2;
        for (int i = 0; i < count; i++)
        {
            float angle = (i * 2.1f) + 0.4f;
            Vector3 p = center + new Vector3(MathF.Cos(angle) * 0.24f, 0.0f, MathF.Sin(angle) * 0.24f);
            float h = isLarge ? 0.32f + (i * 0.08f) : 0.22f + (i * 0.05f);
            HexMeshBuilder.AddBox(propSurf, p + new Vector3(0.0f, h * 0.5f, 0.0f), new Vector3(0.11f, h, 0.11f), towerRoof, towerBody);
            Color winCol = (i & 1) == 0 ? SkylineWindowWarm : SkylineWindowCyan;
            HexMeshBuilder.AddBox(skylineSurf, p + new Vector3(0.0f, h * 0.52f, 0.0f), new Vector3(0.118f, 0.045f, 0.118f), winCol, winCol);
            HexMeshBuilder.AddBox(skylineSurf, p + new Vector3(0.0f, h * 0.80f, 0.0f), new Vector3(0.118f, 0.040f, 0.118f), winCol, winCol);
        }
    }

    private static void AddCitySkylineBeacons(SurfaceTool skylineSurf, Vector3 center, CityZoneKind zone, int devLevel)
    {
        Color col = zone == CityZoneKind.Commercial ? SkylineWindowCyan : SkylineWindowWarm;
        float h = devLevel >= 3 ? 0.96f : 0.48f;
        HexMeshBuilder.AddBox(skylineSurf, center + new Vector3(0.0f, h + 0.06f, 0.0f), new Vector3(0.06f, 0.08f, 0.06f), col, col);
    }

    private static ArrayMesh BuildRainCloudMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color top = Color.FromHtml("#DCEAF8") with { A = 0.82f };
        Color bottom = Color.FromHtml("#9CB8D8") with { A = 0.82f };
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.46f, 0.24f, 0.38f), 1, top, bottom);
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(-0.30f, -0.02f, 0.10f), new Vector3(0.32f, 0.19f, 0.28f), 1, top, bottom);
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.30f, 0.00f, -0.10f), new Vector3(0.34f, 0.20f, 0.30f), 1, top, bottom);
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.08f, 0.02f, 0.24f), new Vector3(0.26f, 0.16f, 0.24f), 1, top, bottom);
        return surf.Commit();
    }

    private static ArrayMesh BuildRainDropsMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color dropTop = new(0.68f, 0.90f, 1.00f, 0.78f);
        Color dropTip = new(0.40f, 0.76f, 0.98f, 0.58f);
        ReadOnlySpan<(float X, float Y, float Z)> drops =
        [
            (-0.28f, 0.00f, -0.12f), (-0.12f, -0.18f, 0.16f), (0.04f, -0.06f, -0.20f),
            (0.22f, -0.22f, 0.08f), (0.34f, -0.04f, -0.06f), (-0.18f, -0.28f, -0.02f),
            (0.14f, -0.32f, 0.22f), (-0.04f, -0.14f, 0.02f), (0.28f, -0.16f, -0.18f),
        ];

        foreach ((float x, float y, float z) in drops)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(x, y, z), new Vector3(0.022f, 0.15f, 0.022f), dropTop, dropTip);
        }

        return surf.Commit();
    }

    private static ArrayMesh BuildStormCloudMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color top = Color.FromHtml("#7E91AD") with { A = 0.84f };
        Color bottom = Color.FromHtml("#4B5B76") with { A = 0.84f };
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.54f, 0.28f, 0.44f), 1, top, bottom);
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(-0.34f, -0.03f, 0.12f), new Vector3(0.36f, 0.22f, 0.32f), 1, top, bottom);
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.34f, 0.01f, -0.12f), new Vector3(0.38f, 0.24f, 0.34f), 1, top, bottom);
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.0f, 0.20f, 0.04f), new Vector3(0.34f, 0.22f, 0.30f), 1, top, bottom);
        return surf.Commit();
    }

    private static ArrayMesh BuildLightningBoltMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color core = Color.FromHtml("#F0F9FF");
        Color edge = Color.FromHtml("#7DD3FC");
        HexMeshBuilder.AddRibbonSegment(surf, new Vector3(0.02f, 2.75f, 0.0f), new Vector3(-0.14f, 1.85f, 0.04f), 0.040f, 0.022f, core, edge);
        HexMeshBuilder.AddRibbonSegment(surf, new Vector3(-0.14f, 1.85f, 0.04f), new Vector3(0.11f, 0.96f, -0.02f), 0.036f, 0.020f, core, edge);
        HexMeshBuilder.AddRibbonSegment(surf, new Vector3(0.11f, 0.96f, -0.02f), new Vector3(-0.04f, 0.02f, 0.02f), 0.028f, 0.016f, core, edge);
        return surf.Commit();
    }

    private static ArrayMesh BuildTornadoFunnelMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        ReadOnlySpan<(float Y, float R, float Ox, float Oz, string TopHex, string SideHex)> tiers =
        [
            (0.00f, 0.07f, 0.00f, 0.00f, "#CBD5E1", "#94A3B8"),
            (0.18f, 0.13f, 0.03f, -0.02f, "#94A3B8", "#64748B"),
            (0.38f, 0.21f, -0.03f, 0.03f, "#64748B", "#475569"),
            (0.60f, 0.32f, 0.02f, 0.02f, "#475569", "#334155"),
            (0.84f, 0.46f, -0.02f, -0.02f, "#334155", "#1E293B"),
        ];

        for (int i = 0; i < tiers.Length; i++)
        {
            (float y, float r, float ox, float oz, string topHex, string sideHex) = tiers[i];
            float h = i == tiers.Length - 1 ? 0.16f : 0.24f;
            HexMeshBuilder.AddPrism(
                surf,
                new Vector3(ox, y, oz),
                r,
                h,
                sides: 7,
                Color.FromHtml(topHex),
                Color.FromHtml(sideHex));
        }

        // Swirling upper cloud collar
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.0f, 1.04f, 0.0f), new Vector3(0.52f, 0.16f, 0.48f), 1, Color.FromHtml("#475569"), Color.FromHtml("#1E293B"));
        return surf.Commit();
    }

    private static ArrayMesh BuildTornadoDebrisMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color dustLight = Color.FromHtml("#D6C29F");
        Color dustDark = Color.FromHtml("#8C7756");
        for (int i = 0; i < 8; i++)
        {
            float angle = MathF.Tau * i / 8.0f;
            float r = 0.24f + ((i & 1) * 0.12f);
            float y = 0.06f + ((i % 3) * 0.11f);
            HexMeshBuilder.AddBox(
                surf,
                new Vector3(MathF.Cos(angle) * r, y, MathF.Sin(angle) * r),
                new Vector3(0.055f, 0.045f, 0.055f),
                dustLight,
                dustDark);
        }

        return surf.Commit();
    }

    private static ImageTexture CreateWeatherIconTexture(WeatherKind kind)
    {
        const int size = 128;
        using var image = Image.CreateEmpty(size, size, useMipmaps: true, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);

        Color ringBg = new(0.03f, 0.09f, 0.16f, 0.86f);
        Color ringBorder = kind switch
        {
            WeatherKind.RainCloud => Color.FromHtml("#38BDF8"),
            WeatherKind.StormCloud => Color.FromHtml("#FBBF24"),
            _ => Color.FromHtml("#F87171"),
        };

        DrawFilledCircle(image, 64.0f, 64.0f, 56.0f, ringBg);
        DrawCircleRing(image, 64.0f, 64.0f, 52.0f, 57.0f, ringBorder);

        if (kind == WeatherKind.RainCloud)
        {
            Color cloud = Color.FromHtml("#93C5FD");
            DrawFilledCircle(image, 52.0f, 52.0f, 16.0f, cloud);
            DrawFilledCircle(image, 72.0f, 50.0f, 18.0f, cloud);
            DrawFilledCircle(image, 42.0f, 58.0f, 12.0f, cloud);
            DrawFilledCircle(image, 84.0f, 58.0f, 12.0f, cloud);
            DrawFilledRect(image, 42, 52, 84, 68, cloud);

            Color drop = Color.FromHtml("#38BDF8");
            DrawLineSegment(image, 46.0f, 76.0f, 41.0f, 92.0f, 3.2f, drop);
            DrawLineSegment(image, 64.0f, 76.0f, 59.0f, 92.0f, 3.2f, drop);
            DrawLineSegment(image, 82.0f, 76.0f, 77.0f, 92.0f, 3.2f, drop);
        }
        else if (kind == WeatherKind.StormCloud)
        {
            Color cloud = Color.FromHtml("#64748B");
            DrawFilledCircle(image, 52.0f, 48.0f, 16.0f, cloud);
            DrawFilledCircle(image, 72.0f, 46.0f, 18.0f, cloud);
            DrawFilledCircle(image, 42.0f, 55.0f, 12.0f, cloud);
            DrawFilledCircle(image, 84.0f, 55.0f, 12.0f, cloud);
            DrawFilledRect(image, 42, 48, 84, 64, cloud);

            Color bolt = Color.FromHtml("#FDE047");
            DrawLineSegment(image, 68.0f, 62.0f, 55.0f, 80.0f, 4.2f, bolt);
            DrawLineSegment(image, 55.0f, 80.0f, 70.0f, 80.0f, 4.0f, bolt);
            DrawLineSegment(image, 70.0f, 80.0f, 58.0f, 99.0f, 3.8f, bolt);
        }
        else
        {
            Color funnel = Color.FromHtml("#E2E8F0");
            Color accent = Color.FromHtml("#38BDF8");
            DrawLineSegment(image, 34.0f, 40.0f, 94.0f, 40.0f, 5.0f, funnel);
            DrawLineSegment(image, 42.0f, 55.0f, 84.0f, 55.0f, 4.5f, accent);
            DrawLineSegment(image, 50.0f, 70.0f, 76.0f, 70.0f, 4.0f, funnel);
            DrawLineSegment(image, 56.0f, 84.0f, 70.0f, 84.0f, 3.5f, accent);
            DrawLineSegment(image, 62.0f, 96.0f, 67.0f, 96.0f, 3.0f, funnel);
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static void DrawFilledCircle(Image image, float cx, float cy, float radius, Color color)
    {
        float rSq = radius * radius;
        int minX = Math.Max(0, (int)MathF.Floor(cx - radius));
        int maxX = Math.Min(image.GetWidth() - 1, (int)MathF.Ceiling(cx + radius));
        int minY = Math.Max(0, (int)MathF.Floor(cy - radius));
        int maxY = Math.Min(image.GetHeight() - 1, (int)MathF.Ceiling(cy + radius));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - cx;
                float dy = y - cy;
                if ((dx * dx) + (dy * dy) <= rSq)
                {
                    image.SetPixel(x, y, color);
                }
            }
        }
    }

    private static void DrawCircleRing(Image image, float cx, float cy, float innerR, float outerR, Color color)
    {
        float innerSq = innerR * innerR;
        float outerSq = outerR * outerR;
        int minX = Math.Max(0, (int)MathF.Floor(cx - outerR));
        int maxX = Math.Min(image.GetWidth() - 1, (int)MathF.Ceiling(cx + outerR));
        int minY = Math.Max(0, (int)MathF.Floor(cy - outerR));
        int maxY = Math.Min(image.GetHeight() - 1, (int)MathF.Ceiling(cy + outerR));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dSq = (dx * dx) + (dy * dy);
                if (dSq >= innerSq && dSq <= outerSq)
                {
                    image.SetPixel(x, y, color);
                }
            }
        }
    }

    private static void DrawFilledRect(Image image, int x0, int y0, int x1, int y1, Color color)
    {
        int minX = Math.Clamp(x0, 0, image.GetWidth() - 1);
        int maxX = Math.Clamp(x1, 0, image.GetWidth() - 1);
        int minY = Math.Clamp(y0, 0, image.GetHeight() - 1);
        int maxY = Math.Clamp(y1, 0, image.GetHeight() - 1);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                image.SetPixel(x, y, color);
            }
        }
    }

    private static void DrawLineSegment(Image image, float x0, float y0, float x1, float y1, float halfWidth, Color color)
    {
        float dx = x1 - x0;
        float dy = y1 - y0;
        float lenSq = (dx * dx) + (dy * dy);
        if (lenSq < 0.0001f)
        {
            return;
        }

        float hwSq = halfWidth * halfWidth;
        int minX = Math.Max(0, (int)MathF.Floor(MathF.Min(x0, x1) - halfWidth));
        int maxX = Math.Min(image.GetWidth() - 1, (int)MathF.Ceiling(MathF.Max(x0, x1) + halfWidth));
        int minY = Math.Max(0, (int)MathF.Floor(MathF.Min(y0, y1) - halfWidth));
        int maxY = Math.Min(image.GetHeight() - 1, (int)MathF.Ceiling(MathF.Max(y0, y1) + halfWidth));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float t = Math.Clamp((((x - x0) * dx) + ((y - y0) * dy)) / lenSq, 0.0f, 1.0f);
                float px = x0 + (t * dx);
                float py = y0 + (t * dy);
                float ddx = x - px;
                float ddy = y - py;
                if ((ddx * ddx) + (ddy * ddy) <= hwSq)
                {
                    image.SetPixel(x, y, color);
                }
            }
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
