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
        uniform float min_roughness = 0.18;
        uniform float max_specular = 0.52;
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
            vec3 tex_lin = pow(max(tex_albedo, vec3(0.0)), vec3(2.2));
            vec3 tex_detail = clamp(tex_lin * 2.06, vec3(0.28), vec3(1.88));

            // Natural horizontal sedimentary banding on layered red/ochre sandstone outcrops & mesas.
            if (abs(layer - 1.0) < 0.25)
            {
                float strata = 0.90 + 0.14 * sin(v_local_pos.y * 30.0 + tex_props.b * 4.5);
                tex_detail *= vec3(strata * 1.02, strata * 0.99, strata * 0.95);
            }

            vec3 albedo_lin = clamp(base_lin * mix(vec3(1.0), tex_detail, tex_albedo_strength), vec3(0.015), vec3(0.90));

            // Harmonize lush foliage canopies toward deep Nordic moss/pine green so forests blend with muted terrain.
            if (abs(layer - 3.0) < 0.25)
            {
                float lum = dot(albedo_lin, vec3(0.2126, 0.7152, 0.0722));
                vec3 desaturated = mix(vec3(lum), albedo_lin, 0.62);
                albedo_lin = clamp(desaturated * vec3(0.58, 0.54, 0.58), vec3(0.012), vec3(0.45));
            }

            ALBEDO = OUTPUT_IS_SRGB ? pow(albedo_lin, vec3(1.0 / 2.2)) : albedo_lin;
            ROUGHNESS = clamp(mix(0.84, tex_props.r, tex_rough_strength), min_roughness, 0.96);
            METALLIC = 0.0;
            SPECULAR = clamp(mix(0.14, tex_props.g, tex_rough_strength), 0.04, max_specular);
            AO = clamp(mix(1.0, tex_props.b, tex_ao_strength), 0.30, 1.0);
            AO_LIGHT_AFFECT = 0.36;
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
        float defaultUvScale = 1.8f,
        float minRoughness = 0.18f,
        float maxSpecular = 0.52f)
    {
        _sharedShader ??= new Shader { Code = PropPbrShaderSource };
        var material = new ShaderMaterial { Shader = _sharedShader };

        PropPbrTextureFactory.PropPbrTextureSet textures = PropPbrTextureFactory.GetPropTextureSet();
        material.SetShaderParameter("prop_albedo_arr", textures.Albedo);
        material.SetShaderParameter("prop_normal_arr", textures.Normal);
        material.SetShaderParameter("prop_props_arr", textures.Props);
        material.SetShaderParameter("default_layer", (float)(int)defaultLayer);
        material.SetShaderParameter("default_uv_scale", defaultUvScale);
        material.SetShaderParameter("min_roughness", minRoughness);
        material.SetShaderParameter("max_specular", maxSpecular);
        material.SetShaderParameter("zoom_scale", 1.0f);
        ApplyPropSurfaceStyle(material, terrainSurfaceStyle);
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
            material.SetShaderParameter("tex_albedo_strength", 0.86f);
            material.SetShaderParameter("tex_normal_strength", 1.05f);
            material.SetShaderParameter("tex_rough_strength", 0.85f);
            material.SetShaderParameter("tex_ao_strength", 0.78f);
        }
        else
        {
            material.SetShaderParameter("tex_albedo_strength", 0.28f);
            material.SetShaderParameter("tex_normal_strength", 0.45f);
            material.SetShaderParameter("tex_rough_strength", 0.40f);
            material.SetShaderParameter("tex_ao_strength", 0.36f);
        }
    }
}
