using Godot;

namespace Civitas.Client;

/// <summary>
/// Procedural Godot 4.7.2 GDShader factory for calm, matte-painterly 4X ocean water:
/// fine multi-octave world-space FBM micro-ripples, high roughness/low specular (eliminating
/// harsh white glare streaks), smooth turquoise coastal shallows blending into deep nautical
/// slate-blue, and delicate soft shoreline foam.
/// </summary>
internal static class WaterShaderFactory
{
    private const string PlanetWaterShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float wrap_period_x = 69.282032;
        uniform float wave_amplitude = 0.004;
        uniform float open_swell_amplitude = 0.052;
        uniform float ripple_strength = 0.052;
        uniform vec3 shallow_tint : source_color = vec3(0.20, 0.82, 0.86);
        uniform vec3 mid_azure_tint : source_color = vec3(0.086, 0.298, 0.471);
        uniform vec3 deep_tint : source_color = vec3(0.059, 0.208, 0.345);
        uniform vec3 foam_tint : source_color = vec3(0.95, 0.97, 0.98);
        uniform float shallow_glow_energy = 0.06;

        varying vec3 v_world_pos;
        varying vec4 v_color;
        varying vec3 v_view_x;
        varying vec3 v_view_z;
        varying float v_swell_crest;
        varying float v_open_ocean;

        float hash31(vec3 p)
        {
            p = fract(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return fract((p.x + p.y) * p.z);
        }

        float noise3d(vec3 p)
        {
            vec3 i = floor(p);
            vec3 f = fract(p);
            vec3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

            float n000 = hash31(i);
            float n100 = hash31(i + vec3(1.0, 0.0, 0.0));
            float n010 = hash31(i + vec3(0.0, 1.0, 0.0));
            float n110 = hash31(i + vec3(1.0, 1.0, 0.0));
            float n001 = hash31(i + vec3(0.0, 0.0, 1.0));
            float n101 = hash31(i + vec3(1.0, 0.0, 1.0));
            float n011 = hash31(i + vec3(0.0, 1.0, 1.0));
            float n111 = hash31(i + vec3(1.0, 1.0, 1.0));

            float nx00 = mix(n000, n100, u.x);
            float nx10 = mix(n010, n110, u.x);
            float nx01 = mix(n001, n101, u.x);
            float nx11 = mix(n011, n111, u.x);
            return mix(mix(nx00, nx10, u.y), mix(nx01, nx11, u.y), u.z);
        }

        float fbm2(vec3 p)
        {
            return 0.65 * noise3d(p) + 0.35 * noise3d(p * 2.13 + vec3(5.7, 9.3, 3.1));
        }

        vec3 to_cylindrical(vec3 wp, float scale)
        {
            float period = max(wrap_period_x, 1.0);
            float angle_x = wp.x * (6.2831853 / period);
            float cyl_r = (period * scale) / 6.2831853;
            return vec3(cos(angle_x) * cyl_r, wp.z * scale, sin(angle_x) * cyl_r);
        }

        void vertex()
        {
            vec4 world = MODEL_MATRIX * vec4(VERTEX, 1.0);
            v_world_pos = world.xyz;
            v_color = COLOR;
            v_view_x = normalize((VIEW_MATRIX * vec4(1.0, 0.0, 0.0, 0.0)).xyz);
            v_view_z = normalize((VIEW_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz);

            float period = max(wrap_period_x, 0.5);
            float k_x = 6.2831853 / period;
            float phase_x = world.x * k_x;
            float shore_damp = 1.0 - smoothstep(0.38, 0.88, COLOR.a);
            float open_ocean = 1.0 - smoothstep(0.02, 0.42, COLOR.a);
            v_open_ocean = open_ocean;
            float t = mod(TIME, 3600.0);

            // Calm coastal micro-waves + taller rolling open-ocean swells far from coastlines.
            float w1 = sin(phase_x * 6.0 + world.z * 2.15 + t * 1.15);
            float w2 = cos(phase_x * 11.0 - world.z * 2.85 + t * 0.85);
            float coastal_y = (w1 * 0.58 + w2 * 0.42) * wave_amplitude * shore_damp;

            float swell_a = sin(phase_x * 9.0 + world.z * 1.15 - t * 1.30);
            float swell_b = sin(phase_x * 14.0 - world.z * 1.55 - t * 0.95);
            float swell_c = cos(phase_x * 5.0 + world.z * 0.85 + t * 0.72);
            float swell_sum = swell_a * 0.50 + swell_b * 0.32 + swell_c * 0.18;
            float swell_y = swell_sum * open_swell_amplitude * open_ocean;

            // Analytic swell slope normal so open-ocean rollers catch soft daylight smoothly.
            float d_swell_dx = (
                cos(phase_x * 9.0 + world.z * 1.15 - t * 1.30) * (9.0 * k_x) * 0.50 +
                cos(phase_x * 14.0 - world.z * 1.55 - t * 0.95) * (14.0 * k_x) * 0.32 -
                sin(phase_x * 5.0 + world.z * 0.85 + t * 0.72) * (5.0 * k_x) * 0.18
            ) * open_swell_amplitude * open_ocean;
            float d_swell_dz = (
                cos(phase_x * 9.0 + world.z * 1.15 - t * 1.30) * 1.15 * 0.50 -
                cos(phase_x * 14.0 - world.z * 1.55 - t * 0.95) * 1.55 * 0.32 -
                sin(phase_x * 5.0 + world.z * 0.85 + t * 0.72) * 0.85 * 0.18
            ) * open_swell_amplitude * open_ocean;
            NORMAL = normalize(vec3(-d_swell_dx * 0.55, 1.0, -d_swell_dz * 0.55));
            v_swell_crest = clamp(swell_sum * 0.5 + 0.5, 0.0, 1.0);

            VERTEX.y += coastal_y + swell_y;
        }

        void fragment()
        {
            float t = mod(TIME, 3600.0);
            vec3 drift_a = vec3(t * 0.14, t * 0.11, -t * 0.09);
            vec3 drift_b = vec3(-t * 0.11, t * 0.16, t * 0.12);

            float eps = 0.045;
            vec3 p0 = to_cylindrical(v_world_pos, 2.85);
            vec3 px = to_cylindrical(v_world_pos + vec3(eps, 0.0, 0.0), 2.85);
            vec3 pz = to_cylindrical(v_world_pos + vec3(0.0, 0.0, eps), 2.85);

            float r0 = fbm2(p0 + drift_a) * 0.60 + noise3d(p0 * 2.35 + drift_b) * 0.40;
            float rx = fbm2(px + drift_a) * 0.60 + noise3d(px * 2.35 + drift_b) * 0.40;
            float rz = fbm2(pz + drift_a) * 0.60 + noise3d(pz * 2.35 + drift_b) * 0.40;

            float d_dx = (rx - r0) / eps;
            float d_dz = (rz - r0) / eps;
            NORMAL = normalize(NORMAL - (v_view_x * d_dx + v_view_z * d_dz) * ripple_strength);

            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            float shallow = clamp(v_color.a, 0.0, 1.0);
            float macro_depth = fbm2(to_cylindrical(v_world_pos, 0.42));

            // Luminous Caribbean-turquoise coastal shallows fading smoothly into azure and deep ocean blue.
            float mid_band = smoothstep(0.03, 0.52, shallow);
            float lagoon_band = smoothstep(0.24, 0.90, shallow);
            vec3 ocean_base = mix(deep_tint, mid_azure_tint, mid_band);
            ocean_base = mix(ocean_base, base_lin, 0.24);
            ocean_base *= (0.94 + 0.12 * macro_depth);
            vec3 water_col = mix(ocean_base, shallow_tint, lagoon_band * 0.90);

            // Subtle organic water mottling & deep-swell trough/crest shading without harsh specular streaks.
            float ripple_tone = smoothstep(0.32, 0.72, r0);
            water_col *= mix(0.96, 1.04, ripple_tone);
            water_col *= mix(1.0, mix(0.90, 1.12, v_swell_crest), v_open_ocean);

            // Delicate painted white shoreline surf ribbons + subtle open-ocean whitecap crests.
            float foam_noise = noise3d(to_cylindrical(v_world_pos, 2.8) - vec3(t * 0.12, 0.0, t * 0.09));
            float surf_pos = shallow + (foam_noise - 0.5) * 0.065;
            float outer_ribbon = (1.0 - smoothstep(0.008, 0.042, abs(surf_pos - 0.79))) * smoothstep(0.32, 0.68, foam_noise) * 0.72;
            float inner_ribbon = (1.0 - smoothstep(0.006, 0.036, abs(surf_pos - 0.91))) * smoothstep(0.24, 0.62, foam_noise) * 0.84;
            float shore_lip = smoothstep(0.945, 0.985, surf_pos) * 0.88;
            float swell_whitecap = v_open_ocean * smoothstep(0.66, 0.96, v_swell_crest) * smoothstep(0.38, 0.74, foam_noise) * 0.52;
            float foam = clamp(max(max(outer_ribbon, inner_ribbon), max(shore_lip, swell_whitecap)), 0.0, 0.88);

            ALBEDO = clamp(mix(water_col, foam_tint, foam), vec3(0.015), vec3(0.86));
            ROUGHNESS = mix(0.56, 0.80, foam);
            METALLIC = 0.01;
            SPECULAR = mix(0.10, 0.05, foam);
            EMISSION = shallow_tint * lagoon_band * shallow_glow_energy * 0.35;
        }
        """;

    private const string PlanetSurfFoamShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform float wrap_period_x = 69.282032;
        uniform float glow_energy = 0.25;

        varying vec3 v_world_pos;
        varying vec4 v_color;

        void vertex()
        {
            v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            v_color = COLOR;
        }

        void fragment()
        {
            float period = max(wrap_period_x, 0.5);
            float px = v_world_pos.x * (6.2831853 / period);
            float surf_wave = 0.5 + 0.5 * sin(px * 9.0 + v_world_pos.z * 2.6 - mod(TIME, 3600.0) * 1.65);
            float pulse = mix(0.62, 0.96, surf_wave);

            vec3 col_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = col_lin * (1.0 + glow_energy * 0.14 * surf_wave);
            ALPHA = clamp(v_color.a * pulse * 0.72, 0.0, 0.78);
        }
        """;

    private const string VertexEmissiveShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_back;

        uniform float emission_strength = 1.25;

        varying vec4 v_color;

        void vertex()
        {
            v_color = COLOR;
        }

        void fragment()
        {
            vec3 col_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = col_lin;
            EMISSION = col_lin * emission_strength;
            ALPHA = v_color.a;
        }
        """;

    public static ShaderMaterial CreateVertexEmissiveMaterial(float emissionStrength = 1.25f)
    {
        var shader = new Shader { Code = VertexEmissiveShaderSource };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("emission_strength", emissionStrength);
        return mat;
    }

    public static ShaderMaterial CreatePlanetWaterMaterial(VisualSkin3DProfile skin, float wrapPeriodX)
    {
        ArgumentNullException.ThrowIfNull(skin);

        Color deepOcean = skin.GetTerrainStyle(Civitas.Core.Simulation.TerrainKind.Ocean).Top;
        var shader = new Shader { Code = PlanetWaterShaderSource };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        mat.SetShaderParameter("wave_amplitude", skin.UseOrganicPlanetTerrain ? 0.004f : 0.002f);
        mat.SetShaderParameter("open_swell_amplitude", skin.UseOrganicPlanetTerrain ? 0.052f : 0.012f);
        mat.SetShaderParameter("ripple_strength", skin.UseOrganicPlanetTerrain ? 0.052f : 0.045f);
        mat.SetShaderParameter("shallow_tint", skin.CoastGlowInnerColor with { A = 1.0f });
        mat.SetShaderParameter("mid_azure_tint", Color.FromHtml("#164C78"));
        mat.SetShaderParameter("deep_tint", deepOcean with { A = 1.0f });
        mat.SetShaderParameter("foam_tint", skin.CoastFoamColor with { A = 1.0f });
        mat.SetShaderParameter("shallow_glow_energy", skin.CoastGlowEmissionEnergy);
        return mat;
    }

    private const string PlanetRiverShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, specular_schlick_ggx, blend_mix;

        uniform vec3 shallow_tint : source_color = vec3(0.20, 0.82, 0.86);
        uniform vec3 mid_azure_tint : source_color = vec3(0.086, 0.298, 0.471);
        uniform vec3 foam_tint : source_color = vec3(0.95, 0.97, 0.98);

        varying vec2 v_uv;
        varying vec4 v_color;

        float hash21(vec2 p)
        {
            p = fract(p * vec2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return fract(p.x * p.y);
        }

        float noise2d(vec2 p)
        {
            vec2 i = floor(p);
            vec2 f = fract(p);
            vec2 u = f * f * (3.0 - 2.0 * f);
            return mix(
                mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
                mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
                u.y);
        }

        void vertex()
        {
            v_uv = UV;
            v_color = COLOR;
        }

        void fragment()
        {
            float t = mod(TIME, 3600.0);
            float bank = smoothstep(0.0, 0.24, v_uv.x) * (1.0 - smoothstep(0.76, 1.0, v_uv.x));
            float flow_a = noise2d(vec2(v_uv.x * 4.5, v_uv.y * 5.2 - t * 0.92));
            float flow_b = noise2d(vec2(v_uv.x * 8.0 + 3.1, v_uv.y * 9.5 - t * 1.45));
            float ripple = flow_a * 0.62 + flow_b * 0.38;

            float center_band = 1.0 - abs(v_uv.x - 0.5) * 2.0;
            vec3 river_col = mix(shallow_tint, mid_azure_tint, clamp(center_band * 0.58 + v_color.r * 0.28, 0.0, 1.0));
            river_col *= mix(0.92, 1.08, ripple);

            float foam_streak = smoothstep(0.70, 0.94, ripple) * smoothstep(0.25, 0.85, center_band) * 0.42;
            float bank_foam = (1.0 - smoothstep(0.14, 0.34, center_band)) * smoothstep(0.45, 0.78, flow_a) * 0.35;
            float foam = clamp(max(foam_streak, bank_foam), 0.0, 0.55);

            ALBEDO = clamp(mix(river_col, foam_tint, foam), vec3(0.02), vec3(0.86));
            ROUGHNESS = mix(0.56, 0.78, foam);
            METALLIC = 0.01;
            SPECULAR = mix(0.09, 0.05, foam);
            ALPHA = clamp(bank * v_color.a * 0.94, 0.0, 0.94);
        }
        """;

    public static ShaderMaterial CreatePlanetRiverMaterial(VisualSkin3DProfile skin)
    {
        ArgumentNullException.ThrowIfNull(skin);

        var shader = new Shader { Code = PlanetRiverShaderSource };
        var mat = new ShaderMaterial { Shader = shader, RenderPriority = 1 };
        mat.SetShaderParameter("shallow_tint", skin.CoastGlowInnerColor with { A = 1.0f });
        mat.SetShaderParameter("mid_azure_tint", Color.FromHtml("#164C78"));
        mat.SetShaderParameter("foam_tint", skin.CoastFoamColor with { A = 1.0f });
        return mat;
    }

    public static ShaderMaterial CreatePlanetSurfFoamMaterial(VisualSkin3DProfile skin, float wrapPeriodX)
    {
        ArgumentNullException.ThrowIfNull(skin);

        var shader = new Shader { Code = PlanetSurfFoamShaderSource };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        mat.SetShaderParameter("glow_energy", skin.CoastGlowEmissionEnergy);
        return mat;
    }
}
