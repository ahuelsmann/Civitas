using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Godot;

namespace Civitas.Client;

internal enum SymbolicBadgeKind
{
    SettlerWagon = 0,
    PioneerCamp = 1,
    AncientCity = 2,
    BorderCrossing = 3,
    SpaceProbe = 4,
    Spaceport = 5,
    JumpGate = 6,
    ColonyShip = 7,
    TerrainForest = 8,
    TerrainMountain = 9,
    TerrainHills = 10,
    ResourceFood = 11,
    ResourceMaterials = 12,
    ResourceEnergy = 13,
    ResourceSpaceMetals = 14,
    ResourceFusionFuel = 15,
    ResourceExotics = 16,
    CityTownHall = 17,
    CityGranary = 18,
    CityMarketplace = 19,
    CityBarracks = 20,
    CityUniversity = 21,
    CityPowerPlant = 22,
    SiteOutpost = 23,
    SiteSmallCity = 24,
    SiteLargeCity = 25,
    SiteBorderPost = 26,
    SiteIndustrialDistrict = 27,
    SiteSecretResearchFacility = 28,
    SiteIntelligenceHeadquarters = 29,
    SiteMilitaryZone = 30,
    UnitWarrior = 31,
    UnitSecretAgent = 32,
    UnitSecretPolice = 33,
    UnitBorderGuard = 34,
    UnitRoadBuilder = 35,
    TerrainPlains = 36,
    TerrainDesertDunes = 37,
    TerrainOasis = 38,
    TerrainJungle = 39,
    TerrainMarsh = 40,
    TerrainTundra = 41,
    TerrainSnow = 42,
    TerrainGlacier = 43,
    TerrainVolcano = 44,
    TerrainCoralReef = 45,
    FlavorWheat = 46,
    FlavorCattle = 47,
    FlavorBananas = 48,
    FlavorDates = 49,
    FlavorFish = 50,
    FlavorTunaSchools = 51,
    FlavorWhales = 52,
    FlavorSharks = 53,
    FlavorGrapes = 54,
    FlavorGold = 55,
    FlavorGems = 56,
    FlavorSpices = 57,
    FlavorPearls = 58,
    FlavorAncientRuins = 59,
    FlavorStone = 60,
    FlavorIron = 61,
    FlavorHardwood = 62,
    FlavorCoal = 63,
    FlavorOil = 64,
    FlavorUranium = 65,
    FlavorGeothermalVent = 66,
    ImprovementMine = 67,
    ImprovementFarm = 68,
    ImprovementPlantation = 69,
    ImprovementOilWell = 70,
    ImprovementFishingBoats = 71,
    PlanetEarth = 72,
    PlanetMars = 73,
}

/// <summary>
/// Procedural high-resolution SDF vector-style 2D badge and topographic terrain decal cache
/// powering the unified Modern Vector Boardgame style in 90° 2D and high-altitude strategic views.
/// </summary>
internal sealed partial class Symbolic2DBadgeLibrary : IDisposable
{
    private const int TextureSize = 256;

    private static readonly Color CyanBright = Color.FromHtml("#8AF5FF");
    private static readonly Color DarkInk = Color.FromHtml("#0B1524");
    private static readonly Color MedallionCore = Color.FromHtml("#0D1E32");
    private static readonly Color MedallionInner = Color.FromHtml("#152D49");
    private static readonly Color IconWhite = Color.FromHtml("#F4FAFF");

    private readonly Dictionary<SymbolicBadgeKind, ImageTexture> _textures = new();
    private readonly Dictionary<SymbolicBadgeKind, ImageTexture> _marsTerrainTextures = new();
    private readonly Dictionary<SymbolicBadgeKind, ImageTexture> _moonTerrainTextures = new();
    private readonly Illustrated2DFigureLibrary _illustratedFigures = new();
    private bool _disposed;

    public Symbolic2DBadgeLibrary()
    {
        PrebuildAll();
    }

    public ImageTexture? GetTexture(SymbolicBadgeKind kind, Color? factionRingColor = null)
    {
        if (_disposed)
        {
            return null;
        }

        if (Illustrated2DFigureLibrary.SupportsKind(kind))
        {
            return _illustratedFigures.GetTexture(kind, factionRingColor);
        }

        return _textures.GetValueOrDefault(kind);
    }

    public Sprite3D? CreateMedallionSprite(
        SymbolicBadgeKind kind,
        string name,
        Vector3 position,
        float pixelSize = 0.0062f,
        int renderPriority = 8,
        Color? factionColor = null,
        bool isStealthed = false)
    {
        bool useIllustrated = Illustrated2DFigureLibrary.SupportsKind(kind);
        ImageTexture? texture = useIllustrated
            ? _illustratedFigures.GetTexture(kind, factionColor)
            : (_disposed ? null : _textures.GetValueOrDefault(kind));
        if (texture is null)
        {
            return null;
        }

        float resolvedPixelSize = useIllustrated ? pixelSize * 0.84f : pixelSize * 0.75f;
        var sprite = new Sprite3D
        {
            Name = name,
            Position = position,
            Texture = texture,
            PixelSize = resolvedPixelSize,
            Centered = true,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Shaded = false,
            DoubleSided = true,
            Transparent = true,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            RenderPriority = renderPriority,
        };

        if (isStealthed)
        {
            sprite.Modulate = new Color(0.74f, 0.68f, 1.00f, 0.88f);
        }

        return sprite;
    }

    public Sprite3D? CreateFlatTerrainDecal(
        SymbolicBadgeKind kind,
        string name,
        Vector3 position,
        float pixelSize = 0.0086f,
        int renderPriority = 1,
        Civitas.Core.Universe.PlanetBodyKind bodyKind = Civitas.Core.Universe.PlanetBodyKind.Terrestrial)
    {
        if (_disposed)
        {
            return null;
        }

        ImageTexture? texture = bodyKind == Civitas.Core.Universe.PlanetBodyKind.Moon &&
            _moonTerrainTextures.TryGetValue(kind, out ImageTexture? moonTex)
            ? moonTex
            : bodyKind == Civitas.Core.Universe.PlanetBodyKind.DesertWorld &&
              _marsTerrainTextures.TryGetValue(kind, out ImageTexture? marsTex)
                ? marsTex
                : _textures.GetValueOrDefault(kind);
        if (texture is null)
        {
            return null;
        }

        return new Sprite3D
        {
            Name = name,
            Position = position,
            Texture = texture,
            PixelSize = pixelSize * 0.75f,
            Centered = true,
            Axis = Vector3.Axis.Y,
            Shaded = false,
            DoubleSided = true,
            Transparent = true,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            RenderPriority = renderPriority,
        };
    }

    public static SymbolicBadgeKind ToResourceBadgeKind(ResourceKind kind) => kind switch
    {
        ResourceKind.Food => SymbolicBadgeKind.ResourceFood,
        ResourceKind.Materials => SymbolicBadgeKind.ResourceMaterials,
        ResourceKind.Energy => SymbolicBadgeKind.ResourceEnergy,
        ResourceKind.Credits => SymbolicBadgeKind.FlavorGold,
        ResourceKind.SpaceMetals => SymbolicBadgeKind.ResourceSpaceMetals,
        ResourceKind.FusionFuel => SymbolicBadgeKind.ResourceFusionFuel,
        ResourceKind.Exotics => SymbolicBadgeKind.ResourceExotics,
        _ => SymbolicBadgeKind.ResourceFood,
    };

    public static SymbolicBadgeKind ToDepositBadgeKind(TileResourceDeposit deposit) => deposit.Flavor switch
    {
        ResourceDepositFlavor.Wheat => SymbolicBadgeKind.FlavorWheat,
        ResourceDepositFlavor.Cattle => SymbolicBadgeKind.FlavorCattle,
        ResourceDepositFlavor.Bananas => SymbolicBadgeKind.FlavorBananas,
        ResourceDepositFlavor.Dates => SymbolicBadgeKind.FlavorDates,
        ResourceDepositFlavor.Fish => SymbolicBadgeKind.FlavorFish,
        ResourceDepositFlavor.TunaSchools => SymbolicBadgeKind.FlavorTunaSchools,
        ResourceDepositFlavor.Whales => SymbolicBadgeKind.FlavorWhales,
        ResourceDepositFlavor.Sharks => SymbolicBadgeKind.FlavorSharks,
        ResourceDepositFlavor.Grapes => SymbolicBadgeKind.FlavorGrapes,
        ResourceDepositFlavor.Gold => SymbolicBadgeKind.FlavorGold,
        ResourceDepositFlavor.Gems => SymbolicBadgeKind.FlavorGems,
        ResourceDepositFlavor.Spices => SymbolicBadgeKind.FlavorSpices,
        ResourceDepositFlavor.Pearls => SymbolicBadgeKind.FlavorPearls,
        ResourceDepositFlavor.AncientRuins => SymbolicBadgeKind.FlavorAncientRuins,
        ResourceDepositFlavor.Stone => SymbolicBadgeKind.FlavorStone,
        ResourceDepositFlavor.Iron => SymbolicBadgeKind.FlavorIron,
        ResourceDepositFlavor.Hardwood => SymbolicBadgeKind.FlavorHardwood,
        ResourceDepositFlavor.Coal => SymbolicBadgeKind.FlavorCoal,
        ResourceDepositFlavor.Oil => SymbolicBadgeKind.FlavorOil,
        ResourceDepositFlavor.Uranium => SymbolicBadgeKind.FlavorUranium,
        ResourceDepositFlavor.GeothermalVent => SymbolicBadgeKind.FlavorGeothermalVent,
        ResourceDepositFlavor.TitaniumAsteroids => SymbolicBadgeKind.ResourceSpaceMetals,
        ResourceDepositFlavor.Helium3Craters => SymbolicBadgeKind.ResourceFusionFuel,
        ResourceDepositFlavor.AnomalyCrystals => SymbolicBadgeKind.ResourceExotics,
        _ => ToResourceBadgeKind(deposit.Kind),
    };

    public static SymbolicBadgeKind? ToTerrainDecalBadgeKind(Civitas.Core.Simulation.TerrainKind kind) => kind switch
    {
        Civitas.Core.Simulation.TerrainKind.Forest => SymbolicBadgeKind.TerrainForest,
        Civitas.Core.Simulation.TerrainKind.Mountain => SymbolicBadgeKind.TerrainMountain,
        Civitas.Core.Simulation.TerrainKind.Hills => SymbolicBadgeKind.TerrainHills,
        Civitas.Core.Simulation.TerrainKind.Plains => SymbolicBadgeKind.TerrainPlains,
        Civitas.Core.Simulation.TerrainKind.DesertDunes => SymbolicBadgeKind.TerrainDesertDunes,
        Civitas.Core.Simulation.TerrainKind.Oasis => SymbolicBadgeKind.TerrainOasis,
        Civitas.Core.Simulation.TerrainKind.Jungle => SymbolicBadgeKind.TerrainJungle,
        Civitas.Core.Simulation.TerrainKind.Marsh => SymbolicBadgeKind.TerrainMarsh,
        Civitas.Core.Simulation.TerrainKind.Tundra => SymbolicBadgeKind.TerrainTundra,
        Civitas.Core.Simulation.TerrainKind.Snow => SymbolicBadgeKind.TerrainSnow,
        Civitas.Core.Simulation.TerrainKind.Glacier => SymbolicBadgeKind.TerrainGlacier,
        Civitas.Core.Simulation.TerrainKind.Volcano => SymbolicBadgeKind.TerrainVolcano,
        Civitas.Core.Simulation.TerrainKind.CoralReef => SymbolicBadgeKind.TerrainCoralReef,
        _ => null,
    };

    public static SymbolicBadgeKind ToSpecializedSiteBadgeKind(SpecializedSiteKind kind) => kind switch
    {
        SpecializedSiteKind.Outpost => SymbolicBadgeKind.SiteOutpost,
        SpecializedSiteKind.SmallCity => SymbolicBadgeKind.SiteSmallCity,
        SpecializedSiteKind.LargeCity => SymbolicBadgeKind.SiteLargeCity,
        SpecializedSiteKind.BorderPost => SymbolicBadgeKind.SiteBorderPost,
        SpecializedSiteKind.IndustrialDistrict => SymbolicBadgeKind.SiteIndustrialDistrict,
        SpecializedSiteKind.SecretResearchFacility => SymbolicBadgeKind.SiteSecretResearchFacility,
        SpecializedSiteKind.IntelligenceHeadquarters => SymbolicBadgeKind.SiteIntelligenceHeadquarters,
        SpecializedSiteKind.MilitaryZone => SymbolicBadgeKind.SiteMilitaryZone,
        _ => SymbolicBadgeKind.SiteOutpost,
    };

    public static SymbolicBadgeKind ToUnitBadgeKind(UnitKind kind) => kind switch
    {
        UnitKind.Settler => SymbolicBadgeKind.SettlerWagon,
        UnitKind.Warrior => SymbolicBadgeKind.UnitWarrior,
        UnitKind.SecretAgent => SymbolicBadgeKind.UnitSecretAgent,
        UnitKind.SecretPolice => SymbolicBadgeKind.UnitSecretPolice,
        UnitKind.BorderGuard => SymbolicBadgeKind.UnitBorderGuard,
        UnitKind.RoadBuilder => SymbolicBadgeKind.UnitRoadBuilder,
        _ => SymbolicBadgeKind.SettlerWagon,
    };

    public static SymbolicBadgeKind? ToImprovementBadgeKind(TileImprovementKind kind) => kind switch
    {
        TileImprovementKind.Mine => SymbolicBadgeKind.ImprovementMine,
        TileImprovementKind.Farm => SymbolicBadgeKind.ImprovementFarm,
        TileImprovementKind.Plantation => SymbolicBadgeKind.ImprovementPlantation,
        TileImprovementKind.OilWell => SymbolicBadgeKind.ImprovementOilWell,
        TileImprovementKind.FishingBoats => SymbolicBadgeKind.ImprovementFishingBoats,
        _ => null,
    };

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _illustratedFigures.Dispose();
        foreach (ImageTexture tex in _textures.Values)
        {
            tex.Dispose();
        }

        foreach (ImageTexture tex in _marsTerrainTextures.Values)
        {
            tex.Dispose();
        }

        foreach (ImageTexture tex in _moonTerrainTextures.Values)
        {
            tex.Dispose();
        }

        _textures.Clear();
        _marsTerrainTextures.Clear();
        _moonTerrainTextures.Clear();
    }

    private void PrebuildAll()
    {
        foreach (SymbolicBadgeKind kind in Enum.GetValues<SymbolicBadgeKind>())
        {
            if (Illustrated2DFigureLibrary.SupportsKind(kind))
            {
                continue;
            }

            _textures[kind] = BuildTexture(kind, isMars: false, isMoon: false);
            if (SupportsMarsTerrainDecal(kind))
            {
                _marsTerrainTextures[kind] = BuildTexture(kind, isMars: true, isMoon: false);
                _moonTerrainTextures[kind] = BuildTexture(kind, isMars: false, isMoon: true);
            }
        }
    }

    private static bool SupportsMarsTerrainDecal(SymbolicBadgeKind kind) => kind is
        SymbolicBadgeKind.TerrainMountain or
        SymbolicBadgeKind.TerrainHills or
        SymbolicBadgeKind.TerrainPlains or
        SymbolicBadgeKind.TerrainDesertDunes or
        SymbolicBadgeKind.TerrainOasis or
        SymbolicBadgeKind.TerrainTundra or
        SymbolicBadgeKind.TerrainSnow or
        SymbolicBadgeKind.TerrainGlacier or
        SymbolicBadgeKind.TerrainVolcano;

    private static ImageTexture BuildTexture(SymbolicBadgeKind kind, bool isMars, bool isMoon)
    {
        byte[] rgba = new byte[TextureSize * TextureSize * 4];
        float invHalf = 2.0f / TextureSize;
        float aa = 2.0f / TextureSize;

        for (int py = 0; py < TextureSize; py++)
        {
            float ny = ((py + 0.5f) * invHalf) - 1.0f;
            for (int px = 0; px < TextureSize; px++)
            {
                float nx = ((px + 0.5f) * invHalf) - 1.0f;
                Color pixel = SamplePixel(kind, nx, ny, aa, isMars, isMoon);

                int idx = ((py * TextureSize) + px) * 4;
                rgba[idx] = (byte)Math.Clamp(MathF.Round(pixel.R * 255.0f), 0.0f, 255.0f);
                rgba[idx + 1] = (byte)Math.Clamp(MathF.Round(pixel.G * 255.0f), 0.0f, 255.0f);
                rgba[idx + 2] = (byte)Math.Clamp(MathF.Round(pixel.B * 255.0f), 0.0f, 255.0f);
                rgba[idx + 3] = (byte)Math.Clamp(MathF.Round(pixel.A * 255.0f), 0.0f, 255.0f);
            }
        }

        using Image image = Image.CreateFromData(TextureSize, TextureSize, useMipmaps: false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static Color SamplePixel(SymbolicBadgeKind kind, float x, float y, float aa, bool isMars, bool isMoon) => kind switch
    {
        SymbolicBadgeKind.TerrainForest => SampleForestDecal(x, y, aa),
        SymbolicBadgeKind.TerrainMountain => SampleMountainDecal(x, y, aa, isMars, isMoon),
        SymbolicBadgeKind.TerrainHills => SampleHillsDecal(x, y, aa, isMars, isMoon),
        SymbolicBadgeKind.TerrainPlains => SamplePlainsDecal(x, y, aa, isMars),
        SymbolicBadgeKind.TerrainDesertDunes => SampleDunesDecal(x, y, aa, isMars, isMoon),
        SymbolicBadgeKind.TerrainOasis => SampleOasisDecal(x, y, aa, isMars),
        SymbolicBadgeKind.TerrainJungle => SampleJungleDecal(x, y, aa),
        SymbolicBadgeKind.TerrainMarsh => SampleMarshDecal(x, y, aa),
        SymbolicBadgeKind.TerrainTundra => SampleTundraDecal(x, y, aa, isMars),
        SymbolicBadgeKind.TerrainSnow => SampleSnowDecal(x, y, aa, isMars),
        SymbolicBadgeKind.TerrainGlacier => SampleGlacierDecal(x, y, aa, isMars),
        SymbolicBadgeKind.TerrainVolcano => SampleVolcanoDecal(x, y, aa, isMars),
        SymbolicBadgeKind.TerrainCoralReef => SampleCoralReefDecal(x, y, aa),
        SymbolicBadgeKind.ResourceFood => SampleResourceBadge(x, y, aa, Color.FromHtml("#34D399"), ResourceKind.Food),
        SymbolicBadgeKind.ResourceMaterials => SampleResourceBadge(x, y, aa, Color.FromHtml("#F59E0B"), ResourceKind.Materials),
        SymbolicBadgeKind.ResourceEnergy => SampleResourceBadge(x, y, aa, Color.FromHtml("#38BDF8"), ResourceKind.Energy),
        SymbolicBadgeKind.ResourceSpaceMetals => SampleResourceBadge(x, y, aa, Color.FromHtml("#60A5FA"), ResourceKind.SpaceMetals),
        SymbolicBadgeKind.ResourceFusionFuel => SampleResourceBadge(x, y, aa, Color.FromHtml("#FBBF24"), ResourceKind.FusionFuel),
        SymbolicBadgeKind.ResourceExotics => SampleResourceBadge(x, y, aa, Color.FromHtml("#C084FC"), ResourceKind.Exotics),
        >= SymbolicBadgeKind.FlavorWheat and <= SymbolicBadgeKind.FlavorGeothermalVent => SampleFlavorBadge(kind, x, y, aa),
        _ => new Color(0.0f, 0.0f, 0.0f, 0.0f),
    };
}
