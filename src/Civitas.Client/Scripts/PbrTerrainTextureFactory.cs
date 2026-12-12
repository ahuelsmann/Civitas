using Godot;

namespace Civitas.Client;

/// <summary>
/// Generates deterministic, seamlessly tileable, mipmapped PBR surface textures
/// (terrain detail albedo, tangent-space normal map, roughness map, and water ripple normal map)
/// once per session using periodic toroidal lattice noise with zero external binary assets.
/// </summary>
internal static class PbrTerrainTextureFactory
{
    public const int TextureSize = 256;

    private static readonly object CacheLock = new();
    private static ImageTexture? _terrainAlbedoTexture;
    private static ImageTexture? _terrainNormalTexture;
    private static ImageTexture? _terrainRoughnessTexture;
    private static ImageTexture? _waterNormalTexture;

    public static ImageTexture GetTerrainDetailAlbedoTexture()
    {
        EnsureTerrainTextures();
        return _terrainAlbedoTexture!;
    }

    public static ImageTexture GetTerrainDetailNormalTexture()
    {
        EnsureTerrainTextures();
        return _terrainNormalTexture!;
    }

    public static ImageTexture GetTerrainDetailRoughnessTexture()
    {
        EnsureTerrainTextures();
        return _terrainRoughnessTexture!;
    }

    public static ImageTexture GetWaterNormalTexture()
    {
        EnsureWaterTexture();
        return _waterNormalTexture!;
    }

    private static void EnsureTerrainTextures()
    {
        lock (CacheLock)
        {
            if (_terrainAlbedoTexture is not null &&
                _terrainNormalTexture is not null &&
                _terrainRoughnessTexture is not null)
            {
                return;
            }

            const int size = TextureSize;
            var heightField = new float[size * size];
            var albedoBytes = new byte[size * size * 3];
            var normalBytes = new byte[size * size * 3];
            var roughnessBytes = new byte[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float macro = SamplePeriodicNoise(u, v, 8, 8, 101u);
                    float mid = SamplePeriodicNoise(u, v, 16, 16, 202u);
                    float strata = SamplePeriodicNoise(u, v, 8, 24, 303u);
                    float fine = SamplePeriodicNoise(u, v, 32, 32, 404u);
                    float micro = SamplePeriodicNoise(u, v, 64, 64, 505u);
                    float grit = SamplePeriodicNoise(u, v, 128, 128, 606u);

                    float h = (macro * 0.34f)
                        + (mid * 0.24f)
                        + (strata * 0.14f)
                        + (fine * 0.14f)
                        + (micro * 0.09f)
                        + (grit * 0.05f);
                    heightField[(y * size) + x] = h;

                    // Neutral-centered micro-albedo grain (~0.36..0.64) preserving underlying biome palette.
                    float baseLuma = 0.50f + ((h - 0.50f) * 0.42f);
                    float warmShift = (strata - 0.50f) * 0.06f;
                    int rgbIdx = ((y * size) + x) * 3;
                    albedoBytes[rgbIdx] = ToByte(baseLuma + warmShift);
                    albedoBytes[rgbIdx + 1] = ToByte(baseLuma + (warmShift * 0.4f));
                    albedoBytes[rgbIdx + 2] = ToByte(baseLuma - (warmShift * 0.8f));

                    // Roughness variation [0.76..0.94]: mineral ridges slightly crisper, soil crevices velvety matte.
                    float rough = 0.88f - ((h - 0.50f) * 0.22f) + ((grit - 0.50f) * 0.05f);
                    roughnessBytes[(y * size) + x] = ToByte(Math.Clamp(rough, 0.76f, 0.94f));
                }
            }

            BakeNormalMapBytes(heightField, size, normalStrength: 3.4f, normalBytes);

            _terrainAlbedoTexture = CreateMipmappedTexture(size, Image.Format.Rgb8, albedoBytes);
            _terrainNormalTexture = CreateMipmappedTexture(size, Image.Format.Rgb8, normalBytes);
            _terrainRoughnessTexture = CreateMipmappedTexture(size, Image.Format.L8, roughnessBytes);
        }
    }

    private static void EnsureWaterTexture()
    {
        lock (CacheLock)
        {
            if (_waterNormalTexture is not null)
            {
                return;
            }

            const int size = TextureSize;
            var heightField = new float[size * size];
            var normalBytes = new byte[size * size * 3];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float swellA = SamplePeriodicNoise(u, v, 6, 12, 701u);
                    float swellB = SamplePeriodicNoise(u, v, 14, 8, 802u);
                    float ridgeA = 1.0f - MathF.Abs((SamplePeriodicNoise(u, v, 16, 24, 903u) * 2.0f) - 1.0f);
                    float ridgeB = 1.0f - MathF.Abs((SamplePeriodicNoise(u, v, 28, 18, 1004u) * 2.0f) - 1.0f);
                    float capillary = SamplePeriodicNoise(u, v, 48, 48, 1105u);

                    heightField[(y * size) + x] =
                        (swellA * 0.30f) +
                        (swellB * 0.26f) +
                        (ridgeA * 0.18f) +
                        (ridgeB * 0.16f) +
                        (capillary * 0.10f);
                }
            }

            BakeNormalMapBytes(heightField, size, normalStrength: 4.2f, normalBytes);
            _waterNormalTexture = CreateMipmappedTexture(size, Image.Format.Rgb8, normalBytes);
        }
    }

    private static void BakeNormalMapBytes(float[] heightField, int size, float normalStrength, byte[] outputRgb)
    {
        for (int y = 0; y < size; y++)
        {
            int ym = (y - 1 + size) % size;
            int yp = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int xm = (x - 1 + size) % size;
                int xp = (x + 1) % size;

                float dx = (heightField[(y * size) + xp] - heightField[(y * size) + xm]) * normalStrength;
                float dy = (heightField[(yp * size) + x] - heightField[(ym * size) + x]) * normalStrength;
                Vector3 n = new Vector3(-dx, -dy, 1.0f).Normalized();

                int idx = ((y * size) + x) * 3;
                outputRgb[idx] = ToByte((n.X * 0.5f) + 0.5f);
                outputRgb[idx + 1] = ToByte((n.Y * 0.5f) + 0.5f);
                outputRgb[idx + 2] = ToByte((n.Z * 0.5f) + 0.5f);
            }
        }
    }

    private static ImageTexture CreateMipmappedTexture(int size, Image.Format format, byte[] data)
    {
        using Image image = Image.CreateFromData(size, size, useMipmaps: false, format, data);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static float SamplePeriodicNoise(float u, float v, int periodX, int periodY, uint seed)
    {
        float fx = u * periodX;
        float fy = v * periodY;
        int ix0 = Mod((int)MathF.Floor(fx), periodX);
        int iy0 = Mod((int)MathF.Floor(fy), periodY);
        int ix1 = (ix0 + 1) % periodX;
        int iy1 = (iy0 + 1) % periodY;

        float tx = fx - MathF.Floor(fx);
        float ty = fy - MathF.Floor(fy);
        float ux = tx * tx * tx * ((tx * ((tx * 6.0f) - 15.0f)) + 10.0f);
        float uy = ty * ty * ty * ((ty * ((ty * 6.0f) - 15.0f)) + 10.0f);

        float n00 = Hash2(ix0, iy0, seed);
        float n10 = Hash2(ix1, iy0, seed);
        float n01 = Hash2(ix0, iy1, seed);
        float n11 = Hash2(ix1, iy1, seed);

        float nx0 = n00 + ((n10 - n00) * ux);
        float nx1 = n01 + ((n11 - n01) * ux);
        return nx0 + ((nx1 - nx0) * uy);
    }

    private static float Hash2(int x, int y, uint seed)
    {
        uint h = unchecked((uint)((x * 374761393) + (y * 668265263)) ^ (seed * 1442695041u));
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0x00FFFFFFu) / 16777215.0f;
    }

    private static int Mod(int value, int modulus)
    {
        int r = value % modulus;
        return r < 0 ? r + modulus : r;
    }

    private static byte ToByte(float value) =>
        (byte)Math.Clamp((int)MathF.Round(value * 255.0f), 0, 255);
}
