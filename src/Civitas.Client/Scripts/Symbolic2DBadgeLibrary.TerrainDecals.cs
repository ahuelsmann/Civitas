using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Godot;

namespace Civitas.Client;

internal sealed partial class Symbolic2DBadgeLibrary
{
    private static Color SampleForestDecal(float x, float y, float aa)
    {
        Color darkTree = Color.FromHtml("#2E623D");
        Color lightTree = Color.FromHtml("#3C7A4D");
        Color trunk = Color.FromHtml("#4B3B2B");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float Tx, float Ty, float Scale, bool Light)> trees =
        [
            (-0.34f, -0.12f, 0.90f, false),
            (0.28f, -0.16f, 0.85f, true),
            (-0.02f, 0.02f, 1.05f, true),
            (-0.32f, 0.34f, 0.82f, true),
            (0.30f, 0.32f, 0.88f, false),
        ];

        foreach ((float tx, float ty, float s, bool isLight) in trees)
        {
            float trunkMask = SmoothCoverage(SdBox(x - tx, y - (ty + (0.14f * s)), 0.03f * s, 0.08f * s), aa);
            if (trunkMask > 0.0f)
            {
                result = BlendOver(result, new Color(trunk.R, trunk.G, trunk.B, trunkMask * 0.85f));
            }

            float upper = SmoothCoverage(SdTriangle(x, y, tx, ty - (0.30f * s), tx - (0.16f * s), ty - (0.04f * s), tx + (0.16f * s), ty - (0.04f * s)), aa);
            float lower = SmoothCoverage(SdTriangle(x, y, tx, ty - (0.16f * s), tx - (0.20f * s), ty + (0.12f * s), tx + (0.20f * s), ty + (0.12f * s)), aa);
            float crown = MathF.Max(upper, lower);
            if (crown > 0.0f)
            {
                Color c = isLight ? lightTree : darkTree;
                result = BlendOver(result, new Color(c.R, c.G, c.B, crown * 0.88f));
            }
        }

        return result;
    }

    private static Color SampleMountainDecal(float x, float y, float aa)
    {
        Color rockDark = Color.FromHtml("#746754");
        Color rockLight = Color.FromHtml("#8C7E69");
        Color snow = Color.FromHtml("#F1F5F9");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        // Back-left peak
        float m1 = SmoothCoverage(SdTriangle(x, y, -0.22f, -0.44f, -0.68f, 0.36f, 0.24f, 0.36f), aa);
        if (m1 > 0.0f)
        {
            result = BlendOver(result, new Color(rockDark.R, rockDark.G, rockDark.B, m1 * 0.90f));
        }

        float s1 = SmoothCoverage(SdTriangle(x, y, -0.22f, -0.44f, -0.39f, -0.15f, -0.05f, -0.15f), aa);
        if (s1 > 0.0f)
        {
            result = BlendOver(result, new Color(snow.R, snow.G, snow.B, s1 * 0.95f));
        }

        // Front-right peak
        float m2 = SmoothCoverage(SdTriangle(x, y, 0.24f, -0.32f, -0.22f, 0.44f, 0.70f, 0.44f), aa);
        if (m2 > 0.0f)
        {
            result = BlendOver(result, new Color(rockLight.R, rockLight.G, rockLight.B, m2 * 0.94f));
        }

        float s2 = SmoothCoverage(SdTriangle(x, y, 0.24f, -0.32f, 0.08f, -0.05f, 0.40f, -0.05f), aa);
        if (s2 > 0.0f)
        {
            result = BlendOver(result, new Color(snow.R, snow.G, snow.B, s2 * 0.96f));
        }

        return result;
    }

    private static Color SampleHillsDecal(float x, float y, float aa)
    {
        Color hillA = Color.FromHtml("#7B8152");
        Color hillB = Color.FromHtml("#8E9461");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        float arcA = SmoothCoverage(MathF.Abs(SdCircle(x, y, -0.20f, 0.22f, 0.34f)) - 0.045f, aa) * (y < 0.16f ? 1.0f : 0.0f);
        float arcB = SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.22f, 0.32f, 0.30f)) - 0.045f, aa) * (y < 0.26f ? 1.0f : 0.0f);

        if (arcA > 0.0f)
        {
            result = BlendOver(result, new Color(hillA.R, hillA.G, hillA.B, arcA * 0.85f));
        }

        if (arcB > 0.0f)
        {
            result = BlendOver(result, new Color(hillB.R, hillB.G, hillB.B, arcB * 0.88f));
        }

        return result;
    }

    private static Color SamplePlainsDecal(float x, float y, float aa)
    {
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float Fx, float Fy, string Hex)> blossoms =
        [
            (-0.34f, -0.22f, "#FDE047"),
            (0.28f, -0.26f, "#FFFBEB"),
            (-0.08f, 0.06f, "#F472B6"),
            (-0.32f, 0.30f, "#FFFBEB"),
            (0.32f, 0.24f, "#FDE047"),
        ];
        foreach ((float fx, float fy, string hex) in blossoms)
        {
            float m = SmoothCoverage(SdCircle(x, y, fx, fy, 0.075f), aa);
            if (m > 0.0f)
            {
                Color c = Color.FromHtml(hex);
                result = BlendOver(result, new Color(c.R, c.G, c.B, m * 0.90f));
            }
        }

        return result;
    }

    private static Color SampleDunesDecal(float x, float y, float aa)
    {
        Color crest = Color.FromHtml("#B4832C");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float w1 = SmoothCoverage(MathF.Abs(y + 0.16f - (0.14f * MathF.Sin(x * 4.2f))) - 0.036f, aa) * (MathF.Abs(x) < 0.62f ? 1.0f : 0.0f);
        float w2 = SmoothCoverage(MathF.Abs(y - 0.18f - (0.14f * MathF.Sin((x * 4.2f) + 0.9f))) - 0.036f, aa) * (MathF.Abs(x) < 0.56f ? 1.0f : 0.0f);
        float m = MathF.Max(w1, w2);
        if (m > 0.0f)
        {
            result = BlendOver(result, new Color(crest.R, crest.G, crest.B, m * 0.86f));
        }

        return result;
    }

    private static Color SampleOasisDecal(float x, float y, float aa)
    {
        Color water = Color.FromHtml("#06B6D4");
        Color palm = Color.FromHtml("#15803D");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float pool = SmoothCoverage(SdCircle(x, y, 0.0f, 0.12f, 0.30f), aa);
        if (pool > 0.0f)
        {
            result = BlendOver(result, new Color(water.R, water.G, water.B, pool * 0.92f));
        }

        float fronds = MathF.Max(
            SmoothCoverage(SdTriangle(x, y, 0.22f, -0.18f, -0.02f, -0.34f, 0.12f, -0.04f), aa),
            SmoothCoverage(SdTriangle(x, y, 0.22f, -0.18f, 0.46f, -0.34f, 0.32f, -0.04f), aa));
        if (fronds > 0.0f)
        {
            result = BlendOver(result, new Color(palm.R, palm.G, palm.B, fronds * 0.95f));
        }

        return result;
    }

    private static Color SampleJungleDecal(float x, float y, float aa)
    {
        Color deep = Color.FromHtml("#14532D");
        Color lush = Color.FromHtml("#22C55E");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float Cx, float Cy, float R, bool Bright)> blobs =
        [
            (-0.24f, -0.14f, 0.22f, false),
            (0.24f, -0.12f, 0.20f, true),
            (0.0f, 0.12f, 0.26f, true),
            (-0.22f, 0.26f, 0.18f, false),
            (0.24f, 0.26f, 0.18f, false),
        ];
        foreach ((float cx, float cy, float r, bool bright) in blobs)
        {
            float m = SmoothCoverage(SdCircle(x, y, cx, cy, r), aa);
            if (m > 0.0f)
            {
                Color c = bright ? lush : deep;
                result = BlendOver(result, new Color(c.R, c.G, c.B, m * 0.88f));
            }
        }

        return result;
    }

    private static Color SampleMarshDecal(float x, float y, float aa)
    {
        Color pool = Color.FromHtml("#0E7490");
        Color reed = Color.FromHtml("#65A30D");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float p1 = SmoothCoverage(SdCircle(x, y, -0.12f, 0.14f, 0.24f), aa);
        if (p1 > 0.0f)
        {
            result = BlendOver(result, new Color(pool.R, pool.G, pool.B, p1 * 0.84f));
        }

        float reeds = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.18f, 0.24f, 0.18f, -0.26f) - 0.032f, aa),
            SmoothCoverage(SdSegment(x, y, 0.32f, 0.26f, 0.34f, -0.18f) - 0.030f, aa));
        if (reeds > 0.0f)
        {
            result = BlendOver(result, new Color(reed.R, reed.G, reed.B, reeds * 0.92f));
        }

        return result;
    }

    private static Color SampleTundraDecal(float x, float y, float aa)
    {
        Color pine = Color.FromHtml("#3B6B62");
        Color frost = Color.FromHtml("#E2EFF8");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float body = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.26f, 0.28f, 0.26f, 0.28f), aa);
        float cap = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.12f, -0.05f, 0.12f, -0.05f), aa);
        if (body > 0.0f) result = BlendOver(result, new Color(pine.R, pine.G, pine.B, body * 0.88f));
        if (cap > 0.0f) result = BlendOver(result, new Color(frost.R, frost.G, frost.B, cap * 0.94f));
        return result;
    }

    private static Color SampleSnowDecal(float x, float y, float aa)
    {
        Color ice = Color.FromHtml("#93C5FD");
        float armA = SmoothCoverage(SdSegment(x, y, -0.32f, 0.0f, 0.32f, 0.0f) - 0.035f, aa);
        float armB = SmoothCoverage(SdSegment(x, y, -0.22f, -0.22f, 0.22f, 0.22f) - 0.035f, aa);
        float armC = SmoothCoverage(SdSegment(x, y, -0.22f, 0.22f, 0.22f, -0.22f) - 0.035f, aa);
        float m = MathF.Max(armA, MathF.Max(armB, armC));
        return m > 0.0f ? new Color(ice.R, ice.G, ice.B, m * 0.86f) : new Color(0.0f, 0.0f, 0.0f, 0.0f);
    }

    private static Color SampleGlacierDecal(float x, float y, float aa)
    {
        Color iceMid = Color.FromHtml("#38BDF8");
        Color iceBright = Color.FromHtml("#E0F2FE");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float g1 = SmoothCoverage(SdTriangle(x, y, -0.14f, -0.44f, -0.52f, 0.36f, 0.22f, 0.36f), aa);
        float g2 = SmoothCoverage(SdTriangle(x, y, 0.22f, -0.28f, -0.08f, 0.40f, 0.54f, 0.40f), aa);
        if (g1 > 0.0f) result = BlendOver(result, new Color(iceMid.R, iceMid.G, iceMid.B, g1 * 0.92f));
        if (g2 > 0.0f) result = BlendOver(result, new Color(iceBright.R, iceBright.G, iceBright.B, g2 * 0.92f));
        return result;
    }

    private static Color SampleVolcanoDecal(float x, float y, float aa)
    {
        Color cone = Color.FromHtml("#44403C");
        Color lava = Color.FromHtml("#FF5500");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float body = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.54f, 0.42f, 0.54f, 0.42f), aa);
        if (body > 0.0f) result = BlendOver(result, new Color(cone.R, cone.G, cone.B, body * 0.94f));
        float glow = SmoothCoverage(SdCircle(x, y, 0.0f, -0.28f, 0.16f), aa);
        if (glow > 0.0f) result = BlendOver(result, new Color(lava.R, lava.G, lava.B, glow * 0.98f));
        return result;
    }

    private static Color SampleCoralReefDecal(float x, float y, float aa)
    {
        Color pink = Color.FromHtml("#FB7185");
        Color orange = Color.FromHtml("#FB923C");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float c1 = SmoothCoverage(SdCircle(x, y, -0.22f, 0.04f, 0.14f), aa);
        float c2 = SmoothCoverage(SdCircle(x, y, 0.20f, -0.08f, 0.13f), aa);
        float c3 = SmoothCoverage(SdCircle(x, y, 0.04f, 0.24f, 0.12f), aa);
        if (c1 > 0.0f) result = BlendOver(result, new Color(pink.R, pink.G, pink.B, c1 * 0.92f));
        if (c2 > 0.0f) result = BlendOver(result, new Color(orange.R, orange.G, orange.B, c2 * 0.92f));
        if (c3 > 0.0f) result = BlendOver(result, new Color(pink.R, pink.G, pink.B, c3 * 0.90f));
        return result;
    }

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

        float r = MathF.Sqrt((x * x) + (y * y));
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        float haloT = MathF.Max(0.0f, 1.0f - MathF.Abs(r - 0.74f) / 0.16f);
        result = BlendOver(result, new Color(ringAccent.R, ringAccent.G, ringAccent.B, haloT * haloT * 0.45f));

        float fillMask = SmoothCoverage(r - 0.68f, aa);
        result = BlendOver(result, new Color(MedallionCore.R, MedallionCore.G, MedallionCore.B, fillMask * 0.95f));

        float ringMask = SmoothCoverage(MathF.Abs(r - 0.69f) - 0.055f, aa);
        result = BlendOver(result, new Color(ringAccent.R, ringAccent.G, ringAccent.B, ringMask));

        float glyphMask = kind switch
        {
            SymbolicBadgeKind.FlavorWhales => MathF.Max(
                SmoothCoverage(SdCircle(x, y - 0.08f, 0.0f, 0.0f, 0.26f), aa),
                MathF.Max(
                    SmoothCoverage(SdSegment(x, y, 0.0f, -0.10f, -0.18f, -0.34f) - 0.045f, aa),
                    SmoothCoverage(SdSegment(x, y, 0.0f, -0.10f, 0.18f, -0.34f) - 0.045f, aa))),
            SymbolicBadgeKind.FlavorSharks => SmoothCoverage(SdTriangle(x, y, 0.04f, -0.36f, -0.30f, 0.28f, 0.26f, 0.28f), aa),
            SymbolicBadgeKind.FlavorTunaSchools or SymbolicBadgeKind.FlavorFish => MathF.Max(
                SmoothCoverage(SdDiamond(x + 0.06f, y, 0.26f, 0.14f), aa),
                SmoothCoverage(SdTriangle(x, y, 0.18f, 0.0f, 0.38f, -0.16f, 0.38f, 0.16f), aa)),
            SymbolicBadgeKind.FlavorBananas => SmoothCoverage(MathF.Abs(SdCircle(x, y, -0.16f, -0.06f, 0.34f)) - 0.07f, aa) * (x > -0.12f ? 1.0f : 0.0f),
            SymbolicBadgeKind.FlavorGrapes => MathF.Max(
                SmoothCoverage(SdCircle(x, y, -0.12f, -0.08f, 0.11f), aa),
                MathF.Max(
                    SmoothCoverage(SdCircle(x, y, 0.12f, -0.08f, 0.11f), aa),
                    SmoothCoverage(SdCircle(x, y, 0.0f, 0.14f, 0.12f), aa))),
            SymbolicBadgeKind.FlavorPearls => SmoothCoverage(SdCircle(x, y, 0.0f, 0.02f, 0.22f), aa),
            SymbolicBadgeKind.FlavorWheat or SymbolicBadgeKind.FlavorDates => MathF.Max(
                SmoothCoverage(SdSegment(x, y, 0.0f, 0.34f, 0.0f, -0.34f) - 0.045f, aa),
                MathF.Max(
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, -0.22f, -0.02f, 0.0f, 0.14f), aa),
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, 0.22f, -0.02f, 0.0f, 0.14f), aa))),
            SymbolicBadgeKind.FlavorOil => SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, -0.22f, 0.22f, 0.22f, 0.22f), aa),
            SymbolicBadgeKind.FlavorUranium => MathF.Max(
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.11f), aa),
                SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.30f)) - 0.045f, aa)),
            SymbolicBadgeKind.FlavorGems or SymbolicBadgeKind.FlavorGold => SmoothCoverage(SdDiamond(x, y, 0.30f, 0.32f), aa),
            SymbolicBadgeKind.FlavorAncientRuins => MathF.Max(
                SmoothCoverage(SdBox(x + 0.16f, y, 0.06f, 0.26f), aa),
                MathF.Max(
                    SmoothCoverage(SdBox(x - 0.16f, y, 0.06f, 0.26f), aa),
                    SmoothCoverage(SdBox(x, y + 0.24f, 0.28f, 0.06f), aa))),
            SymbolicBadgeKind.FlavorIron or SymbolicBadgeKind.FlavorStone => SmoothCoverage(SdBox(x, y, 0.24f, 0.22f), aa),
            SymbolicBadgeKind.FlavorCoal or SymbolicBadgeKind.FlavorGeothermalVent => MathF.Max(
                SmoothCoverage(SdTriangle(x, y, 0.08f, -0.36f, -0.22f, 0.04f, 0.06f, 0.04f), aa),
                SmoothCoverage(SdTriangle(x, y, -0.06f, 0.0f, 0.22f, 0.0f, -0.08f, 0.36f), aa)),
            _ => SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.22f), aa),
        };

        if (glyphMask > 0.0f)
        {
            result = BlendOver(result, new Color(glyphColor.R, glyphColor.G, glyphColor.B, glyphMask));
        }

        return result;
    }

    private static float SmoothCoverage(float sdf, float aa) =>
        Math.Clamp(0.5f - (sdf / aa), 0.0f, 1.0f);

    private static Color BlendOver(Color dst, Color src)
    {
        float outA = src.A + (dst.A * (1.0f - src.A));
        if (outA <= 0.0001f)
        {
            return new Color(0.0f, 0.0f, 0.0f, 0.0f);
        }

        float invOutA = 1.0f / outA;
        return new Color(
            ((src.R * src.A) + (dst.R * dst.A * (1.0f - src.A))) * invOutA,
            ((src.G * src.A) + (dst.G * dst.A * (1.0f - src.A))) * invOutA,
            ((src.B * src.A) + (dst.B * dst.A * (1.0f - src.A))) * invOutA,
            outA);
    }

    private static float SdCircle(float x, float y, float cx, float cy, float r)
    {
        float dx = x - cx;
        float dy = y - cy;
        return MathF.Sqrt((dx * dx) + (dy * dy)) - r;
    }

    private static float SdBox(float x, float y, float halfW, float halfH)
    {
        float dx = MathF.Abs(x) - halfW;
        float dy = MathF.Abs(y) - halfH;
        float outDist = MathF.Sqrt((MathF.Max(dx, 0.0f) * MathF.Max(dx, 0.0f)) + (MathF.Max(dy, 0.0f) * MathF.Max(dy, 0.0f)));
        return outDist + MathF.Min(MathF.Max(dx, dy), 0.0f);
    }

    private static float SdDiamond(float x, float y, float halfW, float halfH) =>
        ((MathF.Abs(x) / halfW) + (MathF.Abs(y) / halfH) - 1.0f) * MathF.Min(halfW, halfH) * 0.7f;

    private static float SdSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float pax = px - ax;
        float pay = py - ay;
        float bax = bx - ax;
        float bay = by - ay;
        float lenSq = (bax * bax) + (bay * bay);
        float h = lenSq > 0.000001f ? Math.Clamp(((pax * bax) + (pay * bay)) / lenSq, 0.0f, 1.0f) : 0.0f;
        float dx = pax - (bax * h);
        float dy = pay - (bay * h);
        return MathF.Sqrt((dx * dx) + (dy * dy));
    }

    private static float SdTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
    {
        float e0x = bx - ax;
        float e0y = by - ay;
        float e1x = cx - bx;
        float e1y = cy - by;
        float e2x = ax - cx;
        float e2y = ay - cy;

        float v0x = px - ax;
        float v0y = py - ay;
        float v1x = px - bx;
        float v1y = py - by;
        float v2x = px - cx;
        float v2y = py - cy;

        float pq0x = v0x - (e0x * Math.Clamp(((v0x * e0x) + (v0y * e0y)) / ((e0x * e0x) + (e0y * e0y)), 0.0f, 1.0f));
        float pq0y = v0y - (e0y * Math.Clamp(((v0x * e0x) + (v0y * e0y)) / ((e0x * e0x) + (e0y * e0y)), 0.0f, 1.0f));
        float pq1x = v1x - (e1x * Math.Clamp(((v1x * e1x) + (v1y * e1y)) / ((e1x * e1x) + (e1y * e1y)), 0.0f, 1.0f));
        float pq1y = v1y - (e1y * Math.Clamp(((v1x * e1x) + (v1y * e1y)) / ((e1x * e1x) + (e1y * e1y)), 0.0f, 1.0f));
        float pq2x = v2x - (e2x * Math.Clamp(((v2x * e2x) + (v2y * e2y)) / ((e2x * e2x) + (e2y * e2y)), 0.0f, 1.0f));
        float pq2y = v2y - (e2y * Math.Clamp(((v2x * e2x) + (v2y * e2y)) / ((e2x * e2x) + (e2y * e2y)), 0.0f, 1.0f));

        float s = MathF.Sign((e0x * e2y) - (e0y * e2x));
        float d0 = (pq0x * pq0x) + (pq0y * pq0y);
        float c0 = s * ((v0x * e0y) - (v0y * e0x));
        float d1 = (pq1x * pq1x) + (pq1y * pq1y);
        float c1 = s * ((v1x * e1y) - (v1y * e1x));
        float d2 = (pq2x * pq2x) + (pq2y * pq2y);
        float c2 = s * ((v2x * e2y) - (v2y * e2x));

        float minD = MathF.Min(d0, MathF.Min(d1, d2));
        float minC = MathF.Min(c0, MathF.Min(c1, c2));
        return -MathF.Sqrt(minD) * MathF.Sign(minC);
    }
}
