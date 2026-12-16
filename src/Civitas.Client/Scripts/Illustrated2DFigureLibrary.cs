using System.Runtime.CompilerServices;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Procedural 256x256 crisp anti-aliased Modern Vector Boardgame 2D token cache
/// for immediate visual recognition of planetary units, settlements, specialized sites,
/// city landmarks, tile improvements, and space vessels/planets in 90° 2D and strategic views.
/// </summary>
internal sealed partial class Illustrated2DFigureLibrary : IDisposable
{
    public const int TextureSize = 256;

    private static readonly Color DefaultCyanRing = Color.FromHtml("#4B9DA8");
    private static readonly Color DarkInk = Color.FromHtml("#141C26");
    private static readonly Color BasePadDark = Color.FromHtml("#182534");
    private static readonly Color BasePadInner = Color.FromHtml("#213448");

    private readonly Dictionary<(SymbolicBadgeKind Kind, uint RingRgba), ImageTexture> _textures = [];
    private bool _disposed;

    public Illustrated2DFigureLibrary()
    {
        PrebuildDefaults();
    }

    public static bool SupportsKind(SymbolicBadgeKind kind) => kind switch
    {
        SymbolicBadgeKind.SettlerWagon => true,
        SymbolicBadgeKind.PioneerCamp => true,
        SymbolicBadgeKind.AncientCity => true,
        SymbolicBadgeKind.BorderCrossing => true,
        SymbolicBadgeKind.SpaceProbe => true,
        SymbolicBadgeKind.Spaceport => true,
        SymbolicBadgeKind.JumpGate => true,
        SymbolicBadgeKind.ColonyShip => true,
        SymbolicBadgeKind.CityTownHall => true,
        SymbolicBadgeKind.CityGranary => true,
        SymbolicBadgeKind.CityMarketplace => true,
        SymbolicBadgeKind.CityBarracks => true,
        SymbolicBadgeKind.CityUniversity => true,
        SymbolicBadgeKind.CityPowerPlant => true,
        SymbolicBadgeKind.SiteOutpost => true,
        SymbolicBadgeKind.SiteSmallCity => true,
        SymbolicBadgeKind.SiteLargeCity => true,
        SymbolicBadgeKind.SiteBorderPost => true,
        SymbolicBadgeKind.SiteIndustrialDistrict => true,
        SymbolicBadgeKind.SiteSecretResearchFacility => true,
        SymbolicBadgeKind.SiteIntelligenceHeadquarters => true,
        SymbolicBadgeKind.SiteMilitaryZone => true,
        SymbolicBadgeKind.UnitWarrior => true,
        SymbolicBadgeKind.UnitSecretAgent => true,
        SymbolicBadgeKind.UnitSecretPolice => true,
        SymbolicBadgeKind.UnitBorderGuard => true,
        SymbolicBadgeKind.UnitRoadBuilder => true,
        SymbolicBadgeKind.ImprovementMine => true,
        SymbolicBadgeKind.ImprovementFarm => true,
        SymbolicBadgeKind.ImprovementPlantation => true,
        SymbolicBadgeKind.ImprovementOilWell => true,
        SymbolicBadgeKind.ImprovementFishingBoats => true,
        SymbolicBadgeKind.PlanetEarth => true,
        SymbolicBadgeKind.PlanetMars => true,
        SymbolicBadgeKind.ShowcaseAnadolu => true,
        SymbolicBadgeKind.ShowcaseAltay => true,
        SymbolicBadgeKind.ShowcaseKaan => true,
        SymbolicBadgeKind.ShowcaseBayraktar => true,
        SymbolicBadgeKind.UnitScout => true,
        SymbolicBadgeKind.UnitExplorerShip => true,
        SymbolicBadgeKind.UnitEnvoy => true,
        SymbolicBadgeKind.UnitReconAirship => true,
        SymbolicBadgeKind.SpaceSensorBuoy => true,
        SymbolicBadgeKind.SpaceMiningVessel => true,
        SymbolicBadgeKind.CityLibrary => true,
        SymbolicBadgeKind.CityWorkshop => true,
        SymbolicBadgeKind.CityWall => true,
        SymbolicBadgeKind.CityConstruction => true,
        _ => false,
    };

    public ImageTexture? GetTexture(SymbolicBadgeKind kind, Color? factionRingColor = null)
    {
        if (_disposed || !SupportsKind(kind))
        {
            return null;
        }

        Color ringColor = factionRingColor ?? ResolveDefaultRingColor(kind);
        uint keyRgba = ringColor.ToRgba32();
        var cacheKey = (kind, keyRgba);
        if (_textures.TryGetValue(cacheKey, out ImageTexture? existing))
        {
            return existing;
        }

        ImageTexture created = BuildFigureTexture(kind, ringColor);
        _textures[cacheKey] = created;
        return created;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (ImageTexture tex in _textures.Values)
        {
            tex.Dispose();
        }

        _textures.Clear();
    }

    private void PrebuildDefaults()
    {
        foreach (SymbolicBadgeKind kind in Enum.GetValues<SymbolicBadgeKind>())
        {
            if (!SupportsKind(kind))
            {
                continue;
            }

            Color ringColor = ResolveDefaultRingColor(kind);
            _textures[(kind, ringColor.ToRgba32())] = BuildFigureTexture(kind, ringColor);
        }
    }

    private static Color ResolveDefaultRingColor(SymbolicBadgeKind kind) => kind switch
    {
        SymbolicBadgeKind.SiteLargeCity => Color.FromHtml("#B89246"),
        SymbolicBadgeKind.SiteBorderPost => Color.FromHtml("#4D9674"),
        SymbolicBadgeKind.SiteIndustrialDistrict => Color.FromHtml("#B5803D"),
        SymbolicBadgeKind.SiteSecretResearchFacility => Color.FromHtml("#84629E"),
        SymbolicBadgeKind.SiteMilitaryZone => Color.FromHtml("#AC5A54"),
        SymbolicBadgeKind.ImprovementMine => Color.FromHtml("#B5803D"),
        SymbolicBadgeKind.ImprovementFarm => Color.FromHtml("#58966E"),
        SymbolicBadgeKind.ImprovementPlantation => Color.FromHtml("#7E964A"),
        SymbolicBadgeKind.ImprovementOilWell => Color.FromHtml("#528DA8"),
        SymbolicBadgeKind.ImprovementFishingBoats => Color.FromHtml("#4B9DA8"),
        SymbolicBadgeKind.PlanetEarth => Color.FromHtml("#4B9DA8"),
        SymbolicBadgeKind.PlanetMars => Color.FromHtml("#B36A44"),
        SymbolicBadgeKind.ShowcaseAnadolu => Color.FromHtml("#38BDF8"),
        SymbolicBadgeKind.ShowcaseAltay => Color.FromHtml("#E30A17"),
        SymbolicBadgeKind.ShowcaseKaan => Color.FromHtml("#E30A17"),
        SymbolicBadgeKind.ShowcaseBayraktar => Color.FromHtml("#D6A84E"),
        SymbolicBadgeKind.UnitScout => Color.FromHtml("#22C55E"),
        SymbolicBadgeKind.UnitExplorerShip => Color.FromHtml("#0EA5E9"),
        SymbolicBadgeKind.UnitEnvoy => Color.FromHtml("#F59E0B"),
        SymbolicBadgeKind.UnitReconAirship => Color.FromHtml("#38BDF8"),
        SymbolicBadgeKind.SpaceSensorBuoy => Color.FromHtml("#22D3EE"),
        SymbolicBadgeKind.SpaceMiningVessel => Color.FromHtml("#FB923C"),
        SymbolicBadgeKind.CityLibrary => Color.FromHtml("#2DD4BF"),
        SymbolicBadgeKind.CityWorkshop => Color.FromHtml("#F59E0B"),
        SymbolicBadgeKind.CityWall => Color.FromHtml("#94A3B8"),
        SymbolicBadgeKind.CityConstruction => Color.FromHtml("#FBBF24"),
        _ => DefaultCyanRing,
    };

    private static ImageTexture BuildFigureTexture(SymbolicBadgeKind kind, Color ringColor)
    {
        var canvas = new FigureCanvas(TextureSize);
        DrawFigure(canvas, kind, ringColor);
        return canvas.ToTexture();
    }

    private static void DrawFigure(FigureCanvas c, SymbolicBadgeKind kind, Color ringColor)
    {
        switch (kind)
        {
            case SymbolicBadgeKind.SettlerWagon:
                DrawSettlerWagon(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitWarrior:
                DrawUnitWarrior(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitSecretAgent:
                DrawUnitSecretAgent(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitSecretPolice:
                DrawUnitSecretPolice(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitBorderGuard:
                DrawUnitBorderGuard(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitRoadBuilder:
                DrawUnitRoadBuilder(c, ringColor);
                break;
            case SymbolicBadgeKind.PioneerCamp:
                DrawPioneerCamp(c, ringColor);
                break;
            case SymbolicBadgeKind.AncientCity:
                DrawAncientCity(c, ringColor);
                break;
            case SymbolicBadgeKind.SiteOutpost:
                DrawSiteOutpost(c, ringColor);
                break;
            case SymbolicBadgeKind.SiteSmallCity:
                DrawSiteSmallCity(c, ringColor);
                break;
            case SymbolicBadgeKind.SiteLargeCity:
                DrawSiteLargeCity(c, ringColor);
                break;
            case SymbolicBadgeKind.SiteBorderPost:
                DrawSiteBorderPost(c, ringColor);
                break;
            case SymbolicBadgeKind.SiteIndustrialDistrict:
                DrawSiteIndustrialDistrict(c, ringColor);
                break;
            case SymbolicBadgeKind.SiteSecretResearchFacility:
                DrawSiteSecretResearchFacility(c, ringColor);
                break;
            case SymbolicBadgeKind.SiteIntelligenceHeadquarters:
                DrawSiteIntelligenceHeadquarters(c, ringColor);
                break;
            case SymbolicBadgeKind.SiteMilitaryZone:
                DrawSiteMilitaryZone(c, ringColor);
                break;
            case SymbolicBadgeKind.SpaceProbe:
                DrawSpaceProbe(c, ringColor);
                break;
            case SymbolicBadgeKind.ColonyShip:
                DrawColonyShip(c, ringColor);
                break;
            case SymbolicBadgeKind.Spaceport:
                DrawSpaceport(c, ringColor);
                break;
            case SymbolicBadgeKind.JumpGate:
                DrawJumpGate(c, ringColor);
                break;
            case SymbolicBadgeKind.BorderCrossing:
                DrawBorderCrossing(c, ringColor);
                break;
            case SymbolicBadgeKind.CityTownHall:
                DrawCityTownHall(c, ringColor);
                break;
            case SymbolicBadgeKind.CityGranary:
                DrawCityGranary(c, ringColor);
                break;
            case SymbolicBadgeKind.CityMarketplace:
                DrawCityMarketplace(c, ringColor);
                break;
            case SymbolicBadgeKind.CityBarracks:
                DrawCityBarracks(c, ringColor);
                break;
            case SymbolicBadgeKind.CityUniversity:
                DrawCityUniversity(c, ringColor);
                break;
            case SymbolicBadgeKind.CityPowerPlant:
                DrawCityPowerPlant(c, ringColor);
                break;
            case SymbolicBadgeKind.CityLibrary:
                DrawCityLibrary(c, ringColor);
                break;
            case SymbolicBadgeKind.CityWorkshop:
                DrawCityWorkshop(c, ringColor);
                break;
            case SymbolicBadgeKind.CityWall:
                DrawCityWall(c, ringColor);
                break;
            case SymbolicBadgeKind.CityConstruction:
                DrawCityConstruction(c, ringColor);
                break;
            case SymbolicBadgeKind.ImprovementMine:
                DrawImprovementMine(c, ringColor);
                break;
            case SymbolicBadgeKind.ImprovementFarm:
                DrawImprovementFarm(c, ringColor);
                break;
            case SymbolicBadgeKind.ImprovementPlantation:
                DrawImprovementPlantation(c, ringColor);
                break;
            case SymbolicBadgeKind.ImprovementOilWell:
                DrawImprovementOilWell(c, ringColor);
                break;
            case SymbolicBadgeKind.ImprovementFishingBoats:
                DrawImprovementFishingBoats(c, ringColor);
                break;
            case SymbolicBadgeKind.PlanetEarth:
                DrawPlanetEarth(c, ringColor);
                break;
            case SymbolicBadgeKind.PlanetMars:
                DrawPlanetMars(c, ringColor);
                break;
            case SymbolicBadgeKind.ShowcaseAnadolu:
                DrawShowcaseAnadolu(c, ringColor);
                break;
            case SymbolicBadgeKind.ShowcaseAltay:
                DrawShowcaseAltay(c, ringColor);
                break;
            case SymbolicBadgeKind.ShowcaseKaan:
                DrawShowcaseKaan(c, ringColor);
                break;
            case SymbolicBadgeKind.ShowcaseBayraktar:
                DrawShowcaseBayraktar(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitScout:
                DrawUnitScout(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitExplorerShip:
                DrawUnitExplorerShip(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitEnvoy:
                DrawUnitEnvoy(c, ringColor);
                break;
            case SymbolicBadgeKind.UnitReconAirship:
                DrawUnitReconAirship(c, ringColor);
                break;
            case SymbolicBadgeKind.SpaceSensorBuoy:
                DrawSpaceSensorBuoy(c, ringColor);
                break;
            case SymbolicBadgeKind.SpaceMiningVessel:
                DrawSpaceMiningVessel(c, ringColor);
                break;
        }
    }

    // -------------------------------------------------------------------------
    // UNITS (#4)
    // -------------------------------------------------------------------------

}
