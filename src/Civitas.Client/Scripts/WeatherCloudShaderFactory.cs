using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds layered world-space FBM volumetric weather cloud shaders (with live Day/Night sun tinting and
/// dark slate-charcoal storm thunderheads), delicate optical rainbow arc shaders, and GPU-instanced
/// falling snowflake curtain shaders.
/// </summary>
internal static class WeatherCloudShaderFactory
{
    private const string WeatherCloudShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_back, blend_mix, depth_draw_never;

        uniform float wrap_period_x = 277.128129;
        uniform float noise_scale = 1.35;
        uniform float drift_speed = 0.085;
        uniform float shader_time = 0.0;
        uniform float base_opacity = 0.80;
        uniform float night_dim = 0.0;
        uniform float storm_contrast = 0.0;
        instance uniform float lightning_boost = 0.0;
        uniform vec3 sunlit_color : source_color = vec3(0.74, 0.76, 0.77);
        uniform vec3 mid_color : source_color = vec3(0.58, 0.64, 0.72);
        uniform vec3 shadow_color : source_color = vec3(0.38, 0.44, 0.52);
        uniform vec3 sun_tint = vec3(1.0, 1.0, 1.0);
        uniform vec3 rim_tint = vec3(1.0, 0.99, 0.96);
        uniform vec3 sun_dir = vec3(0.45, 0.72, 0.38);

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
            float wind_dx = mod(shader_time * drift_speed * 2.2, period);
            float angle_x = (v_world_pos.x - wind_dx) * (6.2831853 / period);
            float cyl_r = (period * noise_scale) / 6.2831853;
            vec3 sample_p = vec3(
                cos(angle_x) * cyl_r,
                v_world_pos.z * noise_scale + v_world_pos.y * 0.68 * noise_scale + sin(shader_time * drift_speed * 0.35) * 0.55,
                sin(angle_x) * cyl_r);

            float billow = fbm3(sample_p);
            float wisp = noise3d(sample_p * 2.15 + vec3(3.1, 7.4, 2.2));
            float density = clamp((billow * 0.68 + wisp * 0.32 - 0.22) / 0.54, 0.0, 1.0);

            // Smooth ellipsoid normals dissolve sphere seams into soft fluffy volumetric puffs.
            float ndotv = abs(dot(normalize(NORMAL), normalize(VIEW)));
            float rim_soft = smoothstep(0.08, 0.76, ndotv);
            float alpha = clamp(rim_soft * mix(0.28, 1.0, density) * v_vert_color.a * base_opacity, 0.0, 0.92);
            if (alpha <= 0.008)
            {
                discard;
            }

            // Volumetric cloud shading from sunlit/anvil crown to dark storm belly.
            vec3 w_norm = normalize(v_world_normal);
            vec3 sdir = normalize(sun_dir);
            float sun_wrap = clamp(w_norm.y * 0.52 + dot(w_norm, sdir) * 0.48 + 0.48, 0.0, 1.0);
            float crown_bias = v_vert_color.r;
            float shade_t = clamp(
                mix(sun_wrap * 0.64 + crown_bias * 0.16 + billow * 0.20,
                    sun_wrap * 0.42 + crown_bias * 0.42 + billow * 0.16,
                    storm_contrast),
                0.0,
                1.0);

            vec3 lit_col = sunlit_color * sun_tint;
            vec3 mid_col = mid_color * mix(vec3(1.0), sun_tint, 0.75);
            vec3 shd_col = shadow_color * mix(vec3(1.0), sun_tint, 0.45);

            vec3 cloud_col = mix(shd_col, mid_col, smoothstep(0.14, 0.54, shade_t));
            cloud_col = mix(cloud_col, lit_col, smoothstep(0.56, 0.94, shade_t));

            // Warm sunrise/sunset rim highlight on upper sunlit edges.
            float rim_mask = smoothstep(0.68, 0.96, shade_t) * (1.0 - smoothstep(0.15, 0.75, ndotv) * 0.45);
            cloud_col = mix(cloud_col, rim_tint * mix(0.85, 1.0, 1.0 - storm_contrast * 0.35), rim_mask * 0.38);

            // Respect Day/Night cycle dimming plus vivid internal thunderhead lightning glow.
            vec3 night_tint = mix(vec3(1.0), vec3(0.32, 0.41, 0.58), clamp(night_dim, 0.0, 1.0));
            cloud_col *= night_tint;

            if (lightning_boost > 0.005)
            {
                float cell_core = smoothstep(0.36, 0.78, billow) * (0.35 + 0.65 * (1.0 - crown_bias));
                vec3 bolt_glow = mix(vec3(0.46, 0.68, 0.98), vec3(0.88, 0.95, 1.00), cell_core);
                cloud_col += bolt_glow * lightning_boost * (0.42 + 0.85 * cell_core);
            }

            ALBEDO = cloud_col;
            ALPHA = alpha;
        }
        """;

    private const string RainbowShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform float sun_visibility = 1.0;
        uniform float shader_time = 0.0;
        uniform vec3 warm_tint = vec3(1.0, 1.0, 1.0);

        varying vec2 v_uv;

        vec3 spectral_color(float t)
        {
            // Non-clipping smooth 7-stop optical dispersion ramp from inner violet (0.0) to outer red (1.0).
            float x = clamp(t, 0.0, 1.0);
            vec3 c0 = vec3(0.44, 0.20, 0.86);
            vec3 c1 = vec3(0.20, 0.46, 0.96);
            vec3 c2 = vec3(0.18, 0.82, 0.90);
            vec3 c3 = vec3(0.28, 0.88, 0.38);
            vec3 c4 = vec3(0.96, 0.88, 0.22);
            vec3 c5 = vec3(0.98, 0.50, 0.16);
            vec3 c6 = vec3(0.92, 0.22, 0.24);
            vec3 col = mix(c0, c1, smoothstep(0.08, 0.22, x));
            col = mix(col, c2, smoothstep(0.22, 0.36, x));
            col = mix(col, c3, smoothstep(0.36, 0.52, x));
            col = mix(col, c4, smoothstep(0.52, 0.68, x));
            col = mix(col, c5, smoothstep(0.68, 0.82, x));
            col = mix(col, c6, smoothstep(0.82, 0.94, x));
            return col;
        }

        void vertex()
        {
            v_uv = UV;
        }

        void fragment()
        {
            if (sun_visibility <= 0.01)
            {
                discard;
            }

            float radial_fade = smoothstep(0.02, 0.26, v_uv.x) * (1.0 - smoothstep(0.74, 0.98, v_uv.x));
            float arch_fade = smoothstep(0.0, 0.26, v_uv.y) * (1.0 - smoothstep(0.74, 1.0, v_uv.y));
            float shimmer = 0.92 + 0.08 * sin(shader_time * 0.9 + v_uv.y * 6.2831853);
            float alpha = radial_fade * arch_fade * sun_visibility * 0.42 * shimmer;
            if (alpha <= 0.004)
            {
                discard;
            }

            ALBEDO = spectral_color(v_uv.x) * warm_tint;
            ALPHA = alpha;
        }
        """;

    private const string SnowfallCurtainShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform vec3 snow_tint = vec3(0.95, 0.98, 1.00);
        uniform float night_dim = 0.0;
        uniform float shader_time = 0.0;

        varying vec2 v_uv;
        varying vec4 v_custom;

        float hash21(vec2 p)
        {
            vec3 p3 = fract(vec3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return fract((p3.x + p3.y) * p3.z);
        }

        float snowflake_layer(vec2 uv, float cols, float rows, float speed, float slant, float phase, float density_threshold, float flake_radius)
        {
            vec2 p = uv * vec2(cols, rows);
            p.y += shader_time * speed;
            p.x -= shader_time * slant;

            vec2 id = floor(p);
            vec2 local = fract(p) - 0.5;
            float rnd = hash21(id + vec2(phase * 13.7, phase * 7.3));
            if (rnd < density_threshold)
            {
                return 0.0;
            }

            float flutter = sin(shader_time * 2.1 + rnd * 6.2831853 + id.y * 0.7) * 0.18;
            vec2 jitter = vec2(hash21(id + 19.1) - 0.5 + flutter, hash21(id + 41.9) - 0.5) * 0.56;
            float dist = length(local - jitter);
            float brightness = 0.65 + 0.35 * fract(rnd * 23.17);
            return (1.0 - smoothstep(flake_radius * 0.22, flake_radius, dist)) * brightness;
        }

        void vertex()
        {
            v_uv = UV;
            v_custom = INSTANCE_CUSTOM;
        }

        void fragment()
        {
            float edge_x = smoothstep(0.0, 0.16, v_uv.x) * (1.0 - smoothstep(0.84, 1.0, v_uv.x));
            float edge_y = smoothstep(0.0, 0.20, v_uv.y) * (1.0 - smoothstep(0.76, 1.0, v_uv.y));
            float envelope = edge_x * edge_y;
            if (envelope <= 0.005)
            {
                discard;
            }

            float phase = v_custom.x;
            float intensity = clamp(v_custom.y, 0.15, 1.0);
            float speed_mult = max(v_custom.z, 0.4);
            float slant = v_custom.w;

            // Lower threshold -> denser snowflakes for Blizzards; higher threshold -> gentle polar snowfall.
            float thresh_fg = mix(0.84, 0.56, intensity);
            float thresh_bg = mix(0.80, 0.48, intensity);

            float fg = snowflake_layer(v_uv, 6.0, 7.0, 1.05 * speed_mult, slant * 0.85, phase, thresh_fg, 0.20);
            float mg = snowflake_layer(v_uv + vec2(0.37, 0.19), 9.0, 10.0, 0.78 * speed_mult, slant * 0.62, phase + 3.1, thresh_bg, 0.17);
            float bg = snowflake_layer(v_uv + vec2(0.71, 0.53), 13.0, 14.0, 0.56 * speed_mult, slant * 0.45, phase + 7.9, thresh_bg + 0.04, 0.15);

            float flake = clamp(fg * 0.92 + mg * 0.72 + bg * 0.52, 0.0, 1.0);
            float alpha = clamp(flake * envelope * mix(0.58, 0.92, intensity), 0.0, 0.92);
            if (alpha <= 0.01)
            {
                discard;
            }

            vec3 night_col = mix(snow_tint, vec3(0.62, 0.74, 0.94), clamp(night_dim, 0.0, 1.0));
            ALBEDO = night_col;
            ALPHA = alpha;
        }
        """;

    private static readonly Shader WeatherCloudShader = new() { Code = WeatherCloudShaderSource };
    private static readonly Shader RainbowShader = new() { Code = RainbowShaderSource };
    private static readonly Shader SnowfallCurtainShader = new() { Code = SnowfallCurtainShaderSource };

    public static ShaderMaterial CreateRainCloudMaterial(float wrapPeriodX)
    {
        var material = new ShaderMaterial
        {
            Shader = WeatherCloudShader,
            RenderPriority = 3,
        };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("noise_scale", 1.35f);
        material.SetShaderParameter("drift_speed", 0.08f);
        material.SetShaderParameter("base_opacity", 0.80f);
        material.SetShaderParameter("storm_contrast", 0.0f);
        material.SetShaderParameter("sunlit_color", Color.FromHtml("#CBD4DF"));
        material.SetShaderParameter("mid_color", Color.FromHtml("#98A5B6"));
        material.SetShaderParameter("shadow_color", Color.FromHtml("#68778C"));
        return material;
    }

    public static ShaderMaterial CreateStormCloudMaterial(float wrapPeriodX)
    {
        var material = new ShaderMaterial
        {
            Shader = WeatherCloudShader,
            RenderPriority = 3,
        };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("noise_scale", 1.48f);
        material.SetShaderParameter("drift_speed", 0.11f);
        material.SetShaderParameter("base_opacity", 0.92f);
        material.SetShaderParameter("storm_contrast", 1.0f);
        material.SetShaderParameter("sunlit_color", Color.FromHtml("#95A4B8"));
        material.SetShaderParameter("mid_color", Color.FromHtml("#313B4A"));
        material.SetShaderParameter("shadow_color", Color.FromHtml("#171D26"));
        return material;
    }

    public static ShaderMaterial CreateBlizzardCloudMaterial(float wrapPeriodX)
    {
        var material = new ShaderMaterial
        {
            Shader = WeatherCloudShader,
            RenderPriority = 4,
        };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX);
        material.SetShaderParameter("noise_scale", 1.75f);
        material.SetShaderParameter("drift_speed", 0.22f);
        material.SetShaderParameter("base_opacity", 0.76f);
        material.SetShaderParameter("storm_contrast", 0.15f);
        material.SetShaderParameter("sunlit_color", Color.FromHtml("#D8E6F2"));
        material.SetShaderParameter("mid_color", Color.FromHtml("#A6C0D6"));
        material.SetShaderParameter("shadow_color", Color.FromHtml("#7491AB"));
        return material;
    }

    public static ShaderMaterial CreateRainbowMaterial()
    {
        var material = new ShaderMaterial
        {
            Shader = RainbowShader,
            RenderPriority = 4,
        };
        material.SetShaderParameter("sun_visibility", 1.0f);
        material.SetShaderParameter("warm_tint", Vector3.One);
        return material;
    }

    public static ShaderMaterial CreateSnowfallCurtainMaterial()
    {
        var material = new ShaderMaterial
        {
            Shader = SnowfallCurtainShader,
            RenderPriority = 4,
        };
        material.SetShaderParameter("snow_tint", new Vector3(0.95f, 0.98f, 1.00f));
        material.SetShaderParameter("night_dim", 0.0f);
        return material;
    }

    public static void ApplySunTint(
        ShaderMaterial cloudMaterial,
        Vector3 sunTint,
        Vector3 rimTint,
        Vector3 sunDir,
        float nightDim,
        float shaderTime = 0.0f)
    {
        ArgumentNullException.ThrowIfNull(cloudMaterial);
        cloudMaterial.SetShaderParameter("sun_tint", sunTint);
        cloudMaterial.SetShaderParameter("rim_tint", rimTint);
        cloudMaterial.SetShaderParameter("sun_dir", sunDir);
        cloudMaterial.SetShaderParameter("night_dim", nightDim);
        cloudMaterial.SetShaderParameter("shader_time", shaderTime);
    }
}
