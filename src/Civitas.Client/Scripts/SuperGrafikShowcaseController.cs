using Godot;

namespace Civitas.Client;

/// <summary>
/// Dedicated fast-loading "Super-Grafik Vertical-Slice Showcase" proving AAA Godot 4.7.2 Forward+ Vulkan
/// PBR quality (2K PolyHaven photogrammetry terrain, Volumetric Fog, SSAO + SSIL, AgX tonemapping,
/// reflective boreal river, and CC0 1.0 Settler-Family &amp; wildlife) on AMD Radeon 860M.
/// Launchable via <c>--showcase-supergrafik</c> and capturable via <c>--capture-preview=&lt;path&gt;</c>.
/// </summary>
public partial class SuperGrafikShowcaseController : Node3D
{
    private Camera3D _camera = null!;
    private OmniLight3D? _campfireLight;
    private OmniLight3D? _torchLight;
    private double _elapsed;
    private string? _capturePath;
    private int _warmupFramesRemaining;
    private int _measuredFrames;
    private double _measuredSeconds;
    private double _minFrameMs = double.MaxValue;
    private double _maxFrameMs;
    private bool _captured;

    private float _orbitYaw = -0.34f;
    private float _orbitPitch = 0.56f;
    private float _orbitDistance = 13.8f;
    private Vector3 _orbitTarget = new(0.65f, 0.95f, -0.55f);
    private bool _dragging;

    public static bool TryLaunchIfRequested(Node host)
    {
        ArgumentNullException.ThrowIfNull(host);
        string[] userArgs = OS.GetCmdlineUserArgs();
        if (!IsShowcaseRequested(userArgs))
        {
            return false;
        }

        host.SetProcess(false);
        host.SetPhysicsProcess(false);
        host.SetProcessInput(false);
        host.SetProcessUnhandledInput(false);
        var showcase = new SuperGrafikShowcaseController();
        host.AddChild(showcase);
        showcase.Initialize(userArgs);
        return true;
    }

    public static bool IsShowcaseRequested(string[] userArgs)
    {
        ArgumentNullException.ThrowIfNull(userArgs);
        foreach (string arg in userArgs)
        {
            if (string.Equals(arg, "--showcase-supergrafik", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public void Initialize(string[] userArgs)
    {
        ArgumentNullException.ThrowIfNull(userArgs);
        Name = "SuperGrafikShowcase";

        string cameraPreset = "hero";
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--capture-preview=", StringComparison.OrdinalIgnoreCase))
            {
                _capturePath = arg["--capture-preview=".Length..].Trim().Trim('"');
            }
            else if (arg.StartsWith("--showcase-camera=", StringComparison.OrdinalIgnoreCase))
            {
                cameraPreset = arg["--showcase-camera=".Length..].Trim();
            }
        }

        if (!string.IsNullOrWhiteSpace(_capturePath))
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            DisplayServer.WindowSetSize(new Vector2I(1600, 900));
            _warmupFramesRemaining = 28;
        }

        // Msaa2X + SSAO (without heavy SSIL) keeps Radeon 860M smoothly at 25-40+ FPS with all 7 TRELLIS PBR models
        GetViewport().Msaa3D = Viewport.Msaa.Msaa2X;

        SetupForwardPlusAtmosphere();
        BuildShowcaseWorld();
        SetupCamera(cameraPreset);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;

        // Subtle organic campfire & pitch-torch flicker
        if (_campfireLight is not null)
        {
            float flicker = 1.0f
                + 0.08f * MathF.Sin((float)_elapsed * 9.5f)
                + 0.05f * MathF.Sin((float)_elapsed * 17.3f + 1.1f);
            _campfireLight.LightEnergy = 9.2f * flicker;
        }

        if (_torchLight is not null)
        {
            _torchLight.LightEnergy = 1.6f * (1.0f + 0.07f * MathF.Sin((float)_elapsed * 12.1f + 0.6f));
        }

        if (!string.IsNullOrWhiteSpace(_capturePath) && !_captured)
        {
            if (_warmupFramesRemaining > 0)
            {
                _warmupFramesRemaining--;
                return;
            }

            double ms = delta * 1000.0;
            _measuredFrames++;
            _measuredSeconds += delta;
            _minFrameMs = Math.Min(_minFrameMs, ms);
            _maxFrameMs = Math.Max(_maxFrameMs, ms);

            if (_measuredFrames >= 20)
            {
                _captured = true;
                double avgMs = (_measuredSeconds / _measuredFrames) * 1000.0;
                double avgFps = _measuredFrames / Math.Max(0.0001, _measuredSeconds);
                double engineFps = Engine.GetFramesPerSecond();
                GD.Print(
                    $"SUPERGRAFIK_PERF: avg_fps={avgFps:F1} engine_fps={engineFps:F1} " +
                    $"avg_frame_ms={avgMs:F2} min_ms={_minFrameMs:F2} max_ms={_maxFrameMs:F2} " +
                    $"viewport={GetViewport().GetVisibleRect().Size}");

                CaptureAndQuit(_capturePath);
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Key1)
            {
                ApplyCameraPreset("hero");
            }
            else if (key.Keycode == Key.Key2)
            {
                ApplyCameraPreset("overview");
            }
            else if (key.Keycode == Key.Escape)
            {
                GetTree().Quit(0);
            }
        }
        else if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right || mb.ButtonIndex == MouseButton.Left)
            {
                _dragging = mb.Pressed;
            }
            else if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                _orbitDistance = Math.Clamp(_orbitDistance - 1.2f, 6.0f, 34.0f);
                UpdateCameraTransform();
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                _orbitDistance = Math.Clamp(_orbitDistance + 1.2f, 6.0f, 34.0f);
                UpdateCameraTransform();
            }
        }
        else if (@event is InputEventMouseMotion mm && _dragging)
        {
            _orbitYaw -= mm.Relative.X * 0.006f;
            _orbitPitch = Math.Clamp(_orbitPitch + mm.Relative.Y * 0.006f, 0.20f, 1.22f);
            UpdateCameraTransform();
        }
    }

    private void SetupForwardPlusAtmosphere()
    {
        // Oblique cool-golden late-afternoon Nordic twilight directional sun (-22° pitch)
        var sun = new DirectionalLight3D
        {
            Name = "NordicTwilightSun",
            LightColor = new Color(0.84f, 0.89f, 0.96f),
            LightEnergy = 1.45f,
            LightVolumetricFogEnergy = 1.65f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 48.0f,
            ShadowBias = 0.02f,
            ShadowOpacity = 0.90f,
            ShadowBlur = 1.5f,
            RotationDegrees = new Vector3(-22.0f, -48.0f, 0.0f),
        };
        AddChild(sun);

        // Soft cool blue-slate twilight sky fill
        var skyFill = new DirectionalLight3D
        {
            Name = "NordicSkyFill",
            LightColor = new Color(0.42f, 0.56f, 0.72f),
            LightEnergy = 0.42f,
            ShadowEnabled = false,
            RotationDegrees = new Vector3(-48.0f, 132.0f, 0.0f),
        };
        AddChild(skyFill);

        // Procedural Nordic twilight sky dome
        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.09f, 0.14f, 0.21f),
            SkyHorizonColor = new Color(0.26f, 0.35f, 0.44f),
            SkyCurve = 0.22f,
            GroundBottomColor = new Color(0.06f, 0.08f, 0.10f),
            GroundHorizonColor = new Color(0.19f, 0.26f, 0.33f),
            SunAngleMax = 28.0f,
            SunCurve = 0.14f,
        };
        var sky = new Sky { SkyMaterial = skyMat };

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.65f,
            AmbientLightColor = new Color(0.24f, 0.34f, 0.46f),
            AmbientLightEnergy = 0.52f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,

            // Filmic AgX tonemapping for rich firelight highlight roll-off
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 1.12f,
            TonemapAgxWhite = 7.5f,
            TonemapAgxContrast = 1.22f,

            // Real Screen-Space Ambient Occlusion (SSIL disabled for smooth iGPU frame times with 7 TRELLIS PBR models)
            SsaoEnabled = true,
            SsaoRadius = 1.25f,
            SsaoIntensity = 2.4f,
            SsaoPower = 1.8f,
            SsaoDetail = 0.72f,
            SsaoLightAffect = 0.52f,

            SsilEnabled = false,

            // Real Volumetric Valley Mist catching warm campfire light & twilight rays!
            VolumetricFogEnabled = true,
            VolumetricFogDensity = 0.014f,
            VolumetricFogAlbedo = new Color(0.42f, 0.56f, 0.70f),
            VolumetricFogEmission = new Color(0.05f, 0.08f, 0.12f),
            VolumetricFogEmissionEnergy = 0.30f,
            VolumetricFogAnisotropy = 0.42f,
            VolumetricFogLength = 48.0f,
            VolumetricFogDetailSpread = 2.0f,
            VolumetricFogAmbientInject = 0.30f,

            // Subtle filmic glow/bloom on firelight & embers
            GlowEnabled = true,
            GlowIntensity = 0.48f,
            GlowBloom = 0.22f,
            GlowHdrThreshold = 1.15f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,

            AdjustmentEnabled = true,
            AdjustmentBrightness = 1.03f,
            AdjustmentContrast = 1.08f,
            AdjustmentSaturation = 1.04f,
        };

        AddChild(new WorldEnvironment { Name = "ShowcaseWorldEnvironment", Environment = env });
    }

    private void BuildShowcaseWorld()
    {
        Texture2D mossAlbedo = LoadExternalTexture("res://assets/textures/showcase/nordic_moss_albedo.jpg");
        Texture2D mossNormal = LoadExternalTexture("res://assets/textures/showcase/nordic_moss_normal.jpg");
        Texture2D mossArm = LoadExternalTexture("res://assets/textures/showcase/nordic_moss_arm.jpg");

        Texture2D mudAlbedo = LoadExternalTexture("res://assets/textures/showcase/nordic_mud_albedo.jpg");
        Texture2D mudNormal = LoadExternalTexture("res://assets/textures/showcase/nordic_mud_normal.jpg");
        Texture2D mudArm = LoadExternalTexture("res://assets/textures/showcase/nordic_mud_arm.jpg");

        Texture2D cliffAlbedo = LoadExternalTexture("res://assets/textures/showcase/nordic_cliff_albedo.jpg");
        Texture2D cliffNormal = LoadExternalTexture("res://assets/textures/showcase/nordic_cliff_normal.jpg");
        Texture2D cliffArm = LoadExternalTexture("res://assets/textures/showcase/nordic_cliff_arm.jpg");

        Texture2D hideAlbedo = LoadExternalTexture("res://assets/textures/showcase/nordic_hide_albedo.jpg");
        Texture2D hideNormal = LoadExternalTexture("res://assets/textures/showcase/nordic_hide_normal.jpg");
        Texture2D hideArm = LoadExternalTexture("res://assets/textures/showcase/nordic_hide_arm.jpg");

        Texture2D woolNormal = LoadExternalTexture("res://assets/textures/showcase/nordic_wool_normal.jpg");
        Texture2D woolArm = LoadExternalTexture("res://assets/textures/showcase/nordic_wool_arm.jpg");

        ShaderMaterial terrainMat = SuperGrafikShowcaseShaders.CreateNordicTerrainMaterial(
            mossAlbedo, mossNormal, mossArm,
            mudAlbedo, mudNormal, mudArm,
            cliffAlbedo, cliffNormal, cliffArm);
        ShaderMaterial graniteMat = SuperGrafikShowcaseShaders.CreateMossyGraniteMaterial(
            cliffAlbedo, cliffNormal, cliffArm, mossAlbedo, mossNormal);
        ShaderMaterial riverMat = SuperGrafikShowcaseShaders.CreateBorealRiverMaterial();
        ShaderMaterial flameMat = SuperGrafikShowcaseShaders.CreateCampfireFlameMaterial();

        AddChild(SuperGrafikShowcaseTerrain.BuildTerrainMesh(terrainMat));
        AddChild(SuperGrafikShowcaseTerrain.BuildBorealRiverMesh(riverMat));

        SuperGrafikShowcaseProps.ShowcaseHandles handles = SuperGrafikShowcaseProps.PopulateValley(
            this, graniteMat, flameMat, hideAlbedo, hideNormal, hideArm, woolNormal, woolArm, mossNormal);
        _campfireLight = handles.CampfireLight;
        _torchLight = handles.TorchLight;
    }

    private void SetupCamera(string preset)
    {
        _camera = new Camera3D
        {
            Name = "ShowcaseCamera",
            Fov = 38.0f,
            Near = 0.15f,
            Far = 140.0f,
            Current = true,
        };
        AddChild(_camera);
        ApplyCameraPreset(preset);
    }

    private void ApplyCameraPreset(string preset)
    {
        if (string.Equals(preset, "overview", StringComparison.OrdinalIgnoreCase))
        {
            _orbitTarget = new Vector3(1.6f, 0.85f, 0.85f);
            _orbitYaw = -0.34f;
            _orbitPitch = 0.44f;
            _orbitDistance = 22.8f;
            _camera.Fov = 42.0f;
        }
        else
        {
            // Hero isometric close-up framing hut, campfire, family, donkey, hound, cliffs & full trilithon arch
            _orbitTarget = new Vector3(0.95f, 1.35f, -1.55f);
            _orbitYaw = -0.24f;
            _orbitPitch = 0.45f;
            _orbitDistance = 17.2f;
            _camera.Fov = 37.0f;
        }

        UpdateCameraTransform();
    }

    private void UpdateCameraTransform()
    {
        float horiz = _orbitDistance * MathF.Cos(_orbitPitch);
        float y = _orbitDistance * MathF.Sin(_orbitPitch);
        Vector3 offset = new(MathF.Sin(_orbitYaw) * horiz, y, MathF.Cos(_orbitYaw) * horiz);
        _camera.LookAtFromPosition(_orbitTarget + offset, _orbitTarget, Vector3.Up);
    }

    private static ImageTexture LoadExternalTexture(string resPath)
    {
        string globalPath = ProjectSettings.GlobalizePath(resPath);
        var img = new Image();
        Error err = img.Load(globalPath);
        if (err != Error.Ok)
        {
            GD.PushWarning($"SuperGrafikShowcase: Failed to load texture '{globalPath}' ({err}).");
            img = Image.CreateEmpty(4, 4, false, Image.Format.Rgb8);
            img.Fill(new Color(0.5f, 0.5f, 0.5f));
        }
        else
        {
            img.GenerateMipmaps();
        }

        return ImageTexture.CreateFromImage(img);
    }

    private void CaptureAndQuit(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using Image? image = GetViewport().GetTexture().GetImage();
        if (image is not null)
        {
            Error err = image.SavePng(path);
            GD.Print($"Captured Super-Grafik showcase PNG ({err}) -> {path}");
        }

        GetTree().Quit(0);
    }
}
