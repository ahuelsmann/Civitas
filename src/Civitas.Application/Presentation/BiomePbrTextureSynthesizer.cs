namespace Civitas.Application.Presentation;

/// <summary>
/// Per-biome procedural PBR texture array layer indices shared between pure texture synthesis,
/// continuous terrain vertex weighting, and the terrain detail shader.
/// </summary>
public enum BiomePbrLayer
{
    Grassland = 0,
    Plains = 1,
    Desert = 2,
    JungleFloor = 3,
    SnowIce = 4,
    Rocky = 5,
    MarsRegolith = 6,
    LunarRegolith = 7,
    LunarMare = 8,
    VolcanicLava = 9,
    CrystalTerrain = 10,
    BioAlienFloor = 11,
}

/// <summary>
/// Deterministic, seamlessly tileable RGB8 PBR texture buffers for a single <see cref="BiomePbrLayer"/>.
/// <para>
/// <see cref="SurfacePropsRgb"/> packs roughness (R), crystal/quartz sparkle mask (G), and micro-AO (B).
/// </para>
/// </summary>
public sealed class BiomePbrTextureData
{
    private readonly byte[] _albedoRgb;
    private readonly byte[] _normalRgb;
    private readonly byte[] _surfacePropsRgb;

    internal BiomePbrTextureData(
        BiomePbrLayer layer,
        int size,
        byte[] albedoRgb,
        byte[] normalRgb,
        byte[] surfacePropsRgb)
    {
        Layer = layer;
        Size = size;
        _albedoRgb = albedoRgb;
        _normalRgb = normalRgb;
        _surfacePropsRgb = surfacePropsRgb;
    }

    /// <summary>Gets the biome layer this texture set represents.</summary>
    public BiomePbrLayer Layer { get; }

    /// <summary>Gets the square texture resolution in pixels.</summary>
    public int Size { get; }

    /// <summary>Gets the neutral-centered micro-albedo grain buffer (RGB8, <c>Size * Size * 3</c> bytes).</summary>
    public ReadOnlyMemory<byte> AlbedoRgb => _albedoRgb;

    /// <summary>Gets the tangent-space normal map buffer (RGB8, <c>Size * Size * 3</c> bytes).</summary>
    public ReadOnlyMemory<byte> NormalRgb => _normalRgb;

    /// <summary>
    /// Gets the packed PBR surface property buffer (RGB8, <c>Size * Size * 3</c> bytes):
    /// R = roughness, G = crystal/quartz sparkle mask, B = micro-ambient-occlusion.
    /// </summary>
    public ReadOnlyMemory<byte> SurfacePropsRgb => _surfacePropsRgb;
}

/// <summary>
/// Generates deterministic, seamlessly tileable per-biome PBR surface texture sets
/// (albedo grain, tangent-space normal map, and packed roughness/sparkle/AO properties)
/// using parallelized pure-byte synthesis with zero engine dependencies.
/// </summary>
public static partial class BiomePbrTextureSynthesizer
{
    public const int DefaultTextureSize = 256;
    public const int MinimumTextureSize = 8;
    public const int MaximumTextureSize = 4096;
    public const int LayerCount = 12;

    private readonly record struct BiomeSample(
        float Height,
        float AlbedoR,
        float AlbedoG,
        float AlbedoB,
        float Roughness,
        float Sparkle,
        float MicroAo);

    /// <summary>
    /// Generates all <see cref="LayerCount"/> biome PBR texture sets in index order (<c>0..8</c>).
    /// </summary>
    public static IReadOnlyList<BiomePbrTextureData> GenerateAllLayers(int size = DefaultTextureSize)
    {
        if (size is < MinimumTextureSize or > MaximumTextureSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size),
                size,
                $"Texture size must be between {MinimumTextureSize} and {MaximumTextureSize} pixels.");
        }

        var results = new BiomePbrTextureData[LayerCount];
        Parallel.For(0, LayerCount, i =>
        {
            results[i] = GenerateLayer((BiomePbrLayer)i, size);
        });

        return results;
    }

    /// <summary>
    /// Generates a deterministic, seamlessly tileable PBR texture set for <paramref name="layer"/>.
    /// </summary>
    public static BiomePbrTextureData GenerateLayer(BiomePbrLayer layer, int size = DefaultTextureSize)
    {
        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), layer, "BiomePbrLayer must be a defined enum value.");
        }

        if (size is < MinimumTextureSize or > MaximumTextureSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size),
                size,
                $"Texture size must be between {MinimumTextureSize} and {MaximumTextureSize} pixels.");
        }

        int pixelCount = size * size;
        var heightField = new float[pixelCount];
        var albedoRgb = new byte[pixelCount * 3];
        var normalRgb = new byte[pixelCount * 3];
        var surfacePropsRgb = new byte[pixelCount * 3];

        Parallel.For(0, size, y =>
        {
            float v = y / (float)size;
            int rowOffset = y * size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                BiomeSample sample = SampleBiomeTexel(layer, u, v, x, y, size);

                int idx = rowOffset + x;
                int rgbIdx = idx * 3;
                heightField[idx] = sample.Height;

                albedoRgb[rgbIdx] = ToByte(sample.AlbedoR);
                albedoRgb[rgbIdx + 1] = ToByte(sample.AlbedoG);
                albedoRgb[rgbIdx + 2] = ToByte(sample.AlbedoB);

                surfacePropsRgb[rgbIdx] = ToByte(sample.Roughness);
                surfacePropsRgb[rgbIdx + 1] = ToByte(sample.Sparkle);
                surfacePropsRgb[rgbIdx + 2] = ToByte(sample.MicroAo);
            }
        });

        float normalStrength = ResolveNormalStrength(layer);
        BakeNormalMapBytes(heightField, size, normalStrength, normalRgb);

        return new BiomePbrTextureData(layer, size, albedoRgb, normalRgb, surfacePropsRgb);
    }

    private static void BakeNormalMapBytes(
        float[] heightField,
        int size,
        float normalStrength,
        byte[] outputRgb)
    {
        Parallel.For(0, size, y =>
        {
            int ym = (y - 1 + size) % size;
            int yp = (y + 1) % size;
            int rowOffset = y * size;
            int rowYm = ym * size;
            int rowYp = yp * size;

            for (int x = 0; x < size; x++)
            {
                int xm = (x - 1 + size) % size;
                int xp = (x + 1) % size;

                float dx = (heightField[rowOffset + xp] - heightField[rowOffset + xm]) * normalStrength;
                float dy = (heightField[rowYp + x] - heightField[rowYm + x]) * normalStrength;

                float nx = -dx;
                float ny = -dy;
                float nz = 1.0f;
                float invLen = 1.0f / MathF.Sqrt((nx * nx) + (ny * ny) + (nz * nz));

                int rgbIdx = (rowOffset + x) * 3;
                outputRgb[rgbIdx] = ToByte((nx * invLen * 0.5f) + 0.5f);
                outputRgb[rgbIdx + 1] = ToByte((ny * invLen * 0.5f) + 0.5f);
                outputRgb[rgbIdx + 2] = ToByte((nz * invLen * 0.5f) + 0.5f);
            }
        });
    }

    private static byte ToByte(float value) =>
        (byte)Math.Clamp((int)MathF.Round(value * 255.0f), 0, 255);
}
