using Civitas.Application.Presentation;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Generates and caches deterministic, seamlessly tileable, mipmapped per-biome PBR
/// <see cref="Texture2DArray"/> layers (albedo grain, tangent-space normal map, and packed
/// roughness/sparkle/AO properties) plus the shared water ripple normal map once per session.
/// CPU byte synthesis runs off-thread via <see cref="Parallel"/> and <see cref="PrewarmTextureBuffersAsync"/>,
/// while Godot <see cref="Texture2DArray"/> and <see cref="ImageTexture"/> uploads run on the main thread.
/// </summary>
internal static class PbrTerrainTextureFactory
{
    public const int TextureSize = 1024;
    private const int WaterTextureSize = BiomePbrTextureSynthesizer.DefaultTextureSize;

    private static readonly string[] LayerFileSlugs =
    [
        "grassland",
        "plains",
        "desert",
        "jungle_floor",
        "snow_ice",
        "rocky",
        "mars_regolith",
        "lunar_regolith",
        "lunar_mare",
        "volcanic_lava",
        "crystal_terrain",
        "bio_alien_floor",
    ];

    internal sealed record BiomePbrTextureSet(
        Texture2DArray Albedo,
        Texture2DArray Normal,
        Texture2DArray Props);

    private static readonly object BufferLock = new();
    private static readonly object TextureLock = new();
    private static IReadOnlyList<BiomePbrTextureData>? _biomeBuffers;
    private static byte[]? _waterNormalBytes;
    private static BiomePbrTextureSet? _biomeTextureSet;
    private static ImageTexture? _waterNormalTexture;

    /// <summary>
    /// Precomputes pure-C# fallback buffers (only for layers lacking available WebP assets) and
    /// water normal bytes off-thread so main-thread GPU upload stays fast.
    /// </summary>
    public static Task PrewarmTextureBuffersAsync(CancellationToken cancellationToken = default)
    {
        bool allBiomeAssetsExist = AllBiomeWebpAssetsExist();
        if (Volatile.Read(ref _waterNormalBytes) is not null &&
            (allBiomeAssetsExist || Volatile.Read(ref _biomeBuffers) is not null))
        {
            return Task.CompletedTask;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() =>
        {
            if (!allBiomeAssetsExist)
            {
                _ = EnsureBiomeTextureBuffers(cancellationToken);
            }

            _ = EnsureWaterNormalBytes(cancellationToken);
        }, cancellationToken);
    }

    public static BiomePbrTextureSet GetBiomeTextureSet()
    {
        lock (TextureLock)
        {
            if (_biomeTextureSet is not null)
            {
                return _biomeTextureSet;
            }

            Texture2DArray? albedo = null;
            Texture2DArray? normal = null;
            Texture2DArray? props = null;
            try
            {
                (albedo, normal, props) = CreateHybridBiomeTextureArrays();
                _biomeTextureSet = new BiomePbrTextureSet(albedo, normal, props);
                return _biomeTextureSet;
            }
            catch
            {
                props?.Dispose();
                normal?.Dispose();
                albedo?.Dispose();
                throw;
            }
        }
    }

    public static ImageTexture GetWaterNormalTexture()
    {
        lock (TextureLock)
        {
            if (_waterNormalTexture is not null)
            {
                return _waterNormalTexture;
            }

            byte[] normalBytes = EnsureWaterNormalBytes(CancellationToken.None);
            _waterNormalTexture = CreateMipmappedTexture(WaterTextureSize, Image.Format.Rgb8, normalBytes);
            return _waterNormalTexture;
        }
    }

    /// <summary>
    /// Releases all cached GPU texture arrays and water textures on shutdown.
    /// </summary>
    public static void DisposeAll()
    {
        lock (TextureLock)
        {
            if (_biomeTextureSet is { } set)
            {
                set.Albedo.Dispose();
                set.Normal.Dispose();
                set.Props.Dispose();
                _biomeTextureSet = null;
            }

            _waterNormalTexture?.Dispose();
            _waterNormalTexture = null;
        }
    }

    private static IReadOnlyList<BiomePbrTextureData> EnsureBiomeTextureBuffers(CancellationToken cancellationToken)
    {
        IReadOnlyList<BiomePbrTextureData>? existing = Volatile.Read(ref _biomeBuffers);
        if (existing is not null)
        {
            return existing;
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (BufferLock)
        {
            if (_biomeBuffers is not null)
            {
                return _biomeBuffers;
            }

            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<BiomePbrTextureData> created = BiomePbrTextureSynthesizer.GenerateAllLayers(TextureSize);
            Volatile.Write(ref _biomeBuffers, created);
            return created;
        }
    }

    private static byte[] EnsureWaterNormalBytes(CancellationToken cancellationToken)
    {
        byte[]? existing = Volatile.Read(ref _waterNormalBytes);
        if (existing is not null)
        {
            return existing;
        }

        lock (BufferLock)
        {
            if (_waterNormalBytes is not null)
            {
                return _waterNormalBytes;
            }

            const int size = WaterTextureSize;
            var heightField = new float[size * size];
            var normalBytes = new byte[size * size * 3];

            Parallel.For(0, size, new ParallelOptions { CancellationToken = cancellationToken }, y =>
            {
                float v = y / (float)size;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float swellA = SamplePeriodicNoise(u, v, 6, 12, 701u);
                    float swellB = SamplePeriodicNoise(u, v, 14, 8, 802u);
                    float ridgeA = 1.0f - MathF.Abs((SamplePeriodicNoise(u, v, 16, 24, 903u) * 2.0f) - 1.0f);
                    float ridgeB = 1.0f - MathF.Abs((SamplePeriodicNoise(u, v, 28, 18, 1004u) * 2.0f) - 1.0f);
                    float capillary = SamplePeriodicNoise(u, v, 48, 48, 1105u);

                    heightField[rowOffset + x] =
                        (swellA * 0.30f) +
                        (swellB * 0.26f) +
                        (ridgeA * 0.18f) +
                        (ridgeB * 0.16f) +
                        (capillary * 0.10f);
                }
            });

            BakeNormalMapBytes(heightField, size, normalStrength: 4.2f, normalBytes, cancellationToken);
            Volatile.Write(ref _waterNormalBytes, normalBytes);
            return normalBytes;
        }
    }

    private static bool AllBiomeWebpAssetsExist()
    {
        for (int i = 0; i < LayerFileSlugs.Length; i++)
        {
            string slug = LayerFileSlugs[i];
            if (!ResourceAssetExists($"res://assets/textures/biomes/{slug}_albedo.webp") ||
                !ResourceAssetExists($"res://assets/textures/biomes/{slug}_normal.webp") ||
                !ResourceAssetExists($"res://assets/textures/biomes/{slug}_props.webp"))
            {
                return false;
            }
        }

        return true;
    }

    private static (Texture2DArray Albedo, Texture2DArray Normal, Texture2DArray Props) CreateHybridBiomeTextureArrays()
    {
        var albedoImages = new Godot.Collections.Array<Image>();
        var normalImages = new Godot.Collections.Array<Image>();
        var propsImages = new Godot.Collections.Array<Image>();
        var transientImages = new List<Image>(LayerFileSlugs.Length * 3);
        Texture2DArray? albedoArr = null;
        Texture2DArray? normalArr = null;
        Texture2DArray? propsArr = null;
        IReadOnlyList<BiomePbrTextureData>? prewarmedBuffers = Volatile.Read(ref _biomeBuffers);
        int loadedCc0Count = 0;

        try
        {
            for (int i = 0; i < LayerFileSlugs.Length; i++)
            {
                string slug = LayerFileSlugs[i];
                if (TryLoadBiomeLayerWebpImages(slug, out Image? aImg, out Image? nImg, out Image? pImg) &&
                    aImg is not null && nImg is not null && pImg is not null)
                {
                    transientImages.Add(aImg);
                    transientImages.Add(nImg);
                    transientImages.Add(pImg);
                    albedoImages.Add(aImg);
                    normalImages.Add(nImg);
                    propsImages.Add(pImg);
                    loadedCc0Count++;
                }
                else
                {
                    BiomePbrTextureData fallback = prewarmedBuffers is not null && i < prewarmedBuffers.Count && prewarmedBuffers[i].Size == TextureSize
                        ? prewarmedBuffers[i]
                        : BiomePbrTextureSynthesizer.GenerateLayer((BiomePbrLayer)i, TextureSize);
                    Image fa = CreateRgb8MipmappedImage(TextureSize, fallback.AlbedoRgb.Span);
                    Image fn = CreateRgb8MipmappedImage(TextureSize, fallback.NormalRgb.Span);
                    Image fp = CreateRgb8MipmappedImage(TextureSize, fallback.SurfacePropsRgb.Span);
                    transientImages.Add(fa);
                    transientImages.Add(fn);
                    transientImages.Add(fp);
                    albedoImages.Add(fa);
                    normalImages.Add(fn);
                    propsImages.Add(fp);
                }
            }

            albedoArr = BuildTextureArray(albedoImages);
            normalArr = BuildTextureArray(normalImages);
            propsArr = BuildTextureArray(propsImages);
            GD.Print($"PbrTerrainTextureFactory: Loaded {loadedCc0Count}/{LayerFileSlugs.Length} CC0 PBR biome texture sets ({TextureSize}x{TextureSize}).");

            Texture2DArray doneAlbedo = albedoArr;
            Texture2DArray doneNormal = normalArr;
            Texture2DArray doneProps = propsArr;
            albedoArr = null;
            normalArr = null;
            propsArr = null;
            return (doneAlbedo, doneNormal, doneProps);
        }
        finally
        {
            propsArr?.Dispose();
            normalArr?.Dispose();
            albedoArr?.Dispose();
            albedoImages.Clear();
            normalImages.Clear();
            propsImages.Clear();
            foreach (Image image in transientImages)
            {
                image.Dispose();
            }
        }
    }

    private static bool TryLoadBiomeLayerWebpImages(
        string slug,
        out Image? albedo,
        out Image? normal,
        out Image? props)
    {
        albedo = TryLoadWebpImage($"res://assets/textures/biomes/{slug}_albedo.webp");
        normal = albedo is not null ? TryLoadWebpImage($"res://assets/textures/biomes/{slug}_normal.webp") : null;
        props = normal is not null ? TryLoadWebpImage($"res://assets/textures/biomes/{slug}_props.webp") : null;

        if (albedo is not null && normal is not null && props is not null)
        {
            return true;
        }

        albedo?.Dispose();
        normal?.Dispose();
        props?.Dispose();
        albedo = null;
        normal = null;
        props = null;
        return false;
    }

    private static Image? TryLoadWebpImage(string resPath)
    {
        Image? img = null;
        if (TryReadResourceBytes(resPath, out byte[] bytes))
        {
            var rawImg = new Image();
            if (rawImg.LoadWebpFromBuffer(bytes) == Error.Ok)
            {
                img = rawImg;
            }
            else
            {
                rawImg.Dispose();
            }
        }

        if (img is null && OS.GetThreadCallerId() == OS.GetMainThreadId() && ResourceLoader.Exists(resPath))
        {
            Texture2D? importedTex = ResourceLoader.Load<Texture2D>(resPath);
            img = importedTex?.GetImage();
            if (img is not null && img.IsCompressed())
            {
                if (img.Decompress() != Error.Ok)
                {
                    img.Dispose();
                    img = null;
                }
            }
        }

        if (img is null)
        {
            return null;
        }

        if (img.GetWidth() != TextureSize || img.GetHeight() != TextureSize)
        {
            img.Resize(TextureSize, TextureSize, Image.Interpolation.Lanczos);
        }

        if (img.GetFormat() != Image.Format.Rgb8)
        {
            img.Convert(Image.Format.Rgb8);
        }

        img.GenerateMipmaps();
        return img;
    }

    private static bool ResourceAssetExists(string resPath)
    {
        if (OS.GetThreadCallerId() == OS.GetMainThreadId() && ResourceLoader.Exists(resPath))
        {
            return true;
        }

        string globalPath = ProjectSettings.GlobalizePath(resPath);
        return File.Exists(globalPath) || Godot.FileAccess.FileExists(resPath);
    }

    private static bool TryReadResourceBytes(string resPath, out byte[] bytes)
    {
        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (File.Exists(globalPath))
        {
            try
            {
                bytes = File.ReadAllBytes(globalPath);
                if (bytes.Length > 0)
                {
                    return true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Fall through cleanly to Godot ResourceLoader/FileAccess fallback.
            }
        }

        if (Godot.FileAccess.FileExists(resPath))
        {
            bytes = Godot.FileAccess.GetFileAsBytes(resPath);
            if (bytes.Length > 0)
            {
                return true;
            }
        }

        bytes = [];
        return false;
    }

    private static Image CreateRgb8MipmappedImage(int size, ReadOnlySpan<byte> data)
    {
        Image image = Image.CreateFromData(size, size, useMipmaps: false, Image.Format.Rgb8, data);
        image.GenerateMipmaps();
        return image;
    }

    private static Texture2DArray BuildTextureArray(Godot.Collections.Array<Image> images)
    {
        var arrayTexture = new Texture2DArray();
        Error err = arrayTexture.CreateFromImages(images);
        if (err != Error.Ok)
        {
            arrayTexture.Dispose();
            throw new InvalidOperationException($"Failed to build biome Texture2DArray ({err}).");
        }

        return arrayTexture;
    }

    private static void BakeNormalMapBytes(
        float[] heightField,
        int size,
        float normalStrength,
        byte[] outputRgb,
        CancellationToken cancellationToken)
    {
        Parallel.For(0, size, new ParallelOptions { CancellationToken = cancellationToken }, y =>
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
        });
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
