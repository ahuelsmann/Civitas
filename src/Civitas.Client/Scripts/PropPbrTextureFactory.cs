using Godot;

namespace Civitas.Client;

internal enum PropPbrLayer
{
    GraniteRock = 0,
    RedSandstone = 1,
    TreeBark = 2,
    LushFoliage = 3,
    ThatchStraw = 4,
    WeatheredWood = 5,
    AntiqueLimestone = 6,
    MossyBoulder = 7,
    FertileSoil = 8,
}

/// <summary>
/// Loads and caches the 9 CC0 1.0 PBR prop texture sets (512x512 seamless WebPs:
/// albedo, tangent-space normal, and packed roughness/specular/AO) into GPU <see cref="Texture2DArray"/>s
/// for all 3D landscape objects, trees, rocks, mesas, ruins, and resource nodes.
/// </summary>
internal static class PropPbrTextureFactory
{
    public const int TextureSize = 512;

    private static readonly string[] LayerSlugs =
    [
        "granite_rock",
        "red_sandstone",
        "tree_bark",
        "lush_foliage",
        "thatch_straw",
        "weathered_wood",
        "antique_limestone",
        "mossy_boulder",
        "fertile_soil",
    ];

    internal sealed record PropPbrTextureSet(
        Texture2DArray Albedo,
        Texture2DArray Normal,
        Texture2DArray Props);

    private static readonly object TextureLock = new();
    private static PropPbrTextureSet? _propTextureSet;

    public static PropPbrTextureSet GetPropTextureSet()
    {
        lock (TextureLock)
        {
            if (_propTextureSet is not null)
            {
                return _propTextureSet;
            }

            Texture2DArray? albedo = null;
            Texture2DArray? normal = null;
            Texture2DArray? props = null;
            try
            {
                (albedo, normal, props) = CreatePropTextureArrays();
                _propTextureSet = new PropPbrTextureSet(albedo, normal, props);
                return _propTextureSet;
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

    public static void DisposeAll()
    {
        lock (TextureLock)
        {
            if (_propTextureSet is { } set)
            {
                set.Albedo.Dispose();
                set.Normal.Dispose();
                set.Props.Dispose();
                _propTextureSet = null;
            }
        }
    }

    private static (Texture2DArray Albedo, Texture2DArray Normal, Texture2DArray Props) CreatePropTextureArrays()
    {
        var albedoImages = new Godot.Collections.Array<Image>();
        var normalImages = new Godot.Collections.Array<Image>();
        var propsImages = new Godot.Collections.Array<Image>();
        var transientImages = new List<Image>(LayerSlugs.Length * 3);
        int loadedCount = 0;

        try
        {
            for (int i = 0; i < LayerSlugs.Length; i++)
            {
                string slug = LayerSlugs[i];
                if (TryLoadPropWebpImages(slug, out Image? aImg, out Image? nImg, out Image? pImg) &&
                    aImg is not null && nImg is not null && pImg is not null)
                {
                    transientImages.Add(aImg);
                    transientImages.Add(nImg);
                    transientImages.Add(pImg);
                    albedoImages.Add(aImg);
                    normalImages.Add(nImg);
                    propsImages.Add(pImg);
                    loadedCount++;
                }
                else
                {
                    (Image fa, Image fn, Image fp) = CreateNeutralFallbackImages();
                    transientImages.Add(fa);
                    transientImages.Add(fn);
                    transientImages.Add(fp);
                    albedoImages.Add(fa);
                    normalImages.Add(fn);
                    propsImages.Add(fp);
                }
            }

            var albedoArr = new Texture2DArray();
            var normalArr = new Texture2DArray();
            var propsArr = new Texture2DArray();
            try
            {
                Error aErr = albedoArr.CreateFromImages(albedoImages);
                Error nErr = normalArr.CreateFromImages(normalImages);
                Error pErr = propsArr.CreateFromImages(propsImages);
                if (aErr != Error.Ok || nErr != Error.Ok || pErr != Error.Ok)
                {
                    throw new InvalidOperationException(
                        $"Failed to upload prop Texture2DArray (albedo={aErr}, normal={nErr}, props={pErr}).");
                }
            }
            catch
            {
                propsArr.Dispose();
                normalArr.Dispose();
                albedoArr.Dispose();
                throw;
            }

            GD.Print($"PropPbrTextureFactory: Loaded {loadedCount}/{LayerSlugs.Length} CC0 PBR prop texture sets ({TextureSize}x{TextureSize}).");
            return (albedoArr, normalArr, propsArr);
        }
        finally
        {
            foreach (Image img in transientImages)
            {
                img.Dispose();
            }
        }
    }

    private static bool TryLoadPropWebpImages(string slug, out Image? albedo, out Image? normal, out Image? props)
    {
        albedo = null;
        normal = null;
        props = null;

        string albedoPath = $"res://assets/textures/props/{slug}_albedo.webp";
        string normalPath = $"res://assets/textures/props/{slug}_normal.webp";
        string propsPath = $"res://assets/textures/props/{slug}_props.webp";

        albedo = LoadMipmappedWebpImage(albedoPath);
        normal = LoadMipmappedWebpImage(normalPath);
        props = LoadMipmappedWebpImage(propsPath);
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

    private static Image? LoadMipmappedWebpImage(string resourcePath)
    {
        Image? img = null;
        if (ResourceLoader.Exists(resourcePath) &&
            ResourceLoader.Load<Texture2D>(resourcePath) is { } resTex &&
            resTex.GetImage() is { } resImg &&
            !resImg.IsEmpty())
        {
            img = (Image)resImg.Duplicate();
        }
        else if (ResourceAssetExists(resourcePath))
        {
            byte[] bytes = Godot.FileAccess.GetFileAsBytes(resourcePath);
            if (bytes.Length > 0)
            {
                img = new Image();
                if (img.LoadWebpFromBuffer(bytes) != Error.Ok)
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

        if (img.GetFormat() != Image.Format.Rgb8)
        {
            img.Convert(Image.Format.Rgb8);
        }

        if (img.GetWidth() != TextureSize || img.GetHeight() != TextureSize)
        {
            img.Resize(TextureSize, TextureSize, Image.Interpolation.Lanczos);
        }

        img.GenerateMipmaps();
        return img;
    }

    private static bool ResourceAssetExists(string resourcePath)
    {
        if (Godot.FileAccess.FileExists(resourcePath))
        {
            return true;
        }

        string globalPath = ProjectSettings.GlobalizePath(resourcePath);
        return File.Exists(globalPath);
    }

    private static (Image Albedo, Image Normal, Image Props) CreateNeutralFallbackImages()
    {
        var aBytes = new byte[TextureSize * TextureSize * 3];
        var nBytes = new byte[TextureSize * TextureSize * 3];
        var pBytes = new byte[TextureSize * TextureSize * 3];
        for (int i = 0; i < TextureSize * TextureSize; i++)
        {
            int idx = i * 3;
            aBytes[idx] = 184;
            aBytes[idx + 1] = 184;
            aBytes[idx + 2] = 184;

            nBytes[idx] = 128;
            nBytes[idx + 1] = 128;
            nBytes[idx + 2] = 255;

            pBytes[idx] = 210;
            pBytes[idx + 1] = 38;
            pBytes[idx + 2] = 235;
        }

        Image a = Image.CreateFromData(TextureSize, TextureSize, false, Image.Format.Rgb8, aBytes);
        Image n = Image.CreateFromData(TextureSize, TextureSize, false, Image.Format.Rgb8, nBytes);
        Image p = Image.CreateFromData(TextureSize, TextureSize, false, Image.Format.Rgb8, pBytes);
        a.GenerateMipmaps();
        n.GenerateMipmaps();
        p.GenerateMipmaps();
        return (a, n, p);
    }
}
