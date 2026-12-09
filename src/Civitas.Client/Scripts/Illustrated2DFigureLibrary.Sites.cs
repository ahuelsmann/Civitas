using System.Runtime.CompilerServices;
using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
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

}
