using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds world-space multi-octave FBM cosmic nebula and twinkling starfield shaders
/// for StarSystem and Galaxy fog-of-war and deep-space backdrops.
/// </summary>
internal static class SpaceNebulaShaderFactory
{
    private const string NebulaShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform vec4 color_void : source_color = vec4(0.016, 0.012, 0.051, 1.0);
        uniform vec4 color_dust_dark : source_color = vec4(0.067, 0.031, 0.141, 1.0);
        uniform vec4 color_dust_mid : source_color = vec4(0.122, 0.055, 0.239, 1.0);
        uniform vec4 color_ridge : source_color = vec4(0.231, 0.102, 0.431, 1.0);
        uniform vec4 color_wisp : source_color = vec4(0.357, 0.165, 0.620, 1.0);
        uniform float noise_scale = 0.085;
        uniform float drift_speed = 0.015;

        varying vec3 v_world_pos;
        varying vec4 v_vert_color;

        float hash21(vec2 p)
        {
            vec3 p3 = fract(vec3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return fract((p3.x + p3.y) * p3.z);
        }

        float value_noise(vec2 p)
        {
            vec2 i = floor(p);
            vec2 f = fract(p);
            vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

            float a = hash21(i);
            float b = hash21(i + vec2(1.0, 0.0));
            float c = hash21(i + vec2(0.0, 1.0));
            float d = hash21(i + vec2(1.0, 1.0));

            return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
        }

        float fbm5(vec2 p)
        {
            float sum = 0.0;
            float amp = 0.50;
            mat2 rot = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
            for (int i = 0; i < 5; i++)
            {
                sum += amp * value_noise(p);
                p = rot * p * 2.04 + vec2(17.1, 31.7);
                amp *= 0.50;
            }
            return sum;
        }

        float background_pinpricks(vec2 world_xz, float cell_scale)
        {
            vec2 gv = world_xz * cell_scale;
            vec2 id = floor(gv);
            vec2 local = fract(gv) - 0.5;
            float rnd = hash21(id);
            if (rnd < 0.84)
            {
                return 0.0;
            }
            vec2 offset = vec2(hash21(id + 13.7), hash21(id + 29.3)) - 0.5;
            float d = length(local - offset * 0.55);
            float brightness = fract(rnd * 19.37);
            return smoothstep(0.11, 0.0, d) * (0.35 + 0.65 * brightness);
        }

        void vertex()
        {
            v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            v_vert_color = COLOR;
        }

        void fragment()
        {
            float fog_mask = clamp(v_vert_color.a, 0.0, 1.0);
            if (fog_mask <= 0.002)
            {
                discard;
            }

            vec2 p = v_world_pos.xz * noise_scale;
            vec2 drift = vec2(TIME * drift_speed, -TIME * drift_speed * 0.62);

            vec2 warp = vec2(
                fbm5(p * 0.95 + drift * 0.55),
                fbm5(p * 0.95 + vec2(4.7, 9.2) - drift * 0.45));

            vec2 warped_p = p + (warp - 0.5) * 1.95 + drift;
            float raw_cloud = fbm5(warped_p);
            float raw_detail = fbm5(p * 2.45 - (warp - 0.5) * 1.25 + drift * 1.20);
            float raw_fine = fbm5(p * 4.90 + vec2(11.3, 6.1) - drift * 0.85);

            // Remap central FBM range [0.28..0.72] -> [0..1] for full velvety contrast.
            float cloud = clamp((raw_cloud - 0.28) / 0.44, 0.0, 1.0);
            float detail = clamp((raw_detail - 0.28) / 0.44, 0.0, 1.0);
            float fine = clamp((raw_fine - 0.28) / 0.44, 0.0, 1.0);

            float cloud_shape = clamp(cloud * 0.64 + detail * 0.26 + fine * 0.10, 0.0, 1.0);
            float eroded_mask = fog_mask * 1.32 - 0.08 - (1.0 - cloud_shape) * 0.58;
            float alpha = smoothstep(0.02, 0.56, eroded_mask) * smoothstep(0.005, 0.10, fog_mask);

            if (alpha <= 0.002)
            {
                discard;
            }

            vec3 col = mix(color_void.rgb, color_dust_dark.rgb, smoothstep(0.10, 0.48, cloud));
            col = mix(col, color_dust_mid.rgb, smoothstep(0.34, 0.74, cloud * 0.76 + detail * 0.24));

            float raw_offset = fbm5(warped_p + vec2(-0.18, -0.15));
            float cloud_offset = clamp((raw_offset - 0.28) / 0.44, 0.0, 1.0);
            float ridge_slope = clamp((cloud - cloud_offset) * 2.4, 0.0, 1.0);
            float rim_band = smoothstep(0.04, 0.34, alpha) * (1.0 - smoothstep(0.48, 0.94, alpha));
            float wisp_mask = clamp(
                smoothstep(0.46, 0.88, cloud) * 0.52 +
                ridge_slope * 0.45 * smoothstep(0.28, 0.72, cloud) +
                rim_band * 0.62 * smoothstep(0.24, 0.76, detail),
                0.0,
                1.0);

            col = mix(col, color_ridge.rgb, smoothstep(0.22, 0.64, wisp_mask) * 0.88);
            col = mix(col, color_wisp.rgb, smoothstep(0.62, 0.96, wisp_mask * (0.62 + 0.38 * fine)) * 0.78);

            float thin_trough = (1.0 - smoothstep(0.18, 0.52, cloud)) * smoothstep(0.32, 0.92, alpha);
            float pinprick = background_pinpricks(v_world_pos.xz, noise_scale * 22.0) * 0.80 +
                             background_pinpricks(v_world_pos.xz + vec2(3.1, 7.4), noise_scale * 38.0) * 0.55;
            col += vec3(0.76, 0.82, 1.0) * pinprick * thin_trough * 0.38;

            ALBEDO = col;
            ALPHA = alpha;
        }
        """;

    private const string StarfieldShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        varying vec4 v_vert_color;
        varying vec2 v_uv;

        void vertex()
        {
            v_vert_color = COLOR;
            v_uv = UV;
        }

        void fragment()
        {
            float dist = length(v_uv);
            float core = smoothstep(0.42, 0.0, dist) * 0.55;
            float halo = exp(-dist * dist * 3.0) * smoothstep(1.02, 0.18, dist);
            float radial = clamp(halo + core, 0.0, 1.0);
            float phase = v_vert_color.a * 6.2831853;
            float speed = 1.1 + v_vert_color.a * 1.9;
            float twinkle = 0.76 + 0.24 * sin(TIME * speed + phase);

            ALBEDO = v_vert_color.rgb * (1.15 * twinkle);
            ALPHA = clamp(radial * twinkle, 0.0, 1.0);
        }
        """;

    private static readonly Shader NebulaShader = new() { Code = NebulaShaderSource };
    private static readonly Shader StarfieldShader = new() { Code = StarfieldShaderSource };

    public static ShaderMaterial CreateNebulaMaterial(
        Color voidColor,
        Color dustDarkColor,
        Color dustMidColor,
        Color ridgeColor,
        Color wispColor,
        float noiseScale,
        float driftSpeed = 0.015f)
    {
        var material = new ShaderMaterial
        {
            Shader = NebulaShader,
            RenderPriority = 1,
        };
        material.SetShaderParameter("color_void", voidColor);
        material.SetShaderParameter("color_dust_dark", dustDarkColor);
        material.SetShaderParameter("color_dust_mid", dustMidColor);
        material.SetShaderParameter("color_ridge", ridgeColor);
        material.SetShaderParameter("color_wisp", wispColor);
        material.SetShaderParameter("noise_scale", noiseScale);
        material.SetShaderParameter("drift_speed", driftSpeed);
        return material;
    }

    public static ShaderMaterial CreateStarfieldMaterial() =>
        new() { Shader = StarfieldShader };
}
