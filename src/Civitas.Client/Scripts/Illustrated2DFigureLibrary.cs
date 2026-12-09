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

    private static readonly Color DefaultCyanRing = Color.FromHtml("#22D3EE");
    private static readonly Color DarkInk = Color.FromHtml("#0B1524");
    private static readonly Color BasePadDark = Color.FromHtml("#0D1E32");
    private static readonly Color BasePadInner = Color.FromHtml("#152D49");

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
        SymbolicBadgeKind.PlanetEarth => Color.FromHtml("#22D3EE"),
        SymbolicBadgeKind.PlanetMars => Color.FromHtml("#F97316"),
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
        }
    }

    // -------------------------------------------------------------------------
    // UNITS (#4)
    // -------------------------------------------------------------------------

}
