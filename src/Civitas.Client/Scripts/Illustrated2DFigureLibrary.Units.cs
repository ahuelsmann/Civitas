using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
    private static void DrawSettlerWagon(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color oxDark = Color.FromHtml("#6B3719");
        Color oxMid = Color.FromHtml("#9C5126");
        Color oxLight = Color.FromHtml("#BA6836");
        Color hornCream = Color.FromHtml("#F5E6C8");
        Color woodDark = Color.FromHtml("#5C3317");
        Color woodMid = Color.FromHtml("#9A5B2A");
        Color woodLight = Color.FromHtml("#C27E42");
        Color tarpTop = Color.FromHtml("#FFFDF6");
        Color tarpShade = Color.FromHtml("#E4D4B5");
        Color tarpRib = Color.FromHtml("#A69072");

        // Subtle faction banner rising from front-right wagon post
        c.DrawFactionPennant(0.28f, -0.58f, -0.18f, ringColor, pointRight: true);

        // Ground shadow inside token
        c.FillShadowEllipse(-0.02f, 0.34f, 0.50f, 0.08f, 0.42f);

        // Wooden hitch tongue connecting ox to wagon
        c.FillCapsule(-0.34f, 0.14f, 0.04f, 0.19f, 0.018f, woodDark, DarkInk, 0.009f);

        // Sturdy lead ox in front-left
        DrawOxFigure(c, oxX: -0.34f, oxY: 0.16f, scale: 0.72f, oxDark, oxMid, oxLight, hornCream);

        // Wooden wagon box
        ReadOnlySpan<Vector2> wagonBody =
        [
            new(-0.04f, 0.03f),
            new(0.46f, -0.02f),
            new(0.44f, 0.19f),
            new(-0.02f, 0.23f),
        ];
        c.FillPolygon(wagonBody, woodLight, woodDark, DarkInk, 0.016f);
        c.FillCapsule(0.01f, 0.14f, 0.41f, 0.10f, 0.012f, ringColor, null, 0.0f);

        // Iconic arched covered-wagon canvas hood
        ReadOnlySpan<Vector2> tarpCanopy =
        [
            new(-0.05f, 0.04f),
            new(-0.08f, -0.14f),
            new(0.00f, -0.30f),
            new(0.15f, -0.38f),
            new(0.34f, -0.39f),
            new(0.46f, -0.31f),
            new(0.49f, -0.15f),
            new(0.46f, 0.00f),
        ];
        c.FillPolygon(tarpCanopy, tarpTop, tarpShade, DarkInk, 0.018f);

        // Crisp hoop ribs across canvas hood
        c.FillCapsule(0.10f, -0.35f, 0.13f, 0.02f, 0.009f, tarpRib with { A = 0.55f }, null, 0.0f);
        c.FillCapsule(0.26f, -0.37f, 0.28f, 0.00f, 0.009f, tarpRib with { A = 0.55f }, null, 0.0f);
        c.FillCapsule(0.39f, -0.33f, 0.40f, -0.02f, 0.009f, tarpRib with { A = 0.55f }, null, 0.0f);

        // Dark front hood opening
        ReadOnlySpan<Vector2> hoodOpening =
        [
            new(-0.03f, 0.04f),
            new(-0.04f, -0.12f),
            new(0.02f, -0.21f),
            new(0.08f, -0.15f),
            new(0.08f, 0.03f),
        ];
        c.FillPolygon(hoodOpening, Color.FromHtml("#3A2414"), Color.FromHtml("#1F120A"), DarkInk, 0.010f);

        // Spoked wooden wheels with faction hub glow
        DrawWagonWheel(c, 0.09f, 0.25f, 0.13f, woodDark, woodLight, ringColor);
        DrawWagonWheel(c, 0.40f, 0.21f, 0.125f, woodDark, woodLight, ringColor);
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
        float legW = 0.022f * scale;
        c.FillCapsule(oxX - (0.10f * scale), oxY + (0.04f * scale), oxX - (0.11f * scale), oxY + (0.17f * scale), legW, darkCoat, DarkInk, 0.008f);
        c.FillCapsule(oxX - (0.03f * scale), oxY + (0.05f * scale), oxX - (0.04f * scale), oxY + (0.18f * scale), legW, midCoat, DarkInk, 0.008f);
        c.FillCapsule(oxX + (0.09f * scale), oxY + (0.04f * scale), oxX + (0.10f * scale), oxY + (0.17f * scale), legW, darkCoat, DarkInk, 0.008f);
        c.FillCapsule(oxX + (0.15f * scale), oxY + (0.04f * scale), oxX + (0.16f * scale), oxY + (0.16f * scale), legW, midCoat, DarkInk, 0.008f);

        c.FillEllipse(oxX + (0.03f * scale), oxY, 0.165f * scale, 0.095f * scale, -0.06f, lightCoat, darkCoat, DarkInk, 0.013f);
        c.FillEllipse(oxX - (0.12f * scale), oxY - (0.04f * scale), 0.085f * scale, 0.075f * scale, -0.35f, lightCoat, midCoat, DarkInk, 0.012f);
        c.FillCircle(oxX - (0.19f * scale), oxY - (0.04f * scale), 0.056f * scale, midCoat, darkCoat, DarkInk, 0.011f);
        c.FillEllipse(oxX - (0.24f * scale), oxY - (0.01f * scale), 0.034f * scale, 0.026f * scale, 0.1f, hornCream, Color.FromHtml("#D6BE9C"), DarkInk, 0.007f);
        c.FillCapsule(oxX - (0.19f * scale), oxY - (0.08f * scale), oxX - (0.25f * scale), oxY - (0.15f * scale), 0.015f * scale, hornCream, DarkInk, 0.007f);
        c.FillCapsule(oxX - (0.15f * scale), oxY - (0.09f * scale), oxX - (0.18f * scale), oxY - (0.16f * scale), 0.015f * scale, hornCream, DarkInk, 0.007f);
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
        c.FillCircle(cx, cy, radius, rimDark, rimDark, DarkInk, 0.011f);
        c.FillCircle(cx, cy, radius * 0.72f, new Color(0.06f, 0.10f, 0.16f, 0.80f), new Color(0.06f, 0.10f, 0.16f, 0.80f), null, 0.0f);

        for (int i = 0; i < 4; i++)
        {
            float a = i * (MathF.PI * 0.25f);
            float dx = MathF.Cos(a) * (radius * 0.76f);
            float dy = MathF.Sin(a) * (radius * 0.76f);
            c.FillCapsule(cx - dx, cy - dy, cx + dx, cy + dy, radius * 0.085f, woodLight, null, 0.0f);
        }

        c.StrokeEllipse(cx, cy, radius * 0.85f, radius * 0.85f, radius * 0.22f, woodLight);
        c.FillCircle(cx, cy, radius * 0.27f, hubGlow, hubGlow, DarkInk, 0.008f);
    }

    private static void DrawUnitWarrior(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameShieldToken(ringColor);

        Color steelLight = Color.FromHtml("#E2E8F0");
        Color steelMid = Color.FromHtml("#64748B");
        Color steelDark = Color.FromHtml("#334155");
        Color bronzeGold = Color.FromHtml("#F59E0B");
        Color bronzeDark = Color.FromHtml("#B45309");
        Color woodShaft = Color.FromHtml("#854D0E");

        // Crossed spears behind central heraldic shield
        c.FillCapsule(-0.36f, 0.42f, 0.34f, -0.38f, 0.022f, woodShaft, DarkInk, 0.010f);
        c.FillCapsule(0.36f, 0.42f, -0.34f, -0.38f, 0.022f, woodShaft, DarkInk, 0.010f);

        ReadOnlySpan<Vector2> tipLeft = [new(-0.42f, -0.49f), new(-0.27f, -0.40f), new(-0.35f, -0.32f), new(-0.39f, -0.35f)];
        c.FillPolygon(tipLeft, steelLight, steelMid, DarkInk, 0.012f);

        ReadOnlySpan<Vector2> tipRight = [new(0.42f, -0.49f), new(0.39f, -0.35f), new(0.35f, -0.32f), new(0.27f, -0.40f)];
        c.FillPolygon(tipRight, steelLight, steelMid, DarkInk, 0.012f);

        // Small faction pennant on right spear
        ReadOnlySpan<Vector2> pennant = [new(0.26f, -0.31f), new(0.45f, -0.22f), new(0.20f, -0.17f)];
        c.FillPolygon(pennant, ringColor, ringColor.Lerp(DarkInk, 0.25f), DarkInk, 0.010f);

        // Iconic central bronze-rimmed heater shield
        ReadOnlySpan<Vector2> shieldOuter =
        [
            new(-0.28f, -0.24f),
            new(0.28f, -0.24f),
            new(0.26f, 0.14f),
            new(0.00f, 0.44f),
            new(-0.26f, 0.14f),
        ];
        c.FillPolygon(shieldOuter, bronzeGold, bronzeDark, DarkInk, 0.018f);

        ReadOnlySpan<Vector2> shieldInner =
        [
            new(-0.21f, -0.17f),
            new(0.21f, -0.17f),
            new(0.19f, 0.12f),
            new(0.00f, 0.35f),
            new(-0.19f, 0.12f),
        ];
        c.FillPolygon(shieldInner, steelMid, steelDark, DarkInk, 0.010f);

        // Faction chevron & boss on shield
        c.FillCircle(0.0f, 0.04f, 0.088f, bronzeGold, bronzeDark, DarkInk, 0.012f);
        c.FillCircle(0.0f, 0.04f, 0.042f, ringColor, ringColor, DarkInk, 0.006f);
    }

    private static void DrawUnitSecretAgent(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color coatTop = Color.FromHtml("#334155");
        Color coatDark = Color.FromHtml("#0F172A");
        Color lapel = Color.FromHtml("#1E293B");
        Color gold = Color.FromHtml("#FBBF24");
        Color goldDark = Color.FromHtml("#B45309");

        c.DrawFactionPennant(0.36f, -0.52f, -0.16f, ringColor, pointRight: true);

        // Trenchcoat silhouette
        ReadOnlySpan<Vector2> coat =
        [
            new(-0.16f, -0.08f),
            new(0.16f, -0.08f),
            new(0.28f, 0.42f),
            new(-0.28f, 0.42f),
        ];
        c.FillPolygon(coat, coatTop, coatDark, DarkInk, 0.018f);

        // Popped collar
        ReadOnlySpan<Vector2> collarL = [new(-0.20f, -0.12f), new(-0.02f, -0.12f), new(-0.05f, 0.07f), new(-0.18f, 0.00f)];
        c.FillPolygon(collarL, coatTop, lapel, DarkInk, 0.012f);
        ReadOnlySpan<Vector2> collarR = [new(0.02f, -0.12f), new(0.20f, -0.12f), new(0.18f, 0.00f), new(0.05f, 0.07f)];
        c.FillPolygon(collarR, coatTop, lapel, DarkInk, 0.012f);

        // Belt + gold buckle
        c.FillRoundBox(0.0f, 0.16f, 0.19f, 0.032f, 0.012f, 0.0f, lapel, coatDark, DarkInk, 0.010f);
        c.FillRoundBox(0.0f, 0.16f, 0.042f, 0.038f, 0.010f, 0.0f, gold, goldDark, DarkInk, 0.008f);

        // Shadowed face + cyan visor slit
        c.FillCircle(0.0f, -0.18f, 0.115f, Color.FromHtml("#1E293B"), coatDark, DarkInk, 0.014f);
        c.FillCapsule(-0.055f, -0.17f, 0.060f, -0.17f, 0.016f, ringColor, null, 0.0f);

        // Classic fedora
        c.FillEllipse(0.0f, -0.26f, 0.28f, 0.060f, -0.06f, coatTop, coatDark, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> crown =
        [
            new(-0.13f, -0.27f),
            new(-0.10f, -0.45f),
            new(0.00f, -0.42f),
            new(0.10f, -0.45f),
            new(0.13f, -0.27f),
        ];
        c.FillPolygon(crown, coatTop, lapel, DarkInk, 0.014f);
        c.FillCapsule(-0.12f, -0.28f, 0.12f, -0.28f, 0.018f, gold, DarkInk, 0.008f);

        // Recon eye emblem on foreground left
        c.FillEllipse(-0.18f, 0.06f, 0.115f, 0.068f, 0.0f, gold, goldDark, DarkInk, 0.012f);
        c.FillCircle(-0.18f, 0.06f, 0.042f, ringColor, Color.FromHtml("#0369A1"), DarkInk, 0.009f);
        c.FillCircle(-0.18f, 0.06f, 0.018f, DarkInk, DarkInk, null, 0.0f);
    }

    private static void DrawUnitSecretPolice(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameShieldToken(ringColor);

        Color navyTop = Color.FromHtml("#1E3A8A");
        Color navyDark = Color.FromHtml("#0F172A");
        Color gold = Color.FromHtml("#FBBF24");
        Color goldDark = Color.FromHtml("#B45309");

        c.DrawFactionPennant(0.32f, -0.50f, -0.12f, ringColor, pointRight: true);

        // Officer coat
        ReadOnlySpan<Vector2> coat =
        [
            new(-0.24f, -0.06f),
            new(0.24f, -0.06f),
            new(0.26f, 0.36f),
            new(-0.26f, 0.36f),
        ];
        c.FillPolygon(coat, navyTop, navyDark, DarkInk, 0.016f);

        // Gold epaulets
        c.FillRoundBox(-0.20f, -0.05f, 0.07f, 0.028f, 0.012f, -0.15f, gold, goldDark, DarkInk, 0.009f);
        c.FillRoundBox(0.20f, -0.05f, 0.07f, 0.028f, 0.012f, 0.15f, gold, goldDark, DarkInk, 0.009f);

        // Face & stern visor
        c.FillCircle(0.0f, -0.18f, 0.115f, Color.FromHtml("#E2C5A8"), Color.FromHtml("#B8916D"), DarkInk, 0.014f);
        c.FillRoundBox(0.0f, -0.18f, 0.085f, 0.026f, 0.010f, 0.0f, Color.FromHtml("#0F172A"), DarkInk, null, 0.0f);

        // Officer peaked visor cap
        ReadOnlySpan<Vector2> capCrown =
        [
            new(-0.18f, -0.29f),
            new(-0.14f, -0.45f),
            new(0.14f, -0.45f),
            new(0.18f, -0.29f),
        ];
        c.FillPolygon(capCrown, navyTop, navyDark, DarkInk, 0.014f);
        c.FillEllipse(0.0f, -0.26f, 0.16f, 0.038f, 0.0f, Color.FromHtml("#1E293B"), DarkInk, DarkInk, 0.010f);
        c.FillCircle(0.0f, -0.36f, 0.036f, gold, goldDark, DarkInk, 0.008f);

        // Prominent 6-point star badge
        c.FillStar(0.0f, 0.15f, 0.16f, 0.075f, 6, Color.FromHtml("#FFFBEB"), gold, DarkInk, 0.012f);
        c.FillCircle(0.0f, 0.15f, 0.045f, ringColor, ringColor, DarkInk, 0.008f);
    }

    private static void DrawUnitBorderGuard(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameShieldToken(ringColor);

        Color stoneLight = Color.FromHtml("#CBD5E1");
        Color stoneDark = Color.FromHtml("#475569");
        Color armorMid = Color.FromHtml("#64748B");
        Color emerald = Color.FromHtml("#10B981");
        Color crimson = Color.FromHtml("#EF4444");

        // Crenellated stone guard watchtower on left
        c.FillRoundBox(-0.22f, 0.12f, 0.12f, 0.24f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.014f);
        c.FillRoundBox(-0.28f, -0.14f, 0.048f, 0.048f, 0.01f, 0.0f, stoneLight, stoneDark, DarkInk, 0.010f);
        c.FillRoundBox(-0.16f, -0.14f, 0.048f, 0.048f, 0.01f, 0.0f, stoneLight, stoneDark, DarkInk, 0.010f);

        // Striped customs barrier arm
        c.FillCapsule(-0.38f, 0.18f, 0.06f, 0.12f, 0.024f, Color.FromHtml("#F8FAFC"), DarkInk, 0.010f);
        c.FillCapsule(-0.30f, 0.17f, -0.22f, 0.155f, 0.022f, crimson, null, 0.0f);
        c.FillCapsule(-0.12f, 0.145f, -0.04f, 0.132f, 0.022f, crimson, null, 0.0f);

        // Upright halberd + faction pennant on right
        c.FillCapsule(0.24f, 0.40f, 0.24f, -0.38f, 0.022f, Color.FromHtml("#78350F"), DarkInk, 0.010f);
        ReadOnlySpan<Vector2> pikeTip = [new(0.24f, -0.56f), new(0.30f, -0.38f), new(0.18f, -0.38f)];
        c.FillPolygon(pikeTip, stoneLight, armorMid, DarkInk, 0.012f);
        ReadOnlySpan<Vector2> axeBlade = [new(0.24f, -0.34f), new(0.42f, -0.39f), new(0.44f, -0.22f), new(0.24f, -0.22f)];
        c.FillPolygon(axeBlade, stoneLight, armorMid, DarkInk, 0.012f);
        c.DrawFactionPennant(-0.22f, -0.46f, -0.16f, ringColor, pointRight: true);

        // Guard silhouette + kettle helm
        c.FillRoundBox(0.04f, 0.12f, 0.13f, 0.22f, 0.03f, 0.0f, armorMid, stoneDark, DarkInk, 0.014f);
        c.FillRoundBox(0.04f, 0.10f, 0.09f, 0.14f, 0.02f, 0.0f, Color.FromHtml("#065F46"), Color.FromHtml("#064E3B"), DarkInk, 0.008f);
        c.FillCapsule(-0.02f, 0.08f, 0.04f, 0.03f, 0.014f, emerald, null, 0.0f);
        c.FillCapsule(0.10f, 0.08f, 0.04f, 0.03f, 0.014f, emerald, null, 0.0f);
        c.FillCircle(0.04f, -0.14f, 0.09f, Color.FromHtml("#E2C5A8"), Color.FromHtml("#B8916D"), DarkInk, 0.012f);
        c.FillEllipse(0.04f, -0.18f, 0.17f, 0.040f, 0.0f, stoneLight, armorMid, DarkInk, 0.012f);
    }

    private static void DrawUnitRoadBuilder(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color roadStone = Color.FromHtml("#64748B");
        Color roadDark = Color.FromHtml("#334155");
        Color leather = Color.FromHtml("#B45309");
        Color leatherDark = Color.FromHtml("#78350F");
        Color brass = Color.FromHtml("#FBBF24");
        Color steel = Color.FromHtml("#CBD5E1");

        c.DrawFactionPennant(0.36f, -0.52f, -0.12f, ringColor, pointRight: true);

        // Road swath in foreground
        ReadOnlySpan<Vector2> roadSwath =
        [
            new(-0.40f, 0.42f),
            new(-0.15f, 0.18f),
            new(0.24f, 0.18f),
            new(0.42f, 0.42f),
        ];
        c.FillPolygon(roadSwath, roadStone, roadDark, DarkInk, 0.014f);
        c.FillCapsule(0.02f, 0.39f, 0.05f, 0.23f, 0.015f, Color.FromHtml("#E2E8F0"), null, 0.0f);

        // Crossed pickaxe & shovel behind engineer helmet
        c.FillCapsule(-0.30f, 0.12f, 0.22f, -0.34f, 0.022f, leatherDark, DarkInk, 0.010f);
        ReadOnlySpan<Vector2> pickHead =
        [
            new(0.00f, -0.43f),
            new(0.24f, -0.38f),
            new(0.38f, -0.20f),
            new(0.26f, -0.25f),
            new(0.14f, -0.32f),
            new(-0.04f, -0.37f),
        ];
        c.FillPolygon(pickHead, steel, roadStone, DarkInk, 0.014f);

        // Engineer body + hard-hat with cyan goggles
        c.FillRoundBox(-0.06f, 0.06f, 0.14f, 0.18f, 0.04f, 0.0f, leather, leatherDark, DarkInk, 0.014f);
        c.FillCircle(-0.06f, -0.20f, 0.105f, Color.FromHtml("#E8C4A0"), Color.FromHtml("#C4946A"), DarkInk, 0.014f);
        ReadOnlySpan<Vector2> hardHat = [new(-0.18f, -0.24f), new(-0.13f, -0.37f), new(0.01f, -0.37f), new(0.06f, -0.24f)];
        c.FillPolygon(hardHat, brass, Color.FromHtml("#D97706"), DarkInk, 0.014f);
        c.FillEllipse(-0.06f, -0.24f, 0.15f, 0.034f, 0.0f, brass, Color.FromHtml("#D97706"), DarkInk, 0.011f);
        c.FillCircle(-0.10f, -0.29f, 0.030f, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.009f);
        c.FillCircle(-0.02f, -0.29f, 0.030f, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.009f);
    }
}
