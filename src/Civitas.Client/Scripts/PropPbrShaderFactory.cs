using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds CC0 PBR spatial shaders for 3D landscape props, trees, mesas, mountain crags, ruins,
/// resource nodes, and zoom-LOD companion scatter. Supports per-vertex <c>UV2.x</c> material-layer
/// selection (across 9 CC0 PBR textures), object-space triplanar fallback, sandstone strata banding,
/// and live <see cref="UserSettings.TerrainSurfaceStylized"/> vs. <see cref="UserSettings.TerrainSurfacePbrTextured"/>
/// switching.
/// </summary>
internal static class PropPbrShaderFactory
{
    private const string PropPbrShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float tex_albedo_strength = 0.86;
        uniform float tex_normal_strength = 1.02;
        uniform float tex_rough_strength = 0.84;
        uniform float tex_ao_strength = 0.76;
        uniform float zoom_scale = 1.0;
        uniform float default_layer = 0.0;
        uniform float default_uv_scale = 1.8;
        uniform float crystal_mode = 0.0;
        uniform sampler2DArray prop_albedo_arr : filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2DArray prop_normal_arr : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2DArray prop_props_arr : filter_linear_mipmap_anisotropic, repeat_enable;

        varying vec4 v_color;
        varying vec2 v_uv;
        varying vec2 v_uv2;
        varying vec3 v_local_pos;
        varying vec3 v_local_normal;
        varying vec3 v_world_normal;
        varying vec3 v_model_x;
        varying vec3 v_model_y;
        varying vec3 v_model_z;

        void vertex()
        {
            if (zoom_scale < 0.999)
            {
                VERTEX *= zoom_scale;
            }

            v_color = COLOR;
            v_uv = UV;
            v_uv2 = UV2;
            v_local_pos = VERTEX;
            v_local_normal = NORMAL;
            v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
            v_model_x = normalize((MODEL_MATRIX * vec4(1.0, 0.0, 0.0, 0.0)).xyz);
            v_model_y = normalize((MODEL_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
            v_model_z = normalize((MODEL_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz);
        }

        void fragment()
        {
            bool has_explicit_uv = v_uv2.y > 0.01;
            float layer = has_explicit_uv ? clamp(round(v_uv2.x), 0.0, 8.0) : clamp(round(default_layer), 0.0, 8.0);

            vec3 tex_albedo;
            vec3 tex_normal;
            vec3 tex_props;

            if (has_explicit_uv)
            {
                tex_albedo = texture(prop_albedo_arr, vec3(v_uv, layer)).rgb;
                tex_normal = texture(prop_normal_arr, vec3(v_uv, layer)).rgb;
                tex_props = texture(prop_props_arr, vec3(v_uv, layer)).rgb;
                NORMAL_MAP = tex_normal;
                NORMAL_MAP_DEPTH = tex_normal_strength;
            }
            else
            {
                vec3 n_abs = abs(normalize(v_local_normal));
                vec3 tri_w = pow(n_abs, vec3(4.0));
                tri_w /= max(dot(tri_w, vec3(1.0)), 1e-4);

                vec2 uv_y = v_local_pos.xz * default_uv_scale;
                vec2 uv_x = v_local_pos.zy * default_uv_scale;
                vec2 uv_z = v_local_pos.xy * default_uv_scale;

                tex_albedo =
                    texture(prop_albedo_arr, vec3(uv_y, layer)).rgb * tri_w.y +
                    texture(prop_albedo_arr, vec3(uv_x, layer)).rgb * tri_w.x +
                    texture(prop_albedo_arr, vec3(uv_z, layer)).rgb * tri_w.z;
                tex_props =
                    texture(prop_props_arr, vec3(uv_y, layer)).rgb * tri_w.y +
                    texture(prop_props_arr, vec3(uv_x, layer)).rgb * tri_w.x +
                    texture(prop_props_arr, vec3(uv_z, layer)).rgb * tri_w.z;

                vec3 n_y = texture(prop_normal_arr, vec3(uv_y, layer)).xyz * 2.0 - 1.0;
                vec3 n_x = texture(prop_normal_arr, vec3(uv_x, layer)).xyz * 2.0 - 1.0;
                vec3 n_z = texture(prop_normal_arr, vec3(uv_z, layer)).xyz * 2.0 - 1.0;
                vec3 obj_n_off =
                    vec3(n_y.x, 0.0, n_y.y) * tri_w.y +
                    vec3(0.0, n_x.y, n_x.x) * tri_w.x +
                    vec3(n_z.x, n_z.y, 0.0) * tri_w.z;
                vec3 world_n_off =
                    v_model_x * obj_n_off.x +
                    v_model_y * obj_n_off.y +
                    v_model_z * obj_n_off.z;
                vec3 world_n = normalize(normalize(v_world_normal) + world_n_off * (tex_normal_strength * 0.55));
                NORMAL = normalize((VIEW_MATRIX * vec4(world_n, 0.0)).xyz);
            }

            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            if (abs(layer - 2.0) < 0.25)
            {
                // Keep tree bark warm brown/grey even when canopy instance tint shifts toward autumn gold or deep pine.
                float bark_lum = dot(base_lin, vec3(0.299, 0.587, 0.114));
                vec3 natural_bark = vec3(bark_lum * 1.18, bark_lum * 0.88, bark_lum * 0.62);
                base_lin = mix(base_lin, natural_bark, 0.82);
            }
            vec3 tex_lin = pow(max(tex_albedo, vec3(0.0)), vec3(2.2));
            vec3 tex_detail = clamp(tex_lin * 2.06, vec3(0.28), vec3(1.88));

            // Natural geological strata, bark fibers, and crystalline mineral veins.
            if (abs(layer - 1.0) < 0.25)
            {
                float strata = 0.86 + 0.18 * sin(v_local_pos.y * 32.0 + tex_props.b * 5.2);
                tex_detail *= vec3(strata * 1.03, strata * 0.99, strata * 0.94);
            }
            else if (layer < 0.25)
            {
                float crevice = 0.88 + 0.14 * sin(v_local_pos.y * 24.0 + v_local_pos.x * 11.0 + tex_props.b * 4.0);
                tex_detail *= vec3(crevice);
            }
            else if (abs(layer - 2.0) < 0.25)
            {
                float bark_grain = 0.90 + 0.12 * sin((v_local_pos.x + v_local_pos.z) * 38.0 + tex_props.r * 5.0);
                tex_detail *= vec3(bark_grain, bark_grain * 0.98, bark_grain * 0.95);
            }

            vec3 albedo_lin = clamp(base_lin * mix(vec3(1.0), tex_detail, tex_albedo_strength), vec3(0.015), vec3(0.90));
            if (crystal_mode > 0.5 && abs(layer - 6.0) < 0.25)
            {
                float fresnel = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 2.4);
                albedo_lin = clamp(albedo_lin + base_lin * (fresnel * 0.32), vec3(0.02), vec3(0.94));
            }
            ALBEDO = OUTPUT_IS_SRGB ? pow(albedo_lin, vec3(1.0 / 2.2)) : albedo_lin;
            bool is_crystal_facet = crystal_mode > 0.5 && abs(layer - 6.0) < 0.25;
            ROUGHNESS = is_crystal_facet
                ? clamp(mix(0.24, tex_props.r * 0.42, tex_rough_strength), 0.12, 0.44)
                : clamp(mix(0.84, tex_props.r, tex_rough_strength), 0.18, 0.96);
            METALLIC = 0.0;
            SPECULAR = is_crystal_facet
                ? clamp(mix(0.62, tex_props.g + 0.35, tex_rough_strength), 0.42, 0.85)
                : clamp(mix(0.14, tex_props.g, tex_rough_strength), 0.08, 0.52);
            AO = clamp(mix(1.0, tex_props.b, tex_ao_strength), 0.26, 1.0);
            AO_LIGHT_AFFECT = 0.42;
        }
        """;

    private static Shader? _sharedShader;

    public static void DisposeAll()
    {
        _sharedShader?.Dispose();
        _sharedShader = null;
    }

    public static ShaderMaterial CreatePropPbrMaterial(
        string terrainSurfaceStyle = UserSettings.TerrainSurfaceStylized,
        PropPbrLayer defaultLayer = PropPbrLayer.GraniteRock,
        float defaultUvScale = 1.8f)
    {
        _sharedShader ??= new Shader { Code = PropPbrShaderSource };
        var material = new ShaderMaterial { Shader = _sharedShader };

        PropPbrTextureFactory.PropPbrTextureSet textures = PropPbrTextureFactory.GetPropTextureSet();
        material.SetShaderParameter("prop_albedo_arr", textures.Albedo);
        material.SetShaderParameter("prop_normal_arr", textures.Normal);
        material.SetShaderParameter("prop_props_arr", textures.Props);
        material.SetShaderParameter("default_layer", (float)(int)defaultLayer);
        material.SetShaderParameter("default_uv_scale", defaultUvScale);
        material.SetShaderParameter("zoom_scale", 1.0f);
        material.SetShaderParameter("crystal_mode", 0.0f);
        ApplyPropSurfaceStyle(material, terrainSurfaceStyle);
        return material;
    }

    public static ShaderMaterial CreateCrystalIcePbrMaterial(
        string terrainSurfaceStyle = UserSettings.TerrainSurfaceStylized)
    {
        ShaderMaterial material = CreatePropPbrMaterial(
            terrainSurfaceStyle,
            PropPbrLayer.AntiqueLimestone,
            defaultUvScale: 2.2f);
        material.SetShaderParameter("crystal_mode", 1.0f);
        return material;
    }

    public static void ApplyPropSurfaceStyle(ShaderMaterial material, string terrainSurfaceStyle)
    {
        ArgumentNullException.ThrowIfNull(material);
        bool isPbrTextured = string.Equals(
            UserSettings.NormalizeTerrainSurfaceStyle(terrainSurfaceStyle),
            UserSettings.TerrainSurfacePbrTextured,
            StringComparison.Ordinal);

        if (isPbrTextured)
        {
            material.SetShaderParameter("tex_albedo_strength", 0.90f);
            material.SetShaderParameter("tex_normal_strength", 1.12f);
            material.SetShaderParameter("tex_rough_strength", 0.88f);
            material.SetShaderParameter("tex_ao_strength", 0.84f);
        }
        else
        {
            // Keep props genuinely PBR-textured (never untextured flat plastic) even in Stylized mode.
            material.SetShaderParameter("tex_albedo_strength", 0.76f);
            material.SetShaderParameter("tex_normal_strength", 0.96f);
            material.SetShaderParameter("tex_rough_strength", 0.78f);
            material.SetShaderParameter("tex_ao_strength", 0.72f);
        }
    }
}
