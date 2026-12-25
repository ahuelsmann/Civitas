using System.Globalization;
using Godot;

namespace Civitas.Client;

internal static partial class CelestialBodyPbrTextureFactory
{
    public const int HeroWidth = 1024;
    public const int HeroHeight = 512;
    public const int ExoticWidth = 512;
    public const int ExoticHeight = 256;
    public const int SunWidth = 512;
    public const int SunHeight = 256;
    private const int MaxCachedBodySets = 32;

    internal sealed record CelestialPbrTextureSet(
        ImageTexture Albedo,
        ImageTexture Normal,
        ImageTexture Roughness,
        ImageTexture? Emission);

    private const string PlanetPbrShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap, repeat_enable;
        uniform sampler2D roughness_tex : filter_linear_mipmap, repeat_enable;
        uniform sampler2D emission_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform float normal_scale = 1.0;
        uniform float emission_energy = 0.08;
        uniform bool has_emission_tex = false;

        void fragment()
        {
            ivec2 tex_size = textureSize(albedo_tex, 0);
            vec2 uv_dx = dFdx(UV) * vec2(tex_size);
            vec2 uv_dy = dFdy(UV) * vec2(tex_size);
            float max_axis = max(length(uv_dx), length(uv_dy));
            float half_v = min(0.49, (0.5 * exp2(min(ceil(max(0.0, log2(max(max_axis, 1.0)))), 8.0)) + 0.5) / float(tex_size.y));
            vec2 uv = vec2(UV.x, clamp(UV.y, half_v, 1.0 - half_v));
            vec3 albedo = texture(albedo_tex, uv).rgb;
            ALBEDO = albedo;
            NORMAL_MAP = texture(normal_tex, uv).rgb;
            NORMAL_MAP_DEPTH = normal_scale;
            ROUGHNESS = texture(roughness_tex, uv).g;
            SPECULAR = 0.45;
            METALLIC = 0.0;
            EMISSION = (has_emission_tex ? texture(emission_tex, uv).rgb : albedo) * emission_energy;
        }
        """;

    private const string SunCoreShaderSource = """
        shader_type spatial;
        render_mode unshaded, cull_back;

        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform float emission_energy = 2.0;

        void fragment()
        {
            ivec2 tex_size = textureSize(albedo_tex, 0);
            vec2 uv_dx = dFdx(UV) * vec2(tex_size);
            vec2 uv_dy = dFdy(UV) * vec2(tex_size);
            float max_axis = max(length(uv_dx), length(uv_dy));
            float half_v = min(0.49, (0.5 * exp2(min(ceil(max(0.0, log2(max(max_axis, 1.0)))), 8.0)) + 0.5) / float(tex_size.y));
            vec2 uv = vec2(UV.x, clamp(UV.y, half_v, 1.0 - half_v));
            ALBEDO = texture(albedo_tex, uv).rgb * emission_energy;
        }
        """;

    private static readonly Shader PlanetPbrShader = new() { Code = PlanetPbrShaderSource };
    private static readonly Shader SunCoreShader = new() { Code = SunCoreShaderSource };
    private static readonly object CacheLock = new();
    private static readonly Dictionary<(string Key, int Seed), CelestialPbrTextureSet> Cache = [];
    private static readonly LinkedList<(string Key, int Seed)> CacheLru = [];

    public static Material CreateEarthMaterial(int seed)
    {
        CelestialPbrTextureSet set = GetOrCreate("earth", seed, HeroWidth, HeroHeight, hasEmission: false, (sx, sy, sz, uSeed, _) =>
            SampleEarthTexel(sx, sy, sz, uSeed));
        return BuildPbrShaderMaterial(set, normalScale: 0.95f, emissionEnergy: 0.07f);
    }

    public static Material CreateMoonMaterial(int seed)
    {
        CelestialPbrTextureSet set = GetOrCreate("moon", seed, HeroWidth, HeroHeight, hasEmission: false, SampleMoonTexel, craterCount: 30, minCraterR: 0.036f, maxCraterR: 0.24f);
        return BuildPbrShaderMaterial(set, normalScale: 1.35f, emissionEnergy: 0.06f);
    }

    public static Material CreateOuterPlanetMaterial(int archetype, int seed, bool hasRings)
    {
        string key = string.Create(CultureInfo.InvariantCulture, $"outer_{archetype}_{(hasRings ? 1 : 0)}");
        PlanetVisualTheme? barrenTheme = archetype == 3
            ? PlanetVisualArchetypeCatalog.Resolve(null, Civitas.Core.Generation.PlanetKind.AridMars, Civitas.Core.Universe.PlanetBodyKind.Barren)
            : null;
        CelestialPbrTextureSet set = archetype switch
        {
            1 => GetOrCreate(key, seed, HeroWidth, HeroHeight, hasEmission: false, SampleMarsTexel, craterCount: 22, minCraterR: 0.032f, maxCraterR: 0.18f),
            3 => GetOrCreate(key, seed, HeroWidth, HeroHeight, hasEmission: false, (sx, sy, sz, uSeed, craters) =>
                SampleExoticThemeTexel(sx, sy, sz, uSeed, barrenTheme!, craters),
                craterCount: 28, minCraterR: 0.032f, maxCraterR: 0.22f),
            4 => GetOrCreate(key, seed, HeroWidth, HeroHeight, hasEmission: false, (sx, sy, sz, uSeed, _) =>
                SampleVenusTexel(sx, sy, sz, uSeed)),
            _ => GetOrCreate(key, seed, HeroWidth, HeroHeight, hasEmission: false, (sx, sy, sz, uSeed, _) =>
                SampleGasOrIceGiantTexel(sx, sy, sz, uSeed, archetype, hasRings)),
        };

        float normalScale = archetype switch
        {
            1 => 1.05f,
            3 => 1.30f,
            4 => 0.45f,
            _ => 0.30f,
        };
        return BuildPbrShaderMaterial(set, normalScale: normalScale, emissionEnergy: 0.08f);
    }

    public static Material CreateExoticPlanetMaterial(PlanetVisualTheme theme, int seed)
    {
        ArgumentNullException.ThrowIfNull(theme);
        bool hasSelfEmission = theme.SphereMode is SphereShaderMode.LavaMagma or SphereShaderMode.VolcanicIo or SphereShaderMode.BioAlien or SphereShaderMode.CryoIceRifts or SphereShaderMode.CrystalSulfur;
        int craterCount = theme.SphereMode is SphereShaderMode.DesertMars or SphereShaderMode.BasaltCrater or SphereShaderMode.BarrenMercury ? 40 : 0;
        string key = string.Create(CultureInfo.InvariantCulture, $"exotic_{theme.Archetype}_{theme.SphereMode}");
        CelestialPbrTextureSet set = GetOrCreate(
            key,
            seed,
            ExoticWidth,
            ExoticHeight,
            hasEmission: hasSelfEmission,
            (sx, sy, sz, uSeed, craters) => SampleExoticThemeTexel(sx, sy, sz, uSeed, theme, craters),
            craterCount: craterCount,
            minCraterR: 0.030f,
            maxCraterR: 0.22f);

        float normalScale = theme.SphereMode switch
        {
            SphereShaderMode.GasBands => 0.30f,
            SphereShaderMode.BasaltCrater or SphereShaderMode.BarrenMercury or SphereShaderMode.DesertMars => 1.20f,
            SphereShaderMode.CrystalSulfur or SphereShaderMode.LavaMagma => 1.05f,
            _ => 0.85f,
        };
        return BuildPbrShaderMaterial(
            set,
            normalScale: normalScale,
            emissionEnergy: hasSelfEmission ? 1.05f : 0.08f);
    }

    public static Material CreateSunMaterial(
        Color warm,
        Color mid,
        Color bright,
        float emissionEnergy,
        int seed)
    {
        string key = string.Create(CultureInfo.InvariantCulture, $"sun_{warm.ToRgba32():X8}_{mid.ToRgba32():X8}");
        CelestialPbrTextureSet set = GetOrCreate(
            key,
            seed,
            SunWidth,
            SunHeight,
            hasEmission: false,
            (sx, sy, sz, uSeed, _) => SampleSunTexel(sx, sy, sz, uSeed, warm, mid, bright));

        var mat = new ShaderMaterial { Shader = SunCoreShader };
        mat.SetShaderParameter("albedo_tex", set.Albedo);
        mat.SetShaderParameter("emission_energy", Math.Clamp(emissionEnergy, 1.0f, 3.2f));
        return mat;
    }

    public static void DisposeAll()
    {
        lock (CacheLock)
        {
            foreach (CelestialPbrTextureSet set in Cache.Values)
            {
                DisposeSet(set);
            }

            Cache.Clear();
            CacheLru.Clear();
        }
    }

    private static ShaderMaterial BuildPbrShaderMaterial(
        CelestialPbrTextureSet set,
        float normalScale,
        float emissionEnergy)
    {
        var mat = new ShaderMaterial { Shader = PlanetPbrShader };
        mat.SetShaderParameter("albedo_tex", set.Albedo);
        mat.SetShaderParameter("normal_tex", set.Normal);
        mat.SetShaderParameter("roughness_tex", set.Roughness);
        mat.SetShaderParameter("normal_scale", normalScale);
        mat.SetShaderParameter("emission_energy", emissionEnergy);
        if (set.Emission is not null)
        {
            mat.SetShaderParameter("emission_tex", set.Emission);
            mat.SetShaderParameter("has_emission_tex", true);
        }
        else
        {
            mat.SetShaderParameter("emission_tex", set.Albedo);
            mat.SetShaderParameter("has_emission_tex", false);
        }

        return mat;
    }

    private static CelestialPbrTextureSet GetOrCreate(
        string key,
        int seed,
        int width,
        int height,
        bool hasEmission,
        Func<float, float, float, uint, CraterSpec[], BodyTexel> sampler,
        int craterCount = 0,
        float minCraterR = 0.04f,
        float maxCraterR = 0.22f)
    {
        var cacheKey = (key, seed);
        lock (CacheLock)
        {
            if (Cache.TryGetValue(cacheKey, out CelestialPbrTextureSet? existing))
            {
                _ = CacheLru.Remove(cacheKey);
                CacheLru.AddLast(cacheKey);
                return existing;
            }
        }

        uint uSeed = unchecked((uint)seed) | 1u;
        CraterSpec[] craters = craterCount > 0
            ? BuildDeterministicCraters(craterCount, uSeed ^ 0x4352_4154u, minCraterR, maxCraterR)
            : [];

        int pixelCount = width * height;
        var heightField = new float[pixelCount];
        var albedoBytes = new byte[pixelCount * 3];
        var roughnessBytes = new byte[pixelCount * 3];
        var normalBytes = new byte[pixelCount * 3];
        byte[]? emissionBytes = hasEmission ? new byte[pixelCount * 3] : null;

        Parallel.For(0, height, py =>
        {
            float v = py / (float)(height - 1);
            float phi = v * MathF.PI;
            float sinPhi = MathF.Sin(phi);
            float cosPhi = MathF.Cos(phi);
            CraterSpec[] rowCraters = FilterCratersForRow(craters, cosPhi);
            int rowOffset = py * width;

            for (int px = 0; px < width; px++)
            {
                float u = (px + 0.5f) / width;
                float theta = u * MathF.Tau;
                float sx = sinPhi * MathF.Cos(theta);
                float sy = cosPhi;
                float sz = sinPhi * MathF.Sin(theta);

                BodyTexel sample = sampler(sx, sy, sz, uSeed, rowCraters);
                int idx = rowOffset + px;
                int rgb = idx * 3;
                heightField[idx] = sample.Height;

                albedoBytes[rgb] = ToByte(sample.Albedo.R);
                albedoBytes[rgb + 1] = ToByte(sample.Albedo.G);
                albedoBytes[rgb + 2] = ToByte(sample.Albedo.B);

                byte rByte = ToByte(sample.Roughness);
                roughnessBytes[rgb] = rByte;
                roughnessBytes[rgb + 1] = rByte;
                roughnessBytes[rgb + 2] = rByte;

                if (emissionBytes is not null)
                {
                    emissionBytes[rgb] = ToByte(sample.Emission.R);
                    emissionBytes[rgb + 1] = ToByte(sample.Emission.G);
                    emissionBytes[rgb + 2] = ToByte(sample.Emission.B);
                }
            }
        });

        BakeEquirectangularNormalMap(heightField, width, height, normalStrength: 9.5f, normalBytes);

        ImageTexture albedoTex = CreateMipmappedTexture(width, height, albedoBytes);
        ImageTexture normalTex = CreateMipmappedTexture(width, height, normalBytes);
        ImageTexture roughnessTex = CreateMipmappedTexture(width, height, roughnessBytes);
        ImageTexture? emissionTex = emissionBytes is not null
            ? CreateMipmappedTexture(width, height, emissionBytes)
            : null;

        var created = new CelestialPbrTextureSet(albedoTex, normalTex, roughnessTex, emissionTex);
        lock (CacheLock)
        {
            if (Cache.TryGetValue(cacheKey, out CelestialPbrTextureSet? raced))
            {
                DisposeSet(created);
                _ = CacheLru.Remove(cacheKey);
                CacheLru.AddLast(cacheKey);
                return raced;
            }

            Cache[cacheKey] = created;
            CacheLru.AddLast(cacheKey);
            while (Cache.Count > MaxCachedBodySets && CacheLru.First is { } oldest)
            {
                (string Key, int Seed) evictKey = oldest.Value;
                CacheLru.RemoveFirst();
                if (Cache.Remove(evictKey, out CelestialPbrTextureSet? evicted))
                {
                    DisposeSet(evicted);
                }
            }

            return created;
        }
    }

    private static void DisposeSet(CelestialPbrTextureSet set)
    {
        set.Albedo.Dispose();
        set.Normal.Dispose();
        set.Roughness.Dispose();
        set.Emission?.Dispose();
    }

    private static void BakeEquirectangularNormalMap(
        float[] heightField,
        int width,
        int height,
        float normalStrength,
        byte[] outputRgb)
    {
        Parallel.For(0, height, py =>
        {
            int ym = Math.Max(0, py - 1);
            int yp = Math.Min(height - 1, py + 1);
            float v = py / (float)(height - 1);
            float sinPhi = MathF.Max(0.24f, MathF.Sin(v * MathF.PI));
            float horizScale = normalStrength / sinPhi;

            int rowOffset = py * width;
            int rowYm = ym * width;
            int rowYp = yp * width;

            for (int px = 0; px < width; px++)
            {
                int xm = px == 0 ? width - 1 : px - 1;
                int xp = px == width - 1 ? 0 : px + 1;

                float dx = (heightField[rowOffset + xp] - heightField[rowOffset + xm]) * horizScale;
                float dy = (heightField[rowYp + px] - heightField[rowYm + px]) * normalStrength;

                // Godot SphereMesh bitangent points toward decreasing V (northward), so +Y normal maps to +dy.
                float nx = -dx;
                float ny = dy;
                float nz = 1.0f;
                float invLen = 1.0f / MathF.Sqrt((nx * nx) + (ny * ny) + (nz * nz));

                int rgbIdx = (rowOffset + px) * 3;
                outputRgb[rgbIdx] = ToByte((nx * invLen * 0.5f) + 0.5f);
                outputRgb[rgbIdx + 1] = ToByte((ny * invLen * 0.5f) + 0.5f);
                outputRgb[rgbIdx + 2] = ToByte((nz * invLen * 0.5f) + 0.5f);
            }
        });
    }

    private static ImageTexture CreateMipmappedTexture(int width, int height, byte[] rgbData)
    {
        using Image image = Image.CreateFromData(width, height, useMipmaps: false, Image.Format.Rgb8, rgbData);
        _ = image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static byte ToByte(float value) =>
        (byte)Math.Clamp((int)MathF.Round(value * 255.0f), 0, 255);
}
