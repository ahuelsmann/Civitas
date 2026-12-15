using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds vertex-animated GPU shader materials for soaring bird flocks (wing flap + glide)
/// and biome/era wildlife (subtle breathing, grazing, and idle body sway) with zero per-frame CPU overhead.
/// </summary>
internal static class WildlifeShaderFactory
{
    private const string SoaringBirdShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, specular_schlick_ggx;

        varying vec4 v_color;

        void vertex()
        {
            float phase = INSTANCE_CUSTOM.x;
            float flap_speed = max(INSTANCE_CUSTOM.y, 2.0);
            float glide_amp = INSTANCE_CUSTOM.z;

            // Wing-flap beats outside the fuselage core (|VERTEX.x| > 0.03).
            float wing_span = smoothstep(0.025, 0.22, abs(VERTEX.x));
            float t = mod(TIME, 3600.0);
            // Smooth cyclic soaring glide: alternates wing-flapping bursts with stretched thermal glides.
            float burst = smoothstep(-0.25, 0.35, sin(t * 0.55 + phase * 1.7));
            float flap = sin(t * flap_speed + phase) * 0.14 * mix(0.25, 1.0, burst);

            VERTEX.y += flap * wing_span;
            VERTEX.z += sin(t * flap_speed + phase) * 0.02 * wing_span;

            // Subtle soaring vertical thermal bob, banking sway, and bounded circular glide orbit.
            float bank = sin(t * 0.90 + phase * 2.1) * 0.10;
            float rotated_y = VERTEX.y + VERTEX.x * bank;
            VERTEX.y = rotated_y + sin(t * 1.25 + phase) * glide_amp;
            VERTEX.x += cos(t * 0.48 + phase) * 0.24;
            VERTEX.z += sin(t * 0.48 + phase) * 0.24;

            v_color = COLOR * INSTANCE_CUSTOM.a;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = base_lin;
            ROUGHNESS = 0.82;
            SPECULAR = 0.12;
        }
        """;

    private const string WildlifeIdleShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        varying vec4 v_color;

        void vertex()
        {
            float phase = INSTANCE_CUSTOM.x;
            float sway_speed = max(INSTANCE_CUSTOM.y, 0.6);
            float sway_amp = INSTANCE_CUSTOM.z;

            float height_weight = smoothstep(0.02, 0.16, max(VERTEX.y, 0.0));
            float t = mod(TIME, 3600.0);

            // Subtle breathing / head-turn / prowling sway anchored at paws/hooves.
            float nod = sin(t * sway_speed + phase) * sway_amp;
            float tail_or_head = smoothstep(0.04, 0.16, abs(VERTEX.z));
            VERTEX.y += nod * 0.45 * height_weight * (0.4 + 0.6 * tail_or_head);
            VERTEX.x += cos(t * (sway_speed * 0.72) + phase) * (sway_amp * 0.55) * height_weight;

            v_color = COLOR;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = base_lin;
            ROUGHNESS = 0.86;
            SPECULAR = 0.10;
        }
        """;

    private const string MicroCritterShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float zoom_scale = 1.0;
        varying vec4 v_color;

        void vertex()
        {
            float phase = INSTANCE_CUSTOM.x;
            float speed = max(INSTANCE_CUSTOM.y, 1.5);
            float amp = INSTANCE_CUSTOM.z;
            float mode = INSTANCE_CUSTOM.w;
            float t = mod(TIME, 3600.0);

            vec3 p = VERTEX * zoom_scale;
            if (mode < 0.25)
            {
                // Desert spiders & scorpions: brisk scurrying patrol loop + rapid leg scuttle.
                float scurry_x = cos(t * (speed * 0.55) + phase) * 0.16;
                float scurry_z = sin(t * (speed * 1.10) + phase * 1.7) * 0.12;
                float leg_mask = smoothstep(0.025, 0.06, abs(VERTEX.x)) * (1.0 - smoothstep(0.025, 0.055, VERTEX.y));
                float leg_wiggle = sin(t * 14.0 + sign(VERTEX.x) * 3.14159 + VERTEX.z * 32.0 + phase) * 0.008 * leg_mask;
                p.x += scurry_x;
                p.z += scurry_z;
                p.y += (leg_wiggle + abs(sin(t * 7.5 + phase)) * (amp * 0.35)) * zoom_scale;
            }
            else if (mode < 0.75)
            {
                // Jungle monkeys: lively hopping & climbing bounce near tree trunks/branches.
                float hop = abs(sin(t * (speed * 1.25) + phase));
                float sway_x = sin(t * (speed * 0.65) + phase * 1.3) * 0.08;
                float sway_z = cos(t * (speed * 0.52) + phase) * 0.06;
                p.y += (hop * 0.085 + sin(t * 5.0 + phase) * (amp * 0.5)) * zoom_scale;
                p.x += sway_x;
                p.z += sway_z;
            }
            else
            {
                // Jungle snakes: sinusoidal slithering wave along body spine + subtle glide.
                float slither = sin(t * (speed * 1.9) + phase + VERTEX.z * 28.0) * 0.024 * zoom_scale;
                float glide_z = sin(t * (speed * 0.45) + phase) * 0.12;
                p.x += slither;
                p.z += glide_z;
            }

            VERTEX = p;
            v_color = COLOR;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = base_lin;
            ROUGHNESS = 0.76;
            SPECULAR = 0.18;
        }
        """;

    public static ShaderMaterial CreateSoaringBirdMaterial()
    {
        return new ShaderMaterial
        {
            Shader = new Shader { Code = SoaringBirdShaderSource },
        };
    }

    public static ShaderMaterial CreateWildlifeMaterial()
    {
        return new ShaderMaterial
        {
            Shader = new Shader { Code = WildlifeIdleShaderSource },
        };
    }

    public static ShaderMaterial CreateMicroCritterMaterial()
    {
        return new ShaderMaterial
        {
            Shader = new Shader { Code = MicroCritterShaderSource },
        };
    }
}
