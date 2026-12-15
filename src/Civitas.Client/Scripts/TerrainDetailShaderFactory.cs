using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

/// <summary>
/// World-space procedural PBR detail shader for planetary terrain meshes.
/// Blends 9 per-biome <see cref="Texture2DArray"/> PBR surface sets smoothly across continuous
/// terrain vertices using <c>CUSTOM0</c>/<c>CUSTOM1</c>/<c>CUSTOM2</c> biome weights, slope-driven
/// rock fracture exposure, tangent-space micro-normals, micro-AO, and quartz/ice crystal glints.
/// </summary>
internal static class TerrainDetailShaderFactory
{
    public const float DefaultPlanetWrapPeriodX = 277.128129f;

    private const string PlanetTerrainShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float wrap_period_x = 277.128129;
        uniform float detail_strength = 0.08;
        uniform float slope_rock_strength = 0.24;
        uniform float micro_normal_strength = 0.015;
        uniform float tex_normal_strength = 0.38;
        uniform float tex_albedo_strength = 0.28;
        uniform float texture_tile_scale = 0.28;
        uniform float base_roughness = 0.85;
        uniform vec3 rock_tint : source_color = vec3(0.46, 0.43, 0.40);
        uniform sampler2DArray biome_albedo_arr : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2DArray biome_normal_arr : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2DArray biome_props_arr : filter_linear_mipmap_anisotropic, repeat_enable;

        varying vec3 v_world_pos;
        varying vec3 v_world_normal;
        varying vec4 v_color;
        varying vec3 v_view_x;
        varying vec3 v_view_z;
        varying vec4 v_biome_w0;
        varying vec4 v_biome_w1;
        varying float v_biome_w8;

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

        float fbm3(vec3 p)
        {
            float sum = 0.0;
            float amp = 0.52;
            for (int i = 0; i < 3; i++)
            {
                sum += amp * noise3d(p);
                p = p * 2.09 + vec3(7.3, 11.7, 5.1);
                amp *= 0.48;
            }
            return sum;
        }

        vec3 to_cylindrical(vec3 wp, float scale)
        {
            float period = max(wrap_period_x, 1.0);
            float angle_x = wp.x * (6.2831853 / period);
            float cyl_r = (period * scale) / 6.2831853;
            return vec3(
                cos(angle_x) * cyl_r,
                wp.z * scale + wp.y * 0.25 * scale,
                sin(angle_x) * cyl_r);
        }

        void vertex()
        {
            v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
            v_color = COLOR;
            v_view_x = normalize((VIEW_MATRIX * vec4(1.0, 0.0, 0.0, 0.0)).xyz);
            v_view_z = normalize((VIEW_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz);
            v_biome_w0 = CUSTOM0;
            v_biome_w1 = CUSTOM1;
            v_biome_w8 = CUSTOM2.x;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));

            float period = max(wrap_period_x, 1.0);
            float tiles_x = max(1.0, round(period * texture_tile_scale));
            float tiles_x_macro = max(1.0, round(period * (texture_tile_scale * 0.5)));
            vec2 detail_uv = vec2(v_world_pos.x * (tiles_x / period), v_world_pos.z * texture_tile_scale);
            vec2 macro_uv = vec2(v_world_pos.x * (tiles_x_macro / period), v_world_pos.z * (texture_tile_scale * 0.5));
            vec2 uv_dx = dFdx(detail_uv);
            vec2 uv_dy = dFdy(detail_uv);
            vec2 macro_dx = dFdx(macro_uv);
            vec2 macro_dy = dFdy(macro_uv);

            float macro_n = fbm3(to_cylindrical(v_world_pos, 0.46));
            float mid_n = fbm3(to_cylindrical(v_world_pos, 1.75) + vec3(3.1, 8.4, 2.7));
            float fine_n = noise3d(to_cylindrical(v_world_pos, 5.40));

            float up_dot = clamp(v_world_normal.y, 0.0, 1.0);
            float slope_mask = 1.0 - smoothstep(0.46, 0.84, up_dot);
            float rock_breakup = smoothstep(0.32, 0.72, mid_n);
            float rock_blend = slope_mask * slope_rock_strength * mix(0.65, 1.0, rock_breakup);

            float w[9];
            w[0] = max(v_biome_w0.x, 0.0);
            w[1] = max(v_biome_w0.y, 0.0);
            w[2] = max(v_biome_w0.z, 0.0);
            w[3] = max(v_biome_w0.w, 0.0);
            w[4] = max(v_biome_w1.x, 0.0);
            w[5] = max(v_biome_w1.y, 0.0);
            w[6] = max(v_biome_w1.z, 0.0);
            w[7] = max(v_biome_w1.w, 0.0);
            w[8] = max(v_biome_w8, 0.0);

            float w_init_sum = w[0] + w[1] + w[2] + w[3] + w[4] + w[5] + w[6] + w[7] + w[8];
            if (w_init_sum <= 1e-4)
            {
                w[0] = 1.0;
                w_init_sum = 1.0;
            }

            float slope_rock_w = clamp(rock_blend * 1.45, 0.0, 0.85);
            for (int i = 0; i < 9; i++)
            {
                w[i] = (w[i] / w_init_sum) * (1.0 - slope_rock_w);
            }
            w[5] += slope_rock_w;

            vec3 tex_albedo = vec3(0.0);
            vec2 tex_n_xy = vec2(0.0);
            vec3 tex_props = vec3(0.0);
            float used_w = 0.0;

            for (int i = 0; i < 9; i++)
            {
                float wi = w[i];
                if (wi <= 0.005)
                {
                    continue;
                }

                used_w += wi;
                float fi = float(i);
                vec3 a_det = textureGrad(biome_albedo_arr, vec3(detail_uv, fi), uv_dx, uv_dy).rgb;
                vec3 a_mac = textureGrad(biome_albedo_arr, vec3(macro_uv + vec2(0.19, 0.43), fi), macro_dx, macro_dy).rgb;
                tex_albedo += mix(a_det, a_mac, 0.36) * wi;

                vec3 n_det = textureGrad(biome_normal_arr, vec3(detail_uv, fi), uv_dx, uv_dy).xyz * 2.0 - 1.0;
                vec3 n_mac = textureGrad(biome_normal_arr, vec3(macro_uv + vec2(0.37, 0.61), fi), macro_dx, macro_dy).xyz * 2.0 - 1.0;
                tex_n_xy += (n_det.xy * 0.72 + n_mac.xy * 0.28) * wi;

                vec3 p_det = textureGrad(biome_props_arr, vec3(detail_uv, fi), uv_dx, uv_dy).rgb;
                tex_props += p_det * wi;
            }

            float norm_used = used_w > 1e-4 ? 1.0 / used_w : 1.0;
            tex_albedo *= norm_used;
            tex_n_xy *= norm_used;
            tex_props *= norm_used;

            float tex_rough = tex_props.r;
            float tex_sparkle = tex_props.g;
            float tex_ao = tex_props.b;

            float grain = (macro_n - 0.5) * 0.55 + (mid_n - 0.5) * 0.30 + (fine_n - 0.5) * 0.15;
            vec3 warm_shift = vec3(
                1.0 + grain * detail_strength * 1.15,
                1.0 + grain * detail_strength,
                1.0 + grain * detail_strength * 0.85);
            vec3 albedo = base_lin * warm_shift * mix(vec3(1.0), tex_albedo * 2.0, tex_albedo_strength);
            albedo = mix(albedo, rock_tint * (0.90 + 0.22 * macro_n), rock_blend);

            vec2 scaled_n_xy = tex_n_xy * tex_normal_strength;
            vec3 n_base = normalize(NORMAL);
            vec3 t_proj = v_view_x - n_base * dot(n_base, v_view_x);
            vec3 t_dir = length(t_proj) > 1e-4 ? normalize(t_proj) : normalize(cross(vec3(0.0, 1.0, 0.0), n_base));
            vec3 b_dir = normalize(cross(t_dir, n_base));
            if (dot(b_dir, v_view_z) < 0.0) {
                b_dir = -b_dir;
            }

            float eps = 0.06;
            float n_0 = noise3d(to_cylindrical(v_world_pos, 3.4));
            float n_x1 = noise3d(to_cylindrical(v_world_pos + vec3(eps, 0.0, 0.0), 3.4));
            float n_z1 = noise3d(to_cylindrical(v_world_pos + vec3(0.0, 0.0, eps), 3.4));
            float d_dx = (n_x1 - n_0) / eps;
            float d_dz = (n_z1 - n_0) / eps;
            NORMAL = normalize(n_base + (t_dir * scaled_n_xy.x + b_dir * scaled_n_xy.y) - (v_view_x * d_dx + v_view_z * d_dz) * micro_normal_strength);

            // Preserve crisp sunlit greens, golden sand, and clean alpine snow within AgX headroom.
            ALBEDO = clamp(albedo, vec3(0.015), vec3(0.86));
            ROUGHNESS = clamp(mix(base_roughness, tex_rough, 0.72) + (mid_n - 0.5) * 0.04, 0.16, 0.96);
            METALLIC = 0.0;
            SPECULAR = clamp(0.18 + (tex_sparkle * 0.58), 0.18, 0.78);
            AO = clamp(mix(1.0, tex_ao, 0.58), 0.35, 1.0);
            AO_LIGHT_AFFECT = 0.28;
        }
        """;

    public static ShaderMaterial CreatePlanetTerrainMaterial(
        PlanetBodyKind bodyKind,
        float wrapPeriodX,
        PlanetVisualTheme? visualTheme = null)
    {
        Color rockTint = visualTheme?.RockTint ?? (bodyKind switch
        {
            PlanetBodyKind.DesertWorld => Color.FromHtml("#733F2E"),
            PlanetBodyKind.Volcanic => Color.FromHtml("#5C3524"),
            PlanetBodyKind.Moon => Color.FromHtml("#646C78"),
            _ => Color.FromHtml("#7A7269"),
        });

        float slopeRockStrength = visualTheme?.SlopeRockStrength ?? (bodyKind switch
        {
            PlanetBodyKind.Moon => 0.24f,
            PlanetBodyKind.DesertWorld => 0.30f,
            PlanetBodyKind.Volcanic => 0.32f,
            _ => 0.24f,
        });

        float baseRoughness = visualTheme?.BaseRoughness ?? 0.85f;

        float texNormalStrength = bodyKind switch
        {
            PlanetBodyKind.Moon => 0.46f,
            PlanetBodyKind.DesertWorld => 0.42f,
            _ => 0.38f,
        };

        var shader = new Shader { Code = PlanetTerrainShaderSource };
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("detail_strength", 0.08f);
        material.SetShaderParameter("slope_rock_strength", slopeRockStrength);
        material.SetShaderParameter("micro_normal_strength", 0.015f);
        material.SetShaderParameter("tex_normal_strength", texNormalStrength);
        material.SetShaderParameter("tex_albedo_strength", 0.28f);
        material.SetShaderParameter("texture_tile_scale", 0.28f);
        material.SetShaderParameter("base_roughness", baseRoughness);
        material.SetShaderParameter("rock_tint", rockTint);
        PbrTerrainTextureFactory.BiomePbrTextureSet biomeTextures = PbrTerrainTextureFactory.GetBiomeTextureSet();
        material.SetShaderParameter("biome_albedo_arr", biomeTextures.Albedo);
        material.SetShaderParameter("biome_normal_arr", biomeTextures.Normal);
        material.SetShaderParameter("biome_props_arr", biomeTextures.Props);
        return material;
    }
}
