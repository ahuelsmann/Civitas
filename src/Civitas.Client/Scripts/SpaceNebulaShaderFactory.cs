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

    private const string EarthAtmosphereShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_back, blend_add, depth_draw_never;

        uniform vec4 rim_color : source_color = vec4(0.24, 0.78, 1.0, 1.0);
        uniform float rim_power = 2.40;
        uniform float rim_intensity = 1.05;

        void fragment()
        {
            float ndotv = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
            float fresnel = pow(1.0 - ndotv, rim_power);
            float outer_fade = smoothstep(0.0, 0.34, ndotv);
            float glow = fresnel * mix(0.35, 1.0, outer_fade) * rim_intensity;
            ALBEDO = rim_color.rgb * glow;
            ALPHA = clamp(glow * 0.58, 0.0, 1.0);
        }
        """;

    private const string SolarCoronaShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_back, blend_add, depth_draw_never;

        uniform vec4 corona_color : source_color = vec4(1.0, 0.85, 0.3, 1.0);
        uniform float base_alpha = 0.32;
        uniform float emission_energy = 1.65;
        uniform float falloff_power = 2.20;

        void fragment()
        {
            float ndotv = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
            float soft = pow(ndotv, falloff_power);
            ALBEDO = corona_color.rgb * emission_energy;
            ALPHA = clamp(soft * base_alpha, 0.0, 1.0);
        }
        """;

    private const string EarthCloudShellShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_back, blend_mix, depth_draw_never;

        uniform vec4 cloud_lit_color : source_color = vec4(0.97, 0.99, 1.0, 1.0);
        uniform vec4 cloud_shadow_color : source_color = vec4(0.62, 0.76, 0.92, 1.0);
        uniform vec3 sun_direction = vec3(0.65, 0.58, 0.49);

        varying vec3 v_local_pos;
        varying vec3 v_world_normal;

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
            vec3 u = f * f * (3.0 - 2.0 * f);

            float n000 = hash31(i + vec3(0.0, 0.0, 0.0));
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

        float fbm3d(vec3 p)
        {
            float sum = 0.0;
            float amp = 0.52;
            for (int i = 0; i < 4; i++)
            {
                sum += amp * noise3d(p);
                p = p * 2.07 + vec3(7.3, 13.1, 5.7);
                amp *= 0.48;
            }
            return sum;
        }

        void vertex()
        {
            v_local_pos = normalize(VERTEX);
            v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
        }

        void fragment()
        {
            vec3 q = v_local_pos * 2.85 + vec3(TIME * 0.018, 0.0, -TIME * 0.011);
            vec3 warp = vec3(fbm3d(q), fbm3d(q + vec3(4.2, 1.7, 8.9)), fbm3d(q - vec3(2.9, 6.1, 3.4)));
            float cloud = fbm3d(q + (warp - 0.5) * 1.45);
            float alpha = smoothstep(0.47, 0.72, cloud) * 0.64;
            if (alpha <= 0.01)
            {
                discard;
            }

            float sun_term = clamp(dot(normalize(v_world_normal), normalize(sun_direction)) * 0.5 + 0.55, 0.0, 1.0);
            ALBEDO = mix(cloud_shadow_color.rgb, cloud_lit_color.rgb, sun_term);
            ALPHA = alpha;
        }
        """;

    private const string JumpGatePortalShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform vec4 color_core : source_color = vec4(0.18, 0.16, 0.58, 1.0);
        uniform vec4 color_vortex : source_color = vec4(0.14, 0.91, 1.0, 1.0);
        uniform vec4 color_rim : source_color = vec4(0.78, 0.97, 1.0, 1.0);

        varying vec2 v_uv;

        void vertex()
        {
            v_uv = UV;
        }

        void fragment()
        {
            float r = length(v_uv);
            if (r > 1.0)
            {
                discard;
            }

            float angle = atan(v_uv.y, v_uv.x);
            float swirl_a = 0.5 + 0.5 * sin(angle * 4.0 - r * 11.0 + TIME * 3.1);
            float swirl_b = 0.5 + 0.5 * sin(angle * 2.0 + r * 7.5 - TIME * 1.9);
            float ripple = 0.5 + 0.5 * sin(r * 16.0 - TIME * 4.2 + swirl_a * 1.6);

            float vortex = pow(clamp(swirl_a * 0.62 + swirl_b * 0.38, 0.0, 1.0), 1.35);
            float rim_band = exp(-pow((r - 0.84) * 7.5, 2.0));
            float center_eye = exp(-r * r * 11.0);

            vec3 col = mix(color_core.rgb, color_vortex.rgb, clamp(vortex * 0.82 + ripple * 0.28, 0.0, 1.0));
            col = mix(col, color_rim.rgb, clamp(rim_band * 0.68 + center_eye * 0.45, 0.0, 1.0));

            float edge_fade = smoothstep(1.0, 0.82, r);
            float shimmer = 0.84 + 0.16 * sin(TIME * 3.6 + angle * 3.0);
            float alpha = clamp((0.30 + vortex * 0.48 + rim_band * 0.32 + center_eye * 0.36) * edge_fade, 0.0, 0.92);

            ALBEDO = col * (1.25 * shimmer);
            ALPHA = alpha;
        }
        """;

    private const string SpiralGalaxyBackdropShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform vec4 color_core : source_color = vec4(1.0, 0.94, 0.78, 1.0);
        uniform vec4 color_arm_inner : source_color = vec4(0.10, 0.28, 0.72, 1.0);
        uniform vec4 color_arm_outer : source_color = vec4(0.22, 0.09, 0.44, 1.0);
        uniform vec4 color_dust_wisp : source_color = vec4(0.36, 0.18, 0.68, 1.0);

        varying vec2 v_uv;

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

        float fbm4(vec2 p)
        {
            float sum = 0.0;
            float amp = 0.52;
            mat2 rot = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
            for (int i = 0; i < 4; i++)
            {
                sum += amp * value_noise(p);
                p = rot * p * 2.04 + vec2(11.7, 23.3);
                amp *= 0.48;
            }
            return sum;
        }

        float micro_cluster(vec2 p, float scale)
        {
            vec2 gv = p * scale;
            vec2 id = floor(gv);
            vec2 local = fract(gv) - 0.5;
            float rnd = hash21(id);
            if (rnd < 0.82)
            {
                return 0.0;
            }
            vec2 jitter = vec2(hash21(id + 7.1), hash21(id + 19.3)) - 0.5;
            float d = length(local - jitter * 0.58);
            return smoothstep(0.14, 0.0, d) * fract(rnd * 27.3);
        }

        void vertex()
        {
            v_uv = UV;
        }

        void fragment()
        {
            // Keep spiral arms pinned to Sol's galactic frame while drifting subtle dust filaments gently.
            vec2 p = v_uv;

            float r = length(p);
            if (r > 0.96)
            {
                discard;
            }

            float theta = atan(p.y, p.x);
            float log_r = log(max(r, 0.025));
            float warp_fbm = fbm4(p * 3.8 + vec2(2.1 + TIME * 0.008, -3.7 - TIME * 0.006));
            float detail_fbm = fbm4(p * 8.4 - vec2(4.5 - TIME * 0.012, 1.8));

            // 4-arm logarithmic spiral matching GalaxyGenerator arm placement with gentle FBM dust filaments.
            float spiral_phase = 4.0 * (theta - 2.45 * log_r) + (warp_fbm - 0.5) * 1.15;
            float arm_wave = pow(0.5 + 0.5 * cos(spiral_phase), 2.8);
            float arm_filament = arm_wave * mix(0.45, 1.15, detail_fbm);

            // Smooth radial fade strictly reaching 0.0 well before quad edge (zero clipped bars)
            float edge_envelope = 1.0 - smoothstep(0.22, 0.92, r);
            float radial_fade = exp(-r * 2.10) * edge_envelope;
            float arm_density = clamp(arm_filament * radial_fade * 1.15, 0.0, 1.0);

            // Tight warm golden-white galactic core + deep royal-blue inner arms so Turn-1 Fog ON blends seamlessly
            float core_glow = (exp(-r * r * 145.0) * 0.22 + exp(-r * r * 45.0) * 0.08) * edge_envelope;
            float dust_halo = fbm4(p * 2.6) * radial_fade * 0.18;

            vec3 col = mix(color_arm_outer.rgb, color_arm_inner.rgb, smoothstep(0.08, 0.65, radial_fade + arm_wave * 0.35));
            col = mix(col, color_dust_wisp.rgb, smoothstep(0.45, 0.88, detail_fbm) * arm_density * 0.45);
            col = mix(col, color_core.rgb, clamp(core_glow * 1.15, 0.0, 0.52));

            float clusters = (micro_cluster(p, 28.0) * 0.55 + micro_cluster(p + 0.37, 46.0) * 0.40) * (arm_density + core_glow * 0.4);
            col += vec3(0.66, 0.80, 1.0) * clusters * 0.34;

            float inner_calm = mix(0.48, 1.0, smoothstep(0.04, 0.24, r));
            float alpha = clamp(((arm_density * 0.40 + dust_halo * 0.24) * inner_calm + core_glow * 0.34) * edge_envelope, 0.0, 0.40);
            if (alpha <= 0.004)
            {
                discard;
            }

            ALBEDO = col;
            ALPHA = alpha;
        }
        """;

    private const string HyperlaneShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_add, depth_draw_never;

        uniform vec4 color_base : source_color = vec4(0.08, 0.66, 0.94, 1.0);
        uniform vec4 color_pulse : source_color = vec4(0.55, 0.98, 1.0, 1.0);

        varying vec2 v_uv;
        varying vec4 v_vert_color;

        void vertex()
        {
            v_uv = UV;
            v_vert_color = COLOR;
        }

        void fragment()
        {
            float across = abs(v_uv.y);
            float core = exp(-across * across * 16.0);
            float glow = exp(-across * across * 3.4) * 0.42;

            float phase = v_vert_color.a * 6.2831853;
            float travel_a = pow(0.5 + 0.5 * sin(v_uv.x * 2.15 - TIME * 2.65 + phase), 6.0);
            float travel_b = pow(0.5 + 0.5 * sin(v_uv.x * 1.35 + TIME * 1.55 + phase * 1.7), 8.0) * 0.50;
            float pulse = clamp(travel_a + travel_b, 0.0, 1.0);

            float intensity = (core * 0.82 + glow) * (0.68 + 0.78 * pulse);
            vec3 col = mix(color_base.rgb * v_vert_color.rgb, color_pulse.rgb, clamp(pulse * 0.85 + core * 0.35, 0.0, 1.0));

            ALBEDO = col * (1.28 + pulse * 0.55);
            ALPHA = clamp(intensity, 0.0, 0.95);
        }
        """;

    private const string StarGlowHaloShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_add, depth_draw_never;

        varying vec2 v_uv;
        varying vec4 v_vert_color;

        void vertex()
        {
            v_uv = UV;
            v_vert_color = COLOR;
        }

        void fragment()
        {
            float r = length(v_uv);
            if (r > 1.0)
            {
                discard;
            }

            float halo = exp(-r * r * 4.4) * smoothstep(1.0, 0.16, r);
            float phase = v_vert_color.a * 6.2831853;
            float breathe = 0.84 + 0.16 * sin(TIME * 2.1 + phase);

            ALBEDO = v_vert_color.rgb * (1.18 * breathe);
            ALPHA = clamp(halo * 0.64 * breathe, 0.0, 1.0);
        }
        """;

    private static readonly Shader NebulaShader = new() { Code = NebulaShaderSource };
    private static readonly Shader StarfieldShader = new() { Code = StarfieldShaderSource };
    private static readonly Shader EarthAtmosphereShader = new() { Code = EarthAtmosphereShaderSource };
    private static readonly Shader SolarCoronaShader = new() { Code = SolarCoronaShaderSource };
    private static readonly Shader EarthCloudShellShader = new() { Code = EarthCloudShellShaderSource };
    private static readonly Shader JumpGatePortalShader = new() { Code = JumpGatePortalShaderSource };
    private static readonly Shader SpiralGalaxyBackdropShader = new() { Code = SpiralGalaxyBackdropShaderSource };
    private static readonly Shader HyperlaneShader = new() { Code = HyperlaneShaderSource };
    private static readonly Shader StarGlowHaloShader = new() { Code = StarGlowHaloShaderSource };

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
        new() { Shader = StarfieldShader, RenderPriority = -1 };

    public static ShaderMaterial CreateEarthAtmosphereMaterial() =>
        new() { Shader = EarthAtmosphereShader, RenderPriority = 2 };

    public static ShaderMaterial CreateSolarCoronaMaterial(Color color, float baseAlpha, float emissionEnergy, float falloffPower = 2.20f)
    {
        var material = new ShaderMaterial { Shader = SolarCoronaShader, RenderPriority = 1 };
        material.SetShaderParameter("corona_color", color);
        material.SetShaderParameter("base_alpha", baseAlpha);
        material.SetShaderParameter("emission_energy", emissionEnergy);
        material.SetShaderParameter("falloff_power", falloffPower);
        return material;
    }

    public static ShaderMaterial CreateEarthCloudShellMaterial() =>
        new() { Shader = EarthCloudShellShader, RenderPriority = 1 };

    public static ShaderMaterial CreateJumpGatePortalMaterial() =>
        new() { Shader = JumpGatePortalShader, RenderPriority = 1 };

    public static ShaderMaterial CreateSpiralGalaxyBackdropMaterial() =>
        new() { Shader = SpiralGalaxyBackdropShader, RenderPriority = -2 };

    public static ShaderMaterial CreateHyperlaneMaterial() =>
        new() { Shader = HyperlaneShader, RenderPriority = 0 };

    public static ShaderMaterial CreateStarGlowHaloMaterial() =>
        new() { Shader = StarGlowHaloShader, RenderPriority = 0 };
}
