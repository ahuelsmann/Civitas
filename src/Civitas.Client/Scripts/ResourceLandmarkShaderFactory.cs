using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds GPU-animated GDShader materials for living 3D resource landmarks:
/// swaying golden wheat &amp; oasis palms, grazing pasture herds, circling coastal fish &amp; breaching whales,
/// glinting metallic/crystalline ore veins, and golden discovery motes.
/// </summary>
internal static class ResourceLandmarkShaderFactory
{
    private const string ResourceEmissivePulseShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float emission_strength = 1.15;

        varying vec4 v_color;
        varying vec3 v_world_pos;

        void vertex()
        {
            v_color = COLOR;
            v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }

        void fragment()
        {
            float t = mod(TIME, 3600.0);
            vec3 col_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            float wave = 0.86 + 0.30 * sin(t * 2.2 + v_world_pos.x * 1.7 + v_world_pos.z * 1.3);
            float glint = pow(max(sin(t * 1.65 - v_world_pos.x * 2.8 + v_world_pos.z * 2.1), 0.0), 6.0) * 0.55;
            ALBEDO = col_lin;
            ROUGHNESS = 0.28;
            METALLIC = 0.45;
            SPECULAR = 0.65;
            EMISSION = col_lin * (emission_strength * wave + glint);
            ALPHA = v_color.a;
        }
        """;

    private const string CropWindShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, specular_schlick_ggx;

        varying vec4 v_color;

        void vertex()
        {
            float phase = INSTANCE_CUSTOM.x;
            float speed = max(INSTANCE_CUSTOM.y, 0.8);
            float amp = INSTANCE_CUSTOM.z;
            float tint = max(INSTANCE_CUSTOM.a, 0.5);

            vec3 world_origin = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
            float height_w = smoothstep(0.02, 0.30, max(VERTEX.y, 0.0));
            float t = mod(TIME, 3600.0);
            float gust = sin(t * speed + phase + world_origin.x * 0.9 + world_origin.z * 0.7);
            float flutter = cos(t * (speed * 1.73) + phase * 1.9) * 0.35;

            VERTEX.x += (gust + flutter) * amp * height_w;
            VERTEX.z += cos(t * (speed * 0.82) + phase * 1.3) * (amp * 0.65) * height_w;
            VERTEX.y -= abs(gust) * (amp * 0.18) * height_w;

            v_color = COLOR * tint;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = base_lin;
            ROUGHNESS = 0.78;
            SPECULAR = 0.14;
        }
        """;

    private const string HerdGrazingShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        varying vec4 v_color;

        void vertex()
        {
            float phase = INSTANCE_CUSTOM.x;
            float speed = max(INSTANCE_CUSTOM.y, 0.5);
            float amp = INSTANCE_CUSTOM.z;

            float t = mod(TIME, 3600.0);
            float height_w = smoothstep(0.02, 0.14, max(VERTEX.y, 0.0));
            // Animals face +X; front neck/head dip down periodically to graze.
            float head_w = smoothstep(0.03, 0.12, VERTEX.x);
            float graze_cycle = pow(max(sin(t * (speed * 0.58) + phase), 0.0), 2.0);
            float breathe = sin(t * (speed * 1.8) + phase) * (amp * 0.45);

            VERTEX.y += (breathe - graze_cycle * amp * 1.9 * head_w) * height_w;
            VERTEX.x += graze_cycle * (amp * 0.45) * head_w;
            VERTEX.z += sin(t * (speed * 0.95) + phase * 1.4) * (amp * 0.40) * height_w;

            v_color = COLOR;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = base_lin;
            ROUGHNESS = 0.84;
            SPECULAR = 0.10;
        }
        """;

    private const string MarineLifeShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, specular_schlick_ggx;

        varying vec4 v_color;

        void vertex()
        {
            float phase = INSTANCE_CUSTOM.x;
            float speed = max(INSTANCE_CUSTOM.y, 0.4);
            float param = INSTANCE_CUSTOM.z;
            float mode = INSTANCE_CUSTOM.a;

            float t = mod(TIME, 3600.0);
            // Tail wag along -X (mesh faces +X).
            float tail_w = smoothstep(0.02, 0.18, -VERTEX.x);

            if (mode < 0.5)
            {
                // Circling fish shoal / shark fin: orbit around tile/deposit center facing forward tangent.
                float a = t * speed + phase;
                float ca = cos(a);
                float sa = sin(a);
                float lx = VERTEX.x;
                float lz = VERTEX.z + sin(t * 7.2 + phase) * 0.018 * tail_w;

                float tx = -sa;
                float tz = ca;
                float rx = -ca;
                float rz = -sa;

                VERTEX.x = lx * tx + lz * rx + ca * param;
                VERTEX.z = lx * tz + lz * rz + sa * param;
                VERTEX.y += sin(t * 2.4 + phase) * 0.014;

                float nx = NORMAL.x * tx + NORMAL.z * rx;
                float nz = NORMAL.x * tz + NORMAL.z * rz;
                NORMAL = normalize(vec3(nx, NORMAL.y, nz));
            }
            else
            {
                // Breaching / gliding whale: rhythmic rise, pitch arc, and fluke wave.
                float breach = pow(max(sin(t * speed + phase), 0.0), 3.0);
                float pitch = (sin(t * speed + phase) * 0.22) * breach;
                VERTEX.y += breach * param + VERTEX.x * pitch + sin(t * 2.2 + phase) * 0.024 * tail_w;
                VERTEX.z += sin(t * 1.3 + phase) * 0.030;
            }

            v_color = COLOR;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = base_lin;
            ROUGHNESS = 0.42;
            SPECULAR = 0.35;
        }
        """;

    private const string DiscoveryMoteShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, unshaded, blend_add;

        varying vec4 v_color;

        void vertex()
        {
            float phase = INSTANCE_CUSTOM.x;
            float speed = max(INSTANCE_CUSTOM.y, 0.5);
            float rise = INSTANCE_CUSTOM.z;

            float t = mod(TIME, 3600.0);
            float cycle = fract(t * (speed * 0.28) + phase / 6.2831853);
            float angle = phase + t * speed;
            float rad = 0.14 + 0.08 * sin(t * 1.7 + phase);

            VERTEX.x += cos(angle) * rad;
            VERTEX.z += sin(angle) * rad;
            VERTEX.y += cycle * rise;

            float fade = sin(cycle * 3.14159265);
            v_color = vec4(COLOR.rgb, COLOR.a * fade);
        }

        void fragment()
        {
            vec3 col_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = col_lin;
            EMISSION = col_lin * 1.65;
            ALPHA = v_color.a;
        }
        """;

    public static ShaderMaterial CreateResourceEmissivePulseMaterial(float emissionStrength = 1.18f)
    {
        var mat = new ShaderMaterial { Shader = new Shader { Code = ResourceEmissivePulseShaderSource } };
        mat.SetShaderParameter("emission_strength", emissionStrength);
        return mat;
    }

    public static ShaderMaterial CreateCropWindMaterial() =>
        new() { Shader = new Shader { Code = CropWindShaderSource } };

    public static ShaderMaterial CreateHerdGrazingMaterial() =>
        new() { Shader = new Shader { Code = HerdGrazingShaderSource } };

    public static ShaderMaterial CreateMarineLifeMaterial() =>
        new() { Shader = new Shader { Code = MarineLifeShaderSource } };

    public static ShaderMaterial CreateDiscoveryMoteMaterial() =>
        new() { Shader = new Shader { Code = DiscoveryMoteShaderSource } };
}
