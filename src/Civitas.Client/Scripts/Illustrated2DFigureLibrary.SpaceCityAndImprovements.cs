using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
    private static void DrawSpaceProbe(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color solarBlue = Color.FromHtml("#2563EB");
        Color solarDark = Color.FromHtml("#1E3A8A");
        Color goldTop = Color.FromHtml("#FDE047");
        Color goldDark = Color.FromHtml("#B45309");
        Color dishLight = Color.FromHtml("#F1F5F9");
        Color dishMid = Color.FromHtml("#94A3B8");

        c.FillRoundBox(-0.36f, 0.04f, 0.19f, 0.11f, 0.02f, -0.24f, solarBlue, solarDark, DarkInk, 0.014f);
        c.FillRoundBox(0.36f, -0.14f, 0.19f, 0.11f, 0.02f, -0.24f, solarBlue, solarDark, DarkInk, 0.014f);
        c.FillCapsule(-0.52f, 0.08f, 0.52f, -0.18f, 0.014f, Color.FromHtml("#93C5FD"), DarkInk, 0.007f);

        c.FillRoundBox(0.0f, -0.04f, 0.13f, 0.13f, 0.03f, -0.24f, goldTop, goldDark, DarkInk, 0.015f);
        c.FillEllipse(-0.06f, -0.23f, 0.19f, 0.09f, -0.24f, dishLight, dishMid, DarkInk, 0.014f);
        c.FillCapsule(-0.06f, -0.23f, -0.13f, -0.39f, 0.015f, dishMid, DarkInk, 0.007f);
        c.FillRadialGlow(-0.14f, -0.43f, 0.16f, ringColor, 0.58f);
        c.FillCircle(-0.14f, -0.43f, 0.038f, Color.FromHtml("#E0F2FE"), ringColor, DarkInk, 0.008f);
    }

    private static void DrawColonyShip(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color hullLight = Color.FromHtml("#F8FAFC");
        Color hullMid = Color.FromHtml("#94A3B8");
        Color hullDark = Color.FromHtml("#475569");
        Color plumeCore = Color.FromHtml("#E0F2FE");
        Color plumeBlue = Color.FromHtml("#38BDF8");

        c.FillRadialGlow(-0.22f, 0.24f, 0.22f, plumeBlue, 0.62f);
        ReadOnlySpan<Vector2> plume1 = [new(-0.12f, 0.08f), new(-0.36f, 0.34f), new(-0.04f, 0.16f)];
        c.FillPolygon(plume1, plumeCore, plumeBlue, null, 0.0f);
        ReadOnlySpan<Vector2> plume2 = [new(0.02f, 0.20f), new(-0.22f, 0.40f), new(0.10f, 0.25f)];
        c.FillPolygon(plume2, plumeCore, plumeBlue, null, 0.0f);

        c.StrokeEllipse(0.00f, -0.02f, 0.32f, 0.14f, 0.06f, hullDark, -0.68f);

        ReadOnlySpan<Vector2> fuselage =
        [
            new(0.44f, -0.44f),
            new(0.25f, -0.14f),
            new(-0.15f, 0.20f),
            new(-0.24f, 0.11f),
            new(0.12f, -0.28f),
        ];
        c.FillPolygon(fuselage, hullLight, hullMid, DarkInk, 0.016f);
        c.FillCapsule(0.00f, 0.00f, 0.31f, -0.31f, 0.017f, ringColor, null, 0.0f);

        c.StrokeEllipse(0.00f, -0.02f, 0.32f, 0.14f, 0.036f, hullLight, -0.68f);
        c.StrokeEllipse(0.00f, -0.02f, 0.32f, 0.14f, 0.015f, ringColor, -0.68f);
    }

    private static void DrawSpaceport(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color gantryOrange = Color.FromHtml("#EA580C");
        Color gantryDark = Color.FromHtml("#9A3412");
        Color hullLight = Color.FromHtml("#F8FAFC");
        Color hullMid = Color.FromHtml("#CBD5E1");
        Color noseRed = Color.FromHtml("#EF4444");

        c.FillRoundBox(0.0f, 0.32f, 0.44f, 0.065f, 0.02f, 0.0f, Color.FromHtml("#64748B"), Color.FromHtml("#1E293B"), DarkInk, 0.014f);

        c.FillCapsule(-0.28f, 0.28f, -0.28f, -0.36f, 0.022f, gantryOrange, DarkInk, 0.010f);
        c.FillCapsule(-0.12f, 0.28f, -0.12f, -0.36f, 0.022f, gantryOrange, DarkInk, 0.010f);
        for (float gy = -0.28f; gy <= 0.18f; gy += 0.16f)
        {
            c.FillCapsule(-0.28f, gy, -0.12f, gy, 0.015f, gantryDark, DarkInk, 0.007f);
            c.FillCapsule(-0.28f, gy, -0.12f, gy + 0.14f, 0.012f, gantryOrange, null, 0.0f);
        }

        c.FillCapsule(-0.12f, -0.18f, 0.10f, -0.18f, 0.017f, Color.FromHtml("#94A3B8"), DarkInk, 0.008f);
        c.FillRadialGlow(0.16f, 0.26f, 0.18f, Color.FromHtml("#FBBF24"), 0.62f);

        ReadOnlySpan<Vector2> finL = [new(0.07f, 0.06f), new(-0.03f, 0.26f), new(0.09f, 0.24f)];
        c.FillPolygon(finL, noseRed, Color.FromHtml("#991B1B"), DarkInk, 0.010f);
        ReadOnlySpan<Vector2> finR = [new(0.25f, 0.06f), new(0.35f, 0.26f), new(0.23f, 0.24f)];
        c.FillPolygon(finR, noseRed, Color.FromHtml("#991B1B"), DarkInk, 0.010f);

        c.FillRoundBox(0.16f, -0.02f, 0.085f, 0.24f, 0.025f, 0.0f, hullLight, hullMid, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> nose = [new(0.07f, -0.26f), new(0.16f, -0.52f), new(0.25f, -0.26f)];
        c.FillPolygon(nose, noseRed, Color.FromHtml("#B91C1C"), DarkInk, 0.014f);
        c.FillCircle(0.16f, -0.09f, 0.038f, ringColor, Color.FromHtml("#0284C7"), DarkInk, 0.008f);
    }

    private static void DrawJumpGate(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color gateDark = Color.FromHtml("#1E293B");
        Color gateLight = Color.FromHtml("#94A3B8");
        Color vortexOuter = Color.FromHtml("#0284C7");
        Color vortexInner = Color.FromHtml("#67E8F9");

        c.FillRadialGlow(0.0f, 0.0f, 0.46f, Color.FromHtml("#A855F7"), 0.55f);
        c.FillCircle(0.0f, 0.0f, 0.42f, vortexOuter with { A = 0.80f }, Color.FromHtml("#3B0764") with { A = 0.90f }, null, 0.0f);
        c.FillRadialGlow(0.0f, 0.0f, 0.32f, vortexInner, 0.82f);

        c.FillStar(0.0f, 0.0f, 0.18f, 0.045f, 4, Color.FromHtml("#FFFFFF"), vortexInner, null, 0.0f);
        c.FillStar(-0.18f, -0.14f, 0.075f, 0.020f, 4, Color.FromHtml("#FFFFFF"), vortexInner, null, 0.0f);
        c.FillStar(0.20f, 0.13f, 0.080f, 0.022f, 4, Color.FromHtml("#FFFFFF"), vortexInner, null, 0.0f);

        c.StrokeEllipse(0.0f, 0.0f, 0.48f, 0.48f, 0.12f, gateDark);
        c.StrokeEllipse(0.0f, 0.0f, 0.48f, 0.48f, 0.07f, gateLight);
        c.StrokeEllipse(0.0f, 0.0f, 0.41f, 0.41f, 0.020f, ringColor);

        ReadOnlySpan<(float X, float Y)> pylons = [(0.0f, -0.50f), (0.0f, 0.50f), (-0.50f, 0.0f), (0.50f, 0.0f)];
        foreach ((float px, float py) in pylons)
        {
            c.FillCircle(px, py, 0.078f, gateLight, gateDark, DarkInk, 0.012f);
            c.FillCircle(px, py, 0.040f, Color.FromHtml("#E0F2FE"), ringColor, null, 0.0f);
        }
    }

    private static void DrawBorderCrossing(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color pillarLight = Color.FromHtml("#F1F5F9");
        Color pillarMid = Color.FromHtml("#94A3B8");
        Color emeraldGlow = Color.FromHtml("#34D399");

        c.FillRoundBox(-0.27f, 0.06f, 0.09f, 0.27f, 0.02f, 0.0f, pillarLight, pillarMid, DarkInk, 0.015f);
        c.FillRoundBox(0.27f, 0.06f, 0.09f, 0.27f, 0.02f, 0.0f, pillarLight, pillarMid, DarkInk, 0.015f);
        ReadOnlySpan<Vector2> archRoof = [new(-0.41f, -0.20f), new(-0.30f, -0.34f), new(0.30f, -0.34f), new(0.41f, -0.20f)];
        c.FillPolygon(archRoof, pillarLight, pillarMid, DarkInk, 0.015f);

        c.FillCapsule(0.0f, -0.16f, 0.0f, 0.29f, 0.020f, emeraldGlow, DarkInk, 0.008f);
        c.FillCapsule(-0.14f, -0.04f, -0.05f, 0.07f, 0.018f, ringColor, null, 0.0f);
        c.FillCapsule(-0.14f, 0.18f, -0.05f, 0.07f, 0.018f, ringColor, null, 0.0f);
        c.FillCapsule(0.14f, -0.04f, 0.05f, 0.07f, 0.018f, ringColor, null, 0.0f);
        c.FillCapsule(0.14f, 0.18f, 0.05f, 0.07f, 0.018f, ringColor, null, 0.0f);
    }

    private static void DrawPlanetEarth(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor, outerRadius: 0.80f);

        Color oceanTop = Color.FromHtml("#1D70B8");
        Color oceanDeep = Color.FromHtml("#0B3B6E");
        Color landBright = Color.FromHtml("#4ADE80");
        Color landMid = Color.FromHtml("#16A34A");
        Color iceCap = Color.FromHtml("#F1F5F9");

        // Ocean sphere
        c.FillCircle(0.0f, 0.0f, 0.54f, oceanTop, oceanDeep, DarkInk, 0.016f);

        // Stylized crisp vector continents
        ReadOnlySpan<Vector2> westCont = [new(-0.38f, -0.26f), new(-0.14f, -0.34f), new(-0.08f, -0.10f), new(-0.18f, 0.08f), new(-0.06f, 0.24f), new(-0.22f, 0.36f), new(-0.34f, 0.12f)];
        c.FillPolygon(westCont, landBright, landMid, DarkInk, 0.010f);

        ReadOnlySpan<Vector2> eastCont = [new(0.08f, -0.30f), new(0.36f, -0.22f), new(0.42f, 0.04f), new(0.24f, 0.28f), new(0.12f, 0.16f), new(0.14f, -0.06f)];
        c.FillPolygon(eastCont, landBright, landMid, DarkInk, 0.010f);

        // North & South polar ice caps
        c.FillEllipse(0.0f, -0.44f, 0.22f, 0.07f, 0.0f, iceCap, Color.FromHtml("#CBD5E1"), null, 0.0f);
        c.FillEllipse(0.0f, 0.45f, 0.18f, 0.055f, 0.0f, iceCap, Color.FromHtml("#CBD5E1"), null, 0.0f);

        // Atmospheric rim arc
        c.StrokeEllipse(0.0f, 0.0f, 0.54f, 0.54f, 0.025f, ringColor);
    }

    private static void DrawPlanetMars(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor, outerRadius: 0.80f);

        Color marsTop = Color.FromHtml("#EA580C");
        Color marsDeep = Color.FromHtml("#9A3412");
        Color basaltMare = Color.FromHtml("#7C2D12");
        Color ridgeOchre = Color.FromHtml("#FB923C");
        Color iceCap = Color.FromHtml("#F1F5F9");

        // Rust-red Martian globe
        c.FillCircle(0.0f, 0.0f, 0.54f, marsTop, marsDeep, DarkInk, 0.016f);

        // Dark basalt mare & canyon band (Valles Marineris)
        ReadOnlySpan<Vector2> mare = [new(-0.34f, 0.04f), new(-0.08f, -0.06f), new(0.26f, 0.08f), new(0.32f, 0.24f), new(-0.16f, 0.28f)];
        c.FillPolygon(mare, basaltMare, Color.FromHtml("#5A1E0A"), null, 0.0f);

        c.FillCapsule(-0.28f, -0.06f, 0.22f, 0.02f, 0.028f, Color.FromHtml("#4A1608"), null, 0.0f);

        // Olympus Mons caldera ring
        c.FillCircle(-0.20f, -0.22f, 0.11f, ridgeOchre, marsDeep, DarkInk, 0.008f);
        c.FillCircle(-0.20f, -0.22f, 0.04f, Color.FromHtml("#FDBA74"), ridgeOchre, null, 0.0f);

        // White north polar ice cap
        c.FillEllipse(0.0f, -0.45f, 0.20f, 0.065f, 0.0f, iceCap, Color.FromHtml("#CBD5E1"), null, 0.0f);
        c.StrokeEllipse(0.0f, 0.0f, 0.54f, 0.54f, 0.024f, ringColor);
    }

    private static void DrawCityTownHall(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        Color marble = Color.FromHtml("#F8FAFC");
        Color stone = Color.FromHtml("#94A3B8");
        Color gold = Color.FromHtml("#FBBF24");

        c.FillRoundBox(0.0f, 0.14f, 0.36f, 0.20f, 0.02f, 0.0f, marble, stone, DarkInk, 0.016f);
        c.FillCircle(0.0f, -0.11f, 0.18f, Color.FromHtml("#FEF08A"), Color.FromHtml("#D97706"), DarkInk, 0.014f);
        c.FillCapsule(0.0f, -0.44f, 0.0f, -0.28f, 0.014f, gold, DarkInk, 0.007f);
        c.FillRoundBox(0.0f, 0.31f, 0.42f, 0.042f, 0.01f, 0.0f, marble, stone, DarkInk, 0.010f);
        for (float px = -0.26f; px <= 0.26f; px += 0.13f)
        {
            c.FillCapsule(px, -0.01f, px, 0.26f, 0.018f, marble, DarkInk, 0.007f);
        }
    }

    private static void DrawCityGranary(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        Color siloLight = Color.FromHtml("#E2E8F0");
        Color siloDark = Color.FromHtml("#64748B");
        Color barnRed = Color.FromHtml("#DC2626");
        Color barnDark = Color.FromHtml("#7F1D1D");

        c.FillRoundBox(-0.20f, 0.05f, 0.115f, 0.25f, 0.02f, 0.0f, siloLight, siloDark, DarkInk, 0.014f);
        c.FillCircle(-0.20f, -0.18f, 0.115f, Color.FromHtml("#F59E0B"), Color.FromHtml("#B45309"), DarkInk, 0.012f);
        c.FillRoundBox(0.20f, 0.05f, 0.115f, 0.25f, 0.02f, 0.0f, siloLight, siloDark, DarkInk, 0.014f);
        c.FillCircle(0.20f, -0.18f, 0.115f, Color.FromHtml("#F59E0B"), Color.FromHtml("#B45309"), DarkInk, 0.012f);

        c.FillRoundBox(0.0f, 0.16f, 0.18f, 0.15f, 0.02f, 0.0f, barnRed, barnDark, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> barnRoof = [new(-0.22f, 0.03f), new(0.0f, -0.16f), new(0.22f, 0.03f)];
        c.FillPolygon(barnRoof, Color.FromHtml("#78350F"), Color.FromHtml("#451A03"), DarkInk, 0.013f);
    }

    private static void DrawCityMarketplace(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        Color cream = Color.FromHtml("#FFFBEB");
        Color red = Color.FromHtml("#DC2626");
        Color wood = Color.FromHtml("#92400E");
        Color gold = Color.FromHtml("#FBBF24");

        c.FillRoundBox(0.0f, 0.16f, 0.32f, 0.15f, 0.02f, 0.0f, wood, Color.FromHtml("#451A03"), DarkInk, 0.014f);
        ReadOnlySpan<Vector2> canopy = [new(-0.39f, 0.03f), new(-0.28f, -0.21f), new(0.28f, -0.21f), new(0.39f, 0.03f)];
        c.FillPolygon(canopy, red, Color.FromHtml("#991B1B"), DarkInk, 0.016f);
        c.FillRoundBox(-0.15f, -0.09f, 0.058f, 0.11f, 0.01f, 0.0f, cream, Color.FromHtml("#E2D6B8"), null, 0.0f);
        c.FillRoundBox(0.15f, -0.09f, 0.058f, 0.11f, 0.01f, 0.0f, cream, Color.FromHtml("#E2D6B8"), null, 0.0f);
        c.FillCircle(0.0f, 0.16f, 0.095f, Color.FromHtml("#FEF08A"), gold, DarkInk, 0.012f);
    }

    private static void DrawCityBarracks(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameShieldToken(ringColor);
        Color stoneLight = Color.FromHtml("#94A3B8");
        Color stoneDark = Color.FromHtml("#334155");
        Color crimson = Color.FromHtml("#DC2626");

        c.FillRoundBox(0.0f, 0.08f, 0.30f, 0.20f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.016f);
        c.FillRoundBox(-0.27f, -0.04f, 0.09f, 0.27f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.014f);
        c.FillRoundBox(0.27f, -0.04f, 0.09f, 0.27f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.014f);
        c.FillRoundBox(0.0f, 0.05f, 0.11f, 0.13f, 0.03f, 0.0f, crimson, Color.FromHtml("#7F1D1D"), Color.FromHtml("#FBBF24"), 0.012f);
    }

    private static void DrawCityUniversity(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        Color brick = Color.FromHtml("#B45309");
        Color slate = Color.FromHtml("#334155");
        Color gold = Color.FromHtml("#FBBF24");

        c.FillRoundBox(0.0f, 0.16f, 0.35f, 0.17f, 0.02f, 0.0f, brick, Color.FromHtml("#78350F"), DarkInk, 0.014f);
        c.FillRoundBox(0.0f, -0.06f, 0.12f, 0.26f, 0.02f, 0.0f, Color.FromHtml("#E2E8F0"), Color.FromHtml("#64748B"), DarkInk, 0.014f);
        ReadOnlySpan<Vector2> spire = [new(-0.15f, -0.31f), new(0.0f, -0.50f), new(0.15f, -0.31f)];
        c.FillPolygon(spire, slate, DarkInk, DarkInk, 0.014f);
        c.FillCircle(0.0f, -0.13f, 0.072f, Color.FromHtml("#FFFBEB"), gold, DarkInk, 0.010f);
    }

    private static void DrawCityPowerPlant(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        Color concreteLight = Color.FromHtml("#CBD5E1");
        Color concreteDark = Color.FromHtml("#475569");
        Color boltYellow = Color.FromHtml("#FACC15");

        ReadOnlySpan<Vector2> towerL = [new(-0.30f, -0.28f), new(-0.14f, -0.28f), new(-0.07f, 0.30f), new(-0.37f, 0.30f)];
        c.FillPolygon(towerL, concreteLight, concreteDark, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> towerR = [new(0.14f, -0.28f), new(0.30f, -0.28f), new(0.37f, 0.30f), new(0.07f, 0.30f)];
        c.FillPolygon(towerR, concreteLight, concreteDark, DarkInk, 0.014f);
        c.FillRoundBox(0.0f, 0.20f, 0.28f, 0.12f, 0.02f, 0.0f, Color.FromHtml("#334155"), Color.FromHtml("#0F172A"), DarkInk, 0.014f);

        ReadOnlySpan<Vector2> boltTop = [new(0.05f, -0.36f), new(-0.13f, 0.02f), new(0.03f, 0.02f)];
        c.FillPolygon(boltTop, boltYellow, Color.FromHtml("#F59E0B"), DarkInk, 0.010f);
        ReadOnlySpan<Vector2> boltBot = [new(-0.03f, -0.02f), new(0.13f, -0.02f), new(-0.05f, 0.30f)];
        c.FillPolygon(boltBot, boltYellow, Color.FromHtml("#F59E0B"), DarkInk, 0.010f);
    }

    private static void DrawImprovementMine(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color timberLight = Color.FromHtml("#B45309");
        Color timberDark = Color.FromHtml("#5C3317");
        Color ironLight = Color.FromHtml("#94A3B8");
        Color ironDark = Color.FromHtml("#334155");
        Color gold = Color.FromHtml("#FACC15");

        c.FillCapsule(-0.28f, 0.33f, -0.11f, -0.28f, 0.038f, timberLight, DarkInk, 0.012f);
        c.FillCapsule(0.05f, 0.33f, -0.11f, -0.28f, 0.038f, timberDark, DarkInk, 0.012f);
        c.FillRoundBox(-0.11f, -0.28f, 0.13f, 0.038f, 0.012f, 0.0f, timberLight, timberDark, DarkInk, 0.010f);
        c.FillCircle(-0.11f, -0.36f, 0.075f, ironLight, ironDark, DarkInk, 0.012f);
        c.FillRoundBox(-0.11f, 0.17f, 0.115f, 0.15f, 0.03f, 0.0f, Color.FromHtml("#0F172A"), Color.FromHtml("#020617"), timberDark, 0.012f);

        c.FillRoundBox(0.20f, 0.23f, 0.18f, 0.10f, 0.025f, 0.0f, ironLight, ironDark, DarkInk, 0.014f);
        c.FillCircle(0.10f, 0.34f, 0.054f, ironDark, DarkInk, DarkInk, 0.010f);
        c.FillCircle(0.30f, 0.34f, 0.054f, ironDark, DarkInk, DarkInk, 0.010f);
        ReadOnlySpan<Vector2> oreHeap = [new(0.05f, 0.13f), new(0.20f, 0.00f), new(0.35f, 0.13f)];
        c.FillPolygon(oreHeap, Color.FromHtml("#FEF08A"), gold, DarkInk, 0.012f);
    }

    private static void DrawImprovementFarm(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color barnRed = Color.FromHtml("#DC2626");
        Color barnDark = Color.FromHtml("#991B1B");
        Color roofSlate = Color.FromHtml("#475569");
        Color cream = Color.FromHtml("#F8FAFC");
        Color cropGold = Color.FromHtml("#FACC15");
        Color cropGreen = Color.FromHtml("#4D9B24");

        c.FillRoundBox(0.14f, 0.31f, 0.30f, 0.045f, 0.018f, 0.0f, cropGold, Color.FromHtml("#CA8A04"), DarkInk, 0.010f);
        c.FillRoundBox(0.18f, 0.19f, 0.26f, 0.045f, 0.018f, 0.0f, cropGreen, Color.FromHtml("#166534"), DarkInk, 0.010f);

        c.FillRoundBox(-0.30f, 0.05f, 0.075f, 0.25f, 0.025f, 0.0f, Color.FromHtml("#E2E8F0"), Color.FromHtml("#64748B"), DarkInk, 0.012f);
        c.FillCircle(-0.30f, -0.19f, 0.075f, cream, Color.FromHtml("#94A3B8"), DarkInk, 0.010f);
        c.FillRoundBox(-0.07f, 0.11f, 0.20f, 0.20f, 0.02f, 0.0f, barnRed, barnDark, DarkInk, 0.015f);
        ReadOnlySpan<Vector2> roof = [new(-0.30f, -0.08f), new(-0.07f, -0.31f), new(0.16f, -0.08f)];
        c.FillPolygon(roof, roofSlate, Color.FromHtml("#1E293B"), DarkInk, 0.015f);
        c.FillRoundBox(-0.07f, 0.18f, 0.085f, 0.115f, 0.012f, 0.0f, cream, Color.FromHtml("#CBD5E1"), DarkInk, 0.010f);
    }

    private static void DrawImprovementPlantation(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color wood = Color.FromHtml("#78350F");
        Color leafBright = Color.FromHtml("#4ADE80");
        Color leafDeep = Color.FromHtml("#15803D");
        Color grape = Color.FromHtml("#9333EA");
        Color grapeDark = Color.FromHtml("#581C87");

        c.FillCapsule(-0.27f, 0.34f, -0.27f, -0.18f, 0.030f, wood, DarkInk, 0.010f);
        c.FillCapsule(0.27f, 0.34f, 0.27f, -0.18f, 0.030f, wood, DarkInk, 0.010f);
        c.FillCapsule(-0.34f, -0.08f, 0.34f, -0.08f, 0.024f, wood, DarkInk, 0.008f);

        c.FillCircle(-0.15f, -0.18f, 0.15f, leafBright, leafDeep, DarkInk, 0.012f);
        c.FillCircle(0.15f, -0.18f, 0.15f, leafBright, leafDeep, DarkInk, 0.012f);
        c.FillCircle(0.0f, -0.26f, 0.17f, leafBright, leafDeep, DarkInk, 0.012f);

        c.FillCircle(-0.12f, 0.06f, 0.064f, grape, grapeDark, DarkInk, 0.009f);
        c.FillCircle(-0.03f, 0.15f, 0.064f, grape, grapeDark, DarkInk, 0.009f);
        c.FillCircle(0.12f, 0.08f, 0.064f, Color.FromHtml("#FACC15"), Color.FromHtml("#CA8A04"), DarkInk, 0.009f);
    }

    private static void DrawImprovementOilWell(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color steelLight = Color.FromHtml("#94A3B8");
        Color steelDark = Color.FromHtml("#334155");
        Color amber = Color.FromHtml("#F59E0B");
        Color amberDark = Color.FromHtml("#B45309");

        c.FillCapsule(-0.14f, 0.34f, 0.03f, -0.10f, 0.032f, steelLight, DarkInk, 0.010f);
        c.FillCapsule(0.19f, 0.34f, 0.03f, -0.10f, 0.032f, steelDark, DarkInk, 0.010f);

        c.FillCapsule(-0.28f, -0.20f, 0.30f, 0.02f, 0.040f, amber, DarkInk, 0.012f);
        c.FillRoundBox(-0.30f, -0.16f, 0.064f, 0.12f, 0.025f, -0.15f, amber, amberDark, DarkInk, 0.012f);
        c.FillCapsule(-0.30f, -0.04f, -0.30f, 0.34f, 0.020f, steelLight, DarkInk, 0.008f);
        c.FillRoundBox(0.27f, 0.05f, 0.085f, 0.10f, 0.020f, 0.0f, steelDark, Color.FromHtml("#0F172A"), DarkInk, 0.012f);
    }

    private static void DrawImprovementFishingBoats(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color wood = Color.FromHtml("#92400E");
        Color woodDark = Color.FromHtml("#451A03");
        Color white = Color.FromHtml("#F8FAFC");
        Color cyan = Color.FromHtml("#22D3EE");
        Color buoyRed = Color.FromHtml("#EF4444");

        c.FillCapsule(-0.38f, 0.34f, 0.38f, 0.34f, 0.020f, cyan, null, 0.0f);
        ReadOnlySpan<Vector2> hull = [new(-0.35f, 0.12f), new(0.33f, 0.12f), new(0.22f, 0.30f), new(-0.25f, 0.30f)];
        c.FillPolygon(hull, wood, woodDark, DarkInk, 0.015f);

        c.FillRoundBox(-0.15f, 0.02f, 0.12f, 0.10f, 0.02f, 0.0f, white, Color.FromHtml("#CBD5E1"), DarkInk, 0.012f);
        c.FillCapsule(0.07f, 0.12f, 0.07f, -0.43f, 0.022f, woodDark, DarkInk, 0.008f);
        ReadOnlySpan<Vector2> sail = [new(0.07f, -0.40f), new(0.32f, 0.05f), new(0.07f, 0.05f)];
        c.FillPolygon(sail, white, cyan, DarkInk, 0.012f);

        c.FillRoundBox(0.40f, 0.21f, 0.058f, 0.095f, 0.018f, 0.0f, buoyRed, white, DarkInk, 0.010f);
        c.FillCircle(0.40f, 0.08f, 0.038f, Color.FromHtml("#FDE047"), Color.FromHtml("#F59E0B"), DarkInk, 0.008f);
    }

    private static void DrawCityLibrary(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        Color marble = Color.FromHtml("#F8FAFC");
        Color stone = Color.FromHtml("#94A3B8");
        Color tealRoof = Color.FromHtml("#14B8A6");
        Color tealDark = Color.FromHtml("#0F766E");

        c.FillRoundBox(0.0f, 0.29f, 0.42f, 0.045f, 0.01f, 0.0f, marble, stone, DarkInk, 0.012f);
        c.FillRoundBox(0.0f, 0.11f, 0.34f, 0.16f, 0.02f, 0.0f, marble, stone, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> pediment = [new(-0.41f, -0.04f), new(0.0f, -0.32f), new(0.41f, -0.04f)];
        c.FillPolygon(pediment, tealRoof, tealDark, DarkInk, 0.015f);
        for (float px = -0.24f; px <= 0.24f; px += 0.16f)
        {
            c.FillCapsule(px, -0.02f, px, 0.24f, 0.022f, marble, DarkInk, 0.007f);
        }

        c.FillCircle(0.0f, -0.15f, 0.058f, Color.FromHtml("#FEF08A"), Color.FromHtml("#F59E0B"), DarkInk, 0.008f);
    }

    private static void DrawCityWorkshop(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        Color brick = Color.FromHtml("#B45309");
        Color brickDark = Color.FromHtml("#78350F");
        Color slate = Color.FromHtml("#475569");
        Color ember = Color.FromHtml("#FB923C");

        c.FillRoundBox(-0.04f, 0.13f, 0.30f, 0.17f, 0.02f, 0.0f, brick, brickDark, DarkInk, 0.014f);
        ReadOnlySpan<Vector2> roof = [new(-0.37f, -0.02f), new(-0.04f, -0.26f), new(0.29f, -0.02f)];
        c.FillPolygon(roof, slate, Color.FromHtml("#1E293B"), DarkInk, 0.014f);
        c.FillRoundBox(0.22f, -0.14f, 0.055f, 0.22f, 0.01f, 0.0f, Color.FromHtml("#64748B"), slate, DarkInk, 0.012f);
        c.FillCircle(-0.04f, 0.17f, 0.085f, Color.FromHtml("#FDE047"), ember, DarkInk, 0.010f);
    }

    private static void DrawCityWall(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameShieldToken(ringColor);
        Color stoneLight = Color.FromHtml("#CBD5E1");
        Color stoneDark = Color.FromHtml("#475569");
        Color woodGate = Color.FromHtml("#92400E");

        c.FillRoundBox(0.0f, 0.10f, 0.36f, 0.18f, 0.02f, 0.0f, stoneLight, stoneDark, DarkInk, 0.015f);
        for (float mx = -0.30f; mx <= 0.30f; mx += 0.15f)
        {
            c.FillRoundBox(mx, -0.10f, 0.055f, 0.065f, 0.01f, 0.0f, stoneLight, stoneDark, DarkInk, 0.010f);
        }

        c.FillRoundBox(0.0f, 0.15f, 0.11f, 0.13f, 0.03f, 0.0f, woodGate, Color.FromHtml("#451A03"), DarkInk, 0.012f);
    }

    private static void DrawCityConstruction(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        Color timber = Color.FromHtml("#D97706");
        Color timberDark = Color.FromHtml("#78350F");
        Color steel = Color.FromHtml("#94A3B8");

        c.FillRoundBox(0.0f, 0.27f, 0.34f, 0.055f, 0.01f, 0.0f, steel, Color.FromHtml("#334155"), DarkInk, 0.012f);
        c.FillCapsule(-0.22f, 0.24f, -0.22f, -0.28f, 0.024f, timber, DarkInk, 0.008f);
        c.FillCapsule(0.22f, 0.24f, 0.22f, -0.28f, 0.024f, timber, DarkInk, 0.008f);
        c.FillCapsule(-0.30f, -0.22f, 0.32f, -0.22f, 0.024f, timberDark, DarkInk, 0.008f);
        c.FillCapsule(-0.22f, -0.02f, 0.22f, -0.22f, 0.018f, timber, null, 0.0f);
        c.FillCircle(0.20f, 0.02f, 0.075f, Color.FromHtml("#FDE047"), timber, DarkInk, 0.010f);
    }
}
