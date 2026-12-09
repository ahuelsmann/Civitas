using Godot;

namespace Civitas.Client;

internal sealed partial class Symbolic2DBadgeLibrary
{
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
