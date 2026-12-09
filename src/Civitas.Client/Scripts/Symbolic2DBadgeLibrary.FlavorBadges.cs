using Godot;

namespace Civitas.Client;

internal sealed partial class Symbolic2DBadgeLibrary
{
    private static Color SampleFlavorBadge(SymbolicBadgeKind kind, float x, float y, float aa)
    {
        (Color ringAccent, Color glyphColor) = kind switch
        {
            SymbolicBadgeKind.FlavorWheat => (Color.FromHtml("#BCA14E"), Color.FromHtml("#C4B788")),
            SymbolicBadgeKind.FlavorCattle => (Color.FromHtml("#5A9972"), Color.FromHtml("#C2B38B")),
            SymbolicBadgeKind.FlavorBananas => (Color.FromHtml("#8AA452"), Color.FromHtml("#C2B166")),
            SymbolicBadgeKind.FlavorDates => (Color.FromHtml("#5A9972"), Color.FromHtml("#BE9266")),
            SymbolicBadgeKind.FlavorFish => (Color.FromHtml("#5896B0"), Color.FromHtml("#C2B166")),
            SymbolicBadgeKind.FlavorTunaSchools => (Color.FromHtml("#4A859E"), Color.FromHtml("#B8C3C9")),
            SymbolicBadgeKind.FlavorWhales => (Color.FromHtml("#6288AD"), Color.FromHtml("#92ABC4")),
            SymbolicBadgeKind.FlavorSharks => (Color.FromHtml("#4B939E"), Color.FromHtml("#9EA7B0")),
            SymbolicBadgeKind.FlavorGrapes => (Color.FromHtml("#8F6E9E"), Color.FromHtml("#AE94BA")),
            SymbolicBadgeKind.FlavorGold => (Color.FromHtml("#BCA14E"), Color.FromHtml("#C4B788")),
            SymbolicBadgeKind.FlavorGems => (Color.FromHtml("#A6697E"), Color.FromHtml("#BE9EA9")),
            SymbolicBadgeKind.FlavorSpices => (Color.FromHtml("#B57B52"), Color.FromHtml("#C29E82")),
            SymbolicBadgeKind.FlavorPearls => (Color.FromHtml("#A88492"), Color.FromHtml("#C4BEB3")),
            SymbolicBadgeKind.FlavorAncientRuins => (Color.FromHtml("#52998E"), Color.FromHtml("#C2B38B")),
            SymbolicBadgeKind.FlavorStone => (Color.FromHtml("#9EA5AE"), Color.FromHtml("#B4BAC2")),
            SymbolicBadgeKind.FlavorIron => (Color.FromHtml("#7D97B0"), Color.FromHtml("#A8B9C9")),
            SymbolicBadgeKind.FlavorHardwood => (Color.FromHtml("#A37043"), Color.FromHtml("#BE9266")),
            SymbolicBadgeKind.FlavorCoal => (Color.FromHtml("#B36D42"), Color.FromHtml("#9EA5AE")),
            SymbolicBadgeKind.FlavorOil => (Color.FromHtml("#5896B0"), Color.FromHtml("#BCA14E")),
            SymbolicBadgeKind.FlavorUranium => (Color.FromHtml("#8AA452"), Color.FromHtml("#A6B87A")),
            SymbolicBadgeKind.FlavorGeothermalVent => (Color.FromHtml("#4B939E"), Color.FromHtml("#B6C4C7")),
            _ => (Color.FromHtml("#5A9972"), IconWhite),
        };

        Color result = SampleBoardgameTokenBase(x, y, aa, ringAccent, outerRadius: 0.72f);

        float glyphMask = kind switch
        {
            SymbolicBadgeKind.FlavorWhales => MathF.Max(
                SmoothCoverage(SdCircle(x, y - 0.08f, 0.0f, 0.0f, 0.24f), aa),
                MathF.Max(
                    SmoothCoverage(SdSegment(x, y, 0.0f, -0.10f, -0.17f, -0.32f) - 0.042f, aa),
                    SmoothCoverage(SdSegment(x, y, 0.0f, -0.10f, 0.17f, -0.32f) - 0.042f, aa))),
            SymbolicBadgeKind.FlavorSharks => SmoothCoverage(SdTriangle(x, y, 0.04f, -0.34f, -0.28f, 0.26f, 0.24f, 0.26f), aa),
            SymbolicBadgeKind.FlavorTunaSchools or SymbolicBadgeKind.FlavorFish => MathF.Max(
                SmoothCoverage(SdDiamond(x + 0.06f, y, 0.24f, 0.13f), aa),
                SmoothCoverage(SdTriangle(x, y, 0.16f, 0.0f, 0.36f, -0.15f, 0.36f, 0.15f), aa)),
            SymbolicBadgeKind.FlavorBananas => SmoothCoverage(MathF.Abs(SdCircle(x, y, -0.16f, -0.06f, 0.32f)) - 0.065f, aa) * (x > -0.12f ? 1.0f : 0.0f),
            SymbolicBadgeKind.FlavorGrapes => MathF.Max(
                SmoothCoverage(SdCircle(x, y, -0.11f, -0.08f, 0.10f), aa),
                MathF.Max(
                    SmoothCoverage(SdCircle(x, y, 0.11f, -0.08f, 0.10f), aa),
                    SmoothCoverage(SdCircle(x, y, 0.0f, 0.13f, 0.11f), aa))),
            SymbolicBadgeKind.FlavorPearls => SmoothCoverage(SdCircle(x, y, 0.0f, 0.02f, 0.21f), aa),
            SymbolicBadgeKind.FlavorWheat or SymbolicBadgeKind.FlavorDates => MathF.Max(
                SmoothCoverage(SdSegment(x, y, 0.0f, 0.32f, 0.0f, -0.32f) - 0.042f, aa),
                MathF.Max(
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.21f, -0.02f, 0.0f, 0.13f), aa),
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, 0.21f, -0.02f, 0.0f, 0.13f), aa))),
            SymbolicBadgeKind.FlavorOil => SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.21f, 0.21f, 0.21f, 0.21f), aa),
            SymbolicBadgeKind.FlavorUranium => MathF.Max(
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.10f), aa),
                SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.28f)) - 0.042f, aa)),
            SymbolicBadgeKind.FlavorGems or SymbolicBadgeKind.FlavorGold => SmoothCoverage(SdDiamond(x, y, 0.28f, 0.30f), aa),
            SymbolicBadgeKind.FlavorAncientRuins => MathF.Max(
                SmoothCoverage(SdBox(x + 0.15f, y, 0.055f, 0.24f), aa),
                MathF.Max(
                    SmoothCoverage(SdBox(x - 0.15f, y, 0.055f, 0.24f), aa),
                    SmoothCoverage(SdBox(x, y + 0.22f, 0.26f, 0.055f), aa))),
            SymbolicBadgeKind.FlavorIron or SymbolicBadgeKind.FlavorStone => SmoothCoverage(SdBox(x, y, 0.22f, 0.20f), aa),
            SymbolicBadgeKind.FlavorCoal or SymbolicBadgeKind.FlavorGeothermalVent => MathF.Max(
                SmoothCoverage(SdTriangle(x, y, 0.08f, -0.34f, -0.20f, 0.04f, 0.06f, 0.04f), aa),
                SmoothCoverage(SdTriangle(x, y, -0.06f, 0.0f, 0.20f, 0.0f, -0.08f, 0.34f), aa)),
            _ => SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.20f), aa),
        };

        if (glyphMask > 0.0f)
        {
            result = BlendOver(result, new Color(glyphColor.R, glyphColor.G, glyphColor.B, glyphMask));
        }

        return result;
    }
}
