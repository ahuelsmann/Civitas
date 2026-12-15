using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds periodic cylindrical world-space FBM Fog-of-War shaders:
/// a rich multi-layered, sun-tinted volumetric cloud deck for Earth (<see cref="PlanetBodyKind.Terrestrial"/>)
/// and preserved non-water-cloud dust/shadow mist veils for Moon, Mars, Volcanic, and Barren worlds.
/// </summary>
internal static class PlanetFogShaderFactory
{
    private const string EarthCloudDeckFogShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

        uniform float wrap_period_x = 277.128129;
        uniform float noise_scale = 0.145;
        uniform float wind_speed_x = 0.24;
        uniform float shader_time = 0.0;
        uniform vec2 sun_dir_xz = vec2(0.72, 0.45);
        uniform vec4 cloud_lit_color : source_color = vec4(0.96, 0.98, 1.00, 1.0);
        uniform vec4 cloud_mid_color : source_color = vec4(0.83, 0.89, 0.95, 1.0);
        uniform vec4 cloud_shadow_color : source_color = vec4(0.46, 0.56, 0.72, 1.0);
        uniform vec4 cloud_rim_color : source_color = vec4(1.00, 0.99, 0.97, 1.0);
        uniform vec4 haze_tint : source_color = vec4(0.50, 0.63, 0.79, 1.0);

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

        float fbm3(vec3 p)
        {
            float sum = 0.0;
            float amp = 0.54;
            for (int i = 0; i < 3; i++)
            {
                sum += amp * noise3d(p);
                p = vec3(
                    p.x * 0.80 - p.z * 0.60,
                    p.y * 1.04 + 11.3,
                    p.x * 0.60 + p.z * 0.80) * 2.04 + vec3(7.3, 13.1, 5.7);
                amp *= 0.48;
            }
            return sum;
        }

        float fbm4(vec3 p)
        {
            float sum = 0.0;
            float amp = 0.52;
            for (int i = 0; i < 4; i++)
            {
                sum += amp * noise3d(p);
                p = vec3(
                    p.x * 0.80 - p.z * 0.60,
                    p.y * 1.04 + 11.3,
                    p.x * 0.60 + p.z * 0.80) * 2.04 + vec3(7.3, 13.1, 5.7);
                amp *= 0.48;
            }
            return sum;
        }

        vec3 to_cylindrical(float world_x, float world_z, float period, float scale)
        {
            float angle_x = world_x * (6.2831853 / period);
            float cyl_r = (period * scale) / 6.2831853;
            return vec3(
                cos(angle_x) * cyl_r,
                world_z * scale,
                sin(angle_x) * cyl_r);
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

            float period = max(wrap_period_x, 1.0);
            float wind_dx = mod(shader_time * wind_speed_x, period);
            float wind_dz = sin(shader_time * 0.035) * 0.85;

            vec3 sample_p = to_cylindrical(v_world_pos.x - wind_dx, v_world_pos.z - wind_dz, period, noise_scale);
            float upper_dx = mod(shader_time * wind_speed_x * 1.42, period);
            float upper_dz = cos(shader_time * 0.042) * 0.65;
            vec3 sample_upper = to_cylindrical(v_world_pos.x - upper_dx, v_world_pos.z - upper_dz, period, noise_scale * 2.05);

            // Domain warp inspired by our Space Nebula shader for organic billowing cloud banks.
            vec3 warp = vec3(
                fbm3(sample_p * 0.82),
                fbm3(sample_p * 0.82 + vec3(4.7, 9.2, 2.9)),
                fbm3(sample_p * 0.82 + vec3(8.3, 1.9, 6.4)));

            vec3 warped_p = sample_p + (warp - 0.5) * 1.90;
            float raw_deck = fbm4(warped_p);
            float raw_cumulus = fbm3(sample_upper - (warp - 0.5) * 1.10);
            float raw_wisp = noise3d(sample_upper * 2.25 + vec3(11.3, 6.1, 3.7));

            // Remap central FBM ranges -> [0..1] for rich volumetric contrast.
            float deck = clamp((raw_deck - 0.27) / 0.43, 0.0, 1.0);
            float cumulus = clamp((raw_cumulus - 0.26) / 0.44, 0.0, 1.0);
            float wisp = clamp((raw_wisp - 0.25) / 0.50, 0.0, 1.0);
            float billow_height = clamp(deck * 0.48 + cumulus * 0.38 + wisp * 0.14, 0.0, 1.0);

            // Feathered organic frontier erosion with puffy cloud fingers + dense billowing deck inside Unexplored.
            float frontier_erode = unexp_mask * 1.40 - (1.0 - billow_height) * 0.86;
            float frontier_edge = unexp_mask > 0.20 ? mix(0.025, 1.0, smoothstep(0.20, 0.34, unexp_mask)) : 0.0;
            float frontier_alpha = max(smoothstep(0.06, 0.56, frontier_erode), mix(0.22, 0.46, billow_height)) * frontier_edge;
            float deep_cover = smoothstep(0.70, 0.98, unexp_mask);
            float cloud_opacity = mix(0.90, 0.99, clamp(deck * 0.60 + cumulus * 0.40, 0.0, 1.0));
            float unexp_alpha = max(frontier_alpha * cloud_opacity, deep_cover * cloud_opacity);

            // Delicate atmospheric haze on Explored tiles so terrain, rivers, and landmarks remain crisp.
            float exp_erode = exp_mask * 1.04 - (1.0 - cumulus) * 0.22;
            float exp_feathered = smoothstep(0.04, 0.88, exp_erode) * smoothstep(0.01, 0.16, exp_mask);
            float exp_alpha = exp_feathered * mix(0.14, 0.22, deck * 0.60 + wisp * 0.40);

            float alpha = clamp(max(unexp_alpha, exp_alpha), 0.0, 0.99);
            if (alpha <= 0.003)
            {
                discard;
            }

            // Directional volumetric self-shading along live sun_dir_xz.
            vec2 sdir = normalize(sun_dir_xz + vec2(0.0001, 0.0001));
            vec3 sun_sample_p = to_cylindrical(
                v_world_pos.x - wind_dx + sdir.x * 1.25,
                v_world_pos.z - wind_dz + sdir.y * 1.25,
                period,
                noise_scale);
            float raw_sun_offset = fbm3(sun_sample_p + (warp - 0.5) * 1.90);
            float deck_sun_offset = clamp((raw_sun_offset - 0.26) / 0.44, 0.0, 1.0);
            float slope_lit = clamp((deck - deck_sun_offset) * 3.6 + 0.44, 0.0, 1.0);

            float crown = smoothstep(0.24, 0.82, billow_height);
            float self_light = clamp(slope_lit * 0.56 + crown * 0.44, 0.0, 1.0);

            vec3 cloud_col = mix(cloud_shadow_color.rgb, cloud_mid_color.rgb, smoothstep(0.14, 0.54, self_light));
            cloud_col = mix(cloud_col, cloud_lit_color.rgb, smoothstep(0.50, 0.88, self_light));

            // Sun-kissed / moon-silvered rims on wispy frontier edges & sunlit billow crests.
            float edge_rim = smoothstep(0.08, 0.38, frontier_alpha) * (1.0 - smoothstep(0.54, 0.94, frontier_alpha));
            float crest_rim = smoothstep(0.54, 0.90, slope_lit) * smoothstep(0.42, 0.86, cumulus);
            float rim_strength = clamp(edge_rim * 0.56 + crest_rim * 0.72, 0.0, 1.0);
            cloud_col = mix(cloud_col, cloud_rim_color.rgb, rim_strength * 0.76);

            float unexp_weight = clamp(unexp_alpha / max(alpha, 0.001), 0.0, 1.0);
            vec3 final_col = mix(haze_tint.rgb, cloud_col, smoothstep(0.0, 0.70, unexp_weight));

            ALBEDO = final_col;
            ALPHA = alpha;
        }
        """;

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

            // Soft feathered erosion for Unexplored borders with opaque 0.90-0.99 cloud cover inside Unexplored tiles.
            float unexp_feathered = smoothstep(0.03, 0.96, unexp_mask * 1.06 - (1.0 - organic) * 0.36);
            float deep_cover = smoothstep(0.68, 0.96, unexp_mask);
            float cloud_opacity = mix(0.90, 0.99, mist);
            float unexp_edge = unexp_mask > 0.20 ? mix(0.025, 1.0, smoothstep(0.20, 0.34, unexp_mask)) : 0.0;
            float unexp_alpha = max(max(unexp_feathered * mix(0.76, 0.92, mist), mix(0.26, 0.52, mist)), deep_cover * cloud_opacity) * unexp_edge;

            // Delicate atmospheric haze (~0.23-0.31) for Explored tiles so landmarks remain crisp and readable.
            float exp_feathered = smoothstep(0.03, 0.90, exp_mask * 1.02 - (1.0 - mist) * 0.24);
            float exp_alpha = exp_feathered * mix(0.23, 0.31, organic) * smoothstep(0.01, 0.18, exp_mask);

            float alpha = clamp(max(unexp_alpha, exp_alpha), 0.0, 0.99);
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

    private static readonly Shader EarthCloudDeckShader = new() { Code = EarthCloudDeckFogShaderSource };
    private static readonly Shader PlanetMistShader = new() { Code = PlanetMistFogShaderSource };

    public static ShaderMaterial CreatePlanetMistMaterial(
        PlanetBodyKind bodyKind,
        float wrapPeriodX,
        PlanetVisualTheme? visualTheme = null)
    {
        float effectivePeriod = wrapPeriodX > 0.5f ? wrapPeriodX : TerrainDetailShaderFactory.DefaultPlanetWrapPeriodX;
        bool useCloudDeck = bodyKind == PlanetBodyKind.Terrestrial;
        if (useCloudDeck)
        {
            var cloudMat = new ShaderMaterial
            {
                Shader = EarthCloudDeckShader,
                RenderPriority = 2,
            };
            cloudMat.SetShaderParameter("wrap_period_x", effectivePeriod);
            cloudMat.SetShaderParameter("noise_scale", 0.145f);
            cloudMat.SetShaderParameter("wind_speed_x", 0.24f);
            cloudMat.SetShaderParameter("shader_time", 0.0f);
            bool isBioAlien = visualTheme?.Archetype == PlanetVisualArchetype.BioAlienWorld;
            bool isOcean = visualTheme?.Archetype == PlanetVisualArchetype.OceanWorld;
            ApplyEarthCloudTint(
                cloudMat,
                litColor: isBioAlien ? Color.FromHtml("#C8FAEB") : (isOcean ? Color.FromHtml("#F0FCFF") : Color.FromHtml("#F5F9FF")),
                midColor: isBioAlien ? Color.FromHtml("#8CE0CB") : (isOcean ? Color.FromHtml("#CBEFF7") : Color.FromHtml("#D4E3F3")),
                shadowColor: isBioAlien ? Color.FromHtml("#3D7A72") : (isOcean ? Color.FromHtml("#7CB8CC") : Color.FromHtml("#738CAB")),
                rimColor: isBioAlien ? Color.FromHtml("#E0FFF5") : Color.FromHtml("#FFFDF8"),
                hazeColor: isBioAlien ? Color.FromHtml("#4EA89B") : (isOcean ? Color.FromHtml("#66B8CC") : Color.FromHtml("#7FA2C9")),
                sunDirXz: new Vector2(0.72f, 0.45f));
            return cloudMat;
        }

        (Color baseCol, Color highlightCol, Color shadowCol, Color hazeTint) = visualTheme is not null
            ? (visualTheme.MistBaseColor, visualTheme.MistHighlightColor, visualTheme.MistShadowColor, visualTheme.MistHazeColor)
            : GetMistPalette(bodyKind);
        var material = new ShaderMaterial
        {
            Shader = PlanetMistShader,
            RenderPriority = 2,
        };
        material.SetShaderParameter("wrap_period_x", effectivePeriod);
        material.SetShaderParameter("noise_scale", 0.34f);
        material.SetShaderParameter("drift_speed", 0.032f);
        material.SetShaderParameter("color_base", baseCol);
        material.SetShaderParameter("color_highlight", highlightCol);
        material.SetShaderParameter("color_shadow", shadowCol);
        material.SetShaderParameter("haze_tint", hazeTint);
        return material;
    }

    public static void ApplyEarthCloudTint(
        ShaderMaterial material,
        Color litColor,
        Color midColor,
        Color shadowColor,
        Color rimColor,
        Color hazeColor,
        Vector2 sunDirXz,
        float shaderTime = 0.0f)
    {
        ArgumentNullException.ThrowIfNull(material);
        material.SetShaderParameter("cloud_lit_color", litColor);
        material.SetShaderParameter("cloud_mid_color", midColor);
        material.SetShaderParameter("cloud_shadow_color", shadowColor);
        material.SetShaderParameter("cloud_rim_color", rimColor);
        material.SetShaderParameter("haze_tint", hazeColor);
        material.SetShaderParameter("sun_dir_xz", sunDirXz);
        material.SetShaderParameter("shader_time", shaderTime);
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
