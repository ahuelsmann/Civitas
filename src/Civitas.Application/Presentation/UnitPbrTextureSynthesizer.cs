namespace Civitas.Application.Presentation;

/// <summary>
/// Distinct physically-based material archetypes synthesized for 3D units, vehicles,
/// structures, and equipment props.
/// </summary>
public enum UnitMaterialClass
{
    WeatheredWood = 0,
    WovenCanvas = 1,
    ForgedSteel = 2,
    ArmoredHull = 3,
    StealthComposite = 4,
    UniformCloth = 5,
    BrushedBrass = 6,
    CarvedStone = 7,
}

/// <summary>
/// Deterministic, seamlessly tileable RGB8 PBR texture buffers for a single <see cref="UnitMaterialClass"/>.
/// <para>
/// <see cref="OrmRgb"/> uses glTF 2.0 channel packing:
/// <c>R</c> = Micro-Ambient Occlusion, <c>G</c> = Roughness, <c>B</c> = Metallic.
/// </para>
/// </summary>
public sealed class UnitPbrTextureData
{
    private readonly byte[] _albedoRgb;
    private readonly byte[] _normalRgb;
    private readonly byte[] _ormRgb;

    internal UnitPbrTextureData(
        UnitMaterialClass materialClass,
        int size,
        byte[] albedoRgb,
        byte[] normalRgb,
        byte[] ormRgb)
    {
        MaterialClass = materialClass;
        Size = size;
        _albedoRgb = albedoRgb;
        _normalRgb = normalRgb;
        _ormRgb = ormRgb;
    }

    /// <summary>Gets the material class this texture set represents.</summary>
    public UnitMaterialClass MaterialClass { get; }

    /// <summary>Gets the square texture resolution in pixels.</summary>
    public int Size { get; }

    /// <summary>Gets the micro-albedo detail buffer (RGB8, <c>Size * Size * 3</c> bytes).</summary>
    public ReadOnlyMemory<byte> AlbedoRgb => _albedoRgb;

    /// <summary>Gets the tangent-space normal map buffer (RGB8, <c>Size * Size * 3</c> bytes).</summary>
    public ReadOnlyMemory<byte> NormalRgb => _normalRgb;

    /// <summary>
    /// Gets the glTF-packed ORM surface property buffer (RGB8, <c>Size * Size * 3</c> bytes):
    /// R = Micro-AO, G = Roughness, B = Metallic.
    /// </summary>
    public ReadOnlyMemory<byte> OrmRgb => _ormRgb;
}

/// <summary>
/// Pure-C# deterministic synthesizer for seamlessly tileable unit and miniature PBR textures
/// (Albedo detail, tangent-space Normal, and packed AO/Roughness/Metallic ORM maps)
/// with zero engine dependencies.
/// </summary>
public static partial class UnitPbrTextureSynthesizer
{
    public const int DefaultTextureSize = 256;
    public const int MinimumTextureSize = 8;
    public const int MaximumTextureSize = 4096;
    public const int MaterialClassCount = 8;

    private readonly record struct UnitTexelSample(
        float Height,
        float AlbedoR,
        float AlbedoG,
        float AlbedoB,
        float MicroAo,
        float Roughness,
        float Metallic);

    /// <summary>
    /// Generates all <see cref="MaterialClassCount"/> unit PBR texture sets in enum order (<c>0..7</c>).
    /// </summary>
    public static IReadOnlyList<UnitPbrTextureData> GenerateAllClasses(
        int size = DefaultTextureSize,
        CancellationToken cancellationToken = default)
    {
        ValidateSize(size);
        cancellationToken.ThrowIfCancellationRequested();

        var results = new UnitPbrTextureData[MaterialClassCount];
        Parallel.For(
            0,
            MaterialClassCount,
            new ParallelOptions { CancellationToken = cancellationToken },
            i => results[i] = GenerateMaterial((UnitMaterialClass)i, size, cancellationToken));

        return results;
    }

    /// <summary>
    /// Generates a deterministic, seamlessly tileable PBR texture set for <paramref name="materialClass"/>.
    /// </summary>
    public static UnitPbrTextureData GenerateMaterial(
        UnitMaterialClass materialClass,
        int size = DefaultTextureSize,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(materialClass))
        {
            throw new ArgumentOutOfRangeException(
                nameof(materialClass),
                materialClass,
                "UnitMaterialClass must be a defined enum value.");
        }

        ValidateSize(size);
        cancellationToken.ThrowIfCancellationRequested();

        int pixelCount = size * size;
        var heightField = new float[pixelCount];
        var albedoRgb = new byte[pixelCount * 3];
        var normalRgb = new byte[pixelCount * 3];
        var ormRgb = new byte[pixelCount * 3];

        Parallel.For(0, size, new ParallelOptions { CancellationToken = cancellationToken }, y =>
        {
            float v = y / (float)size;
            int rowOffset = y * size;
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                UnitTexelSample sample = SampleMaterialTexel(materialClass, u, v);

                int idx = rowOffset + x;
                int rgbIdx = idx * 3;
                heightField[idx] = sample.Height;

                albedoRgb[rgbIdx] = ToByte(sample.AlbedoR);
                albedoRgb[rgbIdx + 1] = ToByte(sample.AlbedoG);
                albedoRgb[rgbIdx + 2] = ToByte(sample.AlbedoB);

                ormRgb[rgbIdx] = ToByte(sample.MicroAo);
                ormRgb[rgbIdx + 1] = ToByte(sample.Roughness);
                ormRgb[rgbIdx + 2] = ToByte(sample.Metallic);
            }
        });

        float normalStrength = ResolveNormalStrength(materialClass);
        BakeNormalMapBytes(heightField, size, normalStrength, normalRgb, cancellationToken);

        return new UnitPbrTextureData(materialClass, size, albedoRgb, normalRgb, ormRgb);
    }

    private static void ValidateSize(int size)
    {
        if (size is < MinimumTextureSize or > MaximumTextureSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size),
                size,
                $"Texture size must be between {MinimumTextureSize} and {MaximumTextureSize} pixels.");
        }
    }

    private static void BakeNormalMapBytes(
        float[] heightField,
        int size,
        float normalStrength,
        byte[] outputRgb,
        CancellationToken cancellationToken)
    {
        bool useFixedUvStep = size > DefaultTextureSize;
        float texelStep = useFixedUvStep ? size / (float)DefaultTextureSize : 1.0f;

        Parallel.For(0, size, new ParallelOptions { CancellationToken = cancellationToken }, y =>
        {
            int rowOffset = y * size;
            for (int x = 0; x < size; x++)
            {
                float hL;
                float hR;
                float hD;
                float hU;
                if (!useFixedUvStep)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;
                    int ym = (y - 1 + size) % size;
                    int yp = (y + 1) % size;
                    hL = heightField[rowOffset + xm];
                    hR = heightField[rowOffset + xp];
                    hD = heightField[(ym * size) + x];
                    hU = heightField[(yp * size) + x];
                }
                else
                {
                    hL = SampleHeightWrapped(heightField, size, x - texelStep, y);
                    hR = SampleHeightWrapped(heightField, size, x + texelStep, y);
                    hD = SampleHeightWrapped(heightField, size, x, y - texelStep);
                    hU = SampleHeightWrapped(heightField, size, x, y + texelStep);
                }

                float dx = (hR - hL) * normalStrength;
                float dy = (hU - hD) * normalStrength;

                float nx = -dx;
                float ny = -dy;
                const float nz = 1.0f;
                float invLen = 1.0f / MathF.Sqrt((nx * nx) + (ny * ny) + (nz * nz));

                int rgbIdx = (rowOffset + x) * 3;
                outputRgb[rgbIdx] = ToByte((nx * invLen * 0.5f) + 0.5f);
                outputRgb[rgbIdx + 1] = ToByte((ny * invLen * 0.5f) + 0.5f);
                outputRgb[rgbIdx + 2] = ToByte((nz * invLen * 0.5f) + 0.5f);
            }
        });
    }

    private static float SampleHeightWrapped(float[] heightField, int size, float x, float y)
    {
        float wx = x - (MathF.Floor(x / size) * size);
        float wy = y - (MathF.Floor(y / size) * size);
        int x0 = Mod((int)MathF.Floor(wx), size);
        int y0 = Mod((int)MathF.Floor(wy), size);
        int x1 = (x0 + 1) % size;
        int y1 = (y0 + 1) % size;

        float fx = wx - MathF.Floor(wx);
        float fy = wy - MathF.Floor(wy);
        float h00 = heightField[(y0 * size) + x0];
        float h10 = heightField[(y0 * size) + x1];
        float h01 = heightField[(y1 * size) + x0];
        float h11 = heightField[(y1 * size) + x1];

        float hx0 = h00 + ((h10 - h00) * fx);
        float hx1 = h01 + ((h11 - h01) * fx);
        return hx0 + ((hx1 - hx0) * fy);
    }

    private static byte ToByte(float value) =>
        (byte)Math.Clamp((int)MathF.Round(value * 255.0f), 0, 255);
}
