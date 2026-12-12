using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

/// <summary>
/// World-space procedural PBR detail shader for planetary terrain meshes.
/// Eliminates flat 6-triangle hex facets by combining continuous smooth terrain normals with
/// multi-octave periodic FBM grain, slope-based rock/earth tinting, micro-normal detail,
/// and matte non-plastic roughness variation.
/// </summary>
internal static class TerrainDetailShaderFactory
{
    public const float DefaultPlanetWrapPeriodX = 277.128129f;

    private const string PlanetTerrainShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float wrap_period_x = 277.128129;
        uniform float detail_strength = 0.09;
        uniform float slope_rock_strength = 0.24;
        uniform float micro_normal_strength = 0.015;
        uniform float tex_normal_strength = 0.34;
        uniform float tex_albedo_strength = 0.24;
        uniform float texture_tile_scale = 0.28;
        uniform float base_roughness = 0.85;
        uniform vec3 rock_tint : source_color = vec3(0.46, 0.43, 0.40);
        uniform sampler2D detail_albedo_tex : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D detail_normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D detail_roughness_tex : filter_linear_mipmap_anisotropic, repeat_enable;

        varying vec3 v_world_pos;
        varying vec3 v_world_normal;
        varying vec4 v_color;
        varying vec3 v_view_x;
        varying vec3 v_view_z;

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
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));

            // Multi-scale world-space organic variation + tileable PBR detail albedo across hex boundaries.
            float period = max(wrap_period_x, 1.0);
            float tiles_x = max(1.0, round(period * texture_tile_scale));
            float tiles_x_macro = max(1.0, round(period * (texture_tile_scale * 0.5)));
            vec2 detail_uv = vec2(v_world_pos.x * (tiles_x / period), v_world_pos.z * texture_tile_scale);
            vec2 macro_uv = vec2(v_world_pos.x * (tiles_x_macro / period), v_world_pos.z * (texture_tile_scale * 0.5));
            vec3 tex_albedo = mix(
                texture(detail_albedo_tex, detail_uv).rgb,
                texture(detail_albedo_tex, macro_uv + vec2(0.19, 0.43)).rgb,
                0.38);

            float macro_n = fbm3(to_cylindrical(v_world_pos, 0.46));
            float mid_n = fbm3(to_cylindrical(v_world_pos, 1.75) + vec3(3.1, 8.4, 2.7));
            float fine_n = noise3d(to_cylindrical(v_world_pos, 5.40));

            float grain = (macro_n - 0.5) * 0.55 + (mid_n - 0.5) * 0.30 + (fine_n - 0.5) * 0.15;
            vec3 warm_shift = vec3(
                1.0 + grain * detail_strength * 1.15,
                1.0 + grain * detail_strength,
                1.0 + grain * detail_strength * 0.85);
            vec3 albedo = base_lin * warm_shift * mix(vec3(1.0), tex_albedo * 2.0, tex_albedo_strength);

            // Subtle slope-driven rock/earth exposure on steep bevels and ridges.
            float up_dot = clamp(v_world_normal.y, 0.0, 1.0);
            float slope_mask = 1.0 - smoothstep(0.46, 0.84, up_dot);
            float rock_breakup = smoothstep(0.32, 0.72, mid_n);
            float rock_blend = slope_mask * slope_rock_strength * mix(0.65, 1.0, rock_breakup);
            albedo = mix(albedo, rock_tint * (0.90 + 0.22 * macro_n), rock_blend);

            // Tangent-space PBR detail normal perturbation with strict orthonormal TBN basis.
            vec3 ts_n1 = texture(detail_normal_tex, detail_uv).xyz * 2.0 - 1.0;
            vec3 ts_n2 = texture(detail_normal_tex, macro_uv + vec2(0.37, 0.61)).xyz * 2.0 - 1.0;
            vec2 tex_n_xy = (ts_n1.xy * 0.68 + ts_n2.xy * 0.32) * tex_normal_strength;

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
            NORMAL = normalize(n_base + (t_dir * tex_n_xy.x + b_dir * tex_n_xy.y) - (v_view_x * d_dx + v_view_z * d_dz) * micro_normal_strength);

            float tex_rough = texture(detail_roughness_tex, detail_uv).r;

            // Preserve crisp sunlit greens, golden sand, and clean alpine snow within AgX headroom.
            ALBEDO = clamp(albedo, vec3(0.015), vec3(0.86));
            ROUGHNESS = clamp(mix(base_roughness, tex_rough, 0.62) + (mid_n - 0.5) * 0.05, 0.74, 0.94);
            METALLIC = 0.0;
            SPECULAR = 0.09;
        }
        """;

    public static ShaderMaterial CreatePlanetTerrainMaterial(PlanetBodyKind bodyKind, float wrapPeriodX)
    {
        Color rockTint = bodyKind switch
        {
            PlanetBodyKind.DesertWorld => Color.FromHtml("#733F2E"),
            PlanetBodyKind.Volcanic => Color.FromHtml("#5C3524"),
            PlanetBodyKind.Moon => Color.FromHtml("#646C78"),
            _ => Color.FromHtml("#7A7269"),
        };

        float slopeRockStrength = bodyKind switch
        {
            PlanetBodyKind.Moon => 0.24f,
            PlanetBodyKind.DesertWorld => 0.30f,
            PlanetBodyKind.Volcanic => 0.32f,
            _ => 0.24f,
        };

        float texNormalStrength = bodyKind switch
        {
            PlanetBodyKind.Moon => 0.42f,
            PlanetBodyKind.DesertWorld => 0.38f,
            _ => 0.32f,
        };

        var shader = new Shader { Code = PlanetTerrainShaderSource };
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("detail_strength", 0.09f);
        material.SetShaderParameter("slope_rock_strength", slopeRockStrength);
        material.SetShaderParameter("micro_normal_strength", 0.015f);
        material.SetShaderParameter("tex_normal_strength", texNormalStrength);
        material.SetShaderParameter("tex_albedo_strength", 0.24f);
        material.SetShaderParameter("texture_tile_scale", 0.28f);
        material.SetShaderParameter("base_roughness", 0.85f);
        material.SetShaderParameter("rock_tint", rockTint);
        material.SetShaderParameter("detail_albedo_tex", PbrTerrainTextureFactory.GetTerrainDetailAlbedoTexture());
        material.SetShaderParameter("detail_normal_tex", PbrTerrainTextureFactory.GetTerrainDetailNormalTexture());
        material.SetShaderParameter("detail_roughness_tex", PbrTerrainTextureFactory.GetTerrainDetailRoughnessTexture());
        return material;
    }
}
