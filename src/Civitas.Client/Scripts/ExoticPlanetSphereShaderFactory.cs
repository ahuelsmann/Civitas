using Godot;

namespace Civitas.Client;

/// <summary>
/// Procedural 3D object-space sphere and planetary-ring shaders for StarSystem celestial bodies,
/// giving each planet and moon archetype unmistakable continents, magma rifts, cryo-fractures,
/// crystal facets, bioluminescence, or turbulent zonal storm bands.
/// </summary>
internal static class ExoticPlanetSphereShaderFactory
{
    private const string PlanetSphereShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform int planet_mode = 0;
        uniform float seed_phase = 0.0;
        uniform vec3 primary_color : source_color = vec3(0.12, 0.45, 0.85);
        uniform vec3 secondary_color : source_color = vec3(0.20, 0.72, 0.38);
        uniform vec3 accent_color : source_color = vec3(0.95, 0.98, 1.00);
        uniform vec3 glow_color : source_color = vec3(0.20, 0.85, 0.98);
        uniform vec3 sun_direction = vec3(0.65, 0.52, 0.55);
        uniform float storm_spot_strength = 0.72;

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
            float amp = 0.52;
            for (int i = 0; i < 4; i++)
            {
                sum += amp * noise3d(p);
                p = p * 2.09 + vec3(7.3, 13.1, 5.7);
                amp *= 0.48;
            }
            return sum;
        }

        float ridged4(vec3 p)
        {
            float sum = 0.0;
            float amp = 0.52;
            for (int i = 0; i < 4; i++)
            {
                float r = 1.0 - abs(noise3d(p) * 2.0 - 1.0);
                sum += amp * r * r;
                p = p * 2.13 + vec3(5.1, 11.7, 3.9);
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
            vec3 n = normalize(v_local_pos);
            vec3 sp = n + vec3(seed_phase, seed_phase * 0.61, -seed_phase * 0.37);
            float macro = fbm4(sp * 2.8);
            float detail = fbm4(sp * 6.4 + vec3(3.1, 7.9, 1.7));
            float ridge = ridged4(sp * 4.2);

            vec3 albedo = primary_color;
            vec3 emission = vec3(0.0);
            float rough = 0.72;
            float spec = 0.25;

            if (planet_mode == 0)
            {
                // Turbulent banded gas / ice giant + anticyclonic Great Spot vortex.
                float swirl = (macro - 0.5) * 0.65 + (detail - 0.5) * 0.24;
                float band = 0.5 + 0.5 * sin((n.y * 17.5) + swirl * 4.5);
                float fine_band = 0.5 + 0.5 * cos((n.y * 34.0) - swirl * 3.0);
                albedo = mix(accent_color, secondary_color, smoothstep(0.18, 0.56, band));
                albedo = mix(albedo, primary_color, smoothstep(0.48, 0.88, band * 0.72 + fine_band * 0.28));

                vec3 spot_dir = normalize(vec3(0.76, -0.24, 0.60));
                float spot_d = distance(n, spot_dir);
                float spot = 1.0 - smoothstep(0.08, 0.28, spot_d);
                albedo = mix(albedo, glow_color, spot * storm_spot_strength);
                rough = 0.54;
            }
            else if (planet_mode == 1)
            {
                // Rusty desert / Martian craters & polar cap.
                float plains = clamp(macro * 0.68 + detail * 0.32, 0.0, 1.0);
                albedo = mix(secondary_color, primary_color, smoothstep(0.32, 0.72, plains));
                albedo = mix(albedo, accent_color, smoothstep(0.76, 0.90, abs(n.y) + (detail - 0.5) * 0.08));
                rough = 0.88;
            }
            else if (planet_mode == 2)
            {
                // Ocean Archipelago: cerulean deep, turquoise coral shallows, emerald islands, polar ice.
                float height_v = macro * 0.65 + detail * 0.35;
                float is_land = smoothstep(0.51, 0.58, height_v);
                float shallow = smoothstep(0.42, 0.52, height_v);
                vec3 sea = mix(primary_color, glow_color, shallow * 0.85);
                vec3 land = mix(secondary_color, secondary_color * 0.72, smoothstep(0.58, 0.82, height_v));
                albedo = mix(sea, land, is_land);
                float polar = smoothstep(0.79, 0.90, abs(n.y) + (detail - 0.5) * 0.08);
                albedo = mix(albedo, accent_color, polar);
                rough = mix(0.26, 0.74, is_land);
                spec = mix(0.62, 0.22, is_land);
            }
            else if (planet_mode == 3)
            {
                // Molten Lava World: obsidian crust + glowing glowing magma rifts & seas.
                float crust = smoothstep(0.36, 0.56, macro);
                float crack = smoothstep(0.58, 0.86, ridge);
                float lava_mask = max(1.0 - crust, crack * 0.90);
                vec3 rock = mix(primary_color, secondary_color, smoothstep(0.45, 0.85, detail));
                vec3 magma = mix(accent_color, glow_color, smoothstep(0.52, 0.92, detail + crack * 0.35));
                albedo = mix(rock, magma, lava_mask);
                float pulse = 0.82 + 0.18 * sin(TIME * 2.1 + macro * 9.0);
                emission = magma * lava_mask * 1.45 * pulse;
                rough = mix(0.32, 0.84, crust);
            }
            else if (planet_mode == 4)
            {
                // Cryo / Europa Ice World & Ice Moon: bright frost + sharp sapphire cryo-fracture lines.
                float rift_a = 1.0 - smoothstep(0.02, 0.14, abs(sin(n.x * 5.2 + n.y * 4.8 + macro * 2.6)));
                float rift_b = 1.0 - smoothstep(0.02, 0.12, abs(cos(n.z * 6.0 - n.y * 4.1 + detail * 2.4)));
                float fracture = clamp(max(rift_a, rift_b), 0.0, 1.0);
                vec3 sheet = mix(secondary_color, primary_color, smoothstep(0.32, 0.74, macro));
                albedo = mix(sheet, accent_color, fracture * 0.90);
                emission = glow_color * fracture * 0.42;
                rough = mix(0.28, 0.44, fracture);
                spec = 0.68;
            }
            else if (planet_mode == 5)
            {
                // Crystal / Sulfur World: golden sulfur dunes + glittering violet crystal ridges.
                float crystal_belt = smoothstep(0.46, 0.78, ridge * 0.68 + detail * 0.32);
                vec3 dunes = mix(primary_color, accent_color * 0.85, smoothstep(0.30, 0.78, macro));
                vec3 crystal = mix(secondary_color, glow_color, smoothstep(0.52, 0.92, detail + ridge * 0.25));
                albedo = mix(dunes, crystal, crystal_belt);
                emission = glow_color * crystal_belt * 0.35;
                rough = mix(0.76, 0.22, crystal_belt);
                spec = mix(0.24, 0.85, crystal_belt);
            }
            else if (planet_mode == 6)
            {
                // Bio-Alien World: deep teal seas + emerald jungle + pulsing bioluminescent clearings.
                float continent = smoothstep(0.44, 0.54, macro);
                float bio_spots = smoothstep(0.62, 0.84, detail) * continent;
                vec3 sea = mix(primary_color, glow_color * 0.85, smoothstep(0.32, 0.46, macro));
                vec3 jungle = mix(secondary_color * 0.72, secondary_color, smoothstep(0.48, 0.82, detail));
                albedo = mix(sea, jungle, continent);
                albedo = mix(albedo, accent_color, bio_spots * 0.82);
                float pulse = 0.78 + 0.22 * sin(TIME * 1.8 + detail * 10.0);
                emission = glow_color * (bio_spots * 1.15 + (1.0 - continent) * 0.14) * pulse;
                rough = mix(0.30, 0.72, continent);
            }
            else if (planet_mode == 7)
            {
                // Volcanic Io Moon: vivid sulfur yellow crust + glowing orange magma calderas.
                float caldera = smoothstep(0.68, 0.88, ridge * 0.55 + detail * 0.45);
                vec3 sulfur = mix(secondary_color, primary_color, smoothstep(0.30, 0.74, macro));
                vec3 magma = mix(accent_color, glow_color, detail);
                albedo = mix(sulfur, magma, caldera);
                emission = accent_color * caldera * 1.35;
                rough = 0.78;
            }
            else
            {
                // Basalt Crater Moon & Barren Mercury: dark basalt maria + bright crater rims.
                float mare = smoothstep(0.36, 0.62, macro);
                float craters = smoothstep(0.66, 0.86, ridge);
                albedo = mix(secondary_color, primary_color, mare);
                albedo = mix(albedo, accent_color, craters * 0.65);
                rough = 0.90;
                spec = 0.16;
            }

            float ndotl = clamp(dot(normalize(v_world_normal), normalize(sun_direction)) * 0.5 + 0.56, 0.16, 1.0);
            ALBEDO = clamp(albedo, vec3(0.02), vec3(0.95));
            ROUGHNESS = rough;
            METALLIC = 0.0;
            SPECULAR = spec;
            EMISSION = (emission + albedo * 0.18) * ndotl;
        }
        """;

    private const string PlanetaryRingShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, blend_mix;

        uniform vec3 ring_color_a : source_color = vec3(0.95, 0.90, 0.75);
        uniform vec3 ring_color_b : source_color = vec3(0.70, 0.45, 0.22);
        uniform float inner_radius = 1.24;
        uniform float outer_radius = 2.26;
        uniform float ring_opacity = 1.0;

        varying vec3 v_local_pos;

        void vertex()
        {
            v_local_pos = VERTEX;
        }

        void fragment()
        {
            float r = length(v_local_pos.xz);
            float t = clamp((r - inner_radius) / max(outer_radius - inner_radius, 0.01), 0.0, 1.0);
            float cassini = smoothstep(0.03, 0.09, abs(t - 0.62));
            float subgap = smoothstep(0.015, 0.05, abs(t - 0.28));
            float bands = 0.5 + 0.5 * sin(t * 36.0) * 0.65 + 0.35 * cos(t * 74.0);
            float edge_fade = smoothstep(0.0, 0.10, t) * (1.0 - smoothstep(0.86, 1.0, t));
            float alpha = clamp((0.28 + 0.58 * bands) * cassini * subgap * edge_fade * ring_opacity, 0.0, 0.86);
            if (alpha <= 0.01)
            {
                discard;
            }

            ALBEDO = mix(ring_color_b, ring_color_a, bands);
            ALPHA = alpha;
        }
        """;

    private static readonly Shader PlanetSphereShader = new() { Code = PlanetSphereShaderSource };
    private static readonly Shader PlanetaryRingShader = new() { Code = PlanetaryRingShaderSource };

    public static ShaderMaterial CreatePlanetSphereMaterial(PlanetVisualTheme theme, int seed)
    {
        ArgumentNullException.ThrowIfNull(theme);
        var mat = new ShaderMaterial { Shader = PlanetSphereShader };
        mat.SetShaderParameter("planet_mode", (int)theme.SphereMode);
        mat.SetShaderParameter("seed_phase", (seed & 0xFF) * 0.047f);
        mat.SetShaderParameter("primary_color", theme.SpherePrimary);
        mat.SetShaderParameter("secondary_color", theme.SphereSecondary);
        mat.SetShaderParameter("accent_color", theme.SphereAccent);
        mat.SetShaderParameter("glow_color", theme.SphereGlow);
        mat.SetShaderParameter("storm_spot_strength", theme.StormSpotStrength);
        return mat;
    }

    public static ShaderMaterial CreatePlanetaryRingMaterial(
        Color ringColorA,
        Color ringColorB,
        float innerRadius,
        float outerRadius,
        float ringOpacity = 1.0f)
    {
        var mat = new ShaderMaterial { Shader = PlanetaryRingShader, RenderPriority = 1 };
        mat.SetShaderParameter("ring_color_a", ringColorA);
        mat.SetShaderParameter("ring_color_b", ringColorB);
        mat.SetShaderParameter("inner_radius", innerRadius);
        mat.SetShaderParameter("outer_radius", outerRadius);
        mat.SetShaderParameter("ring_opacity", ringOpacity);
        return mat;
    }
}
