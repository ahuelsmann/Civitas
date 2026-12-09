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
}

/// <summary>
/// Procedural high-resolution SDF vector-style 2D badge and terrain pictogram texture cache
/// powering Art-Bible 3b semantic swap in 90° 2D and high-altitude strategic views.
/// </summary>
internal sealed partial class Symbolic2DBadgeLibrary : IDisposable
{
    private const int TextureSize = 192;

    private static readonly Color CyanGlow = Color.FromHtml("#22D3EE");
    private static readonly Color CyanBright = Color.FromHtml("#8AF5FF");
    private static readonly Color MedallionCore = Color.FromHtml("#091929");
    private static readonly Color MedallionInner = Color.FromHtml("#0F273E");
    private static readonly Color IconWhite = Color.FromHtml("#F4FAFF");

    private readonly Dictionary<SymbolicBadgeKind, ImageTexture> _textures = new();
    private readonly Illustrated2DFigureLibrary _illustratedFigures = new();
    private bool _disposed;

    public Symbolic2DBadgeLibrary()
    {
        PrebuildAll();
    }

    public VisualSkin2DId ActiveSkin { get; set; } = VisualSkin2DId.IllustratedFigures;

    public ImageTexture? GetTexture(SymbolicBadgeKind kind, Color? factionRingColor = null)
    {
        if (_disposed)
        {
            return null;
        }

        if (ActiveSkin == VisualSkin2DId.IllustratedFigures &&
            Illustrated2DFigureLibrary.SupportsKind(kind))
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
        bool useIllustrated = ActiveSkin == VisualSkin2DId.IllustratedFigures &&
            Illustrated2DFigureLibrary.SupportsKind(kind);
        ImageTexture? texture = useIllustrated
            ? _illustratedFigures.GetTexture(kind, factionColor)
            : (_disposed ? null : _textures.GetValueOrDefault(kind));
        if (texture is null)
        {
            return null;
        }

        float resolvedPixelSize = useIllustrated ? pixelSize * 0.84f : pixelSize;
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

        if (useIllustrated)
        {
            if (isStealthed)
            {
                sprite.Modulate = new Color(0.74f, 0.68f, 1.00f, 0.88f);
            }
        }
        else if (factionColor.HasValue)
        {
            sprite.Modulate = factionColor.Value;
        }
        else if (isStealthed)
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
        int renderPriority = 1)
    {
        ImageTexture? texture = _disposed ? null : _textures.GetValueOrDefault(kind);
        if (texture is null)
        {
            return null;
        }

        return new Sprite3D
        {
            Name = name,
            Position = position,
            Texture = texture,
            PixelSize = pixelSize,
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

        _textures.Clear();
    }

    private void PrebuildAll()
    {
        foreach (SymbolicBadgeKind kind in Enum.GetValues<SymbolicBadgeKind>())
        {
            _textures[kind] = BuildTexture(kind);
        }
    }

    private static ImageTexture BuildTexture(SymbolicBadgeKind kind)
    {
        byte[] rgba = new byte[TextureSize * TextureSize * 4];
        float invHalf = 2.0f / TextureSize;
        float aa = 2.2f / TextureSize;

        for (int py = 0; py < TextureSize; py++)
        {
            float ny = ((py + 0.5f) * invHalf) - 1.0f;
            for (int px = 0; px < TextureSize; px++)
            {
                float nx = ((px + 0.5f) * invHalf) - 1.0f;
                Color pixel = SamplePixel(kind, nx, ny, aa);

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

    private static Color SamplePixel(SymbolicBadgeKind kind, float x, float y, float aa) => kind switch
    {
        SymbolicBadgeKind.TerrainForest => SampleForestDecal(x, y, aa),
        SymbolicBadgeKind.TerrainMountain => SampleMountainDecal(x, y, aa),
        SymbolicBadgeKind.TerrainHills => SampleHillsDecal(x, y, aa),
        SymbolicBadgeKind.TerrainPlains => SamplePlainsDecal(x, y, aa),
        SymbolicBadgeKind.TerrainDesertDunes => SampleDunesDecal(x, y, aa),
        SymbolicBadgeKind.TerrainOasis => SampleOasisDecal(x, y, aa),
        SymbolicBadgeKind.TerrainJungle => SampleJungleDecal(x, y, aa),
        SymbolicBadgeKind.TerrainMarsh => SampleMarshDecal(x, y, aa),
        SymbolicBadgeKind.TerrainTundra => SampleTundraDecal(x, y, aa),
        SymbolicBadgeKind.TerrainSnow => SampleSnowDecal(x, y, aa),
        SymbolicBadgeKind.TerrainGlacier => SampleGlacierDecal(x, y, aa),
        SymbolicBadgeKind.TerrainVolcano => SampleVolcanoDecal(x, y, aa),
        SymbolicBadgeKind.TerrainCoralReef => SampleCoralReefDecal(x, y, aa),
        SymbolicBadgeKind.ResourceFood => SampleResourceBadge(x, y, aa, Color.FromHtml("#34D399"), ResourceKind.Food),
        SymbolicBadgeKind.ResourceMaterials => SampleResourceBadge(x, y, aa, Color.FromHtml("#F59E0B"), ResourceKind.Materials),
        SymbolicBadgeKind.ResourceEnergy => SampleResourceBadge(x, y, aa, Color.FromHtml("#38BDF8"), ResourceKind.Energy),
        SymbolicBadgeKind.ResourceSpaceMetals => SampleResourceBadge(x, y, aa, Color.FromHtml("#60A5FA"), ResourceKind.SpaceMetals),
        SymbolicBadgeKind.ResourceFusionFuel => SampleResourceBadge(x, y, aa, Color.FromHtml("#FBBF24"), ResourceKind.FusionFuel),
        SymbolicBadgeKind.ResourceExotics => SampleResourceBadge(x, y, aa, Color.FromHtml("#C084FC"), ResourceKind.Exotics),
        >= SymbolicBadgeKind.FlavorWheat and <= SymbolicBadgeKind.FlavorGeothermalVent => SampleFlavorBadge(kind, x, y, aa),
        _ => SampleMedallion(kind, x, y, aa),
    };

    private static Color SampleMedallion(SymbolicBadgeKind kind, float x, float y, float aa)
    {
        float r = MathF.Sqrt((x * x) + (y * y));
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        // Soft outer cyan halo
        if (r < 0.96f)
        {
            float haloT = MathF.Max(0.0f, 1.0f - MathF.Abs(r - 0.78f) / 0.18f);
            float haloAlpha = haloT * haloT * 0.55f;
            result = BlendOver(result, new Color(CyanGlow.R, CyanGlow.G, CyanGlow.B, haloAlpha));
        }

        // Dark slate medallion fill
        float fillMask = SmoothCoverage(r - 0.73f, aa);
        if (fillMask > 0.0f)
        {
            float coreGrad = Math.Clamp(1.0f - (r / 0.73f), 0.0f, 1.0f);
            Color coreCol = MedallionCore.Lerp(MedallionInner, coreGrad * 0.65f);
            result = BlendOver(result, new Color(coreCol.R, coreCol.G, coreCol.B, fillMask * 0.97f));
        }

        // Crisp glowing ring (role-tinted for specialized sites, cyan default)
        Color ringAccent = kind switch
        {
            SymbolicBadgeKind.SiteLargeCity => Color.FromHtml("#FBBF24"),
            SymbolicBadgeKind.SiteBorderPost => Color.FromHtml("#34D399"),
            SymbolicBadgeKind.SiteIndustrialDistrict => Color.FromHtml("#F59E0B"),
            SymbolicBadgeKind.SiteSecretResearchFacility => Color.FromHtml("#A855F7"),
            SymbolicBadgeKind.SiteMilitaryZone => Color.FromHtml("#F87171"),
            SymbolicBadgeKind.ImprovementMine => Color.FromHtml("#F59E0B"),
            SymbolicBadgeKind.ImprovementFarm => Color.FromHtml("#34D399"),
            SymbolicBadgeKind.ImprovementPlantation => Color.FromHtml("#A3E635"),
            SymbolicBadgeKind.ImprovementOilWell => Color.FromHtml("#38BDF8"),
            SymbolicBadgeKind.ImprovementFishingBoats => Color.FromHtml("#22D3EE"),
            _ => CyanGlow,
        };
        float ringDist = MathF.Abs(r - 0.74f) - 0.055f;
        float ringMask = SmoothCoverage(ringDist, aa);
        if (ringMask > 0.0f)
        {
            float innerCore = SmoothCoverage(MathF.Abs(r - 0.74f) - 0.024f, aa);
            Color ringCol = ringAccent.Lerp(CyanBright, innerCore * 0.45f);
            result = BlendOver(result, new Color(ringCol.R, ringCol.G, ringCol.B, ringMask));
        }

        // Crisp white pictogram inside the medallion
        float iconMask = kind switch
        {
            SymbolicBadgeKind.SettlerWagon => MaskSettlerWagon(x, y, aa),
            SymbolicBadgeKind.PioneerCamp => MaskPioneerCamp(x, y, aa),
            SymbolicBadgeKind.AncientCity => MaskAncientCity(x, y, aa),
            SymbolicBadgeKind.BorderCrossing => MaskBorderCrossing(x, y, aa),
            SymbolicBadgeKind.SpaceProbe => MaskSpaceProbe(x, y, aa),
            SymbolicBadgeKind.Spaceport => MaskSpaceport(x, y, aa),
            SymbolicBadgeKind.JumpGate => MaskJumpGate(x, y, aa),
            SymbolicBadgeKind.ColonyShip => MaskColonyShip(x, y, aa),
            SymbolicBadgeKind.CityTownHall => MaskCityTownHall(x, y, aa),
            SymbolicBadgeKind.CityGranary => MaskCityGranary(x, y, aa),
            SymbolicBadgeKind.CityMarketplace => MaskCityMarketplace(x, y, aa),
            SymbolicBadgeKind.CityBarracks => MaskCityBarracks(x, y, aa),
            SymbolicBadgeKind.CityUniversity => MaskCityUniversity(x, y, aa),
            SymbolicBadgeKind.CityPowerPlant => MaskCityPowerPlant(x, y, aa),
            SymbolicBadgeKind.SiteOutpost => MaskSiteOutpost(x, y, aa),
            SymbolicBadgeKind.SiteSmallCity => MaskSiteSmallCity(x, y, aa),
            SymbolicBadgeKind.SiteLargeCity => MaskSiteLargeCity(x, y, aa),
            SymbolicBadgeKind.SiteBorderPost => MaskSiteBorderPost(x, y, aa),
            SymbolicBadgeKind.SiteIndustrialDistrict => MaskSiteIndustrialDistrict(x, y, aa),
            SymbolicBadgeKind.SiteSecretResearchFacility => MaskSiteSecretResearchFacility(x, y, aa),
            SymbolicBadgeKind.SiteIntelligenceHeadquarters => MaskSiteIntelligenceHeadquarters(x, y, aa),
            SymbolicBadgeKind.SiteMilitaryZone => MaskSiteMilitaryZone(x, y, aa),
            SymbolicBadgeKind.UnitWarrior => MaskUnitWarrior(x, y, aa),
            SymbolicBadgeKind.UnitSecretAgent => MaskUnitSecretAgent(x, y, aa),
            SymbolicBadgeKind.UnitSecretPolice => MaskUnitSecretPolice(x, y, aa),
            SymbolicBadgeKind.UnitBorderGuard => MaskUnitBorderGuard(x, y, aa),
            SymbolicBadgeKind.UnitRoadBuilder => MaskUnitRoadBuilder(x, y, aa),
            SymbolicBadgeKind.ImprovementMine => MaskImprovementMine(x, y, aa),
            SymbolicBadgeKind.ImprovementFarm => MaskImprovementFarm(x, y, aa),
            SymbolicBadgeKind.ImprovementPlantation => MaskImprovementPlantation(x, y, aa),
            SymbolicBadgeKind.ImprovementOilWell => MaskImprovementOilWell(x, y, aa),
            SymbolicBadgeKind.ImprovementFishingBoats => MaskImprovementFishingBoats(x, y, aa),
            _ => 0.0f,
        };

        if (iconMask > 0.0f)
        {
            result = BlendOver(result, new Color(IconWhite.R, IconWhite.G, IconWhite.B, iconMask));
        }

        return result;
    }

}
