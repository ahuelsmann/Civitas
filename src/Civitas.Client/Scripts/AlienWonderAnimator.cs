using Civitas.Application.Presentation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum AlienWonderMotionKind
{
    StaticGround = 0,
    SkyJellyfishDrift = 1,
    FloatingIslandHover = 2,
    RotatingCapstone = 3,
}

/// <summary>
/// Drives smooth, zero-allocation frame-by-frame high-fantasy animations for planetary alien wonders:
/// sky-drifting bioluminescent spore jellyfish, levitating crystal/storm islands, and rotating monolith capstones.
/// </summary>
internal sealed class AlienWonderAnimator : IDisposable
{
    private readonly record struct AnimatedWonderEntry(
        Node3D TargetNode,
        Vector3 BasePosition,
        Vector3 BaseRotation,
        Vector3 BaseScale,
        AlienWonderMotionKind Motion,
        float PhaseOffset,
        float DriftRadius);

    private const string TranslucentVertexEmissiveShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, blend_mix, specular_schlick_ggx;

        uniform float emission_energy = 1.25;

        varying vec4 v_color;

        void vertex()
        {
            v_color = COLOR;
        }

        void fragment()
        {
            vec3 col = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = col;
            ROUGHNESS = 0.22;
            SPECULAR = 0.72;
            EMISSION = col * emission_energy;
            ALPHA = clamp(v_color.a, 0.0, 1.0);
        }
        """;

    private readonly List<AnimatedWonderEntry> _activeWonders = [];
    private Shader? _translucentGlowShader;
    private ShaderMaterial? _translucentGlowMaterial;
    private StandardMaterial3D? _crystalGlossMaterial;
    private bool _disposed;

    public Material GetTranslucentGlowMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_translucentGlowMaterial is not null)
        {
            return _translucentGlowMaterial;
        }

        _translucentGlowShader ??= new Shader { Code = TranslucentVertexEmissiveShaderSource };
        var material = new ShaderMaterial
        {
            Shader = _translucentGlowShader,
        };
        material.SetShaderParameter("emission_energy", 1.25f);
        _translucentGlowMaterial = material;
        return material;
    }

    public StandardMaterial3D GetCrystalGlossMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_crystalGlossMaterial is not null)
        {
            return _crystalGlossMaterial;
        }

        UnitPbrMaterialLibrary.UnitGpuTextureSet stoneTex = UnitPbrMaterialLibrary.GetTextureSet(UnitMaterialClass.CarvedStone);
        return _crystalGlossMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            NormalEnabled = true,
            NormalTexture = stoneTex.Normal,
            NormalScale = 0.42f,
            Roughness = 0.22f,
            MetallicSpecular = 0.78f,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = Vector3.One * 1.4f,
            Uv1TriplanarSharpness = 5.0f,
        };
    }

    public void Clear() => _activeWonders.Clear();

    public void Register(
        Node3D node,
        AlienWonderMotionKind motion,
        float phaseOffset,
        float driftRadius = 1.2f)
    {
        if (_disposed || motion == AlienWonderMotionKind.StaticGround)
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(node);
        Vector3 basePos = node.Position;
        Vector3 baseRot = node.Rotation;
        Vector3 baseScale = node.Scale;
        node.SetMeta("alien_motion", (int)motion);
        node.SetMeta("alien_base_pos", basePos);
        node.SetMeta("alien_base_rot", baseRot);
        node.SetMeta("alien_base_scale", baseScale);
        node.SetMeta("alien_phase", phaseOffset);
        node.SetMeta("alien_drift_radius", driftRadius);

        _activeWonders.Add(new AnimatedWonderEntry(
            node,
            basePos,
            baseRot,
            baseScale,
            motion,
            phaseOffset,
            driftRadius));
    }

    public void RestoreFromRoot(Node3D? wondersRoot)
    {
        _activeWonders.Clear();
        if (_disposed || wondersRoot is null || !GodotObject.IsInstanceValid(wondersRoot))
        {
            return;
        }

        RestoreRecursive(wondersRoot);
    }

    private void RestoreRecursive(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            if (child is not Node3D node3D || !GodotObject.IsInstanceValid(node3D))
            {
                continue;
            }

            if (node3D.HasMeta("alien_motion"))
            {
                var motion = (AlienWonderMotionKind)node3D.GetMeta("alien_motion").AsInt32();
                if (motion != AlienWonderMotionKind.StaticGround)
                {
                    Vector3 basePos = node3D.HasMeta("alien_base_pos") ? node3D.GetMeta("alien_base_pos").AsVector3() : node3D.Position;
                    Vector3 baseRot = node3D.HasMeta("alien_base_rot") ? node3D.GetMeta("alien_base_rot").AsVector3() : node3D.Rotation;
                    Vector3 baseScale = node3D.HasMeta("alien_base_scale") ? node3D.GetMeta("alien_base_scale").AsVector3() : node3D.Scale;
                    float phase = node3D.HasMeta("alien_phase") ? (float)node3D.GetMeta("alien_phase").AsDouble() : 0.0f;
                    float driftRadius = node3D.HasMeta("alien_drift_radius") ? (float)node3D.GetMeta("alien_drift_radius").AsDouble() : 1.2f;

                    node3D.Position = basePos;
                    node3D.Rotation = baseRot;
                    node3D.Scale = baseScale;

                    _activeWonders.Add(new AnimatedWonderEntry(
                        node3D,
                        basePos,
                        baseRot,
                        baseScale,
                        motion,
                        phase,
                        driftRadius));
                }
            }

            if (node3D.GetChildCount() > 0)
            {
                RestoreRecursive(node3D);
            }
        }
    }

    public void Update(double elapsedSeconds, MapScale activeScale, bool isSymbolic2DMode)
    {
        if (_disposed || activeScale != MapScale.Planet || isSymbolic2DMode || _activeWonders.Count == 0)
        {
            return;
        }

        float t = (float)(elapsedSeconds % 3600.0);
        for (int i = 0; i < _activeWonders.Count; i++)
        {
            AnimatedWonderEntry entry = _activeWonders[i];
            if (!GodotObject.IsInstanceValid(entry.TargetNode))
            {
                continue;
            }

            ApplyMotion(in entry, t);
        }
    }

    private static void ApplyMotion(in AnimatedWonderEntry entry, float t)
    {
        float p = entry.PhaseOffset;
        switch (entry.Motion)
        {
            case AlienWonderMotionKind.SkyJellyfishDrift:
                {
                    float dx = MathF.Sin((t * 0.24f) + p) * entry.DriftRadius;
                    float dz = MathF.Cos((t * 0.19f) + (p * 1.3f)) * (entry.DriftRadius * 0.78f);
                    float pulse = MathF.Sin((t * 1.35f) + p);
                    float dy = MathF.Sin((t * 0.65f) + p) * AlienWonderExtentCatalog.JellyfishVerticalBobAmplitude;
                    entry.TargetNode.Position = entry.BasePosition + new Vector3(dx, dy, dz);
                    entry.TargetNode.Rotation = entry.BaseRotation + new Vector3(
                        MathF.Sin((t * 0.55f) + p) * 0.06f,
                        t * 0.12f,
                        MathF.Cos((t * 0.48f) + p) * 0.06f);
                    float bellSq = 1.0f + (pulse * 0.08f);
                    float bellY = 1.0f - (pulse * (AlienWonderExtentCatalog.JellyfishVerticalStretchMax - 1.0f));
                    entry.TargetNode.Scale = new Vector3(
                        entry.BaseScale.X * bellSq,
                        entry.BaseScale.Y * bellY,
                        entry.BaseScale.Z * bellSq);
                    break;
                }

            case AlienWonderMotionKind.FloatingIslandHover:
                {
                    float bob = MathF.Sin((t * 0.78f) + p) * AlienWonderExtentCatalog.FloatingIslandVerticalBobAmplitude;
                    float swayX = MathF.Sin((t * 0.32f) + p) * 0.028f;
                    float swayZ = MathF.Cos((t * 0.29f) + p) * 0.028f;
                    entry.TargetNode.Position = entry.BasePosition + new Vector3(0.0f, bob, 0.0f);
                    entry.TargetNode.Rotation = entry.BaseRotation + new Vector3(swayX, t * 0.07f, swayZ);
                    break;
                }

            case AlienWonderMotionKind.RotatingCapstone:
                {
                    float bob = MathF.Sin((t * 1.25f) + p) * 0.08f;
                    entry.TargetNode.Position = entry.BasePosition + new Vector3(0.0f, bob, 0.0f);
                    entry.TargetNode.Rotation = entry.BaseRotation + new Vector3(0.0f, t * 0.48f, 0.0f);
                    break;
                }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _activeWonders.Clear();
        _translucentGlowMaterial?.Dispose();
        _translucentGlowMaterial = null;
        _translucentGlowShader?.Dispose();
        _translucentGlowShader = null;
        _crystalGlossMaterial?.Dispose();
        _crystalGlossMaterial = null;
    }
}
