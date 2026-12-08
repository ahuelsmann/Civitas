using System.Runtime.CompilerServices;
using Godot;

namespace Civitas.Client;

internal enum VisualSkin2DId
{
    IllustratedFigures = 0,
    SymbolicBadges = 1,
}

/// <summary>
/// Procedural 256x256 crisp anti-aliased multi-color layered 2D vector/canvas figure cache
/// for immediate visual recognition of planetary units, settlements, specialized sites,
/// city landmarks, and space vessels/structures in 90° 2D and strategic altitude modes.
/// </summary>
internal sealed class Illustrated2DFigureLibrary : IDisposable
{
    public const int TextureSize = 256;

    private static readonly Color DefaultCyanRing = Color.FromHtml("#22D3EE");
    private static readonly Color DarkInk = Color.FromHtml("#07111C");
    private static readonly Color BasePadDark = Color.FromHtml("#091929");
    private static readonly Color BasePadInner = Color.FromHtml("#112B44");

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
        }
    }

    // -------------------------------------------------------------------------
    // UNITS (#4)
    // -------------------------------------------------------------------------

    private static void DrawSettlerWagon(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.34f, 0.80f, 0.34f, ringColor, padOpacity: 0.72f);

        Color oxDark = Color.FromHtml("#6B3719");
        Color oxMid = Color.FromHtml("#924B23");
        Color oxLight = Color.FromHtml("#B36230");
        Color hornCream = Color.FromHtml("#F5E6C8");
        Color woodDark = Color.FromHtml("#5C3317");
        Color woodMid = Color.FromHtml("#9A5B2A");
        Color woodLight = Color.FromHtml("#BC783E");
        Color tarpTop = Color.FromHtml("#FFFDF5");
        Color tarpShade = Color.FromHtml("#E4D4B5");
        Color tarpShadow = Color.FromHtml("#9E8869");

        // Ground shadow under oxen and wagon
        c.FillShadowEllipse(-0.34f, 0.36f, 0.30f, 0.11f, 0.45f);
        c.FillShadowEllipse(0.26f, 0.34f, 0.38f, 0.13f, 0.48f);

        // Far-side wheels (partially occluded behind wagon bed)
        DrawWagonWheel(c, 0.02f, 0.24f, 0.14f, woodDark, woodMid, ringColor);
        DrawWagonWheel(c, 0.44f, 0.18f, 0.14f, woodDark, woodMid, ringColor);

        // Rear / left ox (slightly higher & deeper)
        DrawOxFigure(c, oxX: -0.34f, oxY: 0.13f, scale: 0.90f, oxDark, oxMid, oxLight, hornCream);

        // Wooden hitch tongue & yoke pole connecting oxen to wagon
        c.FillCapsule(-0.46f, 0.18f, 0.06f, 0.24f, 0.022f, woodDark, DarkInk, 0.010f);
        c.FillCapsule(-0.56f, 0.06f, -0.32f, 0.14f, 0.022f, woodLight, DarkInk, 0.010f);

        // Front / right ox (closer foreground)
        DrawOxFigure(c, oxX: -0.46f, oxY: 0.24f, scale: 1.0f, oxMid, oxLight, oxLight, hornCream);

        // Wooden wagon box (3/4 view, angled slightly right-back)
        ReadOnlySpan<Vector2> wagonBody =
        [
            new(-0.08f, 0.04f),
            new(0.58f, -0.04f),
            new(0.56f, 0.22f),
            new(-0.06f, 0.28f),
        ];
        c.FillPolygon(wagonBody, woodLight, woodDark, DarkInk, 0.018f);

        // Wagon cyan tech-trim rail + subtle crate inside front bed
        c.FillRoundBox(0.02f, 0.05f, 0.07f, 0.06f, 0.015f, 0.0f, woodLight, woodMid, DarkInk, 0.012f);
        c.FillCapsule(-0.02f, 0.17f, 0.52f, 0.11f, 0.015f, ringColor, null, 0.0f);

        // Curved covered tarp canopy (tall arched silhouette)
        ReadOnlySpan<Vector2> tarpCanopy =
        [
            new(-0.09f, 0.05f),
            new(-0.13f, -0.18f),
            new(-0.04f, -0.38f),
            new(0.16f, -0.49f),
            new(0.42f, -0.51f),
            new(0.58f, -0.42f),
            new(0.63f, -0.22f),
            new(0.59f, -0.02f),
        ];
        c.FillPolygon(tarpCanopy, tarpTop, tarpShade, DarkInk, 0.020f);

        // Subtle arched hoop ribs across tarp
        c.FillCapsule(0.10f, -0.46f, 0.14f, 0.03f, 0.011f, tarpShadow with { A = 0.45f }, null, 0.0f);
        c.FillCapsule(0.32f, -0.49f, 0.35f, 0.00f, 0.011f, tarpShadow with { A = 0.45f }, null, 0.0f);
        c.FillCapsule(0.50f, -0.44f, 0.51f, -0.02f, 0.011f, tarpShadow with { A = 0.45f }, null, 0.0f);

        // Dark front opening arch under tarp hood
        ReadOnlySpan<Vector2> hoodOpening =
        [
            new(-0.06f, 0.05f),
            new(-0.08f, -0.14f),
            new(-0.01f, -0.27f),
            new(0.07f, -0.20f),
            new(0.07f, 0.04f),
        ];
        c.FillPolygon(hoodOpening, Color.FromHtml("#3A2414"), Color.FromHtml("#1F120A"), DarkInk, 0.012f);

        // Near-side spoked wooden wheels (foreground)
        DrawWagonWheel(c, 0.14f, 0.30f, 0.165f, woodDark, woodLight, ringColor);
        DrawWagonWheel(c, 0.52f, 0.24f, 0.155f, woodDark, woodLight, ringColor);
    }

    private static void DrawOxFigure(
        FigureCanvas c,
        float oxX,
        float oxY,
        float scale,
        Color darkCoat,
        Color midCoat,
        Color lightCoat,
        Color hornCream)
    {
        // Four sturdy legs
        float legW = 0.024f * scale;
        c.FillCapsule(oxX - (0.11f * scale), oxY + (0.04f * scale), oxX - (0.12f * scale), oxY + (0.17f * scale), legW, darkCoat, DarkInk, 0.009f);
        c.FillCapsule(oxX - (0.04f * scale), oxY + (0.05f * scale), oxX - (0.05f * scale), oxY + (0.18f * scale), legW, midCoat, DarkInk, 0.009f);
        c.FillCapsule(oxX + (0.09f * scale), oxY + (0.04f * scale), oxX + (0.10f * scale), oxY + (0.17f * scale), legW, darkCoat, DarkInk, 0.009f);
        c.FillCapsule(oxX + (0.15f * scale), oxY + (0.04f * scale), oxX + (0.16f * scale), oxY + (0.16f * scale), legW, midCoat, DarkInk, 0.009f);

        // Barrel torso
        c.FillEllipse(oxX + (0.03f * scale), oxY, 0.165f * scale, 0.095f * scale, -0.06f, lightCoat, darkCoat, DarkInk, 0.014f);

        // Broad shoulder hump & head facing left
        c.FillEllipse(oxX - (0.13f * scale), oxY - (0.04f * scale), 0.085f * scale, 0.075f * scale, -0.35f, lightCoat, midCoat, DarkInk, 0.013f);
        c.FillCircle(oxX - (0.20f * scale), oxY - (0.04f * scale), 0.058f * scale, midCoat, darkCoat, DarkInk, 0.012f);

        // Pale muzzle & curved horns
        c.FillEllipse(oxX - (0.25f * scale), oxY - (0.01f * scale), 0.036f * scale, 0.028f * scale, 0.1f, hornCream, Color.FromHtml("#D6BE9C"), DarkInk, 0.008f);
        c.FillCapsule(oxX - (0.20f * scale), oxY - (0.09f * scale), oxX - (0.26f * scale), oxY - (0.15f * scale), 0.015f * scale, hornCream, DarkInk, 0.008f);
        c.FillCapsule(oxX - (0.16f * scale), oxY - (0.10f * scale), oxX - (0.19f * scale), oxY - (0.17f * scale), 0.015f * scale, hornCream, DarkInk, 0.008f);
    }

    private static void DrawWagonWheel(
        FigureCanvas c,
        float cx,
        float cy,
        float radius,
        Color rimDark,
        Color woodLight,
        Color hubGlow)
    {
        c.FillCircle(cx, cy, radius, rimDark, rimDark, DarkInk, 0.012f);
        c.FillCircle(cx, cy, radius * 0.72f, new Color(0.08f, 0.11f, 0.15f, 0.72f), new Color(0.08f, 0.11f, 0.15f, 0.72f), null, 0.0f);

        for (int i = 0; i < 4; i++)
        {
            float a = i * (MathF.PI * 0.25f);
            float dx = MathF.Cos(a) * (radius * 0.76f);
            float dy = MathF.Sin(a) * (radius * 0.76f);
            c.FillCapsule(cx - dx, cy - dy, cx + dx, cy + dy, radius * 0.085f, woodLight, null, 0.0f);
        }

        c.StrokeEllipse(cx, cy, radius * 0.85f, radius * 0.85f, radius * 0.22f, woodLight);
        c.FillCircle(cx, cy, radius * 0.26f, hubGlow, hubGlow, DarkInk, 0.009f);
    }

    private static void DrawUnitWarrior(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.68f, 0.26f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.02f, 0.46f, 0.40f, 0.13f, 0.48f);

        Color steelLight = Color.FromHtml("#E2E8F0");
        Color steelMid = Color.FromHtml("#64748B");
        Color steelDark = Color.FromHtml("#334155");
        Color bronzeGold = Color.FromHtml("#F59E0B");
        Color bronzeDark = Color.FromHtml("#B45309");
        Color crimson = Color.FromHtml("#DC2626");
        Color crimsonDark = Color.FromHtml("#7F1D1D");

        // Flowing crimson war cape behind torso
        ReadOnlySpan<Vector2> cape =
        [
            new(-0.08f, -0.22f),
            new(0.18f, -0.20f),
            new(0.28f, 0.34f),
            new(-0.18f, 0.36f),
        ];
        c.FillPolygon(cape, crimson, crimsonDark, DarkInk, 0.018f);

        // Upright spear shaft + steel leaf blade + crimson pennant on right
        c.FillCapsule(0.36f, 0.46f, 0.36f, -0.48f, 0.026f, Color.FromHtml("#78350F"), DarkInk, 0.012f);
        ReadOnlySpan<Vector2> spearTip =
        [
            new(0.36f, -0.78f),
            new(0.45f, -0.52f),
            new(0.36f, -0.42f),
            new(0.27f, -0.52f),
        ];
        c.FillPolygon(spearTip, steelLight, steelMid, DarkInk, 0.015f);
        ReadOnlySpan<Vector2> spearTassel =
        [
            new(0.36f, -0.42f),
            new(0.52f, -0.34f),
            new(0.36f, -0.27f),
        ];
        c.FillPolygon(spearTassel, crimson, crimsonDark, DarkInk, 0.010f);

        // Armored legs & greaves
        c.FillCapsule(-0.08f, 0.16f, -0.10f, 0.44f, 0.055f, steelMid, DarkInk, 0.014f);
        c.FillCapsule(0.12f, 0.16f, 0.15f, 0.44f, 0.055f, steelMid, DarkInk, 0.014f);

        // Armored cuirass torso & pauldrons
        c.FillRoundBox(0.03f, -0.02f, 0.18f, 0.22f, 0.06f, 0.0f, steelLight, steelDark, DarkInk, 0.018f);
        c.FillEllipse(0.21f, -0.14f, 0.10f, 0.08f, 0.30f, bronzeGold, bronzeDark, DarkInk, 0.014f);
        // Spear-holding forearm
        c.FillCapsule(0.18f, -0.06f, 0.34f, -0.04f, 0.045f, steelMid, DarkInk, 0.012f);

        // Crested helm & red plume
        ReadOnlySpan<Vector2> plume =
        [
            new(-0.10f, -0.50f),
            new(0.02f, -0.66f),
            new(0.16f, -0.58f),
            new(0.18f, -0.40f),
            new(-0.02f, -0.40f),
        ];
        c.FillPolygon(plume, crimson, crimsonDark, DarkInk, 0.015f);
        c.FillCircle(0.03f, -0.34f, 0.145f, steelLight, steelMid, DarkInk, 0.018f);
        c.FillRoundBox(0.03f, -0.32f, 0.09f, 0.032f, 0.015f, 0.0f, DarkInk, DarkInk, null, 0.0f);
        c.FillCapsule(0.03f, -0.48f, 0.03f, -0.30f, 0.018f, bronzeGold, DarkInk, 0.008f);

        // Raised large bronze-rimmed heater shield on foreground left
        ReadOnlySpan<Vector2> shieldOuter =
        [
            new(-0.42f, -0.18f),
            new(-0.02f, -0.18f),
            new(-0.04f, 0.12f),
            new(-0.22f, 0.34f),
            new(-0.40f, 0.12f),
        ];
        c.FillPolygon(shieldOuter, bronzeGold, bronzeDark, DarkInk, 0.020f);

        ReadOnlySpan<Vector2> shieldInner =
        [
            new(-0.37f, -0.13f),
            new(-0.07f, -0.13f),
            new(-0.09f, 0.10f),
            new(-0.22f, 0.27f),
            new(-0.35f, 0.10f),
        ];
        c.FillPolygon(shieldInner, steelMid, steelDark, DarkInk, 0.010f);
        c.FillCircle(-0.22f, 0.03f, 0.068f, bronzeGold, bronzeDark, DarkInk, 0.012f);
        c.FillCircle(-0.22f, 0.03f, 0.028f, ringColor, ringColor, null, 0.0f);
    }

    private static void DrawUnitSecretAgent(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.46f, 0.66f, 0.25f, ringColor, padOpacity: 0.75f);
        c.FillShadowEllipse(0.0f, 0.47f, 0.36f, 0.12f, 0.48f);

        Color coatTop = Color.FromHtml("#334155");
        Color coatDark = Color.FromHtml("#0F172A");
        Color lapel = Color.FromHtml("#1E293B");
        Color gold = Color.FromHtml("#FBBF24");
        Color goldDark = Color.FromHtml("#B45309");

        // Sweeping trenchcoat silhouette
        ReadOnlySpan<Vector2> coat =
        [
            new(-0.18f, -0.20f),
            new(0.18f, -0.20f),
            new(0.32f, 0.40f),
            new(-0.30f, 0.40f),
        ];
        c.FillPolygon(coat, coatTop, coatDark, DarkInk, 0.020f);

        // Popped trenchcoat collar & belt
        ReadOnlySpan<Vector2> collarL =
        [
            new(-0.22f, -0.24f),
            new(-0.02f, -0.24f),
            new(-0.06f, -0.02f),
            new(-0.20f, -0.10f),
        ];
        c.FillPolygon(collarL, coatTop, lapel, DarkInk, 0.014f);

        ReadOnlySpan<Vector2> collarR =
        [
            new(0.02f, -0.24f),
            new(0.22f, -0.24f),
            new(0.20f, -0.10f),
            new(0.06f, -0.02f),
        ];
        c.FillPolygon(collarR, coatTop, lapel, DarkInk, 0.014f);

        c.FillRoundBox(0.0f, 0.08f, 0.21f, 0.036f, 0.015f, 0.0f, lapel, coatDark, DarkInk, 0.012f);
        c.FillRoundBox(0.0f, 0.08f, 0.045f, 0.042f, 0.012f, 0.0f, gold, goldDark, DarkInk, 0.010f);

        // Shadowed face + glowing cyan visor glint
        c.FillCircle(0.0f, -0.31f, 0.13f, Color.FromHtml("#1E293B"), coatDark, DarkInk, 0.016f);
        c.FillCapsule(-0.06f, -0.30f, 0.07f, -0.30f, 0.018f, ringColor, null, 0.0f);

        // Classic wide-brim fedora
        c.FillEllipse(0.0f, -0.39f, 0.32f, 0.068f, -0.08f, coatTop, coatDark, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> crown =
        [
            new(-0.15f, -0.40f),
            new(-0.11f, -0.60f),
            new(0.0f, -0.57f),
            new(0.11f, -0.60f),
            new(0.15f, -0.40f),
        ];
        c.FillPolygon(crown, coatTop, lapel, DarkInk, 0.016f);
        c.FillCapsule(-0.14f, -0.42f, 0.14f, -0.42f, 0.020f, gold, DarkInk, 0.008f);

        // Golden spyglass / recon eye emblem floating front-right
        c.FillCapsule(-0.08f, 0.04f, 0.24f, -0.12f, 0.038f, gold, DarkInk, 0.014f);
        c.FillCircle(0.27f, -0.14f, 0.056f, Color.FromHtml("#E0F2FE"), ringColor, DarkInk, 0.012f);

        // Golden Eye emblem badge on lower-left chest
        c.FillEllipse(-0.18f, -0.02f, 0.13f, 0.075f, 0.0f, gold, goldDark, DarkInk, 0.014f);
        c.FillCircle(-0.18f, -0.02f, 0.048f, ringColor, Color.FromHtml("#0369A1"), DarkInk, 0.010f);
        c.FillCircle(-0.18f, -0.02f, 0.020f, DarkInk, DarkInk, null, 0.0f);
    }

    private static void DrawUnitSecretPolice(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.46f, 0.66f, 0.25f, ringColor, padOpacity: 0.75f);
        c.FillShadowEllipse(0.0f, 0.47f, 0.36f, 0.12f, 0.48f);

        Color navyTop = Color.FromHtml("#1E3A8A");
        Color navyDark = Color.FromHtml("#0F172A");
        Color gold = Color.FromHtml("#FBBF24");
        Color goldDark = Color.FromHtml("#B45309");

        // Broad officer greatcoat torso
        ReadOnlySpan<Vector2> coat =
        [
            new(-0.26f, -0.18f),
            new(0.26f, -0.18f),
            new(0.30f, 0.40f),
            new(-0.30f, 0.40f),
        ];
        c.FillPolygon(coat, navyTop, navyDark, DarkInk, 0.020f);

        // Gold epaulets & center brass buttons
        c.FillRoundBox(-0.22f, -0.17f, 0.08f, 0.032f, 0.015f, -0.15f, gold, goldDark, DarkInk, 0.010f);
        c.FillRoundBox(0.22f, -0.17f, 0.08f, 0.032f, 0.015f, 0.15f, gold, goldDark, DarkInk, 0.010f);
        c.FillCircle(0.08f, -0.06f, 0.022f, gold, goldDark, DarkInk, 0.008f);
        c.FillCircle(0.08f, 0.08f, 0.022f, gold, goldDark, DarkInk, 0.008f);
        c.FillCircle(0.08f, 0.22f, 0.022f, gold, goldDark, DarkInk, 0.008f);

        // Head & stern sunglasses visor
        c.FillCircle(0.0f, -0.32f, 0.135f, Color.FromHtml("#E2C5A8"), Color.FromHtml("#B8916D"), DarkInk, 0.016f);
        c.FillRoundBox(0.0f, -0.32f, 0.095f, 0.030f, 0.012f, 0.0f, Color.FromHtml("#0F172A"), DarkInk, null, 0.0f);

        // Peaked officer visor cap with gold badge
        ReadOnlySpan<Vector2> capCrown =
        [
            new(-0.20f, -0.45f),
            new(-0.16f, -0.62f),
            new(0.16f, -0.62f),
            new(0.20f, -0.45f),
        ];
        c.FillPolygon(capCrown, navyTop, navyDark, DarkInk, 0.016f);
        c.FillEllipse(0.0f, -0.41f, 0.18f, 0.045f, 0.0f, Color.FromHtml("#1E293B"), DarkInk, DarkInk, 0.012f);
        c.FillCircle(0.0f, -0.52f, 0.042f, gold, goldDark, DarkInk, 0.010f);

        // Prominent golden shield + star badge on left foreground
        ReadOnlySpan<Vector2> badgeShield =
        [
            new(-0.34f, -0.08f),
            new(-0.02f, -0.08f),
            new(-0.04f, 0.14f),
            new(-0.18f, 0.29f),
            new(-0.32f, 0.14f),
        ];
        c.FillPolygon(badgeShield, gold, goldDark, DarkInk, 0.018f);
        c.FillStar(-0.18f, 0.06f, 0.095f, 0.044f, 6, Color.FromHtml("#FFFBEB"), Color.FromHtml("#FDE047"), DarkInk, 0.010f);
    }

    private static void DrawUnitBorderGuard(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.46f, 0.68f, 0.25f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.47f, 0.40f, 0.12f, 0.48f);

        Color stoneLight = Color.FromHtml("#94A3B8");
        Color stoneDark = Color.FromHtml("#475569");
        Color armorMid = Color.FromHtml("#64748B");
        Color armorLight = Color.FromHtml("#CBD5E1");
        Color emerald = Color.FromHtml("#10B981");
        Color crimson = Color.FromHtml("#EF4444");

        // Crenellated stone guard watchtower/pillar on left-back
        c.FillRoundBox(-0.28f, 0.10f, 0.14f, 0.30f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);
        c.FillRoundBox(-0.35f, -0.22f, 0.055f, 0.055f, 0.01f, 0.0f, stoneLight, stoneDark, DarkInk, 0.012f);
        c.FillRoundBox(-0.21f, -0.22f, 0.055f, 0.055f, 0.01f, 0.0f, stoneLight, stoneDark, DarkInk, 0.012f);

        // Striped customs frontier barrier arm behind guard
        c.FillCapsule(-0.46f, 0.18f, -0.02f, 0.12f, 0.028f, Color.FromHtml("#F8FAFC"), DarkInk, 0.012f);
        c.FillCapsule(-0.38f, 0.17f, -0.28f, 0.155f, 0.026f, crimson, null, 0.0f);
        c.FillCapsule(-0.18f, 0.14f, -0.08f, 0.128f, 0.026f, crimson, null, 0.0f);

        // Upright halberd polearm on right
        c.FillCapsule(0.32f, 0.45f, 0.32f, -0.52f, 0.025f, Color.FromHtml("#78350F"), DarkInk, 0.012f);
        ReadOnlySpan<Vector2> pikeTip =
        [
            new(0.32f, -0.76f),
            new(0.38f, -0.52f),
            new(0.26f, -0.52f),
        ];
        c.FillPolygon(pikeTip, armorLight, armorMid, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> axeBlade =
        [
            new(0.32f, -0.46f),
            new(0.54f, -0.52f),
            new(0.56f, -0.32f),
            new(0.32f, -0.32f),
        ];
        c.FillPolygon(axeBlade, armorLight, armorMid, DarkInk, 0.014f);

        // Guard armored torso & emerald/cyan chevron tabard
        c.FillRoundBox(0.06f, 0.08f, 0.16f, 0.28f, 0.04f, 0.0f, armorMid, stoneDark, DarkInk, 0.018f);
        c.FillRoundBox(0.06f, 0.06f, 0.11f, 0.18f, 0.02f, 0.0f, Color.FromHtml("#065F46"), Color.FromHtml("#064E3B"), DarkInk, 0.010f);
        // Twin bright chevron stripes on chest
        c.FillCapsule(-0.02f, 0.04f, 0.06f, -0.02f, 0.018f, emerald, null, 0.0f);
        c.FillCapsule(0.14f, 0.04f, 0.06f, -0.02f, 0.018f, emerald, null, 0.0f);
        c.FillCapsule(-0.02f, 0.14f, 0.06f, 0.08f, 0.018f, ringColor, null, 0.0f);
        c.FillCapsule(0.14f, 0.14f, 0.06f, 0.08f, 0.018f, ringColor, null, 0.0f);

        // Sentinel kettle helmet
        c.FillCircle(0.06f, -0.25f, 0.11f, Color.FromHtml("#E2C5A8"), Color.FromHtml("#B8916D"), DarkInk, 0.014f);
        ReadOnlySpan<Vector2> kettleHelm =
        [
            new(-0.11f, -0.30f),
            new(-0.05f, -0.45f),
            new(0.17f, -0.45f),
            new(0.23f, -0.30f),
        ];
        c.FillPolygon(kettleHelm, armorLight, armorMid, DarkInk, 0.016f);
        c.FillEllipse(0.06f, -0.30f, 0.21f, 0.045f, 0.0f, armorLight, armorMid, DarkInk, 0.014f);
    }

    private static void DrawUnitRoadBuilder(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.46f, 0.70f, 0.26f, ringColor, padOpacity: 0.74f);

        Color roadStone = Color.FromHtml("#64748B");
        Color roadDark = Color.FromHtml("#334155");
        Color leather = Color.FromHtml("#B45309");
        Color leatherDark = Color.FromHtml("#78350F");
        Color shirt = Color.FromHtml("#F1F5F9");
        Color brass = Color.FromHtml("#FBBF24");
        Color steel = Color.FromHtml("#CBD5E1");

        // Perspective cobblestone road swath in foreground base
        ReadOnlySpan<Vector2> roadSwath =
        [
            new(-0.48f, 0.48f),
            new(-0.18f, 0.20f),
            new(0.32f, 0.20f),
            new(0.54f, 0.48f),
        ];
        c.FillPolygon(roadSwath, roadStone, roadDark, DarkInk, 0.015f);
        c.FillCapsule(0.02f, 0.44f, 0.06f, 0.26f, 0.018f, Color.FromHtml("#E2E8F0"), null, 0.0f);

        // Pioneer engineer body with leather apron & rolled sleeves
        c.FillRoundBox(-0.06f, 0.04f, 0.16f, 0.22f, 0.05f, 0.0f, shirt, Color.FromHtml("#CBD5E1"), DarkInk, 0.016f);
        c.FillRoundBox(-0.06f, 0.10f, 0.13f, 0.19f, 0.03f, 0.0f, leather, leatherDark, DarkInk, 0.014f);

        // Engineer head & brass-goggled helmet
        c.FillCircle(-0.06f, -0.28f, 0.12f, Color.FromHtml("#E8C4A0"), Color.FromHtml("#C4946A"), DarkInk, 0.015f);
        ReadOnlySpan<Vector2> hardHat =
        [
            new(-0.20f, -0.32f),
            new(-0.14f, -0.47f),
            new(0.02f, -0.47f),
            new(0.08f, -0.32f),
        ];
        c.FillPolygon(hardHat, brass, Color.FromHtml("#D97706"), DarkInk, 0.015f);
        c.FillEllipse(-0.06f, -0.32f, 0.17f, 0.038f, 0.0f, brass, Color.FromHtml("#D97706"), DarkInk, 0.012f);
        c.FillCircle(-0.11f, -0.37f, 0.035f, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.010f);
        c.FillCircle(-0.01f, -0.37f, 0.035f, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.010f);

        // Raised pickaxe across shoulder/right
        c.FillCapsule(-0.24f, 0.14f, 0.26f, -0.38f, 0.025f, leatherDark, DarkInk, 0.012f);
        ReadOnlySpan<Vector2> pickHead =
        [
            new(0.02f, -0.48f),
            new(0.28f, -0.42f),
            new(0.46f, -0.22f),
            new(0.32f, -0.28f),
            new(0.18f, -0.36f),
            new(-0.04f, -0.42f),
        ];
        c.FillPolygon(pickHead, steel, roadStone, DarkInk, 0.016f);

        // Shovel propped on right
        c.FillCapsule(0.36f, -0.10f, 0.36f, 0.30f, 0.020f, leather, DarkInk, 0.010f);
        ReadOnlySpan<Vector2> shovelBlade =
        [
            new(0.27f, 0.26f),
            new(0.45f, 0.26f),
            new(0.43f, 0.42f),
            new(0.36f, 0.48f),
            new(0.29f, 0.42f),
        ];
        c.FillPolygon(shovelBlade, steel, roadStone, DarkInk, 0.014f);
    }

    // -------------------------------------------------------------------------
    // SETTLEMENTS & SPECIALIZED SITES (#5)
    // -------------------------------------------------------------------------

    private static void DrawPioneerCamp(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.42f, 0.78f, 0.30f, ringColor, padOpacity: 0.72f);
        c.FillShadowEllipse(-0.30f, 0.30f, 0.26f, 0.10f, 0.42f);
        c.FillShadowEllipse(0.30f, 0.32f, 0.24f, 0.10f, 0.42f);

        Color canvasTop = Color.FromHtml("#FFFBEB");
        Color canvasSide = Color.FromHtml("#D6C3A1");
        Color canvasDark = Color.FromHtml("#A68F6B");
        Color wood = Color.FromHtml("#78350F");

        // Tall flag mast behind left tent
        c.FillCapsule(-0.32f, -0.66f, -0.32f, 0.22f, 0.020f, wood, DarkInk, 0.010f);
        ReadOnlySpan<Vector2> pennant =
        [
            new(-0.32f, -0.66f),
            new(-0.02f, -0.56f),
            new(-0.32f, -0.45f),
        ];
        c.FillPolygon(pennant, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.012f);

        // Left pitched A-frame canvas tent
        ReadOnlySpan<Vector2> leftTent =
        [
            new(-0.32f, -0.26f),
            new(-0.62f, 0.28f),
            new(-0.02f, 0.28f),
        ];
        c.FillPolygon(leftTent, canvasTop, canvasSide, DarkInk, 0.018f);
        ReadOnlySpan<Vector2> leftDoor =
        [
            new(-0.32f, 0.02f),
            new(-0.42f, 0.28f),
            new(-0.22f, 0.28f),
        ];
        c.FillPolygon(leftDoor, Color.FromHtml("#291D12"), Color.FromHtml("#140D08"), DarkInk, 0.010f);

        // Right smaller pitched canvas tent
        ReadOnlySpan<Vector2> rightTent =
        [
            new(0.32f, -0.14f),
            new(0.06f, 0.30f),
            new(0.58f, 0.30f),
        ];
        c.FillPolygon(rightTent, canvasTop, canvasDark, DarkInk, 0.018f);
        ReadOnlySpan<Vector2> rightDoor =
        [
            new(0.32f, 0.08f),
            new(0.24f, 0.30f),
            new(0.40f, 0.30f),
        ];
        c.FillPolygon(rightDoor, Color.FromHtml("#291D12"), Color.FromHtml("#140D08"), DarkInk, 0.010f);

        // Warm glowing front-center campfire
        c.FillRadialGlow(0.0f, 0.28f, 0.34f, Color.FromHtml("#F97316"), 0.52f);
        c.FillCapsule(-0.16f, 0.42f, 0.16f, 0.34f, 0.030f, wood, DarkInk, 0.010f);
        c.FillCapsule(-0.16f, 0.34f, 0.16f, 0.42f, 0.030f, wood, DarkInk, 0.010f);

        ReadOnlySpan<Vector2> outerFlame =
        [
            new(0.0f, 0.00f),
            new(0.14f, 0.24f),
            new(0.10f, 0.38f),
            new(-0.10f, 0.38f),
            new(-0.14f, 0.24f),
        ];
        c.FillPolygon(outerFlame, Color.FromHtml("#FB923C"), Color.FromHtml("#EA580C"), DarkInk, 0.012f);

        ReadOnlySpan<Vector2> innerFlame =
        [
            new(0.0f, 0.12f),
            new(0.08f, 0.28f),
            new(0.05f, 0.37f),
            new(-0.05f, 0.37f),
            new(-0.08f, 0.28f),
        ];
        c.FillPolygon(innerFlame, Color.FromHtml("#FEF08A"), Color.FromHtml("#FBBF24"), null, 0.0f);
    }

    private static void DrawAncientCity(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.44f, 0.80f, 0.30f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.44f, 0.58f, 0.14f, 0.48f);

        Color stoneLight = Color.FromHtml("#E2E8F0");
        Color stoneMid = Color.FromHtml("#94A3B8");
        Color stoneDark = Color.FromHtml("#475569");
        Color terracottaLight = Color.FromHtml("#EA580C");
        Color terracottaDark = Color.FromHtml("#9A3412");
        Color gold = Color.FromHtml("#FBBF24");

        // Central tall citadel keep
        c.FillRoundBox(0.0f, -0.06f, 0.24f, 0.34f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.018f);
        ReadOnlySpan<Vector2> keepRoof =
        [
            new(-0.28f, -0.38f),
            new(0.0f, -0.62f),
            new(0.28f, -0.38f),
        ];
        c.FillPolygon(keepRoof, terracottaLight, terracottaDark, DarkInk, 0.018f);
        c.FillCapsule(0.0f, -0.78f, 0.0f, -0.60f, 0.016f, gold, DarkInk, 0.008f);
        ReadOnlySpan<Vector2> keepBanner =
        [
            new(0.0f, -0.78f),
            new(0.18f, -0.71f),
            new(0.0f, -0.64f),
        ];
        c.FillPolygon(keepBanner, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.009f);

        // Flanking stone wall + crenellated turrets
        c.FillRoundBox(0.0f, 0.22f, 0.50f, 0.17f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.018f);

        // Left turret + terracotta cone roof
        c.FillRoundBox(-0.46f, 0.06f, 0.14f, 0.30f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.018f);
        ReadOnlySpan<Vector2> roofL =
        [
            new(-0.62f, -0.22f),
            new(-0.46f, -0.44f),
            new(-0.30f, -0.22f),
        ];
        c.FillPolygon(roofL, terracottaLight, terracottaDark, DarkInk, 0.016f);

        // Right turret + terracotta cone roof
        c.FillRoundBox(0.46f, 0.06f, 0.14f, 0.30f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.018f);
        ReadOnlySpan<Vector2> roofR =
        [
            new(0.30f, -0.22f),
            new(0.46f, -0.44f),
            new(0.62f, -0.22f),
        ];
        c.FillPolygon(roofR, terracottaLight, terracottaDark, DarkInk, 0.016f);

        // Arched timber gatehouse portal
        c.FillCircle(0.0f, 0.25f, 0.095f, Color.FromHtml("#78350F"), Color.FromHtml("#451A03"), DarkInk, 0.012f);
        c.FillRoundBox(0.0f, 0.32f, 0.095f, 0.075f, 0.01f, 0.0f, Color.FromHtml("#78350F"), Color.FromHtml("#451A03"), DarkInk, 0.012f);

        // Crenellation teeth along center wall
        for (float mx = -0.24f; mx <= 0.24f; mx += 0.16f)
        {
            c.FillRoundBox(mx, 0.02f, 0.045f, 0.045f, 0.008f, 0.0f, stoneLight, stoneMid, DarkInk, 0.010f);
        }
    }

    private static void DrawSiteOutpost(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.44f, 0.76f, 0.28f, ringColor, padOpacity: 0.72f);
        c.FillShadowEllipse(-0.18f, 0.36f, 0.26f, 0.10f, 0.45f);
        c.FillShadowEllipse(0.30f, 0.36f, 0.24f, 0.10f, 0.45f);

        Color timberLight = Color.FromHtml("#B45309");
        Color timberDark = Color.FromHtml("#78350F");
        Color roofCol = Color.FromHtml("#92400E");
        Color tentCol = Color.FromHtml("#E7DEC8");

        // X-braced timber watchtower legs
        c.FillCapsule(-0.34f, 0.38f, -0.26f, -0.14f, 0.032f, timberLight, DarkInk, 0.012f);
        c.FillCapsule(-0.06f, 0.38f, -0.14f, -0.14f, 0.032f, timberLight, DarkInk, 0.012f);
        c.FillCapsule(-0.32f, 0.32f, -0.12f, -0.02f, 0.020f, timberDark, DarkInk, 0.008f);
        c.FillCapsule(-0.08f, 0.32f, -0.28f, -0.02f, 0.020f, timberDark, DarkInk, 0.008f);

        // Watchtower lookout platform & roof
        c.FillRoundBox(-0.20f, -0.16f, 0.20f, 0.055f, 0.015f, 0.0f, timberLight, timberDark, DarkInk, 0.015f);
        c.FillRoundBox(-0.20f, -0.26f, 0.15f, 0.075f, 0.015f, 0.0f, Color.FromHtml("#334155"), DarkInk, DarkInk, 0.012f);
        ReadOnlySpan<Vector2> towerRoof =
        [
            new(-0.40f, -0.32f),
            new(-0.20f, -0.52f),
            new(0.00f, -0.32f),
        ];
        c.FillPolygon(towerRoof, roofCol, timberDark, DarkInk, 0.016f);

        // Flag atop watchtower
        c.FillCapsule(-0.20f, -0.70f, -0.20f, -0.50f, 0.016f, timberLight, DarkInk, 0.008f);
        ReadOnlySpan<Vector2> flag =
        [
            new(-0.20f, -0.70f),
            new(0.04f, -0.62f),
            new(-0.20f, -0.54f),
        ];
        c.FillPolygon(flag, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.010f);

        // Supply tent & crates on right
        ReadOnlySpan<Vector2> supplyTent =
        [
            new(0.04f, 0.36f),
            new(0.14f, 0.02f),
            new(0.46f, 0.02f),
            new(0.56f, 0.36f),
        ];
        c.FillPolygon(supplyTent, tentCol, Color.FromHtml("#A69578"), DarkInk, 0.016f);
        c.FillRoundBox(0.30f, 0.28f, 0.08f, 0.07f, 0.015f, 0.0f, timberLight, timberDark, DarkInk, 0.012f);
    }

    private static void DrawSiteSmallCity(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.44f, 0.80f, 0.30f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.44f, 0.58f, 0.14f, 0.48f);

        Color stoneLight = Color.FromHtml("#E2E8F0");
        Color stoneMid = Color.FromHtml("#94A3B8");
        Color stoneDark = Color.FromHtml("#475569");
        Color terraLight = Color.FromHtml("#EA580C");
        Color terraDark = Color.FromHtml("#9A3412");

        // Back-left & back-right townhouses
        c.FillRoundBox(-0.22f, -0.02f, 0.16f, 0.28f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> rL = [new(-0.40f, -0.28f), new(-0.22f, -0.48f), new(-0.04f, -0.28f)];
        c.FillPolygon(rL, terraLight, terraDark, DarkInk, 0.016f);

        c.FillRoundBox(0.22f, 0.04f, 0.16f, 0.24f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> rR = [new(0.04f, -0.18f), new(0.22f, -0.36f), new(0.40f, -0.18f)];
        c.FillPolygon(rR, terraLight, terraDark, DarkInk, 0.016f);

        // Central bell tower
        c.FillRoundBox(0.0f, -0.14f, 0.11f, 0.36f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> rC = [new(-0.14f, -0.48f), new(0.0f, -0.66f), new(0.14f, -0.48f)];
        c.FillPolygon(rC, terraLight, terraDark, DarkInk, 0.016f);

        // Outer fortified town wall + bastion corners + gate
        c.FillRoundBox(0.0f, 0.26f, 0.52f, 0.15f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.018f);
        c.FillRoundBox(-0.48f, 0.18f, 0.11f, 0.22f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.016f);
        c.FillRoundBox(0.48f, 0.18f, 0.11f, 0.22f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.016f);
        c.FillCircle(0.0f, 0.29f, 0.08f, Color.FromHtml("#78350F"), Color.FromHtml("#451A03"), DarkInk, 0.012f);
    }

    private static void DrawSiteLargeCity(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.46f, 0.82f, 0.30f, ringColor, padOpacity: 0.78f);
        c.FillShadowEllipse(0.0f, 0.46f, 0.64f, 0.14f, 0.50f);

        Color towerLight = Color.FromHtml("#E2E8F0");
        Color towerMid = Color.FromHtml("#64748B");
        Color towerDark = Color.FromHtml("#334155");
        Color windowGlow = Color.FromHtml("#FDE68A");
        Color goldTop = Color.FromHtml("#FEF08A");
        Color goldMid = Color.FromHtml("#F59E0B");
        Color goldDark = Color.FromHtml("#B45309");

        // Outer skyline skyscrapers
        c.FillRoundBox(-0.46f, 0.06f, 0.13f, 0.34f, 0.02f, 0.0f, towerLight, towerDark, DarkInk, 0.016f);
        c.FillRoundBox(0.46f, 0.08f, 0.13f, 0.32f, 0.02f, 0.0f, towerLight, towerDark, DarkInk, 0.016f);
        c.FillRoundBox(-0.24f, -0.06f, 0.14f, 0.44f, 0.02f, 0.0f, towerLight, towerMid, DarkInk, 0.016f);
        c.FillRoundBox(0.24f, -0.02f, 0.14f, 0.40f, 0.02f, 0.0f, towerLight, towerMid, DarkInk, 0.016f);

        // Glowing skyline windows
        for (float wy = -0.34f; wy <= 0.24f; wy += 0.12f)
        {
            c.FillRoundBox(-0.24f, wy, 0.07f, 0.025f, 0.008f, 0.0f, windowGlow, windowGlow, null, 0.0f);
            c.FillRoundBox(0.24f, wy + 0.04f, 0.07f, 0.025f, 0.008f, 0.0f, windowGlow, windowGlow, null, 0.0f);
        }

        // Grand central civic rotunda & golden dome
        c.FillRoundBox(0.0f, 0.16f, 0.26f, 0.24f, 0.02f, 0.0f, towerLight, towerMid, DarkInk, 0.018f);
        c.FillCircle(0.0f, -0.16f, 0.23f, goldTop, goldDark, DarkInk, 0.018f);
        c.FillRoundBox(0.0f, -0.04f, 0.25f, 0.07f, 0.015f, 0.0f, towerLight, towerMid, DarkInk, 0.015f);
        c.FillCapsule(0.0f, -0.58f, 0.0f, -0.38f, 0.018f, goldMid, DarkInk, 0.009f);
        c.FillCircle(0.0f, -0.60f, 0.036f, ringColor, goldMid, DarkInk, 0.008f);

        // Grand archway & colonnade base
        c.FillRoundBox(0.0f, 0.30f, 0.10f, 0.10f, 0.02f, 0.0f, Color.FromHtml("#0F172A"), DarkInk, null, 0.0f);
    }

    private static void DrawSiteBorderPost(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.44f, 0.78f, 0.28f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.44f, 0.56f, 0.14f, 0.48f);

        Color stoneLight = Color.FromHtml("#CBD5E1");
        Color stoneDark = Color.FromHtml("#475569");
        Color tealRoof = Color.FromHtml("#0D9488");
        Color tealDark = Color.FromHtml("#115E59");
        Color crimson = Color.FromHtml("#EF4444");

        // Overhead fortified gatehouse lintel & arch
        c.FillRoundBox(0.0f, -0.22f, 0.42f, 0.10f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);

        // Twin fortified customs gatehouse towers
        c.FillRoundBox(-0.36f, 0.04f, 0.15f, 0.34f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.018f);
        c.FillRoundBox(0.36f, 0.04f, 0.15f, 0.34f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.018f);

        ReadOnlySpan<Vector2> roofL = [new(-0.54f, -0.28f), new(-0.36f, -0.52f), new(-0.18f, -0.28f)];
        c.FillPolygon(roofL, tealRoof, tealDark, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> roofR = [new(0.18f, -0.28f), new(0.36f, -0.52f), new(0.54f, -0.28f)];
        c.FillPolygon(roofR, tealRoof, tealDark, DarkInk, 0.016f);

        // Tower slits
        c.FillRoundBox(-0.36f, 0.02f, 0.025f, 0.09f, 0.01f, 0.0f, DarkInk, DarkInk, null, 0.0f);
        c.FillRoundBox(0.36f, 0.02f, 0.025f, 0.09f, 0.01f, 0.0f, DarkInk, DarkInk, null, 0.0f);

        // Red & white striped customs boom barrier across gatehouse
        c.FillCapsule(-0.24f, 0.20f, 0.24f, 0.06f, 0.032f, Color.FromHtml("#F8FAFC"), DarkInk, 0.014f);
        c.FillCapsule(-0.16f, 0.18f, -0.06f, 0.15f, 0.028f, crimson, null, 0.0f);
        c.FillCapsule(0.06f, 0.115f, 0.16f, 0.085f, 0.028f, crimson, null, 0.0f);
    }

    private static void DrawSiteIndustrialDistrict(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.44f, 0.80f, 0.29f, ringColor, padOpacity: 0.75f);
        c.FillShadowEllipse(0.0f, 0.44f, 0.58f, 0.14f, 0.48f);

        Color brickLight = Color.FromHtml("#B91C1C");
        Color brickDark = Color.FromHtml("#7F1D1D");
        Color ironLight = Color.FromHtml("#64748B");
        Color ironDark = Color.FromHtml("#1E293B");
        Color gearGold = Color.FromHtml("#FBBF24");
        Color gearDark = Color.FromHtml("#B45309");

        // Twin tall smokestacks on right + billowing smoke puffs
        c.FillRoundBox(0.24f, -0.18f, 0.07f, 0.34f, 0.015f, 0.0f, ironLight, ironDark, DarkInk, 0.015f);
        c.FillRoundBox(0.44f, -0.12f, 0.07f, 0.30f, 0.015f, 0.0f, ironLight, ironDark, DarkInk, 0.015f);

        c.FillCircle(0.22f, -0.60f, 0.09f, Color.FromHtml("#E2E8F0") with { A = 0.85f }, Color.FromHtml("#94A3B8") with { A = 0.85f }, null, 0.0f);
        c.FillCircle(0.32f, -0.70f, 0.11f, Color.FromHtml("#F1F5F9") with { A = 0.72f }, Color.FromHtml("#CBD5E1") with { A = 0.72f }, null, 0.0f);
        c.FillCircle(0.46f, -0.52f, 0.085f, Color.FromHtml("#E2E8F0") with { A = 0.80f }, Color.FromHtml("#94A3B8") with { A = 0.80f }, null, 0.0f);

        // Sawtooth factory hall
        c.FillRoundBox(-0.08f, 0.20f, 0.46f, 0.19f, 0.02f, 0.0f, brickLight, brickDark, DarkInk, 0.018f);
        ReadOnlySpan<Vector2> saw1 = [new(-0.54f, 0.02f), new(-0.32f, -0.20f), new(-0.14f, 0.02f)];
        c.FillPolygon(saw1, ironLight, ironDark, DarkInk, 0.015f);
        ReadOnlySpan<Vector2> saw2 = [new(-0.16f, 0.02f), new(0.06f, -0.20f), new(0.24f, 0.02f)];
        c.FillPolygon(saw2, ironLight, ironDark, DarkInk, 0.015f);

        // Glowing amber skylights
        c.FillRoundBox(-0.30f, 0.16f, 0.09f, 0.055f, 0.01f, 0.0f, Color.FromHtml("#FDE047"), Color.FromHtml("#F59E0B"), DarkInk, 0.010f);
        c.FillRoundBox(0.02f, 0.16f, 0.09f, 0.055f, 0.01f, 0.0f, Color.FromHtml("#FDE047"), Color.FromHtml("#F59E0B"), DarkInk, 0.010f);

        // Crisp foreground brass gear emblem on lower-left
        DrawGear(c, -0.26f, 0.26f, 0.18f, gearGold, gearDark);
    }

    private static void DrawGear(FigureCanvas c, float cx, float cy, float radius, Color light, Color dark)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = i * (MathF.Tau / 8.0f);
            float tx = cx + (MathF.Cos(a) * radius * 0.82f);
            float ty = cy + (MathF.Sin(a) * radius * 0.82f);
            c.FillCircle(tx, ty, radius * 0.24f, light, dark, DarkInk, 0.010f);
        }

        c.FillCircle(cx, cy, radius * 0.78f, light, dark, DarkInk, 0.014f);
        c.FillCircle(cx, cy, radius * 0.30f, BasePadDark, BasePadDark, DarkInk, 0.010f);
    }

    private static void DrawSiteSecretResearchFacility(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.44f, 0.78f, 0.28f, ringColor, padOpacity: 0.78f);
        c.FillShadowEllipse(0.0f, 0.44f, 0.56f, 0.14f, 0.52f);

        Color concreteLight = Color.FromHtml("#64748B");
        Color concreteDark = Color.FromHtml("#1E293B");
        Color emeraldGlow = Color.FromHtml("#34D399");
        Color radarWhite = Color.FromHtml("#E2E8F0");
        Color hazardYellow = Color.FromHtml("#FACC15");

        // Classified reinforced concrete bunker dome
        c.FillCircle(-0.04f, 0.24f, 0.42f, concreteLight, concreteDark, DarkInk, 0.018f);
        c.FillRoundBox(-0.04f, 0.34f, 0.46f, 0.09f, 0.02f, 0.0f, Color.FromHtml("#334155"), concreteDark, DarkInk, 0.016f);

        // Glowing emerald blast-door seam
        c.FillRoundBox(-0.04f, 0.26f, 0.15f, 0.12f, 0.02f, 0.0f, Color.FromHtml("#0F172A"), DarkInk, emeraldGlow, 0.014f);

        // Tilted radar dish on upper-right + glowing emerald/cyan signal arcs
        c.FillCapsule(0.26f, -0.06f, 0.26f, -0.22f, 0.025f, concreteLight, DarkInk, 0.010f);
        c.FillEllipse(0.28f, -0.32f, 0.22f, 0.11f, -0.58f, radarWhite, concreteLight, DarkInk, 0.015f);
        c.FillCircle(0.38f, -0.44f, 0.042f, emeraldGlow, Color.FromHtml("#22D3EE"), DarkInk, 0.010f);
        c.FillRadialGlow(0.46f, -0.52f, 0.26f, emeraldGlow, 0.45f);

        // Crisp yellow/black caution triangle on lower-left
        ReadOnlySpan<Vector2> warnTri =
        [
            new(-0.42f, -0.04f),
            new(-0.22f, 0.34f),
            new(-0.62f, 0.34f),
        ];
        c.FillPolygon(warnTri, hazardYellow, Color.FromHtml("#EAB308"), DarkInk, 0.018f);
        c.FillCapsule(-0.42f, 0.10f, -0.42f, 0.21f, 0.018f, DarkInk, null, 0.0f);
        c.FillCircle(-0.42f, 0.27f, 0.020f, DarkInk, DarkInk, null, 0.0f);
    }

    private static void DrawSiteIntelligenceHeadquarters(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.48f, 0.74f, 0.27f, ringColor, padOpacity: 0.78f);
        c.FillShadowEllipse(0.0f, 0.48f, 0.44f, 0.12f, 0.52f);

        Color obsidianLight = Color.FromHtml("#334155");
        Color obsidianMid = Color.FromHtml("#1E293B");
        Color obsidianDark = Color.FromHtml("#09111D");

        // Sleek flanking obsidian wings
        c.FillRoundBox(-0.24f, 0.20f, 0.14f, 0.24f, 0.02f, 0.0f, obsidianLight, obsidianDark, DarkInk, 0.016f);
        c.FillRoundBox(0.24f, 0.20f, 0.14f, 0.24f, 0.02f, 0.0f, obsidianLight, obsidianDark, DarkInk, 0.016f);

        // Central tapered obsidian spire
        ReadOnlySpan<Vector2> spire =
        [
            new(-0.11f, -0.42f),
            new(0.11f, -0.42f),
            new(0.22f, 0.44f),
            new(-0.22f, 0.44f),
        ];
        c.FillPolygon(spire, obsidianLight, obsidianDark, DarkInk, 0.018f);

        // Glowing cyan edge lines & horizontal window bands
        c.FillCapsule(-0.09f, -0.38f, -0.18f, 0.40f, 0.012f, ringColor, null, 0.0f);
        c.FillCapsule(0.09f, -0.38f, 0.18f, 0.40f, 0.012f, ringColor, null, 0.0f);
        for (float wy = -0.26f; wy <= 0.28f; wy += 0.13f)
        {
            c.FillRoundBox(0.0f, wy, 0.10f, 0.018f, 0.008f, 0.0f, Color.FromHtml("#67E8F9"), ringColor, null, 0.0f);
        }

        // Glowing cyan antenna array & beacon orb atop spire
        c.FillCapsule(0.0f, -0.76f, 0.0f, -0.42f, 0.020f, Color.FromHtml("#94A3B8"), DarkInk, 0.010f);
        c.FillCapsule(-0.22f, -0.58f, 0.22f, -0.58f, 0.016f, ringColor, DarkInk, 0.008f);
        c.FillCapsule(-0.14f, -0.68f, 0.14f, -0.68f, 0.014f, ringColor, DarkInk, 0.008f);
        c.FillRadialGlow(0.0f, -0.78f, 0.18f, ringColor, 0.70f);
        c.FillCircle(0.0f, -0.78f, 0.048f, Color.FromHtml("#E0F2FE"), ringColor, DarkInk, 0.009f);
    }

    private static void DrawSiteMilitaryZone(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.44f, 0.78f, 0.28f, ringColor, padOpacity: 0.76f);
        c.FillShadowEllipse(0.0f, 0.44f, 0.54f, 0.14f, 0.50f);

        Color wallLight = Color.FromHtml("#94A3B8");
        Color wallDark = Color.FromHtml("#334155");
        Color crimson = Color.FromHtml("#EF4444");
        Color bronze = Color.FromHtml("#D97706");
        Color ironDark = Color.FromHtml("#1E293B");

        // Star-fortress angular bastion wall
        c.FillStar(0.0f, 0.06f, 0.56f, 0.34f, 5, wallLight, wallDark, DarkInk, 0.020f);
        c.FillStar(0.0f, 0.06f, 0.40f, 0.24f, 5, Color.FromHtml("#475569"), Color.FromHtml("#1E293B"), crimson, 0.014f);

        // Crossed cannon barrels
        c.FillCapsule(-0.28f, 0.24f, 0.28f, -0.14f, 0.042f, ironDark, DarkInk, 0.012f);
        c.FillCapsule(0.28f, 0.24f, -0.28f, -0.14f, 0.042f, ironDark, DarkInk, 0.012f);
        c.FillCircle(-0.26f, 0.23f, 0.055f, bronze, Color.FromHtml("#78350F"), DarkInk, 0.010f);
        c.FillCircle(0.26f, 0.23f, 0.055f, bronze, Color.FromHtml("#78350F"), DarkInk, 0.010f);

        // Central crimson/gold chevron insignia
        c.FillCapsule(-0.14f, 0.02f, 0.0f, -0.12f, 0.024f, Color.FromHtml("#FBBF24"), DarkInk, 0.008f);
        c.FillCapsule(0.14f, 0.02f, 0.0f, -0.12f, 0.024f, Color.FromHtml("#FBBF24"), DarkInk, 0.008f);
    }

    // -------------------------------------------------------------------------
    // SPACE VESSELS & STRUCTURES (#10) + BORDER CROSSING
    // -------------------------------------------------------------------------

    private static void DrawSpaceProbe(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.46f, 0.68f, 0.25f, ringColor, padOpacity: 0.72f);

        Color solarBlue = Color.FromHtml("#2563EB");
        Color solarDark = Color.FromHtml("#1E3A8A");
        Color goldTop = Color.FromHtml("#FDE047");
        Color goldDark = Color.FromHtml("#B45309");
        Color dishLight = Color.FromHtml("#F1F5F9");
        Color dishMid = Color.FromHtml("#94A3B8");

        // Left & right outstretched solar wing panels
        c.FillRoundBox(-0.48f, -0.02f, 0.24f, 0.14f, 0.02f, -0.24f, solarBlue, solarDark, DarkInk, 0.016f);
        c.FillRoundBox(0.48f, -0.24f, 0.24f, 0.14f, 0.02f, -0.24f, solarBlue, solarDark, DarkInk, 0.016f);
        // Solar cell grid struts
        c.FillCapsule(-0.68f, 0.04f, 0.68f, -0.30f, 0.016f, Color.FromHtml("#93C5FD"), DarkInk, 0.008f);

        // Golden foil octagonal/box satellite bus
        c.FillRoundBox(0.0f, -0.12f, 0.16f, 0.16f, 0.04f, -0.24f, goldTop, goldDark, DarkInk, 0.018f);

        // Parabolic dish on top-front + glowing cyan receiver node & signal beam
        c.FillEllipse(-0.08f, -0.36f, 0.24f, 0.11f, -0.24f, dishLight, dishMid, DarkInk, 0.016f);
        c.FillCapsule(-0.08f, -0.36f, -0.16f, -0.56f, 0.018f, dishMid, DarkInk, 0.008f);
        c.FillRadialGlow(-0.18f, -0.60f, 0.20f, ringColor, 0.60f);
        c.FillCircle(-0.18f, -0.60f, 0.045f, Color.FromHtml("#E0F2FE"), ringColor, DarkInk, 0.009f);
    }

    private static void DrawColonyShip(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.48f, 0.72f, 0.26f, ringColor, padOpacity: 0.74f);

        Color hullLight = Color.FromHtml("#F8FAFC");
        Color hullMid = Color.FromHtml("#94A3B8");
        Color hullDark = Color.FromHtml("#475569");
        Color plumeCore = Color.FromHtml("#E0F2FE");
        Color plumeBlue = Color.FromHtml("#38BDF8");

        // Glowing blue thruster plumes at rear (bottom-left)
        c.FillRadialGlow(-0.24f, 0.24f, 0.26f, plumeBlue, 0.65f);
        ReadOnlySpan<Vector2> plume1 =
        [
            new(-0.12f, 0.04f),
            new(-0.42f, 0.34f),
            new(-0.04f, 0.14f),
        ];
        c.FillPolygon(plume1, plumeCore, plumeBlue, null, 0.0f);
        ReadOnlySpan<Vector2> plume2 =
        [
            new(0.04f, 0.18f),
            new(-0.24f, 0.42f),
            new(0.12f, 0.24f),
        ];
        c.FillPolygon(plume2, plumeCore, plumeBlue, null, 0.0f);

        // Rear back half of tilted centrifugal habitat ring
        c.StrokeEllipse(0.02f, -0.08f, 0.38f, 0.16f, 0.07f, hullDark, -0.68f);

        // Sleek diagonal interstellar fuselage pointing upper-right
        ReadOnlySpan<Vector2> fuselage =
        [
            new(0.54f, -0.58f),
            new(0.32f, -0.22f),
            new(-0.16f, 0.20f),
            new(-0.26f, 0.10f),
            new(0.16f, -0.38f),
        ];
        c.FillPolygon(fuselage, hullLight, hullMid, DarkInk, 0.018f);

        // Cyan bridge strip along spine
        c.FillCapsule(0.02f, -0.06f, 0.38f, -0.42f, 0.020f, ringColor, null, 0.0f);

        // Front half / bright rim of habitat ring
        c.StrokeEllipse(0.02f, -0.08f, 0.38f, 0.16f, 0.042f, hullLight, -0.68f);
        c.StrokeEllipse(0.02f, -0.08f, 0.38f, 0.16f, 0.018f, ringColor, -0.68f);
    }

    private static void DrawSpaceport(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.46f, 0.78f, 0.28f, ringColor, padOpacity: 0.76f);
        c.FillShadowEllipse(0.0f, 0.44f, 0.56f, 0.14f, 0.50f);

        Color gantryOrange = Color.FromHtml("#EA580C");
        Color gantryDark = Color.FromHtml("#9A3412");
        Color hullLight = Color.FromHtml("#F8FAFC");
        Color hullMid = Color.FromHtml("#CBD5E1");
        Color noseRed = Color.FromHtml("#EF4444");

        // Launch pad base deck
        c.FillRoundBox(0.0f, 0.32f, 0.52f, 0.08f, 0.02f, 0.0f, Color.FromHtml("#64748B"), Color.FromHtml("#1E293B"), DarkInk, 0.016f);

        // Red/orange steel lattice launch gantry tower on left
        c.FillCapsule(-0.34f, 0.28f, -0.34f, -0.46f, 0.026f, gantryOrange, DarkInk, 0.012f);
        c.FillCapsule(-0.14f, 0.28f, -0.14f, -0.46f, 0.026f, gantryOrange, DarkInk, 0.012f);
        for (float gy = -0.38f; gy <= 0.18f; gy += 0.18f)
        {
            c.FillCapsule(-0.34f, gy, -0.14f, gy, 0.018f, gantryDark, DarkInk, 0.008f);
            c.FillCapsule(-0.34f, gy, -0.14f, gy + 0.16f, 0.014f, gantryOrange, null, 0.0f);
        }

        // Service arm connecting gantry to rocket
        c.FillCapsule(-0.14f, -0.24f, 0.12f, -0.24f, 0.020f, Color.FromHtml("#94A3B8"), DarkInk, 0.009f);

        // Warm ignition glow under rocket nozzles
        c.FillRadialGlow(0.18f, 0.26f, 0.22f, Color.FromHtml("#FBBF24"), 0.65f);

        // Standing white/silver rocket with red nose cone & fins
        ReadOnlySpan<Vector2> finL = [new(0.08f, 0.04f), new(-0.04f, 0.26f), new(0.10f, 0.24f)];
        c.FillPolygon(finL, noseRed, Color.FromHtml("#991B1B"), DarkInk, 0.012f);
        ReadOnlySpan<Vector2> finR = [new(0.28f, 0.04f), new(0.40f, 0.26f), new(0.26f, 0.24f)];
        c.FillPolygon(finR, noseRed, Color.FromHtml("#991B1B"), DarkInk, 0.012f);

        c.FillRoundBox(0.18f, -0.06f, 0.10f, 0.28f, 0.03f, 0.0f, hullLight, hullMid, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> nose = [new(0.07f, -0.34f), new(0.18f, -0.66f), new(0.29f, -0.34f)];
        c.FillPolygon(nose, noseRed, Color.FromHtml("#B91C1C"), DarkInk, 0.016f);
        c.FillCircle(0.18f, -0.14f, 0.045f, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.009f);
    }

    private static void DrawJumpGate(FigureCanvas c, Color ringColor)
    {
        Color gateDark = Color.FromHtml("#1E293B");
        Color gateLight = Color.FromHtml("#64748B");
        Color vortexOuter = Color.FromHtml("#0284C7");
        Color vortexInner = Color.FromHtml("#67E8F9");

        // Luminous outer warp halo & inner starlight shimmer
        c.FillRadialGlow(0.0f, 0.0f, 0.88f, ringColor, 0.45f);
        c.FillRadialGlow(0.0f, 0.0f, 0.56f, Color.FromHtml("#A855F7"), 0.50f);
        c.FillCircle(0.0f, 0.0f, 0.54f, vortexOuter with { A = 0.72f }, Color.FromHtml("#3B0764") with { A = 0.85f }, null, 0.0f);
        c.FillRadialGlow(0.0f, 0.0f, 0.40f, vortexInner, 0.78f);

        // Starlight sparkles inside gate
        c.FillStar(0.0f, 0.0f, 0.22f, 0.055f, 4, Color.FromHtml("#FFFFFF"), vortexInner, null, 0.0f);
        c.FillStar(-0.22f, -0.18f, 0.09f, 0.025f, 4, Color.FromHtml("#FFFFFF"), vortexInner, null, 0.0f);
        c.FillStar(0.24f, 0.16f, 0.10f, 0.028f, 4, Color.FromHtml("#FFFFFF"), vortexInner, null, 0.0f);

        // Dark titanium structural warp-gate ring
        c.StrokeEllipse(0.0f, 0.0f, 0.62f, 0.62f, 0.15f, gateDark);
        c.StrokeEllipse(0.0f, 0.0f, 0.62f, 0.62f, 0.09f, gateLight);
        c.StrokeEllipse(0.0f, 0.0f, 0.54f, 0.54f, 0.025f, ringColor);

        // 4 glowing cyan energy pylons around ring
        ReadOnlySpan<(float X, float Y)> pylons = [(0.0f, -0.66f), (0.0f, 0.66f), (-0.66f, 0.0f), (0.66f, 0.0f)];
        foreach ((float px, float py) in pylons)
        {
            c.FillCircle(px, py, 0.095f, gateLight, gateDark, DarkInk, 0.014f);
            c.FillCircle(px, py, 0.048f, Color.FromHtml("#E0F2FE"), ringColor, null, 0.0f);
        }
    }

    private static void DrawBorderCrossing(FigureCanvas c, Color ringColor)
    {
        // Circular medallion pad so it cleanly interrupts the center-through-tile border line
        c.FillGlowBaseRing(0.0f, 0.0f, 0.74f, 0.74f, ringColor, padOpacity: 0.94f);

        Color pillarLight = Color.FromHtml("#F1F5F9");
        Color pillarMid = Color.FromHtml("#94A3B8");
        Color emeraldGlow = Color.FromHtml("#34D399");

        // Twin checkpoint gatehouse pillars + overhead lintel arch
        c.FillRoundBox(-0.30f, 0.06f, 0.10f, 0.30f, 0.02f, 0.0f, pillarLight, pillarMid, DarkInk, 0.016f);
        c.FillRoundBox(0.30f, 0.06f, 0.10f, 0.30f, 0.02f, 0.0f, pillarLight, pillarMid, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> archRoof =
        [
            new(-0.46f, -0.22f),
            new(-0.34f, -0.38f),
            new(0.34f, -0.38f),
            new(0.46f, -0.22f),
        ];
        c.FillPolygon(archRoof, pillarLight, pillarMid, DarkInk, 0.016f);

        // Luminous emerald/cyan passage chevron & center divider inside archway
        c.FillCapsule(0.0f, -0.18f, 0.0f, 0.32f, 0.022f, emeraldGlow, DarkInk, 0.008f);
        c.FillCapsule(-0.16f, -0.04f, -0.06f, 0.08f, 0.020f, ringColor, null, 0.0f);
        c.FillCapsule(-0.16f, 0.20f, -0.06f, 0.08f, 0.020f, ringColor, null, 0.0f);
        c.FillCapsule(0.16f, -0.04f, 0.06f, 0.08f, 0.020f, ringColor, null, 0.0f);
        c.FillCapsule(0.16f, 0.20f, 0.06f, 0.08f, 0.020f, ringColor, null, 0.0f);
    }

    // -------------------------------------------------------------------------
    // CITY MAP LANDMARKS (#18)
    // -------------------------------------------------------------------------

    private static void DrawCityTownHall(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.78f, 0.28f, ringColor, padOpacity: 0.74f);
        Color marble = Color.FromHtml("#F8FAFC");
        Color stone = Color.FromHtml("#94A3B8");
        Color gold = Color.FromHtml("#FBBF24");

        c.FillRoundBox(0.0f, 0.14f, 0.44f, 0.24f, 0.02f, 0.0f, marble, stone, DarkInk, 0.018f);
        c.FillCircle(0.0f, -0.16f, 0.22f, Color.FromHtml("#FEF08A"), Color.FromHtml("#D97706"), DarkInk, 0.016f);
        c.FillCapsule(0.0f, -0.54f, 0.0f, -0.36f, 0.016f, gold, DarkInk, 0.008f);
        c.FillRoundBox(0.0f, 0.34f, 0.50f, 0.05f, 0.01f, 0.0f, marble, stone, DarkInk, 0.012f);
        for (float px = -0.32f; px <= 0.32f; px += 0.16f)
        {
            c.FillCapsule(px, -0.04f, px, 0.28f, 0.022f, marble, DarkInk, 0.008f);
        }
    }

    private static void DrawCityGranary(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.76f, 0.28f, ringColor, padOpacity: 0.74f);
        Color siloLight = Color.FromHtml("#E2E8F0");
        Color siloDark = Color.FromHtml("#64748B");
        Color barnRed = Color.FromHtml("#DC2626");
        Color barnDark = Color.FromHtml("#7F1D1D");

        c.FillRoundBox(-0.24f, 0.04f, 0.14f, 0.30f, 0.02f, 0.0f, siloLight, siloDark, DarkInk, 0.016f);
        c.FillCircle(-0.24f, -0.24f, 0.14f, Color.FromHtml("#F59E0B"), Color.FromHtml("#B45309"), DarkInk, 0.014f);
        c.FillRoundBox(0.24f, 0.04f, 0.14f, 0.30f, 0.02f, 0.0f, siloLight, siloDark, DarkInk, 0.016f);
        c.FillCircle(0.24f, -0.24f, 0.14f, Color.FromHtml("#F59E0B"), Color.FromHtml("#B45309"), DarkInk, 0.014f);

        c.FillRoundBox(0.0f, 0.18f, 0.22f, 0.18f, 0.02f, 0.0f, barnRed, barnDark, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> barnRoof = [new(-0.26f, 0.02f), new(0.0f, -0.20f), new(0.26f, 0.02f)];
        c.FillPolygon(barnRoof, Color.FromHtml("#78350F"), Color.FromHtml("#451A03"), DarkInk, 0.015f);
    }

    private static void DrawCityMarketplace(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.76f, 0.28f, ringColor, padOpacity: 0.74f);
        Color cream = Color.FromHtml("#FFFBEB");
        Color red = Color.FromHtml("#DC2626");
        Color wood = Color.FromHtml("#92400E");
        Color gold = Color.FromHtml("#FBBF24");

        c.FillRoundBox(0.0f, 0.18f, 0.38f, 0.18f, 0.02f, 0.0f, wood, Color.FromHtml("#451A03"), DarkInk, 0.016f);
        ReadOnlySpan<Vector2> canopy = [new(-0.46f, 0.02f), new(-0.34f, -0.26f), new(0.34f, -0.26f), new(0.46f, 0.02f)];
        c.FillPolygon(canopy, red, Color.FromHtml("#991B1B"), DarkInk, 0.018f);
        c.FillRoundBox(-0.18f, -0.12f, 0.07f, 0.13f, 0.01f, 0.0f, cream, Color.FromHtml("#E2D6B8"), null, 0.0f);
        c.FillRoundBox(0.18f, -0.12f, 0.07f, 0.13f, 0.01f, 0.0f, cream, Color.FromHtml("#E2D6B8"), null, 0.0f);
        c.FillCircle(0.0f, 0.18f, 0.11f, Color.FromHtml("#FEF08A"), gold, DarkInk, 0.014f);
    }

    private static void DrawCityBarracks(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.76f, 0.28f, ringColor, padOpacity: 0.74f);
        Color stoneLight = Color.FromHtml("#94A3B8");
        Color stoneDark = Color.FromHtml("#334155");
        Color crimson = Color.FromHtml("#DC2626");

        c.FillRoundBox(0.0f, 0.12f, 0.38f, 0.24f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.018f);
        c.FillRoundBox(-0.34f, -0.02f, 0.11f, 0.34f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);
        c.FillRoundBox(0.34f, -0.02f, 0.11f, 0.34f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);
        c.FillRoundBox(0.0f, 0.08f, 0.14f, 0.16f, 0.04f, 0.0f, crimson, Color.FromHtml("#7F1D1D"), Color.FromHtml("#FBBF24"), 0.014f);
    }

    private static void DrawCityUniversity(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.76f, 0.28f, ringColor, padOpacity: 0.74f);
        Color brick = Color.FromHtml("#B45309");
        Color slate = Color.FromHtml("#334155");
        Color gold = Color.FromHtml("#FBBF24");

        c.FillRoundBox(0.0f, 0.16f, 0.42f, 0.20f, 0.02f, 0.0f, brick, Color.FromHtml("#78350F"), DarkInk, 0.016f);
        c.FillRoundBox(0.0f, -0.10f, 0.14f, 0.32f, 0.02f, 0.0f, Color.FromHtml("#E2E8F0"), Color.FromHtml("#64748B"), DarkInk, 0.016f);
        ReadOnlySpan<Vector2> spire = [new(-0.18f, -0.40f), new(0.0f, -0.62f), new(0.18f, -0.40f)];
        c.FillPolygon(spire, slate, DarkInk, DarkInk, 0.016f);
        c.FillCircle(0.0f, -0.18f, 0.085f, Color.FromHtml("#FFFBEB"), gold, DarkInk, 0.012f);
    }

    private static void DrawCityPowerPlant(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.78f, 0.28f, ringColor, padOpacity: 0.74f);
        Color concreteLight = Color.FromHtml("#CBD5E1");
        Color concreteDark = Color.FromHtml("#475569");
        Color boltYellow = Color.FromHtml("#FACC15");

        ReadOnlySpan<Vector2> towerL = [new(-0.36f, -0.36f), new(-0.16f, -0.36f), new(-0.08f, 0.36f), new(-0.44f, 0.36f)];
        c.FillPolygon(towerL, concreteLight, concreteDark, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> towerR = [new(0.16f, -0.36f), new(0.36f, -0.36f), new(0.44f, 0.36f), new(0.08f, 0.36f)];
        c.FillPolygon(towerR, concreteLight, concreteDark, DarkInk, 0.016f);
        c.FillRoundBox(0.0f, 0.24f, 0.34f, 0.14f, 0.02f, 0.0f, Color.FromHtml("#334155"), Color.FromHtml("#0F172A"), DarkInk, 0.016f);

        ReadOnlySpan<Vector2> boltTop = [new(0.06f, -0.44f), new(-0.16f, 0.02f), new(0.04f, 0.02f)];
        c.FillPolygon(boltTop, boltYellow, Color.FromHtml("#F59E0B"), DarkInk, 0.012f);
        ReadOnlySpan<Vector2> boltBot = [new(-0.04f, -0.02f), new(0.16f, -0.02f), new(-0.06f, 0.36f)];
        c.FillPolygon(boltBot, boltYellow, Color.FromHtml("#F59E0B"), DarkInk, 0.012f);
    }

    // -------------------------------------------------------------------------
    // TILE IMPROVEMENTS (#28)
    // -------------------------------------------------------------------------

    private static void DrawImprovementMine(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.76f, 0.28f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.45f, 0.48f, 0.14f, 0.46f);

        Color timberLight = Color.FromHtml("#B45309");
        Color timberDark = Color.FromHtml("#5C3317");
        Color ironLight = Color.FromHtml("#94A3B8");
        Color ironDark = Color.FromHtml("#334155");
        Color gold = Color.FromHtml("#FACC15");

        // Timber headframe tower & mine adit
        c.FillCapsule(-0.34f, 0.40f, -0.14f, -0.34f, 0.045f, timberLight, DarkInk, 0.014f);
        c.FillCapsule(0.06f, 0.40f, -0.14f, -0.34f, 0.045f, timberDark, DarkInk, 0.014f);
        c.FillRoundBox(-0.14f, -0.34f, 0.16f, 0.045f, 0.015f, 0.0f, timberLight, timberDark, DarkInk, 0.012f);
        c.FillCircle(-0.14f, -0.44f, 0.09f, ironLight, ironDark, DarkInk, 0.014f);
        c.FillRoundBox(-0.14f, 0.20f, 0.14f, 0.18f, 0.03f, 0.0f, Color.FromHtml("#0F172A"), Color.FromHtml("#020617"), timberDark, 0.014f);

        // Steel mine cart with golden ore heap
        c.FillRoundBox(0.24f, 0.28f, 0.22f, 0.12f, 0.03f, 0.0f, ironLight, ironDark, DarkInk, 0.016f);
        c.FillCircle(0.12f, 0.41f, 0.065f, ironDark, DarkInk, DarkInk, 0.012f);
        c.FillCircle(0.36f, 0.41f, 0.065f, ironDark, DarkInk, DarkInk, 0.012f);
        ReadOnlySpan<Vector2> oreHeap = [new(0.06f, 0.16f), new(0.24f, 0.00f), new(0.42f, 0.16f)];
        c.FillPolygon(oreHeap, Color.FromHtml("#FEF08A"), gold, DarkInk, 0.014f);
    }

    private static void DrawImprovementFarm(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.78f, 0.28f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.46f, 0.52f, 0.14f, 0.45f);

        Color barnRed = Color.FromHtml("#DC2626");
        Color barnDark = Color.FromHtml("#991B1B");
        Color roofSlate = Color.FromHtml("#475569");
        Color cream = Color.FromHtml("#F8FAFC");
        Color cropGold = Color.FromHtml("#FACC15");
        Color cropGreen = Color.FromHtml("#4D9B24");

        // Plowed golden-green crop rows
        c.FillRoundBox(0.18f, 0.36f, 0.36f, 0.055f, 0.02f, 0.0f, cropGold, Color.FromHtml("#CA8A04"), DarkInk, 0.012f);
        c.FillRoundBox(0.22f, 0.22f, 0.32f, 0.055f, 0.02f, 0.0f, cropGreen, Color.FromHtml("#166534"), DarkInk, 0.012f);

        // Red barn + white X door + silver silo
        c.FillRoundBox(-0.36f, 0.04f, 0.09f, 0.30f, 0.03f, 0.0f, Color.FromHtml("#E2E8F0"), Color.FromHtml("#64748B"), DarkInk, 0.014f);
        c.FillCircle(-0.36f, -0.24f, 0.09f, cream, Color.FromHtml("#94A3B8"), DarkInk, 0.012f);
        c.FillRoundBox(-0.08f, 0.12f, 0.24f, 0.24f, 0.02f, 0.0f, barnRed, barnDark, DarkInk, 0.018f);
        ReadOnlySpan<Vector2> roof = [new(-0.36f, -0.10f), new(-0.08f, -0.38f), new(0.20f, -0.10f)];
        c.FillPolygon(roof, roofSlate, Color.FromHtml("#1E293B"), DarkInk, 0.018f);
        c.FillRoundBox(-0.08f, 0.20f, 0.10f, 0.14f, 0.015f, 0.0f, cream, Color.FromHtml("#CBD5E1"), DarkInk, 0.012f);
    }

    private static void DrawImprovementPlantation(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.76f, 0.28f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.46f, 0.48f, 0.14f, 0.45f);

        Color wood = Color.FromHtml("#78350F");
        Color leafBright = Color.FromHtml("#4ADE80");
        Color leafDeep = Color.FromHtml("#15803D");
        Color grape = Color.FromHtml("#9333EA");
        Color grapeDark = Color.FromHtml("#581C87");

        // Trellis posts + vine bar
        c.FillCapsule(-0.32f, 0.40f, -0.32f, -0.22f, 0.036f, wood, DarkInk, 0.012f);
        c.FillCapsule(0.32f, 0.40f, 0.32f, -0.22f, 0.036f, wood, DarkInk, 0.012f);
        c.FillCapsule(-0.40f, -0.10f, 0.40f, -0.10f, 0.028f, wood, DarkInk, 0.010f);

        // Lush vine canopy + grape/fruit clusters
        c.FillCircle(-0.18f, -0.22f, 0.18f, leafBright, leafDeep, DarkInk, 0.014f);
        c.FillCircle(0.18f, -0.22f, 0.18f, leafBright, leafDeep, DarkInk, 0.014f);
        c.FillCircle(0.0f, -0.32f, 0.20f, leafBright, leafDeep, DarkInk, 0.014f);

        c.FillCircle(-0.14f, 0.06f, 0.075f, grape, grapeDark, DarkInk, 0.010f);
        c.FillCircle(-0.04f, 0.16f, 0.075f, grape, grapeDark, DarkInk, 0.010f);
        c.FillCircle(0.14f, 0.08f, 0.075f, Color.FromHtml("#FACC15"), Color.FromHtml("#CA8A04"), DarkInk, 0.010f);
    }

    private static void DrawImprovementOilWell(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.78f, 0.28f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.46f, 0.50f, 0.14f, 0.46f);

        Color steelLight = Color.FromHtml("#94A3B8");
        Color steelDark = Color.FromHtml("#334155");
        Color amber = Color.FromHtml("#F59E0B");
        Color amberDark = Color.FromHtml("#B45309");

        // A-frame Samson post
        c.FillCapsule(-0.16f, 0.40f, 0.04f, -0.12f, 0.038f, steelLight, DarkInk, 0.012f);
        c.FillCapsule(0.22f, 0.40f, 0.04f, -0.12f, 0.038f, steelDark, DarkInk, 0.012f);

        // Walking beam + horsehead + pump rod + counterweight
        c.FillCapsule(-0.34f, -0.24f, 0.36f, 0.02f, 0.048f, amber, DarkInk, 0.014f);
        c.FillRoundBox(-0.36f, -0.20f, 0.075f, 0.14f, 0.03f, -0.15f, amber, amberDark, DarkInk, 0.014f);
        c.FillCapsule(-0.36f, -0.06f, -0.36f, 0.40f, 0.024f, steelLight, DarkInk, 0.010f);
        c.FillRoundBox(0.32f, 0.06f, 0.10f, 0.12f, 0.025f, 0.0f, steelDark, Color.FromHtml("#0F172A"), DarkInk, 0.014f);
    }

    private static void DrawImprovementFishingBoats(FigureCanvas c, Color ringColor)
    {
        c.FillGlowBaseRing(0.0f, 0.45f, 0.78f, 0.28f, ringColor, padOpacity: 0.74f);
        c.FillShadowEllipse(0.0f, 0.46f, 0.50f, 0.14f, 0.40f);

        Color wood = Color.FromHtml("#92400E");
        Color woodDark = Color.FromHtml("#451A03");
        Color white = Color.FromHtml("#F8FAFC");
        Color cyan = Color.FromHtml("#22D3EE");
        Color buoyRed = Color.FromHtml("#EF4444");

        // Water ripple & hull
        c.FillCapsule(-0.46f, 0.40f, 0.46f, 0.40f, 0.024f, cyan, null, 0.0f);
        ReadOnlySpan<Vector2> hull = [new(-0.42f, 0.14f), new(0.40f, 0.14f), new(0.26f, 0.36f), new(-0.30f, 0.36f)];
        c.FillPolygon(hull, wood, woodDark, DarkInk, 0.018f);

        // Cabin, mast & sail
        c.FillRoundBox(-0.18f, 0.02f, 0.14f, 0.12f, 0.02f, 0.0f, white, Color.FromHtml("#CBD5E1"), DarkInk, 0.014f);
        c.FillCapsule(0.08f, 0.14f, 0.08f, -0.52f, 0.025f, woodDark, DarkInk, 0.010f);
        ReadOnlySpan<Vector2> sail = [new(0.08f, -0.48f), new(0.38f, 0.06f), new(0.08f, 0.06f)];
        c.FillPolygon(sail, white, cyan, DarkInk, 0.014f);

        // Red-and-white buoy on right
        c.FillRoundBox(0.48f, 0.24f, 0.07f, 0.11f, 0.02f, 0.0f, buoyRed, white, DarkInk, 0.012f);
        c.FillCircle(0.48f, 0.08f, 0.045f, Color.FromHtml("#FDE047"), Color.FromHtml("#F59E0B"), DarkInk, 0.010f);
    }

    // -------------------------------------------------------------------------
    // BOUNDING-BOX CULLED ANTI-ALIASED 2D VECTOR CANVAS
    // -------------------------------------------------------------------------

    private sealed class FigureCanvas
    {
        private readonly int _size;
        private readonly float[] _rgba;
        private readonly float _invHalf;
        private readonly float _aa;

        public FigureCanvas(int size)
        {
            _size = size;
            _rgba = new float[size * size * 4];
            _invHalf = 2.0f / size;
            _aa = 2.2f / size;
        }

        public ImageTexture ToTexture()
        {
            byte[] bytes = new byte[_size * _size * 4];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)Math.Clamp(MathF.Round(_rgba[i] * 255.0f), 0.0f, 255.0f);
            }

            using Image image = Image.CreateFromData(_size, _size, useMipmaps: false, Image.Format.Rgba8, bytes);
            image.GenerateMipmaps();
            return ImageTexture.CreateFromImage(image);
        }

        public void FillShadowEllipse(float cx, float cy, float rx, float ry, float maxAlpha)
        {
            GetBounds(cx - rx - _aa, cy - ry - _aa, cx + rx + _aa, cy + ry + _aa, out int minX, out int minY, out int maxX, out int maxY);
            float invRx = 1.0f / MathF.Max(rx, 0.001f);
            float invRy = 1.0f / MathF.Max(ry, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dy = (ny - cy) * invRy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dx = (nx - cx) * invRx;
                    float dSq = (dx * dx) + (dy * dy);
                    if (dSq >= 1.0f)
                    {
                        continue;
                    }

                    float t = 1.0f - MathF.Sqrt(dSq);
                    BlendPixel(px, py, new Color(0.02f, 0.04f, 0.08f, t * t * maxAlpha));
                }
            }
        }

        public void FillRadialGlow(float cx, float cy, float r, Color color, float intensity)
        {
            GetBounds(cx - r, cy - r, cx + r, cy + r, out int minX, out int minY, out int maxX, out int maxY);
            float invR = 1.0f / MathF.Max(r, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dy = ny - cy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dx = nx - cx;
                    float t = MathF.Max(0.0f, 1.0f - (MathF.Sqrt((dx * dx) + (dy * dy)) * invR));
                    if (t <= 0.0f)
                    {
                        continue;
                    }

                    BlendPixel(px, py, new Color(color.R, color.G, color.B, t * t * intensity));
                }
            }
        }

        public void FillGlowBaseRing(float cx, float cy, float rx, float ry, Color ringColor, float padOpacity)
        {
            float pad = 0.24f;
            GetBounds(cx - rx - pad, cy - ry - pad, cx + rx + pad, cy + ry + pad, out int minX, out int minY, out int maxX, out int maxY);
            float scaleY = rx / MathF.Max(ry, 0.001f);
            Color brightRing = ringColor.Lerp(new Color(0.88f, 0.99f, 1.0f), 0.35f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dyScaled = (ny - cy) * scaleY;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dx = nx - cx;
                    float dist = MathF.Sqrt((dx * dx) + (dyScaled * dyScaled));
                    float sdOuter = dist - rx;

                    // Soft outer glow halo
                    if (sdOuter < pad && sdOuter > -0.14f)
                    {
                        float haloT = MathF.Max(0.0f, 1.0f - (MathF.Abs(sdOuter - 0.02f) / pad));
                        BlendPixel(px, py, new Color(ringColor.R, ringColor.G, ringColor.B, haloT * haloT * 0.48f));
                    }

                    // Dark translucent base pad
                    float fillCov = SmoothCoverage(sdOuter + 0.015f);
                    if (fillCov > 0.0f)
                    {
                        float centerT = Math.Clamp(1.0f - (dist / MathF.Max(rx, 0.001f)), 0.0f, 1.0f);
                        Color padCol = BasePadDark.Lerp(BasePadInner, centerT * 0.6f);
                        BlendPixel(px, py, new Color(padCol.R, padCol.G, padCol.B, fillCov * padOpacity));
                    }

                    // Crisp glowing ring rim
                    float rimCov = SmoothCoverage(MathF.Abs(sdOuter) - 0.036f);
                    if (rimCov > 0.0f)
                    {
                        float coreCov = SmoothCoverage(MathF.Abs(sdOuter) - 0.015f);
                        Color rimCol = ringColor.Lerp(brightRing, coreCov * 0.5f);
                        BlendPixel(px, py, new Color(rimCol.R, rimCol.G, rimCol.B, rimCov));
                    }
                }
            }
        }

        public void FillCircle(float cx, float cy, float r, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            float pad = outlineWidth + (_aa * 2.0f);
            GetBounds(cx - r - pad, cy - r - pad, cx + r + pad, cy + r + pad, out int minX, out int minY, out int maxX, out int maxY);
            float invSpan = 0.5f / MathF.Max(r, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dy = ny - cy;
                float gradT = Math.Clamp((dy + r) * invSpan, 0.0f, 1.0f);
                Color fillCol = topColor.Lerp(bottomColor, gradT);

                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dx = nx - cx;
                    float sdf = MathF.Sqrt((dx * dx) + (dy * dy)) - r;
                    PaintSdfPixel(px, py, sdf, fillCol, outlineColor, outlineWidth);
                }
            }
        }

        public void FillEllipse(float cx, float cy, float rx, float ry, float angleRad, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            float maxR = MathF.Max(rx, ry) + outlineWidth + (_aa * 2.0f);
            GetBounds(cx - maxR, cy - maxR, cx + maxR, cy + maxR, out int minX, out int minY, out int maxX, out int maxY);
            float cos = MathF.Cos(-angleRad);
            float sin = MathF.Sin(-angleRad);
            float invRx = 1.0f / MathF.Max(rx, 0.001f);
            float invRy = 1.0f / MathF.Max(ry, 0.001f);
            float minScale = MathF.Min(rx, ry);
            float invSpan = 0.5f / MathF.Max(ry, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dyWorld = ny - cy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dxWorld = nx - cx;
                    float lx = (dxWorld * cos) - (dyWorld * sin);
                    float ly = (dxWorld * sin) + (dyWorld * cos);
                    float qx = lx * invRx;
                    float qy = ly * invRy;
                    float sdf = (MathF.Sqrt((qx * qx) + (qy * qy)) - 1.0f) * minScale;
                    float gradT = Math.Clamp((ly + ry) * invSpan, 0.0f, 1.0f);
                    PaintSdfPixel(px, py, sdf, topColor.Lerp(bottomColor, gradT), outlineColor, outlineWidth);
                }
            }
        }

        public void StrokeEllipse(float cx, float cy, float rx, float ry, float thickness, Color color, float angleRad = 0.0f)
        {
            float maxR = MathF.Max(rx, ry) + thickness + (_aa * 2.0f);
            GetBounds(cx - maxR, cy - maxR, cx + maxR, cy + maxR, out int minX, out int minY, out int maxX, out int maxY);
            float cos = MathF.Cos(-angleRad);
            float sin = MathF.Sin(-angleRad);
            float invRx = 1.0f / MathF.Max(rx, 0.001f);
            float invRy = 1.0f / MathF.Max(ry, 0.001f);
            float minScale = MathF.Min(rx, ry);
            float halfThick = thickness * 0.5f;

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dyWorld = ny - cy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dxWorld = nx - cx;
                    float lx = (dxWorld * cos) - (dyWorld * sin);
                    float ly = (dxWorld * sin) + (dyWorld * cos);
                    float qx = lx * invRx;
                    float qy = ly * invRy;
                    float ringDist = MathF.Abs((MathF.Sqrt((qx * qx) + (qy * qy)) - 1.0f) * minScale) - halfThick;
                    float cov = SmoothCoverage(ringDist);
                    if (cov > 0.0f)
                    {
                        BlendPixel(px, py, new Color(color.R, color.G, color.B, color.A * cov));
                    }
                }
            }
        }

        public void FillRoundBox(float cx, float cy, float halfW, float halfH, float cornerR, float angleRad, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            float maxR = MathF.Sqrt((halfW * halfW) + (halfH * halfH)) + outlineWidth + (_aa * 2.0f);
            GetBounds(cx - maxR, cy - maxR, cx + maxR, cy + maxR, out int minX, out int minY, out int maxX, out int maxY);
            float cos = MathF.Cos(-angleRad);
            float sin = MathF.Sin(-angleRad);
            float innerW = MathF.Max(0.0f, halfW - cornerR);
            float innerH = MathF.Max(0.0f, halfH - cornerR);
            float invSpan = 0.5f / MathF.Max(halfH, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dyWorld = ny - cy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dxWorld = nx - cx;
                    float lx = (dxWorld * cos) - (dyWorld * sin);
                    float ly = (dxWorld * sin) + (dyWorld * cos);

                    float qx = MathF.Abs(lx) - innerW;
                    float qy = MathF.Abs(ly) - innerH;
                    float outDist = MathF.Sqrt((MathF.Max(qx, 0.0f) * MathF.Max(qx, 0.0f)) + (MathF.Max(qy, 0.0f) * MathF.Max(qy, 0.0f)));
                    float sdf = outDist + MathF.Min(MathF.Max(qx, qy), 0.0f) - cornerR;

                    float gradT = Math.Clamp((ly + halfH) * invSpan, 0.0f, 1.0f);
                    PaintSdfPixel(px, py, sdf, topColor.Lerp(bottomColor, gradT), outlineColor, outlineWidth);
                }
            }
        }

        public void FillCapsule(float ax, float ay, float bx, float by, float radius, Color color, Color? outlineColor, float outlineWidth)
        {
            float pad = radius + outlineWidth + (_aa * 2.0f);
            GetBounds(MathF.Min(ax, bx) - pad, MathF.Min(ay, by) - pad, MathF.Max(ax, bx) + pad, MathF.Max(ay, by) + pad, out int minX, out int minY, out int maxX, out int maxY);

            float bax = bx - ax;
            float bay = by - ay;
            float lenSq = (bax * bax) + (bay * bay);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float pay = ny - ay;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float pax = nx - ax;
                    float h = lenSq > 0.000001f ? Math.Clamp(((pax * bax) + (pay * bay)) / lenSq, 0.0f, 1.0f) : 0.0f;
                    float dx = pax - (bax * h);
                    float dy = pay - (bay * h);
                    float sdf = MathF.Sqrt((dx * dx) + (dy * dy)) - radius;
                    PaintSdfPixel(px, py, sdf, color, outlineColor, outlineWidth);
                }
            }
        }

        public void FillStar(float cx, float cy, float outerR, float innerR, int points, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            int totalVerts = points * 2;
            Span<Vector2> verts = stackalloc Vector2[totalVerts];
            for (int i = 0; i < totalVerts; i++)
            {
                float angle = -MathF.PI * 0.5f + (i * (MathF.Tau / totalVerts));
                float r = (i & 1) == 0 ? outerR : innerR;
                verts[i] = new Vector2(cx + (MathF.Cos(angle) * r), cy + (MathF.Sin(angle) * r));
            }

            FillPolygon(verts, topColor, bottomColor, outlineColor, outlineWidth);
        }

        public void FillPolygon(ReadOnlySpan<Vector2> pts, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            if (pts.Length < 3)
            {
                return;
            }

            float minXf = pts[0].X;
            float maxXf = pts[0].X;
            float minYf = pts[0].Y;
            float maxYf = pts[0].Y;
            for (int i = 1; i < pts.Length; i++)
            {
                minXf = MathF.Min(minXf, pts[i].X);
                maxXf = MathF.Max(maxXf, pts[i].X);
                minYf = MathF.Min(minYf, pts[i].Y);
                maxYf = MathF.Max(maxYf, pts[i].Y);
            }

            float pad = outlineWidth + (_aa * 2.0f);
            GetBounds(minXf - pad, minYf - pad, maxXf + pad, maxYf + pad, out int minX, out int minY, out int maxX, out int maxY);
            float invSpanY = 1.0f / MathF.Max(maxYf - minYf, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float gradT = Math.Clamp((ny - minYf) * invSpanY, 0.0f, 1.0f);
                Color fillCol = topColor.Lerp(bottomColor, gradT);

                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float sdf = PolygonSdf(nx, ny, pts);
                    PaintSdfPixel(px, py, sdf, fillCol, outlineColor, outlineWidth);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float PolygonSdf(float px, float py, ReadOnlySpan<Vector2> pts)
        {
            float dSq = float.MaxValue;
            bool inside = false;
            int n = pts.Length;

            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = pts[j];
                Vector2 b = pts[i];

                float ex = b.X - a.X;
                float ey = b.Y - a.Y;
                float wx = px - a.X;
                float wy = py - a.Y;
                float lenSq = (ex * ex) + (ey * ey);
                float h = lenSq > 0.000001f ? Math.Clamp(((wx * ex) + (wy * ey)) / lenSq, 0.0f, 1.0f) : 0.0f;
                float dx = wx - (ex * h);
                float dy = wy - (ey * h);
                float edgeDistSq = (dx * dx) + (dy * dy);
                if (edgeDistSq < dSq)
                {
                    dSq = edgeDistSq;
                }

                if (((b.Y > py) != (a.Y > py)) &&
                    (px < ((a.X - b.X) * (py - b.Y) / ((a.Y - b.Y) + 0.0000001f)) + b.X))
                {
                    inside = !inside;
                }
            }

            float dist = MathF.Sqrt(dSq);
            return inside ? -dist : dist;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void PaintSdfPixel(int px, int py, float sdf, Color fillColor, Color? outlineColor, float outlineWidth)
        {
            if (outlineColor.HasValue && outlineWidth > 0.0f)
            {
                float outerCov = SmoothCoverage(sdf - outlineWidth);
                if (outerCov <= 0.0f)
                {
                    return;
                }

                float fillCov = SmoothCoverage(sdf);
                Color oc = outlineColor.Value;
                if (fillCov >= 0.999f)
                {
                    BlendPixel(px, py, fillColor);
                }
                else
                {
                    Color mixed = oc.Lerp(fillColor, fillCov);
                    BlendPixel(px, py, new Color(mixed.R, mixed.G, mixed.B, mixed.A * outerCov));
                }

                return;
            }

            float cov = SmoothCoverage(sdf);
            if (cov > 0.0f)
            {
                BlendPixel(px, py, new Color(fillColor.R, fillColor.G, fillColor.B, fillColor.A * cov));
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private float SmoothCoverage(float sdf) =>
            Math.Clamp(0.5f - (sdf / _aa), 0.0f, 1.0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private float PixelToNorm(int p) =>
            ((p + 0.5f) * _invHalf) - 1.0f;

        private void GetBounds(float minXf, float minYf, float maxXf, float maxYf, out int minX, out int minY, out int maxX, out int maxY)
        {
            minX = Math.Clamp((int)MathF.Floor((minXf + 1.0f) / _invHalf) - 1, 0, _size - 1);
            maxX = Math.Clamp((int)MathF.Ceiling((maxXf + 1.0f) / _invHalf) + 1, 0, _size - 1);
            minY = Math.Clamp((int)MathF.Floor((minYf + 1.0f) / _invHalf) - 1, 0, _size - 1);
            maxY = Math.Clamp((int)MathF.Ceiling((maxYf + 1.0f) / _invHalf) + 1, 0, _size - 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void BlendPixel(int px, int py, Color src)
        {
            if (src.A <= 0.0001f)
            {
                return;
            }

            int idx = ((py * _size) + px) * 4;
            float dstR = _rgba[idx];
            float dstG = _rgba[idx + 1];
            float dstB = _rgba[idx + 2];
            float dstA = _rgba[idx + 3];

            float invSrcA = 1.0f - src.A;
            float outA = src.A + (dstA * invSrcA);
            if (outA <= 0.0001f)
            {
                return;
            }

            float invOutA = 1.0f / outA;
            _rgba[idx] = ((src.R * src.A) + (dstR * dstA * invSrcA)) * invOutA;
            _rgba[idx + 1] = ((src.G * src.A) + (dstG * dstA * invSrcA)) * invOutA;
            _rgba[idx + 2] = ((src.B * src.A) + (dstB * dstA * invSrcA)) * invOutA;
            _rgba[idx + 3] = outA;
        }
    }
}
