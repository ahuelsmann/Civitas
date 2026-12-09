using System.Runtime.CompilerServices;
using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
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

}
