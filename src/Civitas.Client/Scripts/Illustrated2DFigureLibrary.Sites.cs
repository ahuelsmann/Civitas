using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
    private static void DrawPioneerCamp(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color canvasTop = Color.FromHtml("#FFFBEB");
        Color canvasSide = Color.FromHtml("#D6C3A1");
        Color canvasDark = Color.FromHtml("#A68F6B");
        Color wood = Color.FromHtml("#78350F");

        // Prominent faction banner mast rising behind left tent
        c.DrawFactionPennant(-0.24f, -0.58f, 0.05f, ringColor, pointRight: true);

        // Left & right pitched A-frame expedition tents
        ReadOnlySpan<Vector2> leftTent = [new(-0.24f, -0.24f), new(-0.50f, 0.24f), new(0.02f, 0.24f)];
        c.FillPolygon(leftTent, canvasTop, canvasSide, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> leftDoor = [new(-0.24f, 0.02f), new(-0.33f, 0.24f), new(-0.15f, 0.24f)];
        c.FillPolygon(leftDoor, Color.FromHtml("#291D12"), Color.FromHtml("#140D08"), DarkInk, 0.009f);

        ReadOnlySpan<Vector2> rightTent = [new(0.26f, -0.14f), new(0.04f, 0.26f), new(0.48f, 0.26f)];
        c.FillPolygon(rightTent, canvasTop, canvasDark, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> rightDoor = [new(0.26f, 0.06f), new(0.19f, 0.26f), new(0.33f, 0.26f)];
        c.FillPolygon(rightDoor, Color.FromHtml("#291D12"), Color.FromHtml("#140D08"), DarkInk, 0.009f);

        // Warm campfire in center-foreground
        c.FillRadialGlow(0.0f, 0.26f, 0.28f, Color.FromHtml("#F97316"), 0.48f);
        c.FillCapsule(-0.13f, 0.36f, 0.13f, 0.30f, 0.024f, wood, DarkInk, 0.009f);
        c.FillCapsule(-0.13f, 0.30f, 0.13f, 0.36f, 0.024f, wood, DarkInk, 0.009f);

        ReadOnlySpan<Vector2> outerFlame = [new(0.0f, 0.02f), new(0.11f, 0.22f), new(0.08f, 0.33f), new(-0.08f, 0.33f), new(-0.11f, 0.22f)];
        c.FillPolygon(outerFlame, Color.FromHtml("#FB923C"), Color.FromHtml("#EA580C"), DarkInk, 0.011f);
        ReadOnlySpan<Vector2> innerFlame = [new(0.0f, 0.12f), new(0.06f, 0.25f), new(0.04f, 0.32f), new(-0.04f, 0.32f), new(-0.06f, 0.25f)];
        c.FillPolygon(innerFlame, Color.FromHtml("#FEF08A"), Color.FromHtml("#FBBF24"), null, 0.0f);
    }

    private static void DrawAncientCity(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color stoneLight = Color.FromHtml("#E2E8F0");
        Color stoneMid = Color.FromHtml("#94A3B8");
        Color stoneDark = Color.FromHtml("#475569");
        Color terracottaLight = Color.FromHtml("#EA580C");
        Color terracottaDark = Color.FromHtml("#9A3412");

        // Central citadel keep + faction banner
        c.DrawFactionPennant(0.0f, -0.60f, -0.34f, ringColor, pointRight: true);
        c.FillRoundBox(0.0f, -0.04f, 0.20f, 0.28f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> keepRoof = [new(-0.23f, -0.30f), new(0.0f, -0.49f), new(0.23f, -0.30f)];
        c.FillPolygon(keepRoof, terracottaLight, terracottaDark, DarkInk, 0.016f);

        // Crenellated curtain wall & flanking turrets
        c.FillRoundBox(0.0f, 0.20f, 0.42f, 0.14f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);
        c.FillRoundBox(-0.38f, 0.06f, 0.12f, 0.25f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> roofL = [new(-0.51f, -0.17f), new(-0.38f, -0.36f), new(-0.25f, -0.17f)];
        c.FillPolygon(roofL, terracottaLight, terracottaDark, DarkInk, 0.014f);

        c.FillRoundBox(0.38f, 0.06f, 0.12f, 0.25f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> roofR = [new(0.25f, -0.17f), new(0.38f, -0.36f), new(0.51f, -0.17f)];
        c.FillPolygon(roofR, terracottaLight, terracottaDark, DarkInk, 0.014f);

        // Arched gatehouse & battlements
        c.FillCircle(0.0f, 0.22f, 0.08f, Color.FromHtml("#78350F"), Color.FromHtml("#451A03"), DarkInk, 0.010f);
        c.FillRoundBox(0.0f, 0.28f, 0.08f, 0.06f, 0.01f, 0.0f, Color.FromHtml("#78350F"), Color.FromHtml("#451A03"), DarkInk, 0.010f);
        for (float mx = -0.18f; mx <= 0.18f; mx += 0.12f)
        {
            c.FillRoundBox(mx, 0.04f, 0.036f, 0.036f, 0.008f, 0.0f, stoneLight, stoneMid, DarkInk, 0.009f);
        }
    }

    private static void DrawSiteOutpost(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color timberLight = Color.FromHtml("#B45309");
        Color timberDark = Color.FromHtml("#78350F");
        Color roofCol = Color.FromHtml("#92400E");
        Color tentCol = Color.FromHtml("#E7DEC8");

        c.DrawFactionPennant(-0.18f, -0.58f, -0.32f, ringColor, pointRight: true);

        // Timber watchtower
        c.FillCapsule(-0.30f, 0.34f, -0.23f, -0.10f, 0.026f, timberLight, DarkInk, 0.010f);
        c.FillCapsule(-0.06f, 0.34f, -0.13f, -0.10f, 0.026f, timberLight, DarkInk, 0.010f);
        c.FillCapsule(-0.28f, 0.28f, -0.10f, 0.00f, 0.016f, timberDark, DarkInk, 0.008f);
        c.FillCapsule(-0.08f, 0.28f, -0.26f, 0.00f, 0.016f, timberDark, DarkInk, 0.008f);

        c.FillRoundBox(-0.18f, -0.12f, 0.17f, 0.045f, 0.012f, 0.0f, timberLight, timberDark, DarkInk, 0.013f);
        c.FillRoundBox(-0.18f, -0.21f, 0.12f, 0.062f, 0.012f, 0.0f, Color.FromHtml("#334155"), DarkInk, DarkInk, 0.010f);
        ReadOnlySpan<Vector2> towerRoof = [new(-0.34f, -0.26f), new(-0.18f, -0.43f), new(-0.02f, -0.26f)];
        c.FillPolygon(towerRoof, roofCol, timberDark, DarkInk, 0.014f);

        // Supply tent
        ReadOnlySpan<Vector2> supplyTent = [new(0.04f, 0.32f), new(0.12f, 0.04f), new(0.38f, 0.04f), new(0.46f, 0.32f)];
        c.FillPolygon(supplyTent, tentCol, Color.FromHtml("#A69578"), DarkInk, 0.014f);
        c.FillRoundBox(0.25f, 0.24f, 0.065f, 0.06f, 0.012f, 0.0f, timberLight, timberDark, DarkInk, 0.010f);
    }

    private static void DrawSiteSmallCity(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color stoneLight = Color.FromHtml("#E2E8F0");
        Color stoneMid = Color.FromHtml("#94A3B8");
        Color stoneDark = Color.FromHtml("#475569");
        Color terraLight = Color.FromHtml("#EA580C");
        Color terraDark = Color.FromHtml("#9A3412");

        c.DrawFactionPennant(0.0f, -0.60f, -0.36f, ringColor, pointRight: true);

        c.FillRoundBox(-0.19f, 0.00f, 0.14f, 0.23f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> rL = [new(-0.34f, -0.22f), new(-0.19f, -0.39f), new(-0.04f, -0.22f)];
        c.FillPolygon(rL, terraLight, terraDark, DarkInk, 0.014f);

        c.FillRoundBox(0.19f, 0.04f, 0.14f, 0.20f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> rR = [new(0.04f, -0.14f), new(0.19f, -0.30f), new(0.34f, -0.14f)];
        c.FillPolygon(rR, terraLight, terraDark, DarkInk, 0.014f);

        c.FillRoundBox(0.0f, -0.10f, 0.095f, 0.29f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> rC = [new(-0.12f, -0.38f), new(0.0f, -0.53f), new(0.12f, -0.38f)];
        c.FillPolygon(rC, terraLight, terraDark, DarkInk, 0.014f);

        c.FillRoundBox(0.0f, 0.23f, 0.43f, 0.12f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);
        c.FillRoundBox(-0.40f, 0.16f, 0.095f, 0.18f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.014f);
        c.FillRoundBox(0.40f, 0.16f, 0.095f, 0.18f, 0.02f, 0.0f, stoneLight, stoneMid, DarkInk, 0.014f);
        c.FillCircle(0.0f, 0.26f, 0.068f, Color.FromHtml("#78350F"), Color.FromHtml("#451A03"), DarkInk, 0.010f);
    }

    private static void DrawSiteLargeCity(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color towerLight = Color.FromHtml("#E2E8F0");
        Color towerMid = Color.FromHtml("#64748B");
        Color towerDark = Color.FromHtml("#334155");
        Color windowGlow = Color.FromHtml("#FDE68A");
        Color goldTop = Color.FromHtml("#FEF08A");
        Color goldDark = Color.FromHtml("#B45309");

        c.DrawFactionPennant(0.0f, -0.60f, -0.32f, ringColor, pointRight: true);

        c.FillRoundBox(-0.38f, 0.08f, 0.11f, 0.28f, 0.02f, 0.0f, towerLight, towerDark, DarkInk, 0.014f);
        c.FillRoundBox(0.38f, 0.10f, 0.11f, 0.26f, 0.02f, 0.0f, towerLight, towerDark, DarkInk, 0.014f);
        c.FillRoundBox(-0.20f, -0.02f, 0.12f, 0.36f, 0.02f, 0.0f, towerLight, towerMid, DarkInk, 0.014f);
        c.FillRoundBox(0.20f, 0.02f, 0.12f, 0.32f, 0.02f, 0.0f, towerLight, towerMid, DarkInk, 0.014f);

        for (float wy = -0.26f; wy <= 0.22f; wy += 0.11f)
        {
            c.FillRoundBox(-0.20f, wy, 0.058f, 0.020f, 0.006f, 0.0f, windowGlow, windowGlow, null, 0.0f);
            c.FillRoundBox(0.20f, wy + 0.03f, 0.058f, 0.020f, 0.006f, 0.0f, windowGlow, windowGlow, null, 0.0f);
        }

        c.FillRoundBox(0.0f, 0.16f, 0.22f, 0.20f, 0.02f, 0.0f, towerLight, towerMid, DarkInk, 0.016f);
        c.FillCircle(0.0f, -0.12f, 0.19f, goldTop, goldDark, DarkInk, 0.016f);
        c.FillRoundBox(0.0f, -0.02f, 0.21f, 0.058f, 0.012f, 0.0f, towerLight, towerMid, DarkInk, 0.012f);
        c.FillRoundBox(0.0f, 0.28f, 0.085f, 0.085f, 0.02f, 0.0f, Color.FromHtml("#0F172A"), DarkInk, null, 0.0f);
    }

    private static void DrawSiteBorderPost(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color stoneLight = Color.FromHtml("#CBD5E1");
        Color stoneDark = Color.FromHtml("#475569");
        Color tealRoof = Color.FromHtml("#0D9488");
        Color tealDark = Color.FromHtml("#115E59");
        Color crimson = Color.FromHtml("#EF4444");

        c.FillRoundBox(0.0f, -0.16f, 0.36f, 0.085f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.014f);
        c.FillRoundBox(-0.30f, 0.06f, 0.125f, 0.28f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);
        c.FillRoundBox(0.30f, 0.06f, 0.125f, 0.28f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);

        ReadOnlySpan<Vector2> roofL = [new(-0.45f, -0.20f), new(-0.30f, -0.40f), new(-0.15f, -0.20f)];
        c.FillPolygon(roofL, tealRoof, tealDark, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> roofR = [new(0.15f, -0.20f), new(0.30f, -0.40f), new(0.45f, -0.20f)];
        c.FillPolygon(roofR, tealRoof, tealDark, DarkInk, 0.014f);

        c.FillRoundBox(-0.30f, 0.04f, 0.022f, 0.075f, 0.01f, 0.0f, DarkInk, DarkInk, null, 0.0f);
        c.FillRoundBox(0.30f, 0.04f, 0.022f, 0.075f, 0.01f, 0.0f, DarkInk, DarkInk, null, 0.0f);

        c.FillCapsule(-0.20f, 0.18f, 0.20f, 0.06f, 0.026f, Color.FromHtml("#F8FAFC"), DarkInk, 0.012f);
        c.FillCapsule(-0.13f, 0.16f, -0.05f, 0.135f, 0.022f, crimson, null, 0.0f);
        c.FillCapsule(0.05f, 0.105f, 0.13f, 0.08f, 0.022f, crimson, null, 0.0f);
    }

    private static void DrawSiteIndustrialDistrict(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color brickLight = Color.FromHtml("#B91C1C");
        Color brickDark = Color.FromHtml("#7F1D1D");
        Color ironLight = Color.FromHtml("#64748B");
        Color ironDark = Color.FromHtml("#1E293B");
        Color gearGold = Color.FromHtml("#FBBF24");
        Color gearDark = Color.FromHtml("#B45309");

        c.FillRoundBox(0.20f, -0.14f, 0.06f, 0.28f, 0.012f, 0.0f, ironLight, ironDark, DarkInk, 0.013f);
        c.FillRoundBox(0.36f, -0.09f, 0.06f, 0.24f, 0.012f, 0.0f, ironLight, ironDark, DarkInk, 0.013f);

        c.FillCircle(0.18f, -0.46f, 0.075f, Color.FromHtml("#E2E8F0") with { A = 0.85f }, Color.FromHtml("#94A3B8") with { A = 0.85f }, null, 0.0f);
        c.FillCircle(0.28f, -0.54f, 0.090f, Color.FromHtml("#F1F5F9") with { A = 0.72f }, Color.FromHtml("#CBD5E1") with { A = 0.72f }, null, 0.0f);
        c.FillCircle(0.38f, -0.40f, 0.070f, Color.FromHtml("#E2E8F0") with { A = 0.80f }, Color.FromHtml("#94A3B8") with { A = 0.80f }, null, 0.0f);

        c.FillRoundBox(-0.06f, 0.18f, 0.38f, 0.16f, 0.02f, 0.0f, brickLight, brickDark, DarkInk, 0.016f);
        ReadOnlySpan<Vector2> saw1 = [new(-0.44f, 0.03f), new(-0.26f, -0.15f), new(-0.10f, 0.03f)];
        c.FillPolygon(saw1, ironLight, ironDark, DarkInk, 0.013f);
        ReadOnlySpan<Vector2> saw2 = [new(-0.12f, 0.03f), new(0.06f, -0.15f), new(0.22f, 0.03f)];
        c.FillPolygon(saw2, ironLight, ironDark, DarkInk, 0.013f);

        c.FillRoundBox(-0.24f, 0.14f, 0.075f, 0.045f, 0.01f, 0.0f, Color.FromHtml("#FDE047"), Color.FromHtml("#F59E0B"), DarkInk, 0.008f);
        c.FillRoundBox(0.02f, 0.14f, 0.075f, 0.045f, 0.01f, 0.0f, Color.FromHtml("#FDE047"), Color.FromHtml("#F59E0B"), DarkInk, 0.008f);

        DrawGear(c, -0.22f, 0.24f, 0.15f, gearGold, gearDark);
    }

    private static void DrawGear(FigureCanvas c, float cx, float cy, float radius, Color light, Color dark)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = i * (MathF.Tau / 8.0f);
            float tx = cx + (MathF.Cos(a) * radius * 0.82f);
            float ty = cy + (MathF.Sin(a) * radius * 0.82f);
            c.FillCircle(tx, ty, radius * 0.24f, light, dark, DarkInk, 0.009f);
        }

        c.FillCircle(cx, cy, radius * 0.78f, light, dark, DarkInk, 0.012f);
        c.FillCircle(cx, cy, radius * 0.30f, BasePadDark, BasePadDark, DarkInk, 0.009f);
    }

    private static void DrawSiteSecretResearchFacility(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color concreteLight = Color.FromHtml("#64748B");
        Color concreteDark = Color.FromHtml("#1E293B");
        Color emeraldGlow = Color.FromHtml("#34D399");
        Color radarWhite = Color.FromHtml("#E2E8F0");
        Color hazardYellow = Color.FromHtml("#FACC15");

        // Reinforced Area-51 dome bunker
        c.FillCircle(-0.04f, 0.18f, 0.34f, concreteLight, concreteDark, DarkInk, 0.016f);
        c.FillRoundBox(-0.04f, 0.27f, 0.38f, 0.075f, 0.02f, 0.0f, Color.FromHtml("#334155"), concreteDark, DarkInk, 0.014f);
        c.FillRoundBox(-0.04f, 0.20f, 0.12f, 0.10f, 0.02f, 0.0f, Color.FromHtml("#0F172A"), DarkInk, emeraldGlow, 0.012f);

        // Radar dish + signal glow
        c.FillCapsule(0.22f, -0.05f, 0.22f, -0.18f, 0.022f, concreteLight, DarkInk, 0.009f);
        c.FillEllipse(0.24f, -0.26f, 0.18f, 0.095f, -0.58f, radarWhite, concreteLight, DarkInk, 0.013f);
        c.FillCircle(0.32f, -0.36f, 0.036f, emeraldGlow, Color.FromHtml("#22D3EE"), DarkInk, 0.009f);
        c.FillRadialGlow(0.38f, -0.42f, 0.20f, emeraldGlow, 0.42f);

        // Yellow caution triangle
        ReadOnlySpan<Vector2> warnTri = [new(-0.34f, -0.02f), new(-0.18f, 0.30f), new(-0.50f, 0.30f)];
        c.FillPolygon(warnTri, hazardYellow, Color.FromHtml("#EAB308"), DarkInk, 0.015f);
        c.FillCapsule(-0.34f, 0.10f, -0.34f, 0.19f, 0.015f, DarkInk, null, 0.0f);
        c.FillCircle(-0.34f, 0.24f, 0.017f, DarkInk, DarkInk, null, 0.0f);
    }

    private static void DrawSiteIntelligenceHeadquarters(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color obsidianLight = Color.FromHtml("#334155");
        Color obsidianDark = Color.FromHtml("#09111D");

        c.FillRoundBox(-0.20f, 0.20f, 0.12f, 0.19f, 0.02f, 0.0f, obsidianLight, obsidianDark, DarkInk, 0.014f);
        c.FillRoundBox(0.20f, 0.20f, 0.12f, 0.19f, 0.02f, 0.0f, obsidianLight, obsidianDark, DarkInk, 0.014f);

        ReadOnlySpan<Vector2> spire = [new(-0.09f, -0.28f), new(0.09f, -0.28f), new(0.18f, 0.38f), new(-0.18f, 0.38f)];
        c.FillPolygon(spire, obsidianLight, obsidianDark, DarkInk, 0.016f);

        c.FillCapsule(-0.075f, -0.25f, -0.15f, 0.35f, 0.010f, ringColor, null, 0.0f);
        c.FillCapsule(0.075f, -0.25f, 0.15f, 0.35f, 0.010f, ringColor, null, 0.0f);
        for (float wy = -0.16f; wy <= 0.26f; wy += 0.11f)
        {
            c.FillRoundBox(0.0f, wy, 0.085f, 0.016f, 0.006f, 0.0f, Color.FromHtml("#67E8F9"), ringColor, null, 0.0f);
        }

        c.FillCapsule(0.0f, -0.54f, 0.0f, -0.28f, 0.018f, Color.FromHtml("#94A3B8"), DarkInk, 0.009f);
        c.FillCapsule(-0.18f, -0.40f, 0.18f, -0.40f, 0.014f, ringColor, DarkInk, 0.007f);
        c.FillCapsule(-0.12f, -0.48f, 0.12f, -0.48f, 0.012f, ringColor, DarkInk, 0.007f);
        c.FillRadialGlow(0.0f, -0.55f, 0.14f, ringColor, 0.65f);
        c.FillCircle(0.0f, -0.55f, 0.042f, Color.FromHtml("#E0F2FE"), ringColor, DarkInk, 0.008f);
    }

    private static void DrawSiteMilitaryZone(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameShieldToken(ringColor);

        Color wallLight = Color.FromHtml("#94A3B8");
        Color wallDark = Color.FromHtml("#334155");
        Color crimson = Color.FromHtml("#EF4444");
        Color bronze = Color.FromHtml("#D97706");
        Color ironDark = Color.FromHtml("#1E293B");

        c.FillStar(0.0f, 0.04f, 0.44f, 0.26f, 5, wallLight, wallDark, DarkInk, 0.016f);
        c.FillStar(0.0f, 0.04f, 0.31f, 0.18f, 5, Color.FromHtml("#475569"), Color.FromHtml("#1E293B"), crimson, 0.012f);

        c.FillCapsule(-0.22f, 0.19f, 0.22f, -0.12f, 0.036f, ironDark, DarkInk, 0.010f);
        c.FillCapsule(0.22f, 0.19f, -0.22f, -0.12f, 0.036f, ironDark, DarkInk, 0.010f);
        c.FillCircle(-0.20f, 0.18f, 0.046f, bronze, Color.FromHtml("#78350F"), DarkInk, 0.009f);
        c.FillCircle(0.20f, 0.18f, 0.046f, bronze, Color.FromHtml("#78350F"), DarkInk, 0.009f);

        c.FillCapsule(-0.11f, 0.02f, 0.0f, -0.09f, 0.020f, Color.FromHtml("#FBBF24"), DarkInk, 0.007f);
        c.FillCapsule(0.11f, 0.02f, 0.0f, -0.09f, 0.020f, Color.FromHtml("#FBBF24"), DarkInk, 0.007f);
    }
}
