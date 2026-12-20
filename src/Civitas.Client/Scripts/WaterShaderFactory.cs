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

        uniform float wrap_period_x = 277.128129;
        uniform float wave_amplitude = 0.004;
        uniform float open_swell_amplitude = 0.011;
        uniform float ripple_strength = 0.28;
        uniform float water_uv_scale = 0.16;
        uniform vec3 shallow_tint : source_color = vec3(0.24, 0.86, 0.90);
        uniform vec3 mid_azure_tint : source_color = vec3(0.114, 0.471, 0.722);
        uniform vec3 deep_tint : source_color = vec3(0.071, 0.282, 0.522);
        uniform vec3 foam_tint : source_color = vec3(0.95, 0.98, 1.00);
        uniform float shallow_glow_energy = 0.12;
        uniform float fluid_mode = 0.0;
        uniform sampler2D water_normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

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

            // Calm coastal micro-waves + subtle gentle deep-ocean swell motion (glare-free 4X aesthetic).
            float w1 = sin(phase_x * 6.0 + world.z * 2.15 + t * 1.05);
            float w2 = cos(phase_x * 11.0 - world.z * 2.85 + t * 0.80);
            float coastal_y = (w1 * 0.58 + w2 * 0.42) * wave_amplitude * shore_damp;

            float swell_a = sin(phase_x * 4.0 + world.z * 0.65 - t * 0.72);
            float swell_b = sin(phase_x * 6.0 - world.z * 0.82 - t * 0.54);
            float swell_c = cos(phase_x * 3.0 + world.z * 0.48 + t * 0.42);
            float swell_sum = swell_a * 0.50 + swell_b * 0.32 + swell_c * 0.18;
            float swell_y = swell_sum * open_swell_amplitude * open_ocean;

            // Keep surface normal nearly flat so open water stays silky and glare-free.
            float d_swell_dx = (
                cos(phase_x * 4.0 + world.z * 0.65 - t * 0.72) * (4.0 * k_x) * 0.50 +
                cos(phase_x * 6.0 - world.z * 0.82 - t * 0.54) * (6.0 * k_x) * 0.32 -
                sin(phase_x * 3.0 + world.z * 0.48 + t * 0.42) * (3.0 * k_x) * 0.18
            ) * open_swell_amplitude * open_ocean;
            float d_swell_dz = (
                cos(phase_x * 4.0 + world.z * 0.65 - t * 0.72) * 0.65 * 0.50 -
                cos(phase_x * 6.0 - world.z * 0.82 - t * 0.54) * 0.82 * 0.32 -
                sin(phase_x * 3.0 + world.z * 0.48 + t * 0.42) * 0.48 * 0.18
            ) * open_swell_amplitude * open_ocean;
            NORMAL = normalize(vec3(-d_swell_dx * 0.08, 1.0, -d_swell_dz * 0.08));
            v_swell_crest = clamp(swell_sum * 0.5 + 0.5, 0.0, 1.0);

            VERTEX.y += coastal_y + swell_y;
        }

        void fragment()
        {
            float t = mod(TIME, 3600.0);
            float period = max(wrap_period_x, 1.0);
            float tiles_x_a = max(1.0, round(period * water_uv_scale));
            float tiles_x_b = max(1.0, round(period * water_uv_scale * 1.5));
            vec2 uv_a = vec2(v_world_pos.x * (tiles_x_a / period), v_world_pos.z * water_uv_scale) + vec2(t * 0.022, t * 0.014);
            vec2 uv_b = vec2(v_world_pos.x * (tiles_x_b / period), v_world_pos.z * water_uv_scale * 1.5) + vec2(-t * 0.017, t * 0.021);

            vec3 wn_a = texture(water_normal_map, uv_a).xyz * 2.0 - 1.0;
            vec3 wn_b = texture(water_normal_map, uv_b).xyz * 2.0 - 1.0;
            vec3 wn = normalize(vec3((wn_a.xy + wn_b.xy) * 0.65, wn_a.z * wn_b.z));

            vec3 n_base = normalize(NORMAL);
            vec3 t_proj = v_view_x - n_base * dot(n_base, v_view_x);
            vec3 t_dir = length(t_proj) > 1e-4 ? normalize(t_proj) : normalize(cross(vec3(0.0, 1.0, 0.0), n_base));
            vec3 b_dir = normalize(cross(t_dir, n_base));
            if (dot(b_dir, v_view_z) < 0.0) {
                b_dir = -b_dir;
            }
            NORMAL = normalize(n_base + (t_dir * wn.x + b_dir * wn.y) * ripple_strength);

            vec3 drift_a = vec3(t * 0.14, t * 0.11, -t * 0.09);
            vec3 drift_b = vec3(-t * 0.11, t * 0.16, t * 0.12);
            vec3 p0 = to_cylindrical(v_world_pos, 2.85);

            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            float shallow = clamp(v_color.a, 0.0, 1.0);
            float macro_depth = fbm2(to_cylindrical(v_world_pos, 0.42));

            // Luminous Caribbean-turquoise coastal shallows -> vibrant Mediterranean azure -> deep sapphire ocean.
            float mid_band = smoothstep(0.0, 0.62, shallow);
            float lagoon_band = smoothstep(0.32, 0.92, shallow);
            vec3 ocean_base = mix(deep_tint, mid_azure_tint, mid_band);
            ocean_base = mix(ocean_base, base_lin, 0.16);
            ocean_base *= (0.93 + 0.14 * macro_depth);
            vec3 water_col = mix(ocean_base, shallow_tint, lagoon_band * 0.86);

            // Living liquid caustics in shallows + crisp normal-modulated wavelet shading across open ocean.
            float caustic_a = noise3d(p0 * 1.45 + drift_a * 1.35);
            float caustic_b = noise3d(p0 * 2.10 - drift_b * 1.15);
            float caustics = smoothstep(0.56, 0.86, caustic_a * 0.55 + caustic_b * 0.45);
            water_col += shallow_tint * caustics * lagoon_band * 0.16;

            float ripple_tone = clamp(0.5 + (wn.x * 0.36 + wn.y * 0.28), 0.0, 1.0);
            water_col *= mix(0.93, 1.07, ripple_tone);
            water_col *= mix(1.0, mix(0.95, 1.06, v_swell_crest), v_open_ocean);

            // Delicate painted white shoreline surf ribbons following the continuous organic contour.
            float foam_noise = noise3d(to_cylindrical(v_world_pos, 2.8) - vec3(t * 0.12, 0.0, t * 0.09));
            float surf_pos = shallow + (foam_noise - 0.5) * 0.065;
            float outer_ribbon = (1.0 - smoothstep(0.008, 0.042, abs(surf_pos - 0.79))) * smoothstep(0.32, 0.68, foam_noise) * 0.72;
            float inner_ribbon = (1.0 - smoothstep(0.006, 0.036, abs(surf_pos - 0.91))) * smoothstep(0.24, 0.62, foam_noise) * 0.84;
            float shore_lip = smoothstep(0.945, 0.985, surf_pos) * 0.88;
            float foam = clamp(max(max(outer_ribbon, inner_ribbon), shore_lip), 0.0, 0.88);

            if (fluid_mode > 0.5 && fluid_mode < 1.5)
            {
                // Molten magma ocean: incandescent lava rivers, cooled obsidian crust rims, animated heat convection.
                float convect = fbm2(p0 * 0.85 + vec3(t * 0.06, 0.0, -t * 0.04));
                float vein_n = 1.0 - abs(noise3d(p0 * 1.95 - drift_b * 0.32) * 2.0 - 1.0);
                float hot_vein = smoothstep(0.55, 0.92, vein_n * 0.72 + convect * 0.35);
                float shore_crust = smoothstep(0.76, 0.98, shallow + (convect - 0.5) * 0.12);
                vec3 magma_col = mix(deep_tint, mid_azure_tint, smoothstep(0.22, 0.74, convect));
                magma_col = mix(magma_col, shallow_tint, hot_vein);
                magma_col = mix(magma_col, foam_tint, shore_crust * 0.72);
                float pulse = 0.84 + 0.16 * sin(t * 1.9 + convect * 6.0);
                ALBEDO = clamp(magma_col, vec3(0.02), vec3(0.95));
                ROUGHNESS = mix(0.32, 0.88, shore_crust);
                METALLIC = 0.0;
                SPECULAR = 0.22;
                EMISSION = mix(mid_azure_tint * 0.48, shallow_tint * 1.35, hot_vein) * (1.0 - shore_crust * 0.55) * shallow_glow_energy * pulse;
            }
            else if (fluid_mode >= 1.5 && fluid_mode < 2.5)
            {
                // Frozen cryo-ice sea with translucent glacier shelves & sapphire fracture seams.
                float plate_n = fbm2(p0 * 1.25);
                float crack_n = 1.0 - abs(noise3d(p0 * 2.6) * 2.0 - 1.0);
                float rift = smoothstep(0.66, 0.94, crack_n);
                vec3 ice_col = mix(deep_tint, mid_azure_tint, smoothstep(0.15, 0.75, shallow * 0.6 + plate_n * 0.4));
                ice_col = mix(ice_col, shallow_tint, rift * 0.75 + smoothstep(0.65, 0.95, shallow) * 0.45);
                ALBEDO = clamp(mix(ice_col, foam_tint, smoothstep(0.88, 0.98, shallow) * 0.65), vec3(0.04), vec3(0.92));
                ROUGHNESS = mix(0.22, 0.48, rift);
                METALLIC = 0.0;
                SPECULAR = 0.68;
                EMISSION = shallow_tint * rift * shallow_glow_energy * 0.55;
            }
            else
            {
                ALBEDO = clamp(mix(water_col, foam_tint, foam), vec3(0.02), vec3(0.88));
                ROUGHNESS = mix(0.24, 0.78, foam);
                METALLIC = 0.0;
                SPECULAR = mix(0.36, 0.06, foam);
                float bio_boost = fluid_mode >= 2.5 ? caustics * 0.65 : 0.0;
                EMISSION = shallow_tint * (lagoon_band * 0.42 + bio_boost) * shallow_glow_energy;
            }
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

    public static ShaderMaterial CreatePlanetWaterMaterial(
        VisualSkin3DProfile skin,
        float wrapPeriodX,
        PlanetVisualTheme? visualTheme = null)
    {
        ArgumentNullException.ThrowIfNull(skin);

        Color deepOcean = skin.GetTerrainStyle(Civitas.Core.Simulation.TerrainKind.Ocean).Top;
        bool hasTheme = visualTheme is not null;
        float fluidMode = hasTheme ? (float)visualTheme!.FluidMode : 0.0f;
        var shader = new Shader { Code = PlanetWaterShaderSource };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        mat.SetShaderParameter("wave_amplitude", hasTheme && visualTheme!.FluidMode == SurfaceFluidMode.MoltenLava ? 0.002f : (skin.UseOrganicPlanetTerrain ? 0.004f : 0.002f));
        mat.SetShaderParameter("open_swell_amplitude", hasTheme && visualTheme!.FluidMode is SurfaceFluidMode.MoltenLava or SurfaceFluidMode.FrozenIce ? 0.003f : (skin.UseOrganicPlanetTerrain ? 0.011f : 0.005f));
        mat.SetShaderParameter("ripple_strength", hasTheme && visualTheme!.FluidMode == SurfaceFluidMode.FrozenIce ? 0.14f : (skin.UseOrganicPlanetTerrain ? 0.28f : 0.18f));
        mat.SetShaderParameter("water_uv_scale", 0.16f);
        mat.SetShaderParameter("water_normal_map", PbrTerrainTextureFactory.GetWaterNormalTexture());
        mat.SetShaderParameter("fluid_mode", fluidMode);
        mat.SetShaderParameter("shallow_tint", hasTheme ? visualTheme!.ShallowFluidColor : skin.CoastGlowInnerColor with { A = 1.0f });
        mat.SetShaderParameter("mid_azure_tint", hasTheme ? visualTheme!.MidFluidColor : Color.FromHtml("#1D78B8"));
        mat.SetShaderParameter("deep_tint", hasTheme ? visualTheme!.DeepFluidColor : Color.FromHtml("#124885").Lerp(deepOcean with { A = 1.0f }, 0.30f));
        mat.SetShaderParameter("foam_tint", hasTheme ? visualTheme!.FoamColor : skin.CoastFoamColor with { A = 1.0f });
        mat.SetShaderParameter("shallow_glow_energy", hasTheme ? MathF.Max(visualTheme!.FluidGlowEnergy, skin.CoastGlowEmissionEnergy) : skin.CoastGlowEmissionEnergy);
        return mat;
    }

    private const string PlanetRiverShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, specular_schlick_ggx, blend_mix;

        uniform vec3 shallow_tint : source_color = vec3(0.20, 0.82, 0.86);
        uniform vec3 mid_azure_tint : source_color = vec3(0.086, 0.298, 0.471);
        uniform vec3 foam_tint : source_color = vec3(0.95, 0.97, 0.98);
        uniform float river_glow_energy = 0.0;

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
            float flow_pulse = 0.78 + 0.22 * sin(t * 2.1 + v_uv.y * 8.0);
            EMISSION = shallow_tint * (0.45 + 0.55 * center_band) * river_glow_energy * flow_pulse;
            ALPHA = clamp(bank * v_color.a * 0.94, 0.0, 0.94);
        }
        """;

    public static ShaderMaterial CreatePlanetRiverMaterial(VisualSkin3DProfile skin, PlanetVisualTheme? visualTheme = null)
    {
        ArgumentNullException.ThrowIfNull(skin);

        var shader = new Shader { Code = PlanetRiverShaderSource };
        var mat = new ShaderMaterial { Shader = shader, RenderPriority = 1 };
        mat.SetShaderParameter("shallow_tint", visualTheme?.ShallowFluidColor ?? (skin.CoastGlowInnerColor with { A = 1.0f }));
        mat.SetShaderParameter("mid_azure_tint", visualTheme?.MidFluidColor ?? Color.FromHtml("#164C78"));
        mat.SetShaderParameter("foam_tint", visualTheme?.FoamColor ?? (skin.CoastFoamColor with { A = 1.0f }));
        mat.SetShaderParameter("river_glow_energy", visualTheme?.ApplicationProfile?.Atmosphere.RiverGlowEnergy ?? 0.0f);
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
