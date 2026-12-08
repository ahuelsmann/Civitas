using Godot;

namespace Civitas.Client;

/// <summary>
/// Procedural Godot 4.7.2 GDShader factory for animated planetary ocean waves, sun-sparkle ripples,
/// turquoise coastal depth gradients, and rhythmic white foaming surf along sandy shorelines.
/// </summary>
internal static class WaterShaderFactory
{
    private const string PlanetWaterShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float wrap_period_x = 38.105118;
        uniform float wave_amplitude = 0.013;
        uniform float ripple_strength = 0.16;
        uniform vec3 shallow_tint : source_color = vec3(0.08, 0.84, 0.92);
        uniform vec3 foam_tint : source_color = vec3(0.96, 1.0, 1.0);
        uniform float shallow_glow_energy = 0.42;

        varying vec3 v_world_pos;
        varying vec4 v_color;
        varying vec3 v_view_x;
        varying vec3 v_view_z;

        void vertex() {
            vec4 world = MODEL_MATRIX * vec4(VERTEX, 1.0);
            v_world_pos = world.xyz;
            v_color = COLOR;
            v_view_x = normalize((VIEW_MATRIX * vec4(1.0, 0.0, 0.0, 0.0)).xyz);
            v_view_z = normalize((VIEW_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz);

            float period = max(wrap_period_x, 0.5);
            float phase_x = world.x * (6.2831853 / period);
            float shore_damp = 1.0 - smoothstep(0.50, 1.0, COLOR.a) * 0.75;
            float w1 = sin(phase_x * 6.0 + world.z * 2.25 + TIME * 1.85);
            float w2 = cos(phase_x * 11.0 - world.z * 3.10 + TIME * 1.35);
            VERTEX.y += (w1 * 0.60 + w2 * 0.40) * wave_amplitude * shore_damp;
        }

        void fragment() {
            float period = max(wrap_period_x, 0.5);
            float px = v_world_pos.x * (6.2831853 / period);
            float pz = v_world_pos.z;

            // Multi-directional periodic ripples for shimmering sun specular highlights.
            float p1 = px * 10.0 + pz * 3.4 + TIME * 1.75;
            float p2 = px * 16.0 - pz * 4.8 - TIME * 1.45;
            float p3 = px * 7.0 + pz * 5.7 + TIME * 2.10;
            float ripple = sin(p1) * 0.45 + cos(p2) * 0.35 + sin(p3) * 0.20;

            float d_dx = cos(p1) * 0.45 + sin(p2) * 0.35 + cos(p3) * 0.20;
            float d_dz = cos(p1) * 0.40 - sin(p2) * 0.42 + cos(p3) * 0.28;
            NORMAL = normalize(NORMAL + (v_view_x * d_dx + v_view_z * d_dz) * ripple_strength);

            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            float shallow = clamp(v_color.a, 0.0, 1.0);

            // Crest shimmer + smooth, soft turquoise lagoon transition (zero harsh neon triangles).
            float crest = smoothstep(0.18, 0.92, ripple * 0.5 + 0.5);
            float soft_shallow = smoothstep(0.08, 0.96, shallow);
            vec3 water_col = mix(base_lin, shallow_tint, soft_shallow * 0.58);
            water_col = mix(water_col, water_col * 1.18 + shallow_tint * 0.09, crest * 0.34);

            // Animated rhythmic white surf waves pulsing softly onto sandy beaches & reefs.
            float coast_band = smoothstep(0.55, 0.98, shallow);
            float surf_phase = shallow * 22.0 - TIME * 2.35 + sin(px * 8.0 + pz * 2.4) * 1.40;
            float surf_crest = smoothstep(0.52, 0.90, sin(surf_phase));
            float shore_lip = smoothstep(0.91, 1.0, shallow);
            float foam = clamp(max(surf_crest * coast_band * 0.72, shore_lip * 0.82), 0.0, 1.0);

            ALBEDO = mix(water_col, foam_tint, foam);
            ROUGHNESS = mix(0.15, 0.76, foam);
            METALLIC = 0.03;
            SPECULAR = mix(0.72, 0.18, foam);
            EMISSION = (shallow_tint * soft_shallow * 0.14 + foam_tint * foam * 0.12) * shallow_glow_energy;
        }
        """;

    private const string PlanetSurfFoamShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform float wrap_period_x = 38.105118;
        uniform float glow_energy = 1.15;

        varying vec3 v_world_pos;
        varying vec4 v_color;

        void vertex() {
            v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            v_color = COLOR;
        }

        void fragment() {
            float period = max(wrap_period_x, 0.5);
            float px = v_world_pos.x * (6.2831853 / period);
            float surf_wave = 0.5 + 0.5 * sin(px * 9.0 + v_world_pos.z * 2.6 - TIME * 2.55);
            float pulse = mix(0.68, 1.06, surf_wave);

            vec3 col_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = col_lin * (1.0 + glow_energy * 0.28 * surf_wave);
            ALPHA = clamp(v_color.a * pulse, 0.0, 1.0);
        }
        """;

    private const string VertexEmissiveShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_back;

        uniform float emission_strength = 1.35;

        varying vec4 v_color;

        void vertex() {
            v_color = COLOR;
        }

        void fragment() {
            vec3 col_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = col_lin;
            EMISSION = col_lin * emission_strength;
            ALPHA = v_color.a;
        }
        """;

    public static ShaderMaterial CreateVertexEmissiveMaterial(float emissionStrength = 1.35f)
    {
        var shader = new Shader { Code = VertexEmissiveShaderSource };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("emission_strength", emissionStrength);
        return mat;
    }

    public static ShaderMaterial CreatePlanetWaterMaterial(VisualSkin3DProfile skin, float wrapPeriodX)
    {
        ArgumentNullException.ThrowIfNull(skin);

        var shader = new Shader { Code = PlanetWaterShaderSource };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("wrap_period_x", wrapPeriodX);
        mat.SetShaderParameter("wave_amplitude", skin.UseOrganicPlanetTerrain ? 0.013f : 0.008f);
        mat.SetShaderParameter("ripple_strength", skin.UseOrganicPlanetTerrain ? 0.17f : 0.11f);
        mat.SetShaderParameter("shallow_tint", skin.CoastGlowInnerColor with { A = 1.0f });
        mat.SetShaderParameter("foam_tint", skin.CoastFoamColor with { A = 1.0f });
        mat.SetShaderParameter("shallow_glow_energy", skin.UseOrganicPlanetTerrain ? 0.22f : 0.12f);
        return mat;
    }

    public static ShaderMaterial CreatePlanetSurfFoamMaterial(VisualSkin3DProfile skin, float wrapPeriodX)
    {
        ArgumentNullException.ThrowIfNull(skin);

        var shader = new Shader { Code = PlanetSurfFoamShaderSource };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("wrap_period_x", wrapPeriodX);
        mat.SetShaderParameter("glow_energy", skin.CoastGlowEmissionEnergy);
        return mat;
    }
}
