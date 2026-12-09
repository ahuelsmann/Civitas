using System.Runtime.CompilerServices;
using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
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

}
