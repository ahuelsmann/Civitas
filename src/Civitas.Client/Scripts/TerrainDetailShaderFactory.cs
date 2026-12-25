using Civitas.Application.Settings;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

/// <summary>
/// World-space procedural PBR detail shader for planetary terrain meshes.
/// Blends 12 per-biome <see cref="Texture2DArray"/> PBR surface sets smoothly across continuous
/// terrain vertices using <c>CUSTOM0</c>/<c>CUSTOM1</c>/<c>CUSTOM2</c> biome weights, slope-driven
/// rock fracture exposure, tangent-space micro-normals, micro-AO, and emissive fissures, with live-switchable
/// <see cref="UserSettings.TerrainSurfaceStylized"/> vs. <see cref="UserSettings.TerrainSurfacePbrTextured"/> presets.
/// </summary>
internal static class TerrainDetailShaderFactory
{
    public const float DefaultPlanetWrapPeriodX = 277.128129f;

    private const string PlanetTerrainShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float wrap_period_x = 277.128129;
        uniform float detail_strength = 0.14;
        uniform float slope_rock_strength = 0.30;
        uniform float micro_normal_strength = 0.024;
        uniform float tex_normal_strength = 0.52;
        uniform float tex_albedo_strength = 0.22;
        uniform float tex_rough_strength = 0.44;
        uniform float tex_ao_strength = 0.34;
        uniform float texture_tile_scale = 0.44;
        uniform float base_roughness = 0.85;
        uniform float lava_glow_strength = 0.0;
        uniform float crystal_glow_strength = 0.0;
        uniform float bio_glow_strength = 0.0;
        uniform vec3 rock_tint : source_color = vec3(0.46, 0.43, 0.40);
        uniform sampler2DArray biome_albedo_arr : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2DArray biome_normal_arr : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2DArray biome_props_arr : filter_linear_mipmap_anisotropic, repeat_enable;

        varying vec3 v_world_pos;
        varying vec3 v_world_normal;
        varying vec4 v_color;
        varying vec4 v_biome_w0;
        varying vec4 v_biome_w1;
        varying vec4 v_biome_w2;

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
            v_biome_w0 = CUSTOM0;
            v_biome_w1 = CUSTOM1;
            v_biome_w2 = CUSTOM2;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));

            float period = max(wrap_period_x, 1.0);
            float tiles_x = max(1.0, round(period * texture_tile_scale));
            float tiles_x_macro = max(1.0, round(period * (texture_tile_scale * 0.32)));
            float scale_x = tiles_x / period;
            float scale_x_macro = tiles_x_macro / period;
            float scale_z = texture_tile_scale;
            float scale_z_macro = texture_tile_scale * 0.32;

            vec2 uv_y = vec2(v_world_pos.x * scale_x, v_world_pos.z * scale_z);
            vec2 macro_uv_y = vec2(v_world_pos.x * scale_x_macro, v_world_pos.z * scale_z_macro);
            vec2 uv_y_dx = dFdx(uv_y);
            vec2 uv_y_dy = dFdy(uv_y);
            vec2 macro_y_dx = dFdx(macro_uv_y);
            vec2 macro_y_dy = dFdy(macro_uv_y);

            vec2 uv_x = vec2(v_world_pos.z * scale_z, v_world_pos.y * scale_z);
            vec2 macro_uv_x = vec2(v_world_pos.z * scale_z_macro, v_world_pos.y * scale_z_macro);
            vec2 uv_x_dx = dFdx(uv_x);
            vec2 uv_x_dy = dFdy(uv_x);
            vec2 macro_x_dx = dFdx(macro_uv_x);
            vec2 macro_x_dy = dFdy(macro_uv_x);

            vec2 uv_z = vec2(v_world_pos.x * scale_x, v_world_pos.y * scale_z);
            vec2 macro_uv_z = vec2(v_world_pos.x * scale_x_macro, v_world_pos.y * scale_z_macro);
            vec2 uv_z_dx = dFdx(uv_z);
            vec2 uv_z_dy = dFdy(uv_z);
            vec2 macro_z_dx = dFdx(macro_uv_z);
            vec2 macro_z_dy = dFdy(macro_uv_z);

            vec3 world_n_base = normalize(v_world_normal);
            vec3 tri_w = pow(abs(world_n_base), vec3(4.0));
            tri_w /= max(dot(tri_w, vec3(1.0)), 1e-4);
            bool use_side_planes = tri_w.y < 0.96;

            float macro_n = fbm3(to_cylindrical(v_world_pos, 0.46));
            float mid_n = fbm3(to_cylindrical(v_world_pos, 1.75) + vec3(3.1, 8.4, 2.7));
            float fine_n = noise3d(to_cylindrical(v_world_pos, 5.40));

            float up_dot = clamp(v_world_normal.y, 0.0, 1.0);
            float slope_mask = 1.0 - smoothstep(0.46, 0.84, up_dot);
            float rock_breakup = smoothstep(0.32, 0.72, mid_n);

            float w[12];
            w[0] = max(v_biome_w0.x, 0.0);
            w[1] = max(v_biome_w0.y, 0.0);
            w[2] = max(v_biome_w0.z, 0.0);
            w[3] = max(v_biome_w0.w, 0.0);
            w[4] = max(v_biome_w1.x, 0.0);
            w[5] = max(v_biome_w1.y, 0.0);
            w[6] = max(v_biome_w1.z, 0.0);
            w[7] = max(v_biome_w1.w, 0.0);
            w[8] = max(v_biome_w2.x, 0.0);
            w[9] = max(v_biome_w2.y, 0.0);
            w[10] = max(v_biome_w2.z, 0.0);
            w[11] = max(v_biome_w2.w, 0.0);

            float w_init_sum = 0.0;
            for (int i = 0; i < 12; i++)
            {
                w_init_sum += w[i];
            }
            if (w_init_sum <= 1e-4)
            {
                w[0] = 1.0;
                w_init_sum = 1.0;
            }

            float desert_dom = clamp(w[2] / w_init_sum, 0.0, 1.0);
            float rock_blend = slope_mask * slope_rock_strength * mix(0.65, 1.0, rock_breakup) * (1.0 - desert_dom * 0.68);
            float slope_rock_w = clamp(rock_blend * 1.45, 0.0, 0.85);
            for (int i = 0; i < 12; i++)
            {
                w[i] = (w[i] / w_init_sum) * (1.0 - slope_rock_w);
            }
            w[5] += slope_rock_w;

            vec3 tex_albedo = vec3(0.0);
            vec3 tex_world_n_off = vec3(0.0);
            vec3 tex_props = vec3(0.0);
            float lava_em_mask = 0.0;
            float crystal_em_mask = 0.0;
            float bio_em_mask = 0.0;
            float used_w = 0.0;

            for (int i = 0; i < 12; i++)
            {
                float wi = w[i];
                if (wi <= 0.005)
                {
                    continue;
                }

                used_w += wi;
                float fi = float(i);
                vec3 a_y = mix(
                    textureGrad(biome_albedo_arr, vec3(uv_y, fi), uv_y_dx, uv_y_dy).rgb,
                    textureGrad(biome_albedo_arr, vec3(macro_uv_y + vec2(0.23, 0.47), fi), macro_y_dx, macro_y_dy).rgb,
                    0.34);
                vec3 n_y = mix(
                    textureGrad(biome_normal_arr, vec3(uv_y, fi), uv_y_dx, uv_y_dy).xyz * 2.0 - 1.0,
                    textureGrad(biome_normal_arr, vec3(macro_uv_y + vec2(0.37, 0.61), fi), macro_y_dx, macro_y_dy).xyz * 2.0 - 1.0,
                    0.24);
                vec3 p_y = textureGrad(biome_props_arr, vec3(uv_y, fi), uv_y_dx, uv_y_dy).rgb;

                vec3 a_tri = a_y;
                vec3 p_tri = p_y;
                vec3 n_tri_off = vec3(n_y.x, 0.0, n_y.y) * tri_w.y;

                if (use_side_planes)
                {
                    vec3 a_x = mix(
                        textureGrad(biome_albedo_arr, vec3(uv_x, fi), uv_x_dx, uv_x_dy).rgb,
                        textureGrad(biome_albedo_arr, vec3(macro_uv_x + vec2(0.23, 0.47), fi), macro_x_dx, macro_x_dy).rgb,
                        0.34);
                    vec3 a_z = mix(
                        textureGrad(biome_albedo_arr, vec3(uv_z, fi), uv_z_dx, uv_z_dy).rgb,
                        textureGrad(biome_albedo_arr, vec3(macro_uv_z + vec2(0.23, 0.47), fi), macro_z_dx, macro_z_dy).rgb,
                        0.34);
                    a_tri = a_y * tri_w.y + a_x * tri_w.x + a_z * tri_w.z;

                    vec3 n_x = mix(
                        textureGrad(biome_normal_arr, vec3(uv_x, fi), uv_x_dx, uv_x_dy).xyz * 2.0 - 1.0,
                        textureGrad(biome_normal_arr, vec3(macro_uv_x + vec2(0.37, 0.61), fi), macro_x_dx, macro_x_dy).xyz * 2.0 - 1.0,
                        0.24);
                    vec3 n_z = mix(
                        textureGrad(biome_normal_arr, vec3(uv_z, fi), uv_z_dx, uv_z_dy).xyz * 2.0 - 1.0,
                        textureGrad(biome_normal_arr, vec3(macro_uv_z + vec2(0.37, 0.61), fi), macro_z_dx, macro_z_dy).xyz * 2.0 - 1.0,
                        0.24);
                    n_tri_off += vec3(0.0, n_x.y, n_x.x) * tri_w.x;
                    n_tri_off += vec3(n_z.x, n_z.y, 0.0) * tri_w.z;

                    vec3 p_x = textureGrad(biome_props_arr, vec3(uv_x, fi), uv_x_dx, uv_x_dy).rgb;
                    vec3 p_z = textureGrad(biome_props_arr, vec3(uv_z, fi), uv_z_dx, uv_z_dy).rgb;
                    p_tri = p_y * tri_w.y + p_x * tri_w.x + p_z * tri_w.z;
                }

                tex_albedo += a_tri * wi;
                tex_world_n_off += n_tri_off * wi;
                tex_props += p_tri * wi;
                if (i == 9) {
                    lava_em_mask += p_tri.g * wi;
                } else if (i == 10) {
                    crystal_em_mask += p_tri.g * wi;
                } else if (i == 11) {
                    bio_em_mask += p_tri.g * wi;
                }
            }

            float norm_used = used_w > 1e-4 ? 1.0 / used_w : 1.0;
            tex_albedo *= norm_used;
            tex_world_n_off *= norm_used;
            tex_props *= norm_used;

            float tex_rough = tex_props.r;
            float tex_sparkle = tex_props.g;
            float tex_ao = tex_props.b;

            float grain = (macro_n - 0.5) * 0.62 + (mid_n - 0.5) * 0.26 + (fine_n - 0.5) * 0.12;
            vec3 warm_shift = vec3(
                1.0 + grain * detail_strength * 1.25,
                1.0 + grain * detail_strength,
                1.0 + grain * detail_strength * 0.80);
            vec3 tex_lin = pow(max(tex_albedo, vec3(0.0)), vec3(2.2));
            vec3 detail_factor = clamp(tex_lin * 3.85, vec3(0.24), vec3(1.94));
            vec3 albedo = base_lin * warm_shift * mix(vec3(1.0), detail_factor, tex_albedo_strength);
            float strata = 0.82 + 0.26 * sin(v_world_pos.y * 22.0 + macro_n * 5.2 + mid_n * 2.4);
            vec3 rock_shaded = rock_tint * strata * (0.78 + 0.42 * tex_lin.r) * (0.86 + 0.28 * macro_n);
            albedo = mix(albedo, rock_shaded, rock_blend);
            float slope_cavity = mix(1.0, 0.74 + 0.34 * tex_ao, slope_mask * 0.85);
            albedo *= slope_cavity;

            float eps = 0.06;
            float n_0 = noise3d(to_cylindrical(v_world_pos, 3.4));
            float n_x1 = noise3d(to_cylindrical(v_world_pos + vec3(eps, 0.0, 0.0), 3.4));
            float n_z1 = noise3d(to_cylindrical(v_world_pos + vec3(0.0, 0.0, eps), 3.4));
            float d_dx = (n_x1 - n_0) / eps;
            float d_dz = (n_z1 - n_0) / eps;

            float macro_eps = 0.28;
            float m_0 = noise3d(to_cylindrical(v_world_pos, 0.72));
            float m_x1 = noise3d(to_cylindrical(v_world_pos + vec3(macro_eps, 0.0, 0.0), 0.72));
            float m_z1 = noise3d(to_cylindrical(v_world_pos + vec3(0.0, 0.0, macro_eps), 0.72));
            float m_dx = (m_x1 - m_0) / macro_eps;
            float m_dz = (m_z1 - m_0) / macro_eps;

            vec3 world_n_perturbed = normalize(
                world_n_base +
                (tex_world_n_off * tex_normal_strength) -
                vec3(d_dx, 0.0, d_dz) * micro_normal_strength -
                vec3(m_dx, 0.0, m_dz) * (micro_normal_strength * 2.4));
            NORMAL = normalize((VIEW_MATRIX * vec4(world_n_perturbed, 0.0)).xyz);

            // Preserve crisp sunlit greens, golden sand, clean alpine snow, and rich exotic contrast within AgX headroom.
            ALBEDO = clamp(albedo, vec3(0.015), vec3(0.88));
            ROUGHNESS = clamp(mix(base_roughness, tex_rough, tex_rough_strength) + (mid_n - 0.5) * 0.04, 0.14, 0.96);
            METALLIC = 0.0;
            SPECULAR = clamp(0.18 + (tex_sparkle * 0.64), 0.18, 0.85);
            AO = clamp(mix(1.0, tex_ao, tex_ao_strength), 0.30, 1.0);
            AO_LIGHT_AFFECT = 0.34;

            float pulse = 0.82 + 0.18 * sin(mod(TIME, 3600.0) * 1.85 + macro_n * 6.0);
            vec3 lava_em = vec3(1.0, 0.32, 0.04) * (lava_em_mask * norm_used) * lava_glow_strength * pulse;
            vec3 crystal_em = mix(vec3(0.62, 0.24, 0.96), vec3(0.95, 0.62, 0.16), macro_n) * (crystal_em_mask * norm_used) * crystal_glow_strength;
            vec3 bio_em = vec3(0.12, 0.92, 0.74) * (bio_em_mask * norm_used) * bio_glow_strength * pulse;
            EMISSION = lava_em + crystal_em + bio_em;
        }
        """;

    public static ShaderMaterial CreatePlanetTerrainMaterial(
        PlanetBodyKind bodyKind,
        float wrapPeriodX,
        PlanetVisualTheme? visualTheme = null,
        string terrainSurfaceStyle = UserSettings.TerrainSurfaceStylized)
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
            PlanetBodyKind.Moon => 0.28f,
            PlanetBodyKind.DesertWorld => 0.34f,
            PlanetBodyKind.Volcanic => 0.38f,
            _ => 0.30f,
        });

        float baseRoughness = visualTheme?.BaseRoughness ?? 0.85f;
        PlanetVisualArchetype archetype = visualTheme?.Archetype ?? PlanetVisualArchetype.Earth;

        float lavaGlow = archetype is PlanetVisualArchetype.LavaWorld or PlanetVisualArchetype.VolcanicMoon ? 1.45f : 0.0f;
        float crystalGlow = archetype == PlanetVisualArchetype.CrystalWorld ? 0.42f : 0.0f;
        float bioGlow = archetype == PlanetVisualArchetype.BioAlienWorld ? 0.55f : 0.0f;

        var shader = new Shader { Code = PlanetTerrainShaderSource };
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("slope_rock_strength", slopeRockStrength);
        material.SetShaderParameter("base_roughness", baseRoughness);
        material.SetShaderParameter("lava_glow_strength", lavaGlow);
        material.SetShaderParameter("crystal_glow_strength", crystalGlow);
        material.SetShaderParameter("bio_glow_strength", bioGlow);
        material.SetShaderParameter("rock_tint", rockTint);
        ApplyTerrainSurfaceStyle(material, terrainSurfaceStyle, bodyKind, visualTheme);
        PbrTerrainTextureFactory.BiomePbrTextureSet biomeTextures = PbrTerrainTextureFactory.GetBiomeTextureSet();
        material.SetShaderParameter("biome_albedo_arr", biomeTextures.Albedo);
        material.SetShaderParameter("biome_normal_arr", biomeTextures.Normal);
        material.SetShaderParameter("biome_props_arr", biomeTextures.Props);
        return material;
    }

    public static void ApplyTerrainSurfaceStyle(
        ShaderMaterial material,
        string terrainSurfaceStyle,
        PlanetBodyKind bodyKind,
        PlanetVisualTheme? visualTheme = null)
    {
        bool isPbrTextured = string.Equals(
            UserSettings.NormalizeTerrainSurfaceStyle(terrainSurfaceStyle),
            UserSettings.TerrainSurfacePbrTextured,
            StringComparison.Ordinal);

        PlanetVisualArchetype archetype = visualTheme?.Archetype ?? PlanetVisualArchetype.Earth;
        float fullNormal = archetype switch
        {
            PlanetVisualArchetype.CrystalWorld => 1.18f,
            PlanetVisualArchetype.LavaWorld or PlanetVisualArchetype.VolcanicMoon => 1.15f,
            PlanetVisualArchetype.BioAlienWorld => 1.05f,
            PlanetVisualArchetype.CryoWorld or PlanetVisualArchetype.IceMoon => 1.00f,
            _ => bodyKind switch
            {
                PlanetBodyKind.Moon => 1.12f,
                PlanetBodyKind.DesertWorld => 1.06f,
                _ => 0.96f,
            },
        };

        if (isPbrTextured)
        {
            material.SetShaderParameter("detail_strength", 0.24f);
            material.SetShaderParameter("micro_normal_strength", 0.028f);
            material.SetShaderParameter("tex_normal_strength", fullNormal * 1.12f);
            material.SetShaderParameter("tex_albedo_strength", 0.84f);
            material.SetShaderParameter("tex_rough_strength", 0.88f);
            material.SetShaderParameter("tex_ao_strength", 0.78f);
            material.SetShaderParameter("texture_tile_scale", 0.62f);
        }
        else
        {
            bool isEarthLike = archetype is PlanetVisualArchetype.Earth or PlanetVisualArchetype.OceanWorld;
            bool isCalmMars = archetype is PlanetVisualArchetype.Mars or PlanetVisualArchetype.AridFrontier;
            material.SetShaderParameter("detail_strength", isEarthLike ? 0.16f : (isCalmMars ? 0.15f : 0.24f));
            material.SetShaderParameter("micro_normal_strength", isEarthLike ? 0.022f : (isCalmMars ? 0.018f : 0.028f));
            material.SetShaderParameter("tex_normal_strength", isEarthLike ? 0.62f : (isCalmMars ? 0.58f : fullNormal * 0.94f));
            material.SetShaderParameter("tex_albedo_strength", isEarthLike ? 0.34f : (isCalmMars ? 0.30f : 0.66f));
            material.SetShaderParameter("tex_rough_strength", isEarthLike ? 0.52f : (isCalmMars ? 0.52f : 0.78f));
            material.SetShaderParameter("tex_ao_strength", isEarthLike ? 0.46f : (isCalmMars ? 0.42f : 0.70f));
            material.SetShaderParameter("texture_tile_scale", isEarthLike ? 0.48f : (isCalmMars ? 0.46f : 0.56f));
        }
    }
}
