using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds a periodic cylindrical world-space FBM mist/haze GDShader for Planet Fog-of-War,
/// eliminating repeating cloud puffs while preserving smooth feathered transitions across East-West wrap seams.
/// </summary>
internal static class PlanetFogShaderFactory
{
    private const string PlanetMistFogShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform float wrap_period_x = 69.282032;
        uniform float noise_scale = 0.34;
        uniform float drift_speed = 0.032;
        uniform vec4 color_base : source_color = vec4(0.855, 0.898, 0.949, 1.0);
        uniform vec4 color_highlight : source_color = vec4(0.945, 0.965, 0.988, 1.0);
        uniform vec4 color_shadow : source_color = vec4(0.643, 0.722, 0.816, 1.0);
        uniform vec4 haze_tint : source_color = vec4(0.498, 0.635, 0.788, 1.0);

        varying vec3 v_world_pos;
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

        float fbm4(vec3 p)
        {
            float sum = 0.0;
            float amp = 0.50;
            for (int i = 0; i < 4; i++)
            {
                sum += amp * noise3d(p);
                p = p * 2.07 + vec3(7.3, 13.1, 5.7);
                amp *= 0.50;
            }
            return sum;
        }

        void vertex()
        {
            v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            v_vert_color = COLOR;
        }

        void fragment()
        {
            float unexp_mask = clamp(v_vert_color.r, 0.0, 1.0);
            float exp_mask = clamp(v_vert_color.g, 0.0, 1.0);
            if (unexp_mask <= 0.002 && exp_mask <= 0.002)
            {
                discard;
            }

            // Cylindrical periodic embedding guarantees zero E-W wrap seam at every octave.
            float period = max(wrap_period_x, 1.0);
            float angle_x = v_world_pos.x * (6.2831853 / period);
            float cyl_r = (period * noise_scale) / 6.2831853;
            vec3 sample_p = vec3(
                cos(angle_x) * cyl_r,
                v_world_pos.z * noise_scale,
                sin(angle_x) * cyl_r);

            vec3 drift = vec3(TIME * drift_speed, -TIME * drift_speed * 0.55, TIME * drift_speed * 0.35);
            vec3 warp = vec3(
                fbm4(sample_p * 0.85 + drift * 0.6),
                fbm4(sample_p * 0.85 + vec3(4.1, 8.7, 2.3) - drift * 0.4),
                fbm4(sample_p * 0.85 + vec3(9.2, 1.9, 6.4) + drift * 0.3));

            float raw_mist = fbm4(sample_p + (warp - 0.5) * 1.85 + drift);
            float raw_detail = fbm4(sample_p * 2.25 - (warp - 0.5) * 1.10 + drift * 1.15);
            float mist = clamp((raw_mist - 0.25) / 0.50, 0.0, 1.0);
            float detail = clamp((raw_detail - 0.25) / 0.50, 0.0, 1.0);
            float organic = clamp(mist * 0.68 + detail * 0.32, 0.0, 1.0);

            // Soft feathered erosion for Unexplored borders, silky slightly translucent ~0.68-0.76 mist veil.
            float unexp_feathered = smoothstep(0.03, 0.96, unexp_mask * 1.06 - (1.0 - organic) * 0.36);
            float unexp_alpha = unexp_feathered * mix(0.66, 0.76, mist) * smoothstep(0.01, 0.16, unexp_mask);

            // Delicate atmospheric haze (~0.23-0.31) for Explored tiles so landmarks remain crisp and readable.
            float exp_feathered = smoothstep(0.03, 0.90, exp_mask * 1.02 - (1.0 - mist) * 0.24);
            float exp_alpha = exp_feathered * mix(0.23, 0.31, organic) * smoothstep(0.01, 0.18, exp_mask);

            float alpha = clamp(max(unexp_alpha, exp_alpha), 0.0, 0.78);
            if (alpha <= 0.003)
            {
                discard;
            }

            vec3 mist_col = mix(color_shadow.rgb, color_base.rgb, smoothstep(0.18, 0.64, mist));
            mist_col = mix(mist_col, color_highlight.rgb, smoothstep(0.54, 0.94, mist * 0.72 + detail * 0.28) * 0.82);

            float unexp_weight = clamp(unexp_alpha / max(alpha, 0.001), 0.0, 1.0);
            vec3 final_col = mix(haze_tint.rgb, mist_col, smoothstep(0.0, 0.72, unexp_weight));

            ALBEDO = final_col;
            ALPHA = alpha;
        }
        """;

    private static readonly Shader PlanetMistShader = new() { Code = PlanetMistFogShaderSource };

    public static ShaderMaterial CreatePlanetMistMaterial(PlanetBodyKind bodyKind, float wrapPeriodX)
    {
        (Color baseCol, Color highlightCol, Color shadowCol, Color hazeTint) = GetMistPalette(bodyKind);
        var material = new ShaderMaterial
        {
            Shader = PlanetMistShader,
            RenderPriority = 2,
        };
        material.SetShaderParameter("wrap_period_x", wrapPeriodX > 0.5f ? wrapPeriodX : 69.282032f);
        material.SetShaderParameter("noise_scale", 0.34f);
        material.SetShaderParameter("drift_speed", 0.032f);
        material.SetShaderParameter("color_base", baseCol);
        material.SetShaderParameter("color_highlight", highlightCol);
        material.SetShaderParameter("color_shadow", shadowCol);
        material.SetShaderParameter("haze_tint", hazeTint);
        return material;
    }

    private static (Color Base, Color Highlight, Color Shadow, Color Haze) GetMistPalette(PlanetBodyKind bodyKind) =>
        bodyKind switch
        {
            PlanetBodyKind.DesertWorld => (
                Color.FromHtml("#D6A989"),
                Color.FromHtml("#ECC8AD"),
                Color.FromHtml("#9E7358"),
                Color.FromHtml("#B88464")),
            PlanetBodyKind.Volcanic => (
                Color.FromHtml("#C89B5E"),
                Color.FromHtml("#E6BE7E"),
                Color.FromHtml("#7D5636"),
                Color.FromHtml("#A67646")),
            PlanetBodyKind.Moon => (
                Color.FromHtml("#4B5565"),
                Color.FromHtml("#6B778A"),
                Color.FromHtml("#28303D"),
                Color.FromHtml("#3A4454")),
            _ => (
                Color.FromHtml("#DAE5F2"),
                Color.FromHtml("#F1F6FC"),
                Color.FromHtml("#A4B8D0"),
                Color.FromHtml("#7FA2C9")),
        };
}
