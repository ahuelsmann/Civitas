using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Drives continuous frame-by-frame celestial animations in <see cref="MapScale.StarSystem"/>
/// and <see cref="MapScale.Galaxy"/>: pulsing solar coronas, rotating Earth with drifting cloud shell,
/// orbiting/rotating Moon &amp; outer planets, tumbling asteroid clusters, spinning JumpGate portals,
/// and orbiting mini-planets around Galaxy star systems.
/// </summary>
internal sealed class SpaceVisualsAnimator
{
    private sealed class SunVisualState
    {
        public required Node3D? CoreNode { get; init; }
        public required MeshInstance3D? InnerCorona { get; init; }
        public required StandardMaterial3D? InnerCoronaMat { get; init; }
        public required ShaderMaterial? InnerCoronaShaderMat { get; init; }
        public required float InnerBaseAlpha { get; init; }
        public required MeshInstance3D? OuterCorona { get; init; }
        public required StandardMaterial3D? OuterCoronaMat { get; init; }
        public required ShaderMaterial? OuterCoronaShaderMat { get; init; }
        public required float OuterBaseAlpha { get; init; }
        public required OmniLight3D? SolarLight { get; init; }
        public required float BaseLightEnergy { get; init; }
        public required float PhaseOffset { get; init; }
    }

    private sealed class EarthVisualState
    {
        public required Node3D GlobeNode { get; init; }
        public required Node3D? CloudShellNode { get; init; }
        public required float GlobeSpinSpeed { get; init; }
        public required float CloudSpinSpeed { get; init; }
    }

    private sealed class MoonVisualState
    {
        public required Node3D RootNode { get; init; }
        public required Node3D SpinNode { get; init; }
        public required Vector3 BasePosition { get; init; }
        public required float SpinSpeed { get; init; }
        public required float OrbitWobbleRadius { get; init; }
        public required float OrbitSpeed { get; init; }
        public required float PhaseOffset { get; init; }
    }

    private sealed class TumbleVisualState
    {
        public required Node3D TargetNode { get; init; }
        public required Vector3 AngularVelocity { get; init; }
    }

    private sealed class OrbitPivotVisualState
    {
        public required Node3D PivotNode { get; init; }
        public required float AngularSpeed { get; init; }
    }

    private readonly List<SunVisualState> _starSystemSuns = [];
    private readonly List<EarthVisualState> _starSystemEarths = [];
    private readonly List<MoonVisualState> _starSystemMoons = [];
    private readonly List<TumbleVisualState> _starSystemTumblers = [];

    private readonly List<SunVisualState> _galaxySuns = [];
    private readonly List<TumbleVisualState> _galaxyTumblers = [];
    private readonly List<OrbitPivotVisualState> _galaxyOrbitPivots = [];

    public void ClearStarSystem()
    {
        _starSystemSuns.Clear();
        _starSystemEarths.Clear();
        _starSystemMoons.Clear();
        _starSystemTumblers.Clear();
    }

    public void ClearGalaxy()
    {
        _galaxySuns.Clear();
        _galaxyTumblers.Clear();
        _galaxyOrbitPivots.Clear();
    }

    public void RegisterSun(Node3D sunRoot, MapScale scale, float phaseOffset = 0.0f)
    {
        ArgumentNullException.ThrowIfNull(sunRoot);

        Node3D? coreNode = sunRoot.GetNodeOrNull<Node3D>("SunCore");
        MeshInstance3D? innerCorona = sunRoot.GetNodeOrNull<MeshInstance3D>("SunCoronaInner");
        MeshInstance3D? outerCorona = sunRoot.GetNodeOrNull<MeshInstance3D>("SunCoronaOuter");
        OmniLight3D? solarLight = sunRoot.GetNodeOrNull<OmniLight3D>("SolarOmniLight");

        var innerMat = innerCorona?.MaterialOverride as StandardMaterial3D;
        var innerShaderMat = innerCorona?.MaterialOverride as ShaderMaterial;
        var outerMat = outerCorona?.MaterialOverride as StandardMaterial3D;
        var outerShaderMat = outerCorona?.MaterialOverride as ShaderMaterial;
        float innerAlpha = innerMat?.AlbedoColor.A
            ?? (innerShaderMat is not null ? innerShaderMat.GetShaderParameter("base_alpha").AsSingle() : 0.28f);
        float outerAlpha = outerMat?.AlbedoColor.A
            ?? (outerShaderMat is not null ? outerShaderMat.GetShaderParameter("base_alpha").AsSingle() : 0.12f);

        var entry = new SunVisualState
        {
            CoreNode = coreNode,
            InnerCorona = innerCorona,
            InnerCoronaMat = innerMat,
            InnerCoronaShaderMat = innerShaderMat,
            InnerBaseAlpha = innerAlpha,
            OuterCorona = outerCorona,
            OuterCoronaMat = outerMat,
            OuterCoronaShaderMat = outerShaderMat,
            OuterBaseAlpha = outerAlpha,
            SolarLight = solarLight,
            BaseLightEnergy = solarLight?.LightEnergy ?? 2.35f,
            PhaseOffset = phaseOffset,
        };

        if (scale == MapScale.Galaxy)
        {
            _galaxySuns.Add(entry);
        }
        else
        {
            _starSystemSuns.Add(entry);
        }
    }

    public void RegisterEarth(Node3D earthRoot)
    {
        ArgumentNullException.ThrowIfNull(earthRoot);

        Node3D? globe = earthRoot.GetNodeOrNull<Node3D>("EarthGlobe");
        Node3D? clouds = earthRoot.GetNodeOrNull<Node3D>("EarthClouds");
        if (globe is null)
        {
            return;
        }

        _starSystemEarths.Add(new EarthVisualState
        {
            GlobeNode = globe,
            CloudShellNode = clouds,
            GlobeSpinSpeed = 0.14f,
            CloudSpinSpeed = 0.21f,
        });
    }

    public void RegisterMoon(Node3D moonRoot, float phaseOffset = 0.7f)
    {
        ArgumentNullException.ThrowIfNull(moonRoot);

        Node3D? spinNode = moonRoot.GetNodeOrNull<Node3D>("MoonMesh")
            ?? moonRoot.GetNodeOrNull<Node3D>("PlanetBody")
            ?? moonRoot;
        _starSystemMoons.Add(new MoonVisualState
        {
            RootNode = moonRoot,
            SpinNode = spinNode,
            BasePosition = moonRoot.Position,
            SpinSpeed = 0.18f,
            OrbitWobbleRadius = 0.085f,
            OrbitSpeed = 0.55f,
            PhaseOffset = phaseOffset,
        });
    }

    public void RegisterOuterPlanet(Node3D planetRoot, int variant)
    {
        ArgumentNullException.ThrowIfNull(planetRoot);

        Node3D? body = planetRoot.GetNodeOrNull<Node3D>("PlanetBody");
        float bodySpeed = (Math.Abs(variant) % 6) switch
        {
            0 => 0.18f,
            1 => 0.14f,
            3 => 0.09f,
            4 => 0.11f,
            _ => 0.22f,
        };
        if (body is not null)
        {
            _starSystemTumblers.Add(new TumbleVisualState
            {
                TargetNode = body,
                AngularVelocity = new Vector3(0.0f, bodySpeed, 0.0f),
            });
        }

        Node3D? clouds = planetRoot.GetNodeOrNull<Node3D>("PlanetClouds");
        if (clouds is not null)
        {
            _starSystemTumblers.Add(new TumbleVisualState
            {
                TargetNode = clouds,
                AngularVelocity = new Vector3(0.0f, bodySpeed * 1.45f, 0.0f),
            });
        }

        Node3D? rings = planetRoot.GetNodeOrNull<Node3D>("PlanetaryRings");
        if (rings is not null)
        {
            _starSystemTumblers.Add(new TumbleVisualState
            {
                TargetNode = rings,
                AngularVelocity = new Vector3(0.0f, -0.06f, 0.0f),
            });
        }
    }

    public void RegisterJumpGate(Node3D gateRoot, MapScale scale)
    {
        ArgumentNullException.ThrowIfNull(gateRoot);

        List<TumbleVisualState> list = scale == MapScale.Galaxy ? _galaxyTumblers : _starSystemTumblers;

        Node3D? plasmaRing = gateRoot.GetNodeOrNull<Node3D>("JumpGatePlasmaRing");
        if (plasmaRing is not null)
        {
            list.Add(new TumbleVisualState
            {
                TargetNode = plasmaRing,
                AngularVelocity = new Vector3(0.0f, 0.42f, 0.0f),
            });
        }

        Node3D? chassis = gateRoot.GetNodeOrNull<Node3D>("JumpGateChassis");
        if (chassis is not null)
        {
            list.Add(new TumbleVisualState
            {
                TargetNode = chassis,
                AngularVelocity = new Vector3(0.0f, -0.14f, 0.0f),
            });
        }
    }

    public void RegisterGalaxyOrbitPivot(Node3D pivotNode, float angularSpeed)
    {
        ArgumentNullException.ThrowIfNull(pivotNode);
        _galaxyOrbitPivots.Add(new OrbitPivotVisualState
        {
            PivotNode = pivotNode,
            AngularSpeed = angularSpeed,
        });
    }

    public void Update(double deltaSeconds, double elapsedSeconds, MapScale activeScale)
    {
        float dt = (float)deltaSeconds;
        float t = (float)elapsedSeconds;

        if (activeScale == MapScale.StarSystem)
        {
            UpdateSuns(_starSystemSuns, dt, t);
            UpdateEarths(dt);
            UpdateMoons(dt, t);
            UpdateTumblers(_starSystemTumblers, dt);
        }
        else if (activeScale == MapScale.Galaxy)
        {
            UpdateSuns(_galaxySuns, dt, t);
            UpdateTumblers(_galaxyTumblers, dt);
            for (int i = 0; i < _galaxyOrbitPivots.Count; i++)
            {
                OrbitPivotVisualState orbit = _galaxyOrbitPivots[i];
                if (GodotObject.IsInstanceValid(orbit.PivotNode))
                {
                    orbit.PivotNode.RotateY(orbit.AngularSpeed * dt);
                }
            }
        }
    }

    private static void UpdateSuns(List<SunVisualState> suns, float dt, float elapsedSeconds)
    {
        for (int i = 0; i < suns.Count; i++)
        {
            SunVisualState sun = suns[i];
            if (sun.CoreNode is not null && GodotObject.IsInstanceValid(sun.CoreNode))
            {
                sun.CoreNode.RotateY(0.085f * dt);
            }

            float wave1 = MathF.Sin((elapsedSeconds * 1.85f) + sun.PhaseOffset);
            float wave2 = MathF.Cos((elapsedSeconds * 1.25f) + (sun.PhaseOffset * 1.3f));

            if (sun.InnerCorona is not null && GodotObject.IsInstanceValid(sun.InnerCorona))
            {
                float s1 = 1.0f + (0.036f * wave1);
                sun.InnerCorona.Scale = new Vector3(s1, s1, s1);
                float nextAlpha = Math.Clamp(sun.InnerBaseAlpha + (0.055f * wave1), 0.14f, 0.58f);
                if (sun.InnerCoronaMat is not null)
                {
                    Color c = sun.InnerCoronaMat.AlbedoColor;
                    c.A = nextAlpha;
                    sun.InnerCoronaMat.AlbedoColor = c;
                }
                else
                {
                    sun.InnerCoronaShaderMat?.SetShaderParameter("base_alpha", nextAlpha);
                }
            }

            if (sun.OuterCorona is not null && GodotObject.IsInstanceValid(sun.OuterCorona))
            {
                float s2 = 1.0f + (0.052f * wave2);
                sun.OuterCorona.Scale = new Vector3(s2, s2, s2);
                float nextAlpha = Math.Clamp(sun.OuterBaseAlpha + (0.032f * wave2), 0.05f, 0.34f);
                if (sun.OuterCoronaMat is not null)
                {
                    Color c = sun.OuterCoronaMat.AlbedoColor;
                    c.A = nextAlpha;
                    sun.OuterCoronaMat.AlbedoColor = c;
                }
                else
                {
                    sun.OuterCoronaShaderMat?.SetShaderParameter("base_alpha", nextAlpha);
                }
            }

            if (sun.SolarLight is not null && GodotObject.IsInstanceValid(sun.SolarLight))
            {
                sun.SolarLight.LightEnergy = sun.BaseLightEnergy + (0.18f * wave1);
            }
        }
    }

    private void UpdateEarths(float dt)
    {
        for (int i = 0; i < _starSystemEarths.Count; i++)
        {
            EarthVisualState earth = _starSystemEarths[i];
            if (GodotObject.IsInstanceValid(earth.GlobeNode))
            {
                earth.GlobeNode.RotateY(earth.GlobeSpinSpeed * dt);
            }

            if (earth.CloudShellNode is not null && GodotObject.IsInstanceValid(earth.CloudShellNode))
            {
                earth.CloudShellNode.RotateY(earth.CloudSpinSpeed * dt);
            }
        }
    }

    private void UpdateMoons(float dt, float elapsedSeconds)
    {
        for (int i = 0; i < _starSystemMoons.Count; i++)
        {
            MoonVisualState moon = _starSystemMoons[i];
            if (!GodotObject.IsInstanceValid(moon.RootNode))
            {
                continue;
            }

            if (GodotObject.IsInstanceValid(moon.SpinNode))
            {
                moon.SpinNode.RotateY(moon.SpinSpeed * dt);
            }

            float angle = (elapsedSeconds * moon.OrbitSpeed) + moon.PhaseOffset;
            moon.RootNode.Position = moon.BasePosition + new Vector3(
                MathF.Cos(angle) * moon.OrbitWobbleRadius,
                MathF.Sin(angle * 0.7f) * 0.025f,
                MathF.Sin(angle) * moon.OrbitWobbleRadius);
        }
    }

    private static void UpdateTumblers(List<TumbleVisualState> tumblers, float dt)
    {
        for (int i = 0; i < tumblers.Count; i++)
        {
            TumbleVisualState item = tumblers[i];
            if (GodotObject.IsInstanceValid(item.TargetNode))
            {
                Vector3 omega = item.AngularVelocity * dt;
                if (omega.Y != 0.0f) item.TargetNode.RotateY(omega.Y);
                if (omega.X != 0.0f) item.TargetNode.RotateX(omega.X);
                if (omega.Z != 0.0f) item.TargetNode.RotateZ(omega.Z);
            }
        }
    }
}
