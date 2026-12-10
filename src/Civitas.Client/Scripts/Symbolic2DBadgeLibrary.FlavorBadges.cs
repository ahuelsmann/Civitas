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
            SymbolicBadgeKind.FlavorHorses => (Color.FromHtml("#9E7147"), Color.FromHtml("#C9A984")),
            SymbolicBadgeKind.FlavorDeer => (Color.FromHtml("#8A6D49"), Color.FromHtml("#C8B493")),
            SymbolicBadgeKind.FlavorCacao => (Color.FromHtml("#8C5536"), Color.FromHtml("#BA825B")),
            SymbolicBadgeKind.FlavorCopper => (Color.FromHtml("#B86E43"), Color.FromHtml("#CF8D66")),
            SymbolicBadgeKind.FlavorSalt => (Color.FromHtml("#9CA9B4"), Color.FromHtml("#D6DEE6")),
            SymbolicBadgeKind.FlavorQuartz => (Color.FromHtml("#AE97B6"), Color.FromHtml("#D4C4DA")),
            SymbolicBadgeKind.FlavorCrabs => (Color.FromHtml("#B85846"), Color.FromHtml("#D47B6A")),
            SymbolicBadgeKind.FlavorFurs => (Color.FromHtml("#7D6957"), Color.FromHtml("#BDA996")),
            SymbolicBadgeKind.FlavorWaterIce => (Color.FromHtml("#5EA8C6"), Color.FromHtml("#C6EAF4")),
            SymbolicBadgeKind.FlavorRareEarths => (Color.FromHtml("#689EA8"), Color.FromHtml("#9CD0D6")),
            SymbolicBadgeKind.FlavorIronOxide => (Color.FromHtml("#B55C42"), Color.FromHtml("#D67D62")),
            SymbolicBadgeKind.FlavorIceCraters => (Color.FromHtml("#6C9CB8"), Color.FromHtml("#CFE6F2")),
            SymbolicBadgeKind.FlavorAncientTreasure => (Color.FromHtml("#C9A03C"), Color.FromHtml("#EAD078")),
            SymbolicBadgeKind.FlavorHelium3Craters => (Color.FromHtml("#5EB8D4"), Color.FromHtml("#BCEEFF")),
            SymbolicBadgeKind.FlavorTitaniumAsteroids => (Color.FromHtml("#7397BC"), Color.FromHtml("#C6D9ED")),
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
            SymbolicBadgeKind.FlavorIron or SymbolicBadgeKind.FlavorStone or SymbolicBadgeKind.FlavorCopper or SymbolicBadgeKind.FlavorSalt => SmoothCoverage(SdBox(x, y, 0.22f, 0.20f), aa),
            SymbolicBadgeKind.FlavorQuartz or SymbolicBadgeKind.FlavorRareEarths => SmoothCoverage(SdDiamond(x, y, 0.24f, 0.34f), aa),
            SymbolicBadgeKind.FlavorWaterIce or SymbolicBadgeKind.FlavorIceCraters => MathF.Max(
                SmoothCoverage(SdDiamond(x, y, 0.30f, 0.12f), aa),
                SmoothCoverage(SdDiamond(x, y, 0.12f, 0.30f), aa)),
            SymbolicBadgeKind.FlavorIronOxide => MathF.Max(
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.02f, 0.24f), aa),
                SmoothCoverage(SdDiamond(x, y, 0.22f, 0.22f), aa)),
            SymbolicBadgeKind.FlavorHorses or SymbolicBadgeKind.FlavorDeer => MathF.Max(
                SmoothCoverage(SdBox(x, y - 0.06f, 0.20f, 0.12f), aa),
                MathF.Max(
                    SmoothCoverage(SdSegment(x, y, -0.10f, 0.06f, -0.18f, -0.28f) - 0.042f, aa),
                    SmoothCoverage(SdSegment(x, y, 0.10f, 0.06f, 0.18f, -0.28f) - 0.042f, aa))),
            SymbolicBadgeKind.FlavorCacao or SymbolicBadgeKind.FlavorFurs => SmoothCoverage(SdDiamond(x, y, 0.18f, 0.28f), aa),
            SymbolicBadgeKind.FlavorCrabs => MathF.Max(
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.05f, 0.20f), aa),
                MathF.Max(
                    SmoothCoverage(SdSegment(x, y, -0.14f, -0.02f, -0.28f, -0.22f) - 0.042f, aa),
                    SmoothCoverage(SdSegment(x, y, 0.14f, -0.02f, 0.28f, -0.22f) - 0.042f, aa))),
            SymbolicBadgeKind.FlavorAncientTreasure => MathF.Max(
                SmoothCoverage(SdBox(x, y - 0.06f, 0.24f, 0.16f), aa),
                SmoothCoverage(SdBox(x, y + 0.16f, 0.26f, 0.08f), aa)),
            SymbolicBadgeKind.FlavorHelium3Craters => MathF.Max(
                SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.31f)) - 0.055f, aa),
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.12f), aa)),
            SymbolicBadgeKind.FlavorTitaniumAsteroids => MathF.Max(
                SmoothCoverage(SdDiamond(x - 0.08f, y - 0.04f, 0.20f, 0.28f), aa),
                SmoothCoverage(SdDiamond(x + 0.12f, y + 0.08f, 0.15f, 0.22f), aa)),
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
