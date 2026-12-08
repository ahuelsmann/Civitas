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
internal sealed class Symbolic2DBadgeLibrary : IDisposable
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

    private static Color SampleResourceBadge(float x, float y, float aa, Color accent, ResourceKind kind)
    {
        float r = MathF.Sqrt((x * x) + (y * y));
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        float haloT = MathF.Max(0.0f, 1.0f - MathF.Abs(r - 0.74f) / 0.16f);
        result = BlendOver(result, new Color(accent.R, accent.G, accent.B, haloT * haloT * 0.42f));

        float fillMask = SmoothCoverage(r - 0.68f, aa);
        result = BlendOver(result, new Color(MedallionCore.R, MedallionCore.G, MedallionCore.B, fillMask * 0.94f));

        float ringMask = SmoothCoverage(MathF.Abs(r - 0.69f) - 0.055f, aa);
        result = BlendOver(result, new Color(accent.R, accent.G, accent.B, ringMask));

        float glyphMask = kind switch
        {
            ResourceKind.Food => MathF.Max(
                SmoothCoverage(SdSegment(x, y, 0.0f, 0.34f, 0.0f, -0.34f) - 0.045f, aa),
                MathF.Max(
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, -0.22f, -0.02f, 0.0f, 0.14f), aa),
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, 0.22f, -0.02f, 0.0f, 0.14f), aa))),
            ResourceKind.Materials => MathF.Max(
                SmoothCoverage(SdSegment(x, y, -0.24f, 0.28f, 0.22f, -0.18f) - 0.055f, aa),
                SmoothCoverage(SdSegment(x, y, -0.08f, -0.30f, 0.30f, 0.08f) - 0.065f, aa)),
            ResourceKind.Energy => MathF.Max(
                SmoothCoverage(SdTriangle(x, y, 0.08f, -0.36f, -0.22f, 0.04f, 0.06f, 0.04f), aa),
                SmoothCoverage(SdTriangle(x, y, -0.06f, 0.0f, 0.22f, 0.0f, -0.08f, 0.36f), aa)),
            ResourceKind.SpaceMetals => SmoothCoverage(SdDiamond(x, y, 0.32f, 0.32f), aa),
            ResourceKind.FusionFuel => MathF.Max(
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.14f), aa),
                SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.34f)) - 0.04f, aa)),
            _ => MathF.Max(
                SmoothCoverage(SdDiamond(x, y, 0.36f, 0.16f), aa),
                SmoothCoverage(SdDiamond(x, y, 0.16f, 0.36f), aa)),
        };

        if (glyphMask > 0.0f)
        {
            result = BlendOver(result, new Color(IconWhite.R, IconWhite.G, IconWhite.B, glyphMask));
        }

        return result;
    }

    private static float MaskSettlerWagon(float x, float y, float aa)
    {
        // Wagon wheel centered slightly left-low + mast and flag rising upper-right
        float cx = -0.05f;
        float cy = 0.08f;
        float distWheel = MathF.Sqrt(((x - cx) * (x - cx)) + ((y - cy) * (y - cy)));
        float rim = SmoothCoverage(MathF.Abs(distWheel - 0.33f) - 0.052f, aa);
        float hub = SmoothCoverage(distWheel - 0.095f, aa);

        float spokes = 0.0f;
        for (int i = 0; i < 4; i++)
        {
            float a = i * (MathF.PI * 0.25f);
            float dx = MathF.Cos(a) * 0.32f;
            float dy = MathF.Sin(a) * 0.32f;
            spokes = MathF.Max(spokes, SmoothCoverage(SdSegment(x, y, cx - dx, cy - dy, cx + dx, cy + dy) - 0.032f, aa));
        }

        // Flag mast + pennant on upper right
        float mast = SmoothCoverage(SdSegment(x, y, 0.26f, -0.44f, 0.26f, 0.34f) - 0.036f, aa);
        float flag = SmoothCoverage(SdTriangle(x, y, 0.26f, -0.44f, 0.50f, -0.32f, 0.26f, -0.20f), aa);

        return MathF.Max(MathF.Max(rim, hub), MathF.Max(spokes, MathF.Max(mast, flag)));
    }

    private static float MaskPioneerCamp(float x, float y, float aa)
    {
        // Tent outer silhouette minus triangular doorway cutout + peak pole/flag
        float tentOuter = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.22f, -0.42f, 0.36f, 0.42f, 0.36f), aa);
        float doorCutout = SmoothCoverage(SdTriangle(x, y, 0.0f, 0.06f, -0.15f, 0.38f, 0.15f, 0.38f), aa);
        float tentBody = Math.Clamp(tentOuter - doorCutout, 0.0f, 1.0f);

        float pole = SmoothCoverage(SdSegment(x, y, 0.0f, -0.46f, 0.0f, -0.18f) - 0.032f, aa);
        float flag = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.46f, 0.26f, -0.36f, 0.0f, -0.26f), aa);
        float baseLine = SmoothCoverage(SdSegment(x, y, -0.46f, 0.36f, 0.46f, 0.36f) - 0.032f, aa);

        return MathF.Max(MathF.Max(tentBody, baseLine), MathF.Max(pole, flag));
    }

    private static float MaskAncientCity(float x, float y, float aa)
    {
        // 8-tooth citadel gear ring with hollow ring and 5-pointed star core
        float r = MathF.Sqrt((x * x) + (y * y));
        float angle = MathF.Atan2(y, x);
        float teeth = 0.0f;
        for (int i = 0; i < 8; i++)
        {
            float a = i * (MathF.Tau / 8.0f);
            float tx = MathF.Cos(a) * 0.40f;
            float ty = MathF.Sin(a) * 0.40f;
            teeth = MathF.Max(teeth, SmoothCoverage(SdCircle(x, y, tx, ty, 0.105f), aa));
        }

        float gearOuter = SmoothCoverage(r - 0.39f, aa);
        float gearInnerCut = SmoothCoverage(r - 0.24f, aa);
        float gearRing = Math.Clamp(MathF.Max(gearOuter, teeth) - gearInnerCut, 0.0f, 1.0f);

        // 5-pointed star in the center
        float starAngle = MathF.Abs(((angle + MathF.PI * 0.5f) % (MathF.Tau / 5.0f)) - (MathF.PI / 5.0f));
        float starBound = 0.145f + (0.085f * MathF.Cos(starAngle * 2.5f));
        float star = SmoothCoverage(r - starBound, aa);

        return MathF.Max(gearRing, star);
    }

    private static float MaskBorderCrossing(float x, float y, float aa)
    {
        // Central checkpoint gate line | flanked by >> and << chevrons
        float centerBar = SmoothCoverage(SdSegment(x, y, 0.0f, -0.38f, 0.0f, 0.38f) - 0.042f, aa);

        float leftOuter = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.44f, -0.22f, -0.24f, 0.0f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, -0.44f, 0.22f, -0.24f, 0.0f) - 0.042f, aa));
        float leftInner = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.26f, -0.22f, -0.09f, 0.0f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, -0.26f, 0.22f, -0.09f, 0.0f) - 0.042f, aa));

        float rightOuter = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.44f, -0.22f, 0.24f, 0.0f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, 0.44f, 0.22f, 0.24f, 0.0f) - 0.042f, aa));
        float rightInner = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.26f, -0.22f, 0.09f, 0.0f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, 0.26f, 0.22f, 0.09f, 0.0f) - 0.042f, aa));

        return MathF.Max(centerBar, MathF.Max(MathF.Max(leftOuter, leftInner), MathF.Max(rightOuter, rightInner)));
    }

    private static float MaskSpaceProbe(float x, float y, float aa)
    {
        // Tilted satellite dish facing upper-right + tripod stand + 2 signal wave arcs
        float dish = SmoothCoverage(SdCircle(x, y, -0.06f, 0.06f, 0.29f), aa);
        float dishCut = SmoothCoverage(SdCircle(x, y, 0.14f, -0.14f, 0.30f), aa);
        float dishBowl = Math.Clamp(dish - dishCut, 0.0f, 1.0f);

        float stem = SmoothCoverage(SdSegment(x, y, -0.06f, 0.06f, 0.14f, -0.14f) - 0.032f, aa);
        float tip = SmoothCoverage(SdCircle(x, y, 0.15f, -0.15f, 0.055f), aa);
        float baseStand = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.14f, 0.24f, -0.28f, 0.42f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, -0.02f, 0.24f, 0.08f, 0.42f) - 0.036f, aa));

        float rWave = MathF.Sqrt(((x - 0.15f) * (x - 0.15f)) + ((y + 0.15f) * (y + 0.15f)));
        float upperRightSector = (x > 0.05f && y < -0.02f) ? 1.0f : 0.0f;
        float arc1 = SmoothCoverage(MathF.Abs(rWave - 0.16f) - 0.028f, aa) * upperRightSector;
        float arc2 = SmoothCoverage(MathF.Abs(rWave - 0.30f) - 0.028f, aa) * upperRightSector;

        return MathF.Max(MathF.Max(dishBowl, baseStand), MathF.Max(MathF.Max(stem, tip), MathF.Max(arc1, arc2)));
    }

    private static float MaskSpaceport(float x, float y, float aa)
    {
        float nose = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.46f, -0.14f, -0.12f, 0.14f, -0.12f), aa);
        float body = SmoothCoverage(SdBox(x, y - 0.08f, 0.13f, 0.22f), aa);
        float leftFin = SmoothCoverage(SdTriangle(x, y, -0.13f, 0.08f, -0.32f, 0.36f, -0.13f, 0.30f), aa);
        float rightFin = SmoothCoverage(SdTriangle(x, y, 0.13f, 0.08f, 0.32f, 0.36f, 0.13f, 0.30f), aa);
        float pad = SmoothCoverage(SdSegment(x, y, -0.38f, 0.38f, 0.38f, 0.38f) - 0.035f, aa);
        return MathF.Max(MathF.Max(nose, body), MathF.Max(MathF.Max(leftFin, rightFin), pad));
    }

    private static float MaskJumpGate(float x, float y, float aa)
    {
        float r = MathF.Sqrt((x * x) + (y * y));
        float ring = SmoothCoverage(MathF.Abs(r - 0.28f) - 0.045f, aa);

        float top = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.12f, -0.36f, 0.0f, -0.48f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, 0.12f, -0.36f, 0.0f, -0.48f) - 0.036f, aa));
        float bottom = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.12f, 0.36f, 0.0f, 0.48f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, 0.12f, 0.36f, 0.0f, 0.48f) - 0.036f, aa));
        float left = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.36f, -0.12f, -0.48f, 0.0f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, -0.36f, 0.12f, -0.48f, 0.0f) - 0.036f, aa));
        float right = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.36f, -0.12f, 0.48f, 0.0f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, 0.36f, 0.12f, 0.48f, 0.0f) - 0.036f, aa));

        return MathF.Max(ring, MathF.Max(MathF.Max(top, bottom), MathF.Max(left, right)));
    }

    private static float MaskColonyShip(float x, float y, float aa)
    {
        float hull = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.46f, -0.24f, 0.32f, 0.24f, 0.32f), aa);
        float notch = SmoothCoverage(SdTriangle(x, y, 0.0f, 0.14f, -0.12f, 0.36f, 0.12f, 0.36f), aa);
        float leftWing = SmoothCoverage(SdTriangle(x, y, -0.16f, -0.02f, -0.42f, 0.38f, -0.20f, 0.30f), aa);
        float rightWing = SmoothCoverage(SdTriangle(x, y, 0.16f, -0.02f, 0.42f, 0.38f, 0.20f, 0.30f), aa);
        return MathF.Max(Math.Clamp(hull - notch, 0.0f, 1.0f), MathF.Max(leftWing, rightWing));
    }

    private static float MaskCityTownHall(float x, float y, float aa)
    {
        float dome = SmoothCoverage(SdCircle(x, y, 0.0f, -0.08f, 0.24f), aa);
        float body = SmoothCoverage(SdBox(x, y - 0.16f, 0.36f, 0.18f), aa);
        float baseStep = SmoothCoverage(SdBox(x, y - 0.36f, 0.44f, 0.06f), aa);
        float spire = SmoothCoverage(SdSegment(x, y, 0.0f, -0.46f, 0.0f, -0.26f) - 0.032f, aa);
        return MathF.Max(MathF.Max(dome, body), MathF.Max(baseStep, spire));
    }

    private static float MaskCityGranary(float x, float y, float aa)
    {
        float leftSilo = SmoothCoverage(SdBox(x + 0.18f, y - 0.08f, 0.12f, 0.26f), aa);
        float rightSilo = SmoothCoverage(SdBox(x - 0.18f, y - 0.08f, 0.12f, 0.26f), aa);
        float leftCap = SmoothCoverage(SdCircle(x, y, -0.18f, -0.18f, 0.12f), aa);
        float rightCap = SmoothCoverage(SdCircle(x, y, 0.18f, -0.18f, 0.12f), aa);
        float barn = SmoothCoverage(SdBox(x, y - 0.20f, 0.20f, 0.14f), aa);
        return MathF.Max(MathF.Max(leftSilo, rightSilo), MathF.Max(MathF.Max(leftCap, rightCap), barn));
    }

    private static float MaskCityMarketplace(float x, float y, float aa)
    {
        float roof = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.42f, -0.04f, 0.42f, -0.04f), aa);
        float stall = SmoothCoverage(SdBox(x, y - 0.16f, 0.34f, 0.18f), aa);
        float coin = SmoothCoverage(SdCircle(x, y, 0.0f, 0.16f, 0.10f), aa);
        return MathF.Max(roof, Math.Clamp(stall - coin, 0.0f, 1.0f));
    }

    private static float MaskCityBarracks(float x, float y, float aa)
    {
        float shield = SmoothCoverage(SdBox(x, y - 0.02f, 0.30f, 0.24f), aa);
        float leftTower = SmoothCoverage(SdBox(x + 0.28f, y + 0.14f, 0.10f, 0.18f), aa);
        float rightTower = SmoothCoverage(SdBox(x - 0.28f, y + 0.14f, 0.10f, 0.18f), aa);
        return MathF.Max(shield, MathF.Max(leftTower, rightTower));
    }

    private static float MaskCityUniversity(float x, float y, float aa)
    {
        float cap = SmoothCoverage(SdDiamond(x, y + 0.14f, 0.42f, 0.20f), aa);
        float stem = SmoothCoverage(SdBox(x, y - 0.14f, 0.22f, 0.18f), aa);
        float tassel = SmoothCoverage(SdSegment(x, y, 0.32f, -0.14f, 0.36f, 0.14f) - 0.03f, aa);
        return MathF.Max(cap, MathF.Max(stem, tassel));
    }

    private static float MaskCityPowerPlant(float x, float y, float aa)
    {
        float towerL = SmoothCoverage(SdBox(x + 0.20f, y - 0.12f, 0.12f, 0.24f), aa);
        float towerR = SmoothCoverage(SdBox(x - 0.20f, y - 0.12f, 0.12f, 0.24f), aa);
        float bolt = MathF.Max(
            SmoothCoverage(SdTriangle(x, y, 0.08f, -0.44f, -0.16f, -0.06f, 0.06f, -0.06f), aa),
            SmoothCoverage(SdTriangle(x, y, -0.06f, -0.10f, 0.16f, -0.10f, -0.08f, 0.28f), aa));
        return MathF.Max(bolt, MathF.Max(towerL, towerR));
    }

    private static float MaskSiteOutpost(float x, float y, float aa)
    {
        float tower = SmoothCoverage(SdBox(x + 0.08f, y - 0.06f, 0.12f, 0.28f), aa);
        float roof = SmoothCoverage(SdTriangle(x, y, -0.08f, -0.40f, -0.26f, -0.20f, 0.10f, -0.20f), aa);
        float mast = SmoothCoverage(SdSegment(x, y, 0.22f, -0.38f, 0.22f, 0.34f) - 0.030f, aa);
        float flag = SmoothCoverage(SdTriangle(x, y, 0.22f, -0.38f, 0.44f, -0.28f, 0.22f, -0.18f), aa);
        float baseLine = SmoothCoverage(SdSegment(x, y, -0.38f, 0.36f, 0.38f, 0.36f) - 0.032f, aa);
        return MathF.Max(MathF.Max(tower, roof), MathF.Max(MathF.Max(mast, flag), baseLine));
    }

    private static float MaskSiteSmallCity(float x, float y, float aa)
    {
        float leftTower = SmoothCoverage(SdBox(x + 0.16f, y - 0.08f, 0.12f, 0.26f), aa);
        float rightTower = SmoothCoverage(SdBox(x - 0.16f, y - 0.14f, 0.12f, 0.20f), aa);
        float leftRoof = SmoothCoverage(SdTriangle(x, y, -0.16f, -0.34f, -0.32f, -0.16f, 0.0f, -0.16f), aa);
        float rightRoof = SmoothCoverage(SdTriangle(x, y, 0.16f, -0.24f, 0.0f, -0.06f, 0.32f, -0.06f), aa);
        float plinth = SmoothCoverage(SdSegment(x, y, -0.40f, 0.36f, 0.40f, 0.36f) - 0.034f, aa);
        return MathF.Max(MathF.Max(leftTower, rightTower), MathF.Max(MathF.Max(leftRoof, rightRoof), plinth));
    }

    private static float MaskSiteLargeCity(float x, float y, float aa)
    {
        float centerTower = SmoothCoverage(SdBox(x, y - 0.04f, 0.14f, 0.30f), aa);
        float spire = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.46f, -0.14f, -0.24f, 0.14f, -0.24f), aa);
        float leftWing = SmoothCoverage(SdBox(x + 0.26f, y - 0.14f, 0.10f, 0.20f), aa);
        float rightWing = SmoothCoverage(SdBox(x - 0.26f, y - 0.14f, 0.10f, 0.20f), aa);
        float plinth = SmoothCoverage(SdSegment(x, y, -0.44f, 0.36f, 0.44f, 0.36f) - 0.036f, aa);
        return MathF.Max(MathF.Max(centerTower, spire), MathF.Max(MathF.Max(leftWing, rightWing), plinth));
    }

    private static float MaskSiteBorderPost(float x, float y, float aa)
    {
        float gateL = SmoothCoverage(SdBox(x + 0.24f, y - 0.04f, 0.08f, 0.30f), aa);
        float gateR = SmoothCoverage(SdBox(x - 0.24f, y - 0.04f, 0.08f, 0.30f), aa);
        float lintel = SmoothCoverage(SdBox(x, y + 0.24f, 0.34f, 0.07f), aa);
        float barrier = SmoothCoverage(SdSegment(x, y, -0.38f, 0.08f, 0.38f, -0.04f) - 0.038f, aa);
        return MathF.Max(MathF.Max(gateL, gateR), MathF.Max(lintel, barrier));
    }

    private static float MaskSiteIndustrialDistrict(float x, float y, float aa)
    {
        float hall = SmoothCoverage(SdBox(x, y - 0.18f, 0.36f, 0.16f), aa);
        float sawL = SmoothCoverage(SdTriangle(x, y, -0.22f, -0.14f, -0.36f, 0.04f, 0.0f, 0.04f), aa);
        float sawR = SmoothCoverage(SdTriangle(x, y, 0.06f, -0.14f, -0.06f, 0.04f, 0.24f, 0.04f), aa);
        float stack1 = SmoothCoverage(SdBox(x - 0.22f, y + 0.18f, 0.055f, 0.20f), aa);
        float stack2 = SmoothCoverage(SdBox(x - 0.34f, y + 0.14f, 0.055f, 0.16f), aa);
        return MathF.Max(MathF.Max(hall, MathF.Max(sawL, sawR)), MathF.Max(stack1, stack2));
    }

    private static float MaskSiteSecretResearchFacility(float x, float y, float aa)
    {
        // Area 51: stealth geodesic dome + orbital ring + central beacon core
        float dome = SmoothCoverage(SdCircle(x, y, 0.0f, 0.10f, 0.24f), aa);
        float baseBar = SmoothCoverage(SdBox(x, y - 0.26f, 0.38f, 0.07f), aa);
        float rOrbit = MathF.Sqrt((x * x) + ((y + 0.08f) * (y + 0.08f) * 2.4f));
        float orbitRing = SmoothCoverage(MathF.Abs(rOrbit - 0.40f) - 0.035f, aa);
        float needle = SmoothCoverage(SdSegment(x, y, 0.0f, -0.44f, 0.0f, -0.12f) - 0.028f, aa);
        return MathF.Max(MathF.Max(dome, baseBar), MathF.Max(orbitRing, needle));
    }

    private static float MaskSiteIntelligenceHeadquarters(float x, float y, float aa)
    {
        // Surveillance diamond + iris ring + pupil dot
        float outerDiamond = SmoothCoverage(MathF.Abs(SdDiamond(x, y, 0.44f, 0.28f)) - 0.042f, aa);
        float iris = SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.17f)) - 0.038f, aa);
        float pupil = SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.075f), aa);
        return MathF.Max(outerDiamond, MathF.Max(iris, pupil));
    }

    private static float MaskSiteMilitaryZone(float x, float y, float aa)
    {
        // Fortified shield + twin crossed chevrons
        float shield = SmoothCoverage(MathF.Abs(SdDiamond(x, y, 0.38f, 0.42f)) - 0.045f, aa);
        float chevTop = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.22f, -0.02f, 0.0f, -0.20f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, 0.22f, -0.02f, 0.0f, -0.20f) - 0.042f, aa));
        float chevBot = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.22f, 0.18f, 0.0f, 0.00f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, 0.22f, 0.18f, 0.0f, 0.00f) - 0.042f, aa));
        return MathF.Max(shield, MathF.Max(chevTop, chevBot));
    }

    private static float MaskUnitWarrior(float x, float y, float aa)
    {
        // Crossed twin blades + central shield diamond
        float bladeA = SmoothCoverage(SdSegment(x, y, -0.38f, 0.38f, 0.36f, -0.36f) - 0.044f, aa);
        float bladeB = SmoothCoverage(SdSegment(x, y, 0.38f, 0.38f, -0.36f, -0.36f) - 0.044f, aa);
        float guardA = SmoothCoverage(SdSegment(x, y, -0.34f, 0.14f, -0.14f, 0.34f) - 0.036f, aa);
        float guardB = SmoothCoverage(SdSegment(x, y, 0.34f, 0.14f, 0.14f, 0.34f) - 0.036f, aa);
        float shield = SmoothCoverage(SdDiamond(x, y + 0.02f, 0.20f, 0.26f), aa);
        return MathF.Max(MathF.Max(bladeA, bladeB), MathF.Max(MathF.Max(guardA, guardB), shield));
    }

    private static float MaskUnitSecretAgent(float x, float y, float aa)
    {
        // Hooded stealth silhouette + sharp recon eye
        float hood = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.44f, -0.38f, 0.36f, 0.38f, 0.36f), aa);
        float cowlCut = SmoothCoverage(SdCircle(x, y, 0.0f, 0.02f, 0.19f), aa);
        float body = Math.Clamp(hood - cowlCut, 0.0f, 1.0f);
        float eye = SmoothCoverage(SdDiamond(x, y - 0.02f, 0.16f, 0.075f), aa);
        return MathF.Max(body, eye);
    }

    private static float MaskUnitSecretPolice(float x, float y, float aa)
    {
        // Hex/star security badge + inner chevron
        float badgeOuter = SmoothCoverage(SdDiamond(x, y, 0.38f, 0.42f), aa);
        float badgeInner = SmoothCoverage(SdDiamond(x, y, 0.24f, 0.27f), aa);
        float ring = Math.Clamp(badgeOuter - badgeInner, 0.0f, 1.0f);
        float core = SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.13f), aa);
        float topBar = SmoothCoverage(SdBox(x, y + 0.30f, 0.24f, 0.05f), aa);
        return MathF.Max(MathF.Max(ring, core), topBar);
    }

    private static float MaskUnitBorderGuard(float x, float y, float aa)
    {
        // Crenellated watchtower + gate arch
        float tower = SmoothCoverage(SdBox(x, y - 0.10f, 0.26f, 0.28f), aa);
        float door = SmoothCoverage(SdBox(x, y - 0.28f, 0.09f, 0.14f), aa);
        float body = Math.Clamp(tower - door, 0.0f, 1.0f);
        float merlonL = SmoothCoverage(SdBox(x + 0.22f, y + 0.24f, 0.08f, 0.10f), aa);
        float merlonC = SmoothCoverage(SdBox(x, y + 0.26f, 0.08f, 0.12f), aa);
        float merlonR = SmoothCoverage(SdBox(x - 0.22f, y + 0.24f, 0.08f, 0.10f), aa);
        return MathF.Max(MathF.Max(body, merlonC), MathF.Max(merlonL, merlonR));
    }

    private static float MaskUnitRoadBuilder(float x, float y, float aa)
    {
        // Tapered road chevron + construction mallet
        float roadLeft = SmoothCoverage(SdSegment(x, y, -0.38f, 0.38f, -0.10f, -0.34f) - 0.048f, aa);
        float roadRight = SmoothCoverage(SdSegment(x, y, 0.38f, 0.38f, 0.10f, -0.34f) - 0.048f, aa);
        float dash1 = SmoothCoverage(SdSegment(x, y, 0.0f, -0.26f, 0.0f, -0.06f) - 0.036f, aa);
        float dash2 = SmoothCoverage(SdSegment(x, y, 0.0f, 0.10f, 0.0f, 0.34f) - 0.042f, aa);
        float malletHead = SmoothCoverage(SdBox(x, y + 0.34f, 0.22f, 0.07f), aa);
        return MathF.Max(MathF.Max(roadLeft, roadRight), MathF.Max(MathF.Max(dash1, dash2), malletHead));
    }

    private static float MaskImprovementMine(float x, float y, float aa)
    {
        float handle = SmoothCoverage(SdSegment(x, y, -0.34f, 0.36f, 0.24f, -0.22f) - 0.044f, aa);
        float headA = SmoothCoverage(SdSegment(x, y, -0.02f, -0.38f, 0.36f, 0.00f) - 0.052f, aa);
        float headTip = SmoothCoverage(SdTriangle(x, y, 0.24f, -0.24f, 0.44f, -0.04f, 0.36f, 0.08f), aa);
        float cart = SmoothCoverage(SdBox(x - 0.14f, y - 0.24f, 0.18f, 0.12f), aa);
        return MathF.Max(MathF.Max(handle, headA), MathF.Max(headTip, cart));
    }

    private static float MaskImprovementFarm(float x, float y, float aa)
    {
        float barn = SmoothCoverage(SdBox(x + 0.12f, y - 0.08f, 0.22f, 0.20f), aa);
        float roof = SmoothCoverage(SdTriangle(x, y, -0.12f, -0.36f, -0.38f, -0.10f, 0.14f, -0.10f), aa);
        float row1 = SmoothCoverage(SdSegment(x, y, -0.40f, 0.34f, 0.40f, 0.34f) - 0.036f, aa);
        float row2 = SmoothCoverage(SdSegment(x, y, 0.16f, 0.18f, 0.42f, 0.18f) - 0.036f, aa);
        return MathF.Max(MathF.Max(barn, roof), MathF.Max(row1, row2));
    }

    private static float MaskImprovementPlantation(float x, float y, float aa)
    {
        float canopyL = SmoothCoverage(SdCircle(x, y, -0.16f, -0.10f, 0.18f), aa);
        float canopyR = SmoothCoverage(SdCircle(x, y, 0.16f, -0.10f, 0.18f), aa);
        float canopyTop = SmoothCoverage(SdCircle(x, y, 0.0f, -0.26f, 0.18f), aa);
        float trunk = SmoothCoverage(SdBox(x, y - 0.20f, 0.06f, 0.20f), aa);
        float crate = SmoothCoverage(SdBox(x, y - 0.34f, 0.34f, 0.045f), aa);
        return MathF.Max(MathF.Max(canopyL, canopyR), MathF.Max(canopyTop, MathF.Max(trunk, crate)));
    }

    private static float MaskImprovementOilWell(float x, float y, float aa)
    {
        float post = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.16f, -0.18f, 0.36f, 0.18f, 0.36f), aa);
        float beam = SmoothCoverage(SdSegment(x, y, -0.36f, -0.26f, 0.36f, -0.06f) - 0.052f, aa);
        float head = SmoothCoverage(SdBox(x + 0.34f, y + 0.22f, 0.06f, 0.14f), aa);
        float rod = SmoothCoverage(SdSegment(x, y, -0.34f, -0.08f, -0.34f, 0.36f) - 0.030f, aa);
        return MathF.Max(MathF.Max(post, beam), MathF.Max(head, rod));
    }

    private static float MaskImprovementFishingBoats(float x, float y, float aa)
    {
        float hull = SmoothCoverage(SdBox(x, y - 0.22f, 0.34f, 0.09f), aa);
        float sail = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.40f, -0.24f, 0.08f, 0.04f, 0.08f), aa);
        float cabin = SmoothCoverage(SdBox(x - 0.16f, y - 0.06f, 0.10f, 0.10f), aa);
        float wave = SmoothCoverage(SdSegment(x, y, -0.42f, 0.38f, 0.42f, 0.38f) - 0.032f, aa);
        return MathF.Max(MathF.Max(hull, sail), MathF.Max(cabin, wave));
    }

    private static Color SampleForestDecal(float x, float y, float aa)
    {
        Color darkTree = Color.FromHtml("#2E623D");
        Color lightTree = Color.FromHtml("#3C7A4D");
        Color trunk = Color.FromHtml("#4B3B2B");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float Tx, float Ty, float Scale, bool Light)> trees =
        [
            (-0.34f, -0.12f, 0.90f, false),
            (0.28f, -0.16f, 0.85f, true),
            (-0.02f, 0.02f, 1.05f, true),
            (-0.32f, 0.34f, 0.82f, true),
            (0.30f, 0.32f, 0.88f, false),
        ];

        foreach ((float tx, float ty, float s, bool isLight) in trees)
        {
            float trunkMask = SmoothCoverage(SdBox(x - tx, y - (ty + (0.14f * s)), 0.03f * s, 0.08f * s), aa);
            if (trunkMask > 0.0f)
            {
                result = BlendOver(result, new Color(trunk.R, trunk.G, trunk.B, trunkMask * 0.85f));
            }

            float upper = SmoothCoverage(SdTriangle(x, y, tx, ty - (0.30f * s), tx - (0.16f * s), ty - (0.04f * s), tx + (0.16f * s), ty - (0.04f * s)), aa);
            float lower = SmoothCoverage(SdTriangle(x, y, tx, ty - (0.16f * s), tx - (0.20f * s), ty + (0.12f * s), tx + (0.20f * s), ty + (0.12f * s)), aa);
            float crown = MathF.Max(upper, lower);
            if (crown > 0.0f)
            {
                Color c = isLight ? lightTree : darkTree;
                result = BlendOver(result, new Color(c.R, c.G, c.B, crown * 0.88f));
            }
        }

        return result;
    }

    private static Color SampleMountainDecal(float x, float y, float aa)
    {
        Color rockDark = Color.FromHtml("#746754");
        Color rockLight = Color.FromHtml("#8C7E69");
        Color snow = Color.FromHtml("#F1F5F9");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        // Back-left peak
        float m1 = SmoothCoverage(SdTriangle(x, y, -0.22f, -0.44f, -0.68f, 0.36f, 0.24f, 0.36f), aa);
        if (m1 > 0.0f)
        {
            result = BlendOver(result, new Color(rockDark.R, rockDark.G, rockDark.B, m1 * 0.90f));
        }

        float s1 = SmoothCoverage(SdTriangle(x, y, -0.22f, -0.44f, -0.39f, -0.15f, -0.05f, -0.15f), aa);
        if (s1 > 0.0f)
        {
            result = BlendOver(result, new Color(snow.R, snow.G, snow.B, s1 * 0.95f));
        }

        // Front-right peak
        float m2 = SmoothCoverage(SdTriangle(x, y, 0.24f, -0.32f, -0.22f, 0.44f, 0.70f, 0.44f), aa);
        if (m2 > 0.0f)
        {
            result = BlendOver(result, new Color(rockLight.R, rockLight.G, rockLight.B, m2 * 0.94f));
        }

        float s2 = SmoothCoverage(SdTriangle(x, y, 0.24f, -0.32f, 0.08f, -0.05f, 0.40f, -0.05f), aa);
        if (s2 > 0.0f)
        {
            result = BlendOver(result, new Color(snow.R, snow.G, snow.B, s2 * 0.96f));
        }

        return result;
    }

    private static Color SampleHillsDecal(float x, float y, float aa)
    {
        Color hillA = Color.FromHtml("#7B8152");
        Color hillB = Color.FromHtml("#8E9461");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        float arcA = SmoothCoverage(MathF.Abs(SdCircle(x, y, -0.20f, 0.22f, 0.34f)) - 0.045f, aa) * (y < 0.16f ? 1.0f : 0.0f);
        float arcB = SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.22f, 0.32f, 0.30f)) - 0.045f, aa) * (y < 0.26f ? 1.0f : 0.0f);

        if (arcA > 0.0f)
        {
            result = BlendOver(result, new Color(hillA.R, hillA.G, hillA.B, arcA * 0.85f));
        }

        if (arcB > 0.0f)
        {
            result = BlendOver(result, new Color(hillB.R, hillB.G, hillB.B, arcB * 0.88f));
        }

        return result;
    }

    private static Color SamplePlainsDecal(float x, float y, float aa)
    {
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float Fx, float Fy, string Hex)> blossoms =
        [
            (-0.34f, -0.22f, "#FDE047"),
            (0.28f, -0.26f, "#FFFBEB"),
            (-0.08f, 0.06f, "#F472B6"),
            (-0.32f, 0.30f, "#FFFBEB"),
            (0.32f, 0.24f, "#FDE047"),
        ];
        foreach ((float fx, float fy, string hex) in blossoms)
        {
            float m = SmoothCoverage(SdCircle(x, y, fx, fy, 0.075f), aa);
            if (m > 0.0f)
            {
                Color c = Color.FromHtml(hex);
                result = BlendOver(result, new Color(c.R, c.G, c.B, m * 0.90f));
            }
        }

        return result;
    }

    private static Color SampleDunesDecal(float x, float y, float aa)
    {
        Color crest = Color.FromHtml("#B4832C");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float w1 = SmoothCoverage(MathF.Abs(y + 0.16f - (0.14f * MathF.Sin(x * 4.2f))) - 0.036f, aa) * (MathF.Abs(x) < 0.62f ? 1.0f : 0.0f);
        float w2 = SmoothCoverage(MathF.Abs(y - 0.18f - (0.14f * MathF.Sin((x * 4.2f) + 0.9f))) - 0.036f, aa) * (MathF.Abs(x) < 0.56f ? 1.0f : 0.0f);
        float m = MathF.Max(w1, w2);
        if (m > 0.0f)
        {
            result = BlendOver(result, new Color(crest.R, crest.G, crest.B, m * 0.86f));
        }

        return result;
    }

    private static Color SampleOasisDecal(float x, float y, float aa)
    {
        Color water = Color.FromHtml("#06B6D4");
        Color palm = Color.FromHtml("#15803D");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float pool = SmoothCoverage(SdCircle(x, y, 0.0f, 0.12f, 0.30f), aa);
        if (pool > 0.0f)
        {
            result = BlendOver(result, new Color(water.R, water.G, water.B, pool * 0.92f));
        }

        float fronds = MathF.Max(
            SmoothCoverage(SdTriangle(x, y, 0.22f, -0.18f, -0.02f, -0.34f, 0.12f, -0.04f), aa),
            SmoothCoverage(SdTriangle(x, y, 0.22f, -0.18f, 0.46f, -0.34f, 0.32f, -0.04f), aa));
        if (fronds > 0.0f)
        {
            result = BlendOver(result, new Color(palm.R, palm.G, palm.B, fronds * 0.95f));
        }

        return result;
    }

    private static Color SampleJungleDecal(float x, float y, float aa)
    {
        Color deep = Color.FromHtml("#14532D");
        Color lush = Color.FromHtml("#22C55E");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float Cx, float Cy, float R, bool Bright)> blobs =
        [
            (-0.24f, -0.14f, 0.22f, false),
            (0.24f, -0.12f, 0.20f, true),
            (0.0f, 0.12f, 0.26f, true),
            (-0.22f, 0.26f, 0.18f, false),
            (0.24f, 0.26f, 0.18f, false),
        ];
        foreach ((float cx, float cy, float r, bool bright) in blobs)
        {
            float m = SmoothCoverage(SdCircle(x, y, cx, cy, r), aa);
            if (m > 0.0f)
            {
                Color c = bright ? lush : deep;
                result = BlendOver(result, new Color(c.R, c.G, c.B, m * 0.88f));
            }
        }

        return result;
    }

    private static Color SampleMarshDecal(float x, float y, float aa)
    {
        Color pool = Color.FromHtml("#0E7490");
        Color reed = Color.FromHtml("#65A30D");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float p1 = SmoothCoverage(SdCircle(x, y, -0.12f, 0.14f, 0.24f), aa);
        if (p1 > 0.0f)
        {
            result = BlendOver(result, new Color(pool.R, pool.G, pool.B, p1 * 0.84f));
        }

        float reeds = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.18f, 0.24f, 0.18f, -0.26f) - 0.032f, aa),
            SmoothCoverage(SdSegment(x, y, 0.32f, 0.26f, 0.34f, -0.18f) - 0.030f, aa));
        if (reeds > 0.0f)
        {
            result = BlendOver(result, new Color(reed.R, reed.G, reed.B, reeds * 0.92f));
        }

        return result;
    }

    private static Color SampleTundraDecal(float x, float y, float aa)
    {
        Color pine = Color.FromHtml("#3B6B62");
        Color frost = Color.FromHtml("#E2EFF8");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float body = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.26f, 0.28f, 0.26f, 0.28f), aa);
        float cap = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.12f, -0.05f, 0.12f, -0.05f), aa);
        if (body > 0.0f) result = BlendOver(result, new Color(pine.R, pine.G, pine.B, body * 0.88f));
        if (cap > 0.0f) result = BlendOver(result, new Color(frost.R, frost.G, frost.B, cap * 0.94f));
        return result;
    }

    private static Color SampleSnowDecal(float x, float y, float aa)
    {
        Color ice = Color.FromHtml("#93C5FD");
        float armA = SmoothCoverage(SdSegment(x, y, -0.32f, 0.0f, 0.32f, 0.0f) - 0.035f, aa);
        float armB = SmoothCoverage(SdSegment(x, y, -0.22f, -0.22f, 0.22f, 0.22f) - 0.035f, aa);
        float armC = SmoothCoverage(SdSegment(x, y, -0.22f, 0.22f, 0.22f, -0.22f) - 0.035f, aa);
        float m = MathF.Max(armA, MathF.Max(armB, armC));
        return m > 0.0f ? new Color(ice.R, ice.G, ice.B, m * 0.86f) : new Color(0.0f, 0.0f, 0.0f, 0.0f);
    }

    private static Color SampleGlacierDecal(float x, float y, float aa)
    {
        Color iceMid = Color.FromHtml("#38BDF8");
        Color iceBright = Color.FromHtml("#E0F2FE");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float g1 = SmoothCoverage(SdTriangle(x, y, -0.14f, -0.44f, -0.52f, 0.36f, 0.22f, 0.36f), aa);
        float g2 = SmoothCoverage(SdTriangle(x, y, 0.22f, -0.28f, -0.08f, 0.40f, 0.54f, 0.40f), aa);
        if (g1 > 0.0f) result = BlendOver(result, new Color(iceMid.R, iceMid.G, iceMid.B, g1 * 0.92f));
        if (g2 > 0.0f) result = BlendOver(result, new Color(iceBright.R, iceBright.G, iceBright.B, g2 * 0.92f));
        return result;
    }

    private static Color SampleVolcanoDecal(float x, float y, float aa)
    {
        Color cone = Color.FromHtml("#44403C");
        Color lava = Color.FromHtml("#FF5500");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float body = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.54f, 0.42f, 0.54f, 0.42f), aa);
        if (body > 0.0f) result = BlendOver(result, new Color(cone.R, cone.G, cone.B, body * 0.94f));
        float glow = SmoothCoverage(SdCircle(x, y, 0.0f, -0.28f, 0.16f), aa);
        if (glow > 0.0f) result = BlendOver(result, new Color(lava.R, lava.G, lava.B, glow * 0.98f));
        return result;
    }

    private static Color SampleCoralReefDecal(float x, float y, float aa)
    {
        Color pink = Color.FromHtml("#FB7185");
        Color orange = Color.FromHtml("#FB923C");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float c1 = SmoothCoverage(SdCircle(x, y, -0.22f, 0.04f, 0.14f), aa);
        float c2 = SmoothCoverage(SdCircle(x, y, 0.20f, -0.08f, 0.13f), aa);
        float c3 = SmoothCoverage(SdCircle(x, y, 0.04f, 0.24f, 0.12f), aa);
        if (c1 > 0.0f) result = BlendOver(result, new Color(pink.R, pink.G, pink.B, c1 * 0.92f));
        if (c2 > 0.0f) result = BlendOver(result, new Color(orange.R, orange.G, orange.B, c2 * 0.92f));
        if (c3 > 0.0f) result = BlendOver(result, new Color(pink.R, pink.G, pink.B, c3 * 0.90f));
        return result;
    }

    private static Color SampleFlavorBadge(SymbolicBadgeKind kind, float x, float y, float aa)
    {
        (Color ringAccent, Color glyphColor) = kind switch
        {
            SymbolicBadgeKind.FlavorWheat => (Color.FromHtml("#FACC15"), Color.FromHtml("#FEF08A")),
            SymbolicBadgeKind.FlavorCattle => (Color.FromHtml("#34D399"), Color.FromHtml("#FDE68A")),
            SymbolicBadgeKind.FlavorBananas => (Color.FromHtml("#A3E635"), Color.FromHtml("#FDE047")),
            SymbolicBadgeKind.FlavorDates => (Color.FromHtml("#34D399"), Color.FromHtml("#FDBA74")),
            SymbolicBadgeKind.FlavorFish => (Color.FromHtml("#38BDF8"), Color.FromHtml("#FDE047")),
            SymbolicBadgeKind.FlavorTunaSchools => (Color.FromHtml("#0EA5E9"), Color.FromHtml("#E0F2FE")),
            SymbolicBadgeKind.FlavorWhales => (Color.FromHtml("#60A5FA"), Color.FromHtml("#93C5FD")),
            SymbolicBadgeKind.FlavorSharks => (Color.FromHtml("#22D3EE"), Color.FromHtml("#CBD5E1")),
            SymbolicBadgeKind.FlavorGrapes => (Color.FromHtml("#C084FC"), Color.FromHtml("#D8B4FE")),
            SymbolicBadgeKind.FlavorGold => (Color.FromHtml("#FACC15"), Color.FromHtml("#FEF08A")),
            SymbolicBadgeKind.FlavorGems => (Color.FromHtml("#F472B6"), Color.FromHtml("#FBCFE8")),
            SymbolicBadgeKind.FlavorSpices => (Color.FromHtml("#FB923C"), Color.FromHtml("#FED7AA")),
            SymbolicBadgeKind.FlavorPearls => (Color.FromHtml("#F9A8D4"), Color.FromHtml("#FFFBEB")),
            SymbolicBadgeKind.FlavorAncientRuins => (Color.FromHtml("#2DD4BF"), Color.FromHtml("#FDE68A")),
            SymbolicBadgeKind.FlavorStone => (Color.FromHtml("#CBD5E1"), Color.FromHtml("#E2E8F0")),
            SymbolicBadgeKind.FlavorIron => (Color.FromHtml("#93C5FD"), Color.FromHtml("#DBEAFE")),
            SymbolicBadgeKind.FlavorHardwood => (Color.FromHtml("#D97706"), Color.FromHtml("#FDBA74")),
            SymbolicBadgeKind.FlavorCoal => (Color.FromHtml("#F97316"), Color.FromHtml("#CBD5E1")),
            SymbolicBadgeKind.FlavorOil => (Color.FromHtml("#38BDF8"), Color.FromHtml("#FACC15")),
            SymbolicBadgeKind.FlavorUranium => (Color.FromHtml("#A3E635"), Color.FromHtml("#D9F99D")),
            SymbolicBadgeKind.FlavorGeothermalVent => (Color.FromHtml("#22D3EE"), Color.FromHtml("#ECFEFF")),
            _ => (Color.FromHtml("#34D399"), IconWhite),
        };

        float r = MathF.Sqrt((x * x) + (y * y));
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        float haloT = MathF.Max(0.0f, 1.0f - MathF.Abs(r - 0.74f) / 0.16f);
        result = BlendOver(result, new Color(ringAccent.R, ringAccent.G, ringAccent.B, haloT * haloT * 0.45f));

        float fillMask = SmoothCoverage(r - 0.68f, aa);
        result = BlendOver(result, new Color(MedallionCore.R, MedallionCore.G, MedallionCore.B, fillMask * 0.95f));

        float ringMask = SmoothCoverage(MathF.Abs(r - 0.69f) - 0.055f, aa);
        result = BlendOver(result, new Color(ringAccent.R, ringAccent.G, ringAccent.B, ringMask));

        float glyphMask = kind switch
        {
            SymbolicBadgeKind.FlavorWhales => MathF.Max(
                SmoothCoverage(SdCircle(x, y - 0.08f, 0.0f, 0.0f, 0.26f), aa),
                MathF.Max(
                    SmoothCoverage(SdSegment(x, y, 0.0f, -0.10f, -0.18f, -0.34f) - 0.045f, aa),
                    SmoothCoverage(SdSegment(x, y, 0.0f, -0.10f, 0.18f, -0.34f) - 0.045f, aa))),
            SymbolicBadgeKind.FlavorSharks => SmoothCoverage(SdTriangle(x, y, 0.04f, -0.36f, -0.30f, 0.28f, 0.26f, 0.28f), aa),
            SymbolicBadgeKind.FlavorTunaSchools or SymbolicBadgeKind.FlavorFish => MathF.Max(
                SmoothCoverage(SdDiamond(x + 0.06f, y, 0.26f, 0.14f), aa),
                SmoothCoverage(SdTriangle(x, y, 0.18f, 0.0f, 0.38f, -0.16f, 0.38f, 0.16f), aa)),
            SymbolicBadgeKind.FlavorBananas => SmoothCoverage(MathF.Abs(SdCircle(x, y, -0.16f, -0.06f, 0.34f)) - 0.07f, aa) * (x > -0.12f ? 1.0f : 0.0f),
            SymbolicBadgeKind.FlavorGrapes => MathF.Max(
                SmoothCoverage(SdCircle(x, y, -0.12f, -0.08f, 0.11f), aa),
                MathF.Max(
                    SmoothCoverage(SdCircle(x, y, 0.12f, -0.08f, 0.11f), aa),
                    SmoothCoverage(SdCircle(x, y, 0.0f, 0.14f, 0.12f), aa))),
            SymbolicBadgeKind.FlavorPearls => SmoothCoverage(SdCircle(x, y, 0.0f, 0.02f, 0.22f), aa),
            SymbolicBadgeKind.FlavorWheat or SymbolicBadgeKind.FlavorDates => MathF.Max(
                SmoothCoverage(SdSegment(x, y, 0.0f, 0.34f, 0.0f, -0.34f) - 0.045f, aa),
                MathF.Max(
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, -0.22f, -0.02f, 0.0f, 0.14f), aa),
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, 0.22f, -0.02f, 0.0f, 0.14f), aa))),
            SymbolicBadgeKind.FlavorOil => SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, -0.22f, 0.22f, 0.22f, 0.22f), aa),
            SymbolicBadgeKind.FlavorUranium => MathF.Max(
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.11f), aa),
                SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.30f)) - 0.045f, aa)),
            SymbolicBadgeKind.FlavorGems or SymbolicBadgeKind.FlavorGold => SmoothCoverage(SdDiamond(x, y, 0.30f, 0.32f), aa),
            SymbolicBadgeKind.FlavorAncientRuins => MathF.Max(
                SmoothCoverage(SdBox(x + 0.16f, y, 0.06f, 0.26f), aa),
                MathF.Max(
                    SmoothCoverage(SdBox(x - 0.16f, y, 0.06f, 0.26f), aa),
                    SmoothCoverage(SdBox(x, y + 0.24f, 0.28f, 0.06f), aa))),
            SymbolicBadgeKind.FlavorIron or SymbolicBadgeKind.FlavorStone => SmoothCoverage(SdBox(x, y, 0.24f, 0.22f), aa),
            SymbolicBadgeKind.FlavorCoal or SymbolicBadgeKind.FlavorGeothermalVent => MathF.Max(
                SmoothCoverage(SdTriangle(x, y, 0.08f, -0.36f, -0.22f, 0.04f, 0.06f, 0.04f), aa),
                SmoothCoverage(SdTriangle(x, y, -0.06f, 0.0f, 0.22f, 0.0f, -0.08f, 0.36f), aa)),
            _ => SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.22f), aa),
        };

        if (glyphMask > 0.0f)
        {
            result = BlendOver(result, new Color(glyphColor.R, glyphColor.G, glyphColor.B, glyphMask));
        }

        return result;
    }

    private static float SmoothCoverage(float sdf, float aa) =>
        Math.Clamp(0.5f - (sdf / aa), 0.0f, 1.0f);

    private static Color BlendOver(Color dst, Color src)
    {
        float outA = src.A + (dst.A * (1.0f - src.A));
        if (outA <= 0.0001f)
        {
            return new Color(0.0f, 0.0f, 0.0f, 0.0f);
        }

        float invOutA = 1.0f / outA;
        return new Color(
            ((src.R * src.A) + (dst.R * dst.A * (1.0f - src.A))) * invOutA,
            ((src.G * src.A) + (dst.G * dst.A * (1.0f - src.A))) * invOutA,
            ((src.B * src.A) + (dst.B * dst.A * (1.0f - src.A))) * invOutA,
            outA);
    }

    private static float SdCircle(float x, float y, float cx, float cy, float r)
    {
        float dx = x - cx;
        float dy = y - cy;
        return MathF.Sqrt((dx * dx) + (dy * dy)) - r;
    }

    private static float SdBox(float x, float y, float halfW, float halfH)
    {
        float dx = MathF.Abs(x) - halfW;
        float dy = MathF.Abs(y) - halfH;
        float outDist = MathF.Sqrt((MathF.Max(dx, 0.0f) * MathF.Max(dx, 0.0f)) + (MathF.Max(dy, 0.0f) * MathF.Max(dy, 0.0f)));
        return outDist + MathF.Min(MathF.Max(dx, dy), 0.0f);
    }

    private static float SdDiamond(float x, float y, float halfW, float halfH) =>
        ((MathF.Abs(x) / halfW) + (MathF.Abs(y) / halfH) - 1.0f) * MathF.Min(halfW, halfH) * 0.7f;

    private static float SdSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float pax = px - ax;
        float pay = py - ay;
        float bax = bx - ax;
        float bay = by - ay;
        float lenSq = (bax * bax) + (bay * bay);
        float h = lenSq > 0.000001f ? Math.Clamp(((pax * bax) + (pay * bay)) / lenSq, 0.0f, 1.0f) : 0.0f;
        float dx = pax - (bax * h);
        float dy = pay - (bay * h);
        return MathF.Sqrt((dx * dx) + (dy * dy));
    }

    private static float SdTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
    {
        float e0x = bx - ax;
        float e0y = by - ay;
        float e1x = cx - bx;
        float e1y = cy - by;
        float e2x = ax - cx;
        float e2y = ay - cy;

        float v0x = px - ax;
        float v0y = py - ay;
        float v1x = px - bx;
        float v1y = py - by;
        float v2x = px - cx;
        float v2y = py - cy;

        float pq0x = v0x - (e0x * Math.Clamp(((v0x * e0x) + (v0y * e0y)) / ((e0x * e0x) + (e0y * e0y)), 0.0f, 1.0f));
        float pq0y = v0y - (e0y * Math.Clamp(((v0x * e0x) + (v0y * e0y)) / ((e0x * e0x) + (e0y * e0y)), 0.0f, 1.0f));
        float pq1x = v1x - (e1x * Math.Clamp(((v1x * e1x) + (v1y * e1y)) / ((e1x * e1x) + (e1y * e1y)), 0.0f, 1.0f));
        float pq1y = v1y - (e1y * Math.Clamp(((v1x * e1x) + (v1y * e1y)) / ((e1x * e1x) + (e1y * e1y)), 0.0f, 1.0f));
        float pq2x = v2x - (e2x * Math.Clamp(((v2x * e2x) + (v2y * e2y)) / ((e2x * e2x) + (e2y * e2y)), 0.0f, 1.0f));
        float pq2y = v2y - (e2y * Math.Clamp(((v2x * e2x) + (v2y * e2y)) / ((e2x * e2x) + (e2y * e2y)), 0.0f, 1.0f));

        float s = MathF.Sign((e0x * e2y) - (e0y * e2x));
        float d0 = (pq0x * pq0x) + (pq0y * pq0y);
        float c0 = s * ((v0x * e0y) - (v0y * e0x));
        float d1 = (pq1x * pq1x) + (pq1y * pq1y);
        float c1 = s * ((v1x * e1y) - (v1y * e1x));
        float d2 = (pq2x * pq2x) + (pq2y * pq2y);
        float c2 = s * ((v2x * e2y) - (v2y * e2x));

        float minD = MathF.Min(d0, MathF.Min(d1, d2));
        float minC = MathF.Min(c0, MathF.Min(c1, c2));
        return -MathF.Sqrt(minD) * MathF.Sign(minC);
    }
}
