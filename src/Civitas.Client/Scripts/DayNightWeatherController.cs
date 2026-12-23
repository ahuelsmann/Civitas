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

internal enum TimeOfDayMode
{
    AutoCycle = 0,
    Day = 1,
    Dusk = 2,
    Night = 3,
    Dawn = 4,
}

internal static class TimeOfDayModeExtensions
{
    public static TimeOfDayMode CycleNext(this TimeOfDayMode mode) =>
        mode switch
        {
            TimeOfDayMode.AutoCycle => TimeOfDayMode.Day,
            TimeOfDayMode.Day => TimeOfDayMode.Dusk,
            TimeOfDayMode.Dusk => TimeOfDayMode.Night,
            TimeOfDayMode.Night => TimeOfDayMode.Dawn,
            _ => TimeOfDayMode.AutoCycle,
        };

    public static string GetButtonLabel(this TimeOfDayMode mode) =>
        mode switch
        {
            TimeOfDayMode.AutoCycle => "Cycle: Auto",
            TimeOfDayMode.Day => "Cycle: Day",
            TimeOfDayMode.Dusk => "Cycle: Dusk",
            TimeOfDayMode.Night => "Cycle: Night",
            TimeOfDayMode.Dawn => "Cycle: Dawn",
            _ => "Cycle: Auto",
        };
}

/// <summary>
/// Coordinates the smooth Day/Night lighting cycle, era-aware night illumination
/// (Ancient campfires and torches transitioning to Modern streetlights and glowing skylines),
/// and animated 3D/2D planetary tile weather (Rain Clouds, Storm Clouds with lightning, and spinning Tornadoes).
/// </summary>
internal sealed partial class DayNightWeatherController : IDisposable
{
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
    private readonly ShaderMaterial _rainCloudMaterial;
    private readonly StandardMaterial3D _rainDropMaterial;
    private readonly ShaderMaterial _stormCloudMaterial;
    private readonly StandardMaterial3D _lightningBoltMaterial;
    private readonly StandardMaterial3D _tornadoFunnelMaterial;
    private readonly StandardMaterial3D _tornadoDebrisMaterial;
    private readonly ShaderMaterial _blizzardCloudMaterial;
    private readonly ShaderMaterial _rainbowMaterial;
    private readonly ShaderMaterial _snowfallCurtainMaterial;
    private readonly StandardMaterial3D _nightPropShadedMaterial;

    private readonly ArrayMesh _rainCloudMesh;
    private readonly ArrayMesh _rainDropsMesh;
    private readonly ArrayMesh _stormCloudMesh;
    private readonly ArrayMesh _lightningBoltMesh;
    private readonly ArrayMesh _tornadoFunnelMesh;
    private readonly ArrayMesh _tornadoDebrisMesh;
    private readonly ArrayMesh _blizzardHazeMesh;
    private readonly ArrayMesh _rainbowArcMesh;
    private readonly ArrayMesh _snowCurtainMesh;
    private readonly Dictionary<WeatherKind, ImageTexture> _weather2DTextures = [];

    private Node3D? _planetWeather3DRoot;
    private Node3D? _planetWeather2DRoot;
    private Node3D? _planetNightLights3DRoot;
    private Node3D? _cityNightLights3DRoot;
    private PlanetBodyKind _activeBodyKind = PlanetBodyKind.Terrestrial;
    private PlanetVisualTheme? _activePlanetTheme;
    private ShaderMaterial? _activeFog3DMaterial;
    private ShaderMaterial? _activeFog2DMaterial;
    private Node3D? _lastWeatherRoot;
    private ulong _lastWeatherSignature;
    private Vector2 _sunDirXz = new(0.72f, 0.45f);

    private readonly List<RainCloudVisual> _rainVisuals = [];
    private readonly List<StormCloudVisual> _stormVisuals = [];
    private readonly List<TornadoVisual> _tornadoVisuals = [];
    private readonly List<BlizzardVisual> _blizzardVisuals = [];
    private readonly List<MeshInstance3D> _rainbowVisuals = [];
    private readonly Dictionary<PlanetTurnSession, SessionRainHistory> _rainHistoryBySession = new(ReferenceEqualityComparer.Instance);
    private readonly List<FlameVisual> _planetFlameVisuals = [];
    private readonly List<FlameVisual> _cityFlameVisuals = [];
    private readonly List<OmniLightEntry> _planetOmniLights = [];
    private readonly List<OmniLightEntry> _cityOmniLights = [];
    private readonly List<OmniLight3D> _stormFlashPool = [];

    private sealed class SessionRainHistory
    {
        public int LastTurn { get; set; } = -1;
        public HashSet<HexCoord> PreviousRainCoords { get; } = [];
        public HashSet<HexCoord> PostRainRainbowCoords { get; } = [];
    }

    private TimeOfDayMode _mode = TimeOfDayMode.AutoCycle;
    private DayNightCycleDurations _durations = DayNightCycleDurations.Default;
    private double _cycleElapsedSeconds;
    private DayNightCycleState _cycleState = DayNightCyclePhaseCalculator.Evaluate(0.0, DayNightCycleDurations.Default);
    private float _nightLightFactor;
    private float _rainbowSunFactor = 1.0f;
    private double _elapsedSeconds;
    private bool _isDisposed;

    internal sealed class RainCloudVisual
    {
        public required Node3D CloudNode { get; init; }
        public required Node3D DropsNode { get; init; }
        public required float BaseX { get; init; }
        public required float BaseZ { get; init; }
        public required float BaseCloudY { get; init; }
        public required float PhaseOffset { get; init; }
    }

    internal sealed class StormCloudVisual
    {
        public required MeshInstance3D CloudNode { get; init; }
        public required Node3D BoltNode { get; init; }
        public required float BaseX { get; init; }
        public required float BaseZ { get; init; }
        public required float BoltBaseY { get; init; }
        public required float BaseCloudY { get; init; }
        public required float PhaseOffset { get; init; }
    }

    internal sealed class TornadoVisual
    {
        public required Node3D FunnelNode { get; init; }
        public required Node3D DebrisNode { get; init; }
        public required float BaseY { get; init; }
        public required float PhaseOffset { get; init; }
    }

    internal sealed class BlizzardVisual
    {
        public required Node3D HazeNode { get; init; }
        public required float BaseX { get; init; }
        public required float BaseZ { get; init; }
        public required float BaseY { get; init; }
        public required float PhaseOffset { get; init; }
    }

    internal sealed class FlameVisual
    {
        public required Node3D FlameNode { get; init; }
        public required float PhaseOffset { get; init; }
    }

    internal sealed class OmniLightEntry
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

        _nightPropShadedMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.84f);

        _rainCloudMaterial = WeatherCloudShaderFactory.CreateRainCloudMaterial(69.282032f);
        _rainDropMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        _stormCloudMaterial = WeatherCloudShaderFactory.CreateStormCloudMaterial(69.282032f);
        _lightningBoltMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = LightningFlashColor,
            EmissionEnergyMultiplier = 2.40f,
        };

        _tornadoFunnelMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.86f, transparent: true);
        _tornadoDebrisMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.90f);
        _blizzardCloudMaterial = WeatherCloudShaderFactory.CreateBlizzardCloudMaterial(TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        _rainbowMaterial = WeatherCloudShaderFactory.CreateRainbowMaterial();
        _snowfallCurtainMaterial = WeatherCloudShaderFactory.CreateSnowfallCurtainMaterial();

        _rainCloudMesh = BuildRainCloudMesh();
        _rainDropsMesh = BuildRainDropsMesh();
        _stormCloudMesh = BuildStormCloudMesh();
        _lightningBoltMesh = BuildLightningBoltMesh();
        _tornadoFunnelMesh = BuildTornadoFunnelMesh();
        _tornadoDebrisMesh = BuildTornadoDebrisMesh();
        _blizzardHazeMesh = BuildBlizzardHazeMesh();
        _rainbowArcMesh = BuildRainbowArcMesh();
        _snowCurtainMesh = BuildSnowCurtainMesh();

        _weather2DTextures[WeatherKind.RainCloud] = CreateWeatherIconTexture(WeatherKind.RainCloud);
        _weather2DTextures[WeatherKind.StormCloud] = CreateWeatherIconTexture(WeatherKind.StormCloud);
        _weather2DTextures[WeatherKind.Tornado] = CreateWeatherIconTexture(WeatherKind.Tornado);
        _weather2DTextures[WeatherKind.Blizzard] = CreateWeatherIconTexture(WeatherKind.Blizzard);
    }

    public TimeOfDayMode Mode => _mode;

    public DayNightCycleDurations Durations => _durations;

    public DayNightCycleState CurrentCycleState => _cycleState;

    public float CyclePhase => _cycleState.CycleProgress;

    public float NightLightFactor => _nightLightFactor;

    public void CycleMode()
    {
        _mode = _mode.CycleNext();
    }

    public void SetDurations(DayNightCycleDurations durations)
    {
        DayNightCycleDurations normalized = durations.Normalize();
        if (normalized.Equals(_durations))
        {
            return;
        }

        _cycleElapsedSeconds = DayNightCyclePhaseCalculator.RemapElapsedSeconds(
            _cycleElapsedSeconds,
            _durations,
            normalized);
        _durations = normalized;
        _cycleState = DayNightCyclePhaseCalculator.Evaluate(_cycleElapsedSeconds, _durations);
        _nightLightFactor = _cycleState.NightIntensity;
    }

    public void SetMode(TimeOfDayMode mode, bool immediate = false)
    {
        _mode = mode;
        if (!immediate)
        {
            return;
        }

        _cycleElapsedSeconds = mode == TimeOfDayMode.AutoCycle
            ? 0.0
            : DayNightCyclePhaseCalculator.GetElapsedSecondsForPhase(_durations, ResolveTargetPhase(mode), 0.5f);
        _cycleState = DayNightCyclePhaseCalculator.Evaluate(_cycleElapsedSeconds, _durations);
        _nightLightFactor = _cycleState.NightIntensity;
    }

    public string GetActivePhaseLabel() => _cycleState.ActivePhase.ToString();

    private static DayNightPhase ResolveTargetPhase(TimeOfDayMode mode) =>
        mode switch
        {
            TimeOfDayMode.Day => DayNightPhase.Day,
            TimeOfDayMode.Dusk => DayNightPhase.Dusk,
            TimeOfDayMode.Night => DayNightPhase.Night,
            TimeOfDayMode.Dawn => DayNightPhase.Dawn,
            _ => DayNightPhase.Day,
        };

    internal sealed class PlanetAtmosphereVisualSnapshot
    {
        public List<RainCloudVisual> RainVisuals { get; } = [];
        public List<StormCloudVisual> StormVisuals { get; } = [];
        public List<TornadoVisual> TornadoVisuals { get; } = [];
        public List<BlizzardVisual> BlizzardVisuals { get; } = [];
        public List<MeshInstance3D> RainbowVisuals { get; } = [];
        public List<OmniLight3D> StormFlashPool { get; } = [];
        public List<FlameVisual> PlanetFlameVisuals { get; } = [];
        public List<OmniLightEntry> PlanetOmniLights { get; } = [];
        public Node3D? LastWeatherRoot { get; set; }
        public ulong LastWeatherSignature { get; set; }

        public void Clear()
        {
            RainVisuals.Clear();
            StormVisuals.Clear();
            TornadoVisuals.Clear();
            BlizzardVisuals.Clear();
            RainbowVisuals.Clear();
            StormFlashPool.Clear();
            PlanetFlameVisuals.Clear();
            PlanetOmniLights.Clear();
            LastWeatherRoot = null;
            LastWeatherSignature = 0UL;
        }
    }

    internal readonly record struct PlanetAtmosphereRoots(
        Node3D? NightLights3DRoot,
        Node3D? Weather3DRoot,
        Node3D? Weather2DRoot,
        PlanetBodyKind BodyKind,
        ShaderMaterial? Fog3DMaterial,
        ShaderMaterial? Fog2DMaterial,
        PlanetVisualTheme? VisualTheme = null,
        PlanetAtmosphereVisualSnapshot? Snapshot = null);

    public PlanetAtmosphereRoots CapturePlanetRoots()
    {
        var snapshot = new PlanetAtmosphereVisualSnapshot
        {
            LastWeatherRoot = _lastWeatherRoot,
            LastWeatherSignature = _lastWeatherSignature,
        };
        snapshot.RainVisuals.AddRange(_rainVisuals);
        snapshot.StormVisuals.AddRange(_stormVisuals);
        snapshot.TornadoVisuals.AddRange(_tornadoVisuals);
        snapshot.BlizzardVisuals.AddRange(_blizzardVisuals);
        snapshot.RainbowVisuals.AddRange(_rainbowVisuals);
        snapshot.StormFlashPool.AddRange(_stormFlashPool);
        snapshot.PlanetFlameVisuals.AddRange(_planetFlameVisuals);
        snapshot.PlanetOmniLights.AddRange(_planetOmniLights);

        return new PlanetAtmosphereRoots(
            _planetNightLights3DRoot,
            _planetWeather3DRoot,
            _planetWeather2DRoot,
            _activeBodyKind,
            _activeFog3DMaterial,
            _activeFog2DMaterial,
            _activePlanetTheme,
            snapshot);
    }

    public void RestorePlanetRoots(PlanetAtmosphereRoots roots, float wrapPeriodX = TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX)
    {
        float effectivePeriod = wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX;
        _rainCloudMaterial.SetShaderParameter("wrap_period_x", effectivePeriod);
        _stormCloudMaterial.SetShaderParameter("wrap_period_x", effectivePeriod);
        _blizzardCloudMaterial.SetShaderParameter("wrap_period_x", effectivePeriod);

        _planetNightLights3DRoot = roots.NightLights3DRoot;
        _planetWeather3DRoot = roots.Weather3DRoot;
        _planetWeather2DRoot = roots.Weather2DRoot;
        _activeBodyKind = roots.BodyKind;
        _activePlanetTheme = roots.VisualTheme;
        _activeFog3DMaterial = roots.Fog3DMaterial;
        _activeFog2DMaterial = roots.Fog2DMaterial;

        ClearActivePlanetVisualLists();
        if (roots.Snapshot is { } snapshot)
        {
            _rainVisuals.AddRange(snapshot.RainVisuals);
            _stormVisuals.AddRange(snapshot.StormVisuals);
            _tornadoVisuals.AddRange(snapshot.TornadoVisuals);
            _blizzardVisuals.AddRange(snapshot.BlizzardVisuals);
            _rainbowVisuals.AddRange(snapshot.RainbowVisuals);
            _stormFlashPool.AddRange(snapshot.StormFlashPool);
            _planetFlameVisuals.AddRange(snapshot.PlanetFlameVisuals);
            _planetOmniLights.AddRange(snapshot.PlanetOmniLights);
            _lastWeatherRoot = snapshot.LastWeatherRoot;
            _lastWeatherSignature = snapshot.LastWeatherSignature;
        }
    }

    public void InvalidatePlanetRoots(PlanetAtmosphereRoots roots)
    {
        roots.Snapshot?.Clear();
        bool matchesActive =
            (roots.NightLights3DRoot is not null && ReferenceEquals(_planetNightLights3DRoot, roots.NightLights3DRoot)) ||
            (roots.Weather3DRoot is not null && ReferenceEquals(_planetWeather3DRoot, roots.Weather3DRoot)) ||
            (roots.Weather2DRoot is not null && ReferenceEquals(_planetWeather2DRoot, roots.Weather2DRoot));
        if (!matchesActive)
        {
            return;
        }

        _planetNightLights3DRoot = null;
        _planetWeather3DRoot = null;
        _planetWeather2DRoot = null;
        _activeFog3DMaterial = null;
        _activeFog2DMaterial = null;
        ClearActivePlanetVisualLists();
    }

    public void ClearPlanetSessionHistory() => _rainHistoryBySession.Clear();

    public void RecordPlanetTurnWeatherHistory(PlanetTurnSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _ = UpdatePostRainTracking(session);
    }

    private void ClearActivePlanetVisualLists()
    {
        _rainVisuals.Clear();
        _stormVisuals.Clear();
        _tornadoVisuals.Clear();
        _blizzardVisuals.Clear();
        _rainbowVisuals.Clear();
        _stormFlashPool.Clear();
        _planetFlameVisuals.Clear();
        _planetOmniLights.Clear();
        _lastWeatherRoot = null;
        _lastWeatherSignature = 0UL;
    }

    public void AttachPlanetRoots(
        Node3D planetLayer,
        float wrapPeriodX = TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial,
        ShaderMaterial? fog3DMaterial = null,
        ShaderMaterial? fog2DMaterial = null,
        PlanetVisualTheme? visualTheme = null)
    {
        ArgumentNullException.ThrowIfNull(planetLayer);

        float effectivePeriod = wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX;
        _rainCloudMaterial.SetShaderParameter("wrap_period_x", effectivePeriod);
        _stormCloudMaterial.SetShaderParameter("wrap_period_x", effectivePeriod);
        _blizzardCloudMaterial.SetShaderParameter("wrap_period_x", effectivePeriod);

        ClearActivePlanetVisualLists();
        _planetNightLights3DRoot = new Node3D { Name = "PlanetEraNightLights" };
        _planetWeather3DRoot = new Node3D { Name = "PlanetWeather3D" };
        _planetWeather2DRoot = new Node3D { Name = "PlanetWeather2D" };
        _activeBodyKind = bodyKind;
        _activePlanetTheme = visualTheme;
        _activeFog3DMaterial = fog3DMaterial;
        _activeFog2DMaterial = fog2DMaterial;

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
        bool isSymbolic2DMode,
        ulong fogSignature = 0UL)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(wrapEnumerator);
        ArgumentNullException.ThrowIfNull(tileTopResolver);
        ArgumentNullException.ThrowIfNull(visualVisibilityResolver);

        RefreshPlanetNightLights(session, wrapEnumerator, tileTopResolver, visualVisibilityResolver, crossingCoord);
        RefreshPlanetWeather(session, wrapEnumerator, tileTopResolver, visualVisibilityResolver, fogSignature);
        ApplyPresentationVisibility(isSymbolic2DMode);
    }

    public void Update(
        double deltaSeconds,
        MapScale activeScale,
        VisualSkin3DProfile skin,
        DirectionalLight3D? sunLight,
        DirectionalLight3D? fillLight,
        Godot.Environment? worldEnvironment,
        CityMapSceneRenderer cityRenderer,
        bool isSymbolic2DMode = false,
        float orthoSize = AlienPlanetFogCalculator.DefaultPlanetOrthoSize)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(cityRenderer);

        double cycleDeltaSeconds = double.IsFinite(deltaSeconds) && deltaSeconds > 0.0 ? deltaSeconds : 0.0;
        float dt = (float)Math.Clamp(deltaSeconds, 0.0, 0.1);
        _elapsedSeconds += dt;

        UpdateCyclePhase(cycleDeltaSeconds);
        bool isSpaceScale = activeScale is MapScale.StarSystem or MapScale.Galaxy;
        ApplyLightingAndEnvironment(activeScale, isSpaceScale, isSymbolic2DMode, skin, sunLight, fillLight, worldEnvironment, orthoSize);

        float nightFactor = isSpaceScale ? 0.0f : _nightLightFactor;
        cityRenderer.UpdateNightLighting(nightFactor);
        UpdateEraNightLights(nightFactor, activeScale);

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
        _blizzardVisuals.Clear();
        _rainbowVisuals.Clear();
        _rainHistoryBySession.Clear();
        _lastWeatherRoot = null;
        _lastWeatherSignature = 0UL;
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
        _blizzardHazeMesh.Dispose();
        _rainbowArcMesh.Dispose();
        _snowCurtainMesh.Dispose();

        _ancientFlameMaterial.Dispose();
        _streetLightGlowMaterial.Dispose();
        _modernSkylineGlowMaterial.Dispose();
        _rainCloudMaterial.Dispose();
        _rainDropMaterial.Dispose();
        _stormCloudMaterial.Dispose();
        _lightningBoltMaterial.Dispose();
        _tornadoFunnelMaterial.Dispose();
        _tornadoDebrisMaterial.Dispose();
        _blizzardCloudMaterial.Dispose();
        _rainbowMaterial.Dispose();
        _snowfallCurtainMaterial.Dispose();
        _nightPropShadedMaterial.Dispose();
    }

}
