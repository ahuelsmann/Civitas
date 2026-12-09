using Godot;

namespace Civitas.Client;

internal sealed partial class Symbolic2DBadgeLibrary
{
    private static Color SampleForestDecal(float x, float y, float aa)
    {
        Color outlineInk = Color.FromHtml("#0B1524");
        Color darkPine = Color.FromHtml("#1D4E3B");
        Color lightPine = Color.FromHtml("#2C7254");
        Color highlightRim = Color.FromHtml("#40946E");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float Tx, float Ty, float Scale, bool Light)> trees =
        [
            (-0.34f, -0.18f, 0.88f, false),
            (0.28f, -0.22f, 0.84f, true),
            (0.00f, -0.02f, 1.00f, true),
            (-0.32f, 0.28f, 0.86f, true),
            (0.32f, 0.26f, 0.90f, false),
        ];

        foreach ((float tx, float ty, float s, bool isLight) in trees)
        {
            float baseShadow = SmoothCoverage(SdEllipse(x - tx, y - (ty + (0.16f * s)), 0.15f * s, 0.055f * s), aa);
            if (baseShadow > 0.0f)
            {
                result = BlendOver(result, new Color(outlineInk.R, outlineInk.G, outlineInk.B, baseShadow * 0.42f));
            }

            float dOuter = SdTriangle(
                x,
                y,
                tx,
                ty - (0.28f * s),
                tx - (0.17f * s),
                ty + (0.14f * s),
                tx + (0.17f * s),
                ty + (0.14f * s));
            float inkMask = SmoothCoverage(dOuter - 0.014f, aa);
            float fillMask = SmoothCoverage(dOuter, aa);
            if (inkMask > 0.0f)
            {
                result = BlendOver(result, new Color(outlineInk.R, outlineInk.G, outlineInk.B, inkMask * 0.72f));
            }

            if (fillMask > 0.0f)
            {
                Color bodyCol = isLight ? lightPine : darkPine;
                Color c = x < tx ? bodyCol.Lerp(highlightRim, 0.35f) : bodyCol;
                result = BlendOver(result, new Color(c.R, c.G, c.B, fillMask * 0.94f));
            }
        }

        return result;
    }

    private static Color SampleMountainDecal(float x, float y, float aa, bool isMars, bool isMoon)
    {
        Color contourCol = isMoon ? Color.FromHtml("#9CA3AF") : isMars ? Color.FromHtml("#D47B52") : Color.FromHtml("#647D94");
        Color inkCol = Color.FromHtml("#0B1524");
        Color rockLeft = isMoon ? Color.FromHtml("#9CA3AF") : isMars ? Color.FromHtml("#9E4E38") : Color.FromHtml("#7B8FA3");
        Color rockRight = isMoon ? Color.FromHtml("#4B5563") : isMars ? Color.FromHtml("#5B2B22") : Color.FromHtml("#445464");
        Color capLeft = isMoon ? Color.FromHtml("#D1D5DB") : isMars ? Color.FromHtml("#E3966F") : Color.FromHtml("#E6F1FA");
        Color capRight = isMoon ? Color.FromHtml("#9CA3AF") : isMars ? Color.FromHtml("#B86244") : Color.FromHtml("#B0C6DA");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        // Outer topographic elevation contour ring framing the massif
        float baseContour = SmoothCoverage(MathF.Abs(SdOrganicContour(x, y, 0.0f, 0.08f, 0.70f, 0.56f, 0.08f, 0.6f)) - 0.014f, aa);
        if (baseContour > 0.0f)
        {
            result = BlendOver(result, new Color(contourCol.R, contourCol.G, contourCol.B, baseContour * 0.72f));
        }

        float midContour = SmoothCoverage(MathF.Abs(SdOrganicContour(x, y, 0.0f, 0.08f, 0.54f, 0.42f, 0.06f, 1.8f)) - 0.012f, aa);
        if (midContour > 0.0f)
        {
            result = BlendOver(result, new Color(contourCol.R, contourCol.G, contourCol.B, midContour * 0.62f));
        }

        // Back-left faceted peak
        result = PaintFacetedPeak(result, x, y, aa, -0.22f, -0.44f, -0.64f, 0.32f, 0.18f, 0.32f, -0.18f, rockLeft, rockRight, capLeft, capRight, inkCol, 0.90f);

        // Front-right primary faceted peak
        result = PaintFacetedPeak(result, x, y, aa, 0.20f, -0.34f, -0.24f, 0.44f, 0.66f, 0.44f, 0.22f, rockLeft, rockRight, capLeft, capRight, inkCol, 0.96f);

        return result;
    }

    private static Color PaintFacetedPeak(
        Color dst,
        float x,
        float y,
        float aa,
        float apexX,
        float apexY,
        float leftX,
        float baseY,
        float rightX,
        float rightBaseY,
        float spineX,
        Color rockLeft,
        Color rockRight,
        Color capLeft,
        Color capRight,
        Color inkCol,
        float opacity)
    {
        float bodyOuter = SdTriangle(x, y, apexX, apexY, leftX, baseY, rightX, rightBaseY);
        float inkMask = SmoothCoverage(bodyOuter - 0.018f, aa);
        if (inkMask > 0.0f)
        {
            dst = BlendOver(dst, new Color(inkCol.R, inkCol.G, inkCol.B, inkMask * 0.92f));
        }

        float leftSlope = SmoothCoverage(SdTriangle(x, y, apexX, apexY, leftX, baseY, spineX, baseY), aa);
        if (leftSlope > 0.0f)
        {
            dst = BlendOver(dst, new Color(rockLeft.R, rockLeft.G, rockLeft.B, leftSlope * opacity));
        }

        float rightSlope = SmoothCoverage(SdTriangle(x, y, apexX, apexY, spineX, baseY, rightX, rightBaseY), aa);
        if (rightSlope > 0.0f)
        {
            dst = BlendOver(dst, new Color(rockRight.R, rockRight.G, rockRight.B, rightSlope * opacity));
        }

        float capY = apexY + ((baseY - apexY) * 0.38f);
        float capLeftX = Mathf.Lerp(apexX, leftX, 0.38f);
        float capRightX = Mathf.Lerp(apexX, rightX, 0.38f);
        float capMidX = Mathf.Lerp(apexX, spineX, 0.44f);
        float capMidY = capY + 0.05f;

        float capLMask = SmoothCoverage(SdTriangle(x, y, apexX, apexY, capLeftX, capY, capMidX, capMidY), aa);
        if (capLMask > 0.0f)
        {
            dst = BlendOver(dst, new Color(capLeft.R, capLeft.G, capLeft.B, capLMask * opacity));
        }

        float capRMask = SmoothCoverage(SdTriangle(x, y, apexX, apexY, capMidX, capMidY, capRightX, capY), aa);
        if (capRMask > 0.0f)
        {
            dst = BlendOver(dst, new Color(capRight.R, capRight.G, capRight.B, capRMask * opacity));
        }

        return dst;
    }

    private static Color SampleHillsDecal(float x, float y, float aa, bool isMars, bool isMoon)
    {
        Color ringOuter = isMoon ? Color.FromHtml("#6B7280") : isMars ? Color.FromHtml("#BD6844") : Color.FromHtml("#5D8C72");
        Color ringMid = isMoon ? Color.FromHtml("#9CA3AF") : isMars ? Color.FromHtml("#D68159") : Color.FromHtml("#7AAE90");
        Color ringInner = isMoon ? Color.FromHtml("#D1D5DB") : isMars ? Color.FromHtml("#EB9F77") : Color.FromHtml("#9DCBB0");
        Color fillTint = isMoon ? Color.FromHtml("#4B5563") : isMars ? Color.FromHtml("#7B3D2A") : Color.FromHtml("#3C5D4B");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        // Three crisp nested topographic elevation contour loops
        float d1 = SdOrganicContour(x, y, 0.02f, 0.04f, 0.66f, 0.48f, 0.08f, 0.4f);
        float d2 = SdOrganicContour(x, y, -0.02f, 0.01f, 0.46f, 0.32f, 0.07f, 1.3f);
        float d3 = SdOrganicContour(x, y, -0.06f, -0.04f, 0.25f, 0.17f, 0.05f, 2.1f);

        float fill2 = SmoothCoverage(d2, aa);
        if (fill2 > 0.0f)
        {
            result = BlendOver(result, new Color(fillTint.R, fillTint.G, fillTint.B, fill2 * 0.26f));
        }

        float c1 = SmoothCoverage(MathF.Abs(d1) - 0.013f, aa);
        if (c1 > 0.0f)
        {
            result = BlendOver(result, new Color(ringOuter.R, ringOuter.G, ringOuter.B, c1 * 0.72f));
        }

        float c2 = SmoothCoverage(MathF.Abs(d2) - 0.012f, aa);
        if (c2 > 0.0f)
        {
            result = BlendOver(result, new Color(ringMid.R, ringMid.G, ringMid.B, c2 * 0.78f));
        }

        float c3 = SmoothCoverage(MathF.Abs(d3) - 0.012f, aa);
        if (c3 > 0.0f)
        {
            result = BlendOver(result, new Color(ringInner.R, ringInner.G, ringInner.B, c3 * 0.85f));
        }

        return result;
    }

    private static Color SamplePlainsDecal(float x, float y, float aa, bool isMars)
    {
        Color tickCol = isMars ? Color.FromHtml("#9E5438") : Color.FromHtml("#4B7A60");
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        float t1 = SmoothCoverage(SdSegment(x, y, -0.28f, -0.14f, -0.10f, -0.18f) - 0.012f, aa);
        float t2 = SmoothCoverage(SdSegment(x, y, 0.14f, 0.22f, 0.34f, 0.18f) - 0.012f, aa);
        float m = MathF.Max(t1, t2);
        if (m > 0.0f)
        {
            result = BlendOver(result, new Color(tickCol.R, tickCol.G, tickCol.B, m * 0.50f));
        }

        return result;
    }

    private static Color SampleDunesDecal(float x, float y, float aa, bool isMars, bool isMoon)
    {
        Color ridgeLight = isMoon ? Color.FromHtml("#D1D5DB") : isMars ? Color.FromHtml("#EA9C6B") : Color.FromHtml("#C7B07B");
        Color ridgeShadow = isMoon ? Color.FromHtml("#4B5563") : isMars ? Color.FromHtml("#A65132") : Color.FromHtml("#8B764A");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float OffsetY, float Phase, float HalfW)> waves =
        [
            (-0.26f, 0.0f, 0.56f),
            (0.02f, 1.1f, 0.64f),
            (0.30f, 2.2f, 0.54f),
        ];

        foreach ((float oy, float phase, float hw) in waves)
        {
            if (MathF.Abs(x) > hw)
            {
                continue;
            }

            float curveY = oy + (0.10f * MathF.Sin((x * 4.4f) + phase));
            float taper = Math.Clamp(1.0f - MathF.Pow(MathF.Abs(x) / hw, 3.0f), 0.0f, 1.0f);
            float crest = SmoothCoverage(MathF.Abs(y - curveY) - 0.016f, aa) * taper;
            float shadow = SmoothCoverage(MathF.Abs(y - (curveY + 0.042f)) - 0.013f, aa) * taper;

            if (shadow > 0.0f)
            {
                result = BlendOver(result, new Color(ridgeShadow.R, ridgeShadow.G, ridgeShadow.B, shadow * 0.68f));
            }

            if (crest > 0.0f)
            {
                result = BlendOver(result, new Color(ridgeLight.R, ridgeLight.G, ridgeLight.B, crest * 0.90f));
            }
        }

        return result;
    }

    private static Color SampleOasisDecal(float x, float y, float aa, bool isMars)
    {
        Color poolRim = Color.FromHtml("#22D3EE");
        Color poolCore = Color.FromHtml("#0E7490");
        Color palm = isMars ? Color.FromHtml("#4B7C54") : Color.FromHtml("#228B4E");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float dPool = SdEllipse(x, y - 0.10f, 0.30f, 0.22f);
        float rim = SmoothCoverage(MathF.Abs(dPool) - 0.018f, aa);
        float fill = SmoothCoverage(dPool, aa);
        if (fill > 0.0f)
        {
            result = BlendOver(result, new Color(poolCore.R, poolCore.G, poolCore.B, fill * 0.88f));
        }

        if (rim > 0.0f)
        {
            result = BlendOver(result, new Color(poolRim.R, poolRim.G, poolRim.B, rim * 0.94f));
        }

        float fronds = MathF.Max(
            SmoothCoverage(SdTriangle(x, y, 0.20f, -0.18f, -0.04f, -0.34f, 0.12f, -0.04f), aa),
            SmoothCoverage(SdTriangle(x, y, 0.20f, -0.18f, 0.44f, -0.34f, 0.28f, -0.04f), aa));
        if (fronds > 0.0f)
        {
            result = BlendOver(result, new Color(palm.R, palm.G, palm.B, fronds * 0.94f));
        }

        return result;
    }

    private static Color SampleJungleDecal(float x, float y, float aa)
    {
        Color outline = Color.FromHtml("#0B1524");
        Color deep = Color.FromHtml("#1B5A3E");
        Color lush = Color.FromHtml("#2D8A5A");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        ReadOnlySpan<(float Cx, float Cy, float R, bool Bright)> canopies =
        [
            (-0.26f, -0.16f, 0.20f, false),
            (0.24f, -0.14f, 0.19f, true),
            (0.00f, 0.08f, 0.24f, true),
            (-0.22f, 0.26f, 0.17f, false),
            (0.24f, 0.24f, 0.17f, false),
        ];

        foreach ((float cx, float cy, float r, bool bright) in canopies)
        {
            float d = SdCircle(x, y, cx, cy, r);
            float rim = SmoothCoverage(d - 0.015f, aa);
            float fill = SmoothCoverage(d, aa);
            if (rim > 0.0f)
            {
                result = BlendOver(result, new Color(outline.R, outline.G, outline.B, rim * 0.65f));
            }

            if (fill > 0.0f)
            {
                Color c = bright ? lush : deep;
                result = BlendOver(result, new Color(c.R, c.G, c.B, fill * 0.92f));
            }
        }

        return result;
    }

    private static Color SampleMarshDecal(float x, float y, float aa)
    {
        Color poolRim = Color.FromHtml("#2E859E");
        Color poolFill = Color.FromHtml("#154B5C");
        Color reed = Color.FromHtml("#6FA642");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float dPool = SdOrganicContour(x, y, -0.12f, 0.12f, 0.30f, 0.20f, 0.09f, 0.8f);
        float fill = SmoothCoverage(dPool, aa);
        float rim = SmoothCoverage(MathF.Abs(dPool) - 0.014f, aa);
        if (fill > 0.0f)
        {
            result = BlendOver(result, new Color(poolFill.R, poolFill.G, poolFill.B, fill * 0.78f));
        }

        if (rim > 0.0f)
        {
            result = BlendOver(result, new Color(poolRim.R, poolRim.G, poolRim.B, rim * 0.82f));
        }

        float reeds = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.16f, 0.24f, 0.16f, -0.24f) - 0.018f, aa),
            MathF.Max(
                SmoothCoverage(SdSegment(x, y, 0.28f, 0.26f, 0.31f, -0.18f) - 0.017f, aa),
                SmoothCoverage(SdSegment(x, y, 0.04f, 0.22f, 0.02f, -0.14f) - 0.016f, aa)));
        if (reeds > 0.0f)
        {
            result = BlendOver(result, new Color(reed.R, reed.G, reed.B, reeds * 0.92f));
        }

        return result;
    }

    private static Color SampleTundraDecal(float x, float y, float aa, bool isMars)
    {
        Color contour = isMars ? Color.FromHtml("#A36958") : Color.FromHtml("#688A87");
        Color pine = isMars ? Color.FromHtml("#73483C") : Color.FromHtml("#3C6862");
        Color frost = Color.FromHtml("#DCEBF7");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float arc = SmoothCoverage(MathF.Abs(SdOrganicContour(x, y, 0.0f, 0.12f, 0.56f, 0.34f, 0.05f, 1.2f)) - 0.012f, aa);
        if (arc > 0.0f)
        {
            result = BlendOver(result, new Color(contour.R, contour.G, contour.B, arc * 0.55f));
        }

        float body = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.30f, -0.22f, 0.24f, 0.22f, 0.24f), aa);
        float cap = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.30f, -0.10f, -0.05f, 0.10f, -0.05f), aa);
        if (body > 0.0f)
        {
            result = BlendOver(result, new Color(pine.R, pine.G, pine.B, body * 0.90f));
        }

        if (cap > 0.0f)
        {
            result = BlendOver(result, new Color(frost.R, frost.G, frost.B, cap * 0.94f));
        }

        return result;
    }

    private static Color SampleSnowDecal(float x, float y, float aa, bool isMars)
    {
        Color contour = isMars ? Color.FromHtml("#9E9288") : Color.FromHtml("#6F97B2");
        Color crystal = Color.FromHtml("#E6F2FA");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float ring = SmoothCoverage(MathF.Abs(SdOrganicContour(x, y, 0.0f, 0.0f, 0.56f, 0.44f, 0.06f, 0.5f)) - 0.011f, aa);
        if (ring > 0.0f)
        {
            result = BlendOver(result, new Color(contour.R, contour.G, contour.B, ring * 0.40f));
        }

        float armA = SmoothCoverage(SdSegment(x, y, -0.20f, 0.0f, 0.20f, 0.0f) - 0.014f, aa);
        float armB = SmoothCoverage(SdSegment(x, y, -0.14f, -0.14f, 0.14f, 0.14f) - 0.014f, aa);
        float armC = SmoothCoverage(SdSegment(x, y, -0.14f, 0.14f, 0.14f, -0.14f) - 0.014f, aa);
        float m = MathF.Max(armA, MathF.Max(armB, armC));
        if (m > 0.0f)
        {
            result = BlendOver(result, new Color(crystal.R, crystal.G, crystal.B, m * 0.42f));
        }

        return result;
    }

    private static Color SampleGlacierDecal(float x, float y, float aa, bool isMars)
    {
        Color contour = isMars ? Color.FromHtml("#CBD5E1") : Color.FromHtml("#93C5FD");
        Color iceLeft = isMars ? Color.FromHtml("#F1F5F9") : Color.FromHtml("#E0F2FE");
        Color iceRight = isMars ? Color.FromHtml("#94A3B8") : Color.FromHtml("#38BDF8");
        Color ink = Color.FromHtml("#0F2942");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float outer = SmoothCoverage(MathF.Abs(SdOrganicContour(x, y, 0.0f, 0.06f, 0.66f, 0.50f, 0.07f, 1.0f)) - 0.014f, aa);
        if (outer > 0.0f)
        {
            result = BlendOver(result, new Color(contour.R, contour.G, contour.B, outer * 0.72f));
        }

        result = PaintFacetedPeak(result, x, y, aa, -0.12f, -0.40f, -0.48f, 0.32f, 0.22f, 0.32f, -0.10f, iceLeft, iceRight, iceLeft, iceRight, ink, 0.92f);
        result = PaintFacetedPeak(result, x, y, aa, 0.24f, -0.26f, -0.06f, 0.38f, 0.52f, 0.38f, 0.24f, iceLeft, iceRight, iceLeft, iceRight, ink, 0.94f);
        return result;
    }

    private static Color SampleVolcanoDecal(float x, float y, float aa, bool isMars)
    {
        Color contour = isMars ? Color.FromHtml("#D9774A") : Color.FromHtml("#9A6B5C");
        Color ink = Color.FromHtml("#0B1524");
        Color coneLeft = isMars ? Color.FromHtml("#6E332B") : Color.FromHtml("#57494A");
        Color coneRight = isMars ? Color.FromHtml("#3D1B17") : Color.FromHtml("#33292B");
        Color lavaCore = Color.FromHtml("#FACC15");
        Color lavaRim = Color.FromHtml("#F97316");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float c1 = SmoothCoverage(MathF.Abs(SdOrganicContour(x, y, 0.0f, 0.08f, 0.70f, 0.56f, 0.06f, 0.7f)) - 0.015f, aa);
        float c2 = SmoothCoverage(MathF.Abs(SdOrganicContour(x, y, 0.0f, 0.08f, 0.54f, 0.42f, 0.05f, 1.6f)) - 0.013f, aa);
        if (c1 > 0.0f) result = BlendOver(result, new Color(contour.R, contour.G, contour.B, c1 * 0.76f));
        if (c2 > 0.0f) result = BlendOver(result, new Color(contour.R, contour.G, contour.B, c2 * 0.68f));

        // Truncated volcanic cone with left/right faceted slopes
        float bodyOuter = SdPolygon(x, y, -0.16f, -0.28f, 0.16f, -0.28f, 0.54f, 0.40f, -0.54f, 0.40f);
        float inkMask = SmoothCoverage(bodyOuter - 0.018f, aa);
        if (inkMask > 0.0f)
        {
            result = BlendOver(result, new Color(ink.R, ink.G, ink.B, inkMask * 0.94f));
        }

        float leftSlope = SmoothCoverage(SdPolygon(x, y, -0.16f, -0.28f, 0.0f, -0.28f, 0.0f, 0.40f, -0.54f, 0.40f), aa);
        float rightSlope = SmoothCoverage(SdPolygon(x, y, 0.0f, -0.28f, 0.16f, -0.28f, 0.54f, 0.40f, 0.0f, 0.40f), aa);
        if (leftSlope > 0.0f) result = BlendOver(result, new Color(coneLeft.R, coneLeft.G, coneLeft.B, leftSlope * 0.96f));
        if (rightSlope > 0.0f) result = BlendOver(result, new Color(coneRight.R, coneRight.G, coneRight.B, rightSlope * 0.96f));

        // Glowing volcanic crater rim & ember core
        float craterRim = SmoothCoverage(SdEllipse(x, y + 0.28f, 0.18f, 0.075f), aa);
        float craterCore = SmoothCoverage(SdEllipse(x, y + 0.28f, 0.11f, 0.045f), aa);
        if (craterRim > 0.0f) result = BlendOver(result, new Color(lavaRim.R, lavaRim.G, lavaRim.B, craterRim * 0.96f));
        if (craterCore > 0.0f) result = BlendOver(result, new Color(lavaCore.R, lavaCore.G, lavaCore.B, craterCore * 0.98f));

        return result;
    }

    private static Color SampleCoralReefDecal(float x, float y, float aa)
    {
        Color atoll = Color.FromHtml("#4B9490");
        Color coralMuted = Color.FromHtml("#B06D5E");
        Color coralOchre = Color.FromHtml("#B8855A");

        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);
        float ring = SmoothCoverage(MathF.Abs(SdOrganicContour(x, y, 0.0f, 0.02f, 0.56f, 0.44f, 0.10f, 0.9f)) - 0.015f, aa);
        if (ring > 0.0f)
        {
            result = BlendOver(result, new Color(atoll.R, atoll.G, atoll.B, ring * 0.65f));
        }

        float c1 = SmoothCoverage(SdCircle(x, y, -0.20f, 0.04f, 0.11f), aa);
        float c2 = SmoothCoverage(SdCircle(x, y, 0.18f, -0.08f, 0.10f), aa);
        float c3 = SmoothCoverage(SdCircle(x, y, 0.04f, 0.20f, 0.095f), aa);
        if (c1 > 0.0f) result = BlendOver(result, new Color(coralMuted.R, coralMuted.G, coralMuted.B, c1 * 0.82f));
        if (c2 > 0.0f) result = BlendOver(result, new Color(coralOchre.R, coralOchre.G, coralOchre.B, c2 * 0.82f));
        if (c3 > 0.0f) result = BlendOver(result, new Color(coralMuted.R, coralMuted.G, coralMuted.B, c3 * 0.80f));
        return result;
    }

    private static float SdOrganicContour(
        float x,
        float y,
        float cx,
        float cy,
        float rx,
        float ry,
        float wobbleAmp,
        float phase)
    {
        float dx = (x - cx) / rx;
        float dy = (y - cy) / ry;
        float dist = MathF.Sqrt((dx * dx) + (dy * dy));
        float angle = MathF.Atan2(dy, dx);
        float wobble = 1.0f + (wobbleAmp * ((0.6f * MathF.Sin((2.0f * angle) + phase)) + (0.4f * MathF.Cos((3.0f * angle) - (phase * 0.7f)))));
        return (dist - wobble) * MathF.Min(rx, ry);
    }

    private static float SdEllipse(float dx, float dy, float rx, float ry)
    {
        float qx = dx / rx;
        float qy = dy / ry;
        return (MathF.Sqrt((qx * qx) + (qy * qy)) - 1.0f) * MathF.Min(rx, ry);
    }

    private static float SdPolygon(float px, float py, float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3)
    {
        float d1 = SdTriangle(px, py, x0, y0, x1, y1, x2, y2);
        float d2 = SdTriangle(px, py, x0, y0, x2, y2, x3, y3);
        return MathF.Min(d1, d2);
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
