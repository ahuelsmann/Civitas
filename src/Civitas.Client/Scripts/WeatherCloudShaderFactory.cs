using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds a soft, layered translucent world-space FBM volumetric cloud puff GDShader
/// for planetary Rain and Storm weather cells, replacing harsh flat-shaded grey spheres.
/// </summary>
internal static class WeatherCloudShaderFactory
{
    private const string WeatherCloudShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_back, blend_mix, depth_draw_never;

        uniform float wrap_period_x = 69.282032;
        uniform float noise_scale = 1.35;
        uniform float drift_speed = 0.085;
        uniform float base_opacity = 0.80;
        uniform float night_dim = 0.0;
        instance uniform float lightning_boost = 0.0;
        uniform vec3 sunlit_color : source_color = vec3(0.74, 0.76, 0.77);
        uniform vec3 mid_color : source_color = vec3(0.58, 0.64, 0.72);
        uniform vec3 shadow_color : source_color = vec3(0.38, 0.44, 0.52);

        varying vec3 v_world_pos;
        varying vec3 v_world_normal;
        varying vec4 v_vert_color;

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
                p = p * 2.08 + vec3(6.1, 11.3, 4.7);
                amp *= 0.48;
            }
            return sum;
        }

        void vertex()
        {
            v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
            v_vert_color = COLOR;
        }

        void fragment()
        {
            float period = max(wrap_period_x, 1.0);
            float angle_x = v_world_pos.x * (6.2831853 / period);
            float cyl_r = (period * noise_scale) / 6.2831853;
            vec3 sample_p = vec3(
                cos(angle_x) * cyl_r,
                v_world_pos.z * noise_scale + v_world_pos.y * 0.65 * noise_scale,
                sin(angle_x) * cyl_r);

            float t = mod(TIME, 3600.0);
            vec3 drift = vec3(t * drift_speed, -t * drift_speed * 0.45, t * drift_speed * 0.30);
            float billow = fbm3(sample_p + drift);
            float wisp = noise3d(sample_p * 2.15 - drift * 1.15);
            float density = clamp((billow * 0.68 + wisp * 0.32 - 0.22) / 0.54, 0.0, 1.0);

            // Smooth ellipsoid normals dissolve sphere seams into soft fluffy volumetric puffs.
            float ndotv = abs(dot(normalize(NORMAL), normalize(VIEW)));
            float rim_soft = smoothstep(0.08, 0.76, ndotv);
            float alpha = clamp(rim_soft * mix(0.24, 1.0, density) * v_vert_color.a * base_opacity, 0.0, 0.84);
            if (alpha <= 0.008)
            {
                discard;
            }

            // Soft painterly cloud shading from sunlit crown to cool shadowed underside.
            vec3 w_norm = normalize(v_world_normal);
            float sun_wrap = clamp(w_norm.y * 0.55 + dot(w_norm, normalize(vec3(0.45, 0.72, 0.38))) * 0.45 + 0.50, 0.0, 1.0);
            float shade_t = clamp(sun_wrap * 0.65 + v_vert_color.r * 0.15 + billow * 0.20, 0.0, 1.0);
            vec3 cloud_col = mix(shadow_color, mid_color, smoothstep(0.14, 0.56, shade_t));
            cloud_col = mix(cloud_col, sunlit_color, smoothstep(0.52, 0.92, shade_t));

            // Respect Day/Night cycle dimming plus per-instance internal storm lightning glow.
            vec3 night_tint = mix(vec3(1.0), vec3(0.34, 0.42, 0.58), clamp(night_dim, 0.0, 1.0));
            cloud_col *= night_tint;
            cloud_col += vec3(0.56, 0.72, 0.96) * lightning_boost * (0.45 + 0.55 * (1.0 - sun_wrap));

            ALBEDO = cloud_col;
            ALPHA = alpha;
        }
        """;

    public static ShaderMaterial CreateRainCloudMaterial(float wrapPeriodX)
    {
        var shader = new Shader { Code = WeatherCloudShaderSource };
        var material = new ShaderMaterial
        {
            Shader = shader,
            RenderPriority = 3,
        };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("noise_scale", 1.35f);
        material.SetShaderParameter("drift_speed", 0.08f);
        material.SetShaderParameter("base_opacity", 0.78f);
        material.SetShaderParameter("sunlit_color", Color.FromHtml("#B9BEC5"));
        material.SetShaderParameter("mid_color", Color.FromHtml("#98A4B4"));
        material.SetShaderParameter("shadow_color", Color.FromHtml("#6D7B8E"));
        return material;
    }

    public static ShaderMaterial CreateStormCloudMaterial(float wrapPeriodX)
    {
        var shader = new Shader { Code = WeatherCloudShaderSource };
        var material = new ShaderMaterial
        {
            Shader = shader,
            RenderPriority = 3,
        };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("noise_scale", 1.55f);
        material.SetShaderParameter("drift_speed", 0.12f);
        material.SetShaderParameter("base_opacity", 0.84f);
        material.SetShaderParameter("sunlit_color", Color.FromHtml("#8390A2"));
        material.SetShaderParameter("mid_color", Color.FromHtml("#596678"));
        material.SetShaderParameter("shadow_color", Color.FromHtml("#394352"));
        return material;
    }

    public static ShaderMaterial CreateBlizzardCloudMaterial(float wrapPeriodX)
    {
        var shader = new Shader { Code = WeatherCloudShaderSource };
        var material = new ShaderMaterial
        {
            Shader = shader,
            RenderPriority = 4,
        };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("noise_scale", 1.75f);
        material.SetShaderParameter("drift_speed", 0.24f);
        material.SetShaderParameter("base_opacity", 0.72f);
        material.SetShaderParameter("sunlit_color", Color.FromHtml("#D2E2EE"));
        material.SetShaderParameter("mid_color", Color.FromHtml("#A8C2D6"));
        material.SetShaderParameter("shadow_color", Color.FromHtml("#7D99B2"));
        return material;
    }
}
