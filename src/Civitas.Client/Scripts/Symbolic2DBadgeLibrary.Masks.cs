using Civitas.Core.Economy;
using Godot;

namespace Civitas.Client;

internal sealed partial class Symbolic2DBadgeLibrary
{
    private static Color SampleBoardgameTokenBase(float x, float y, float aa, Color accent, float outerRadius = 0.72f)
    {
        float r = MathF.Sqrt((x * x) + (y * y));
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        // Subtle outer faction/resource glow halo
        if (r < outerRadius + 0.16f)
        {
            float haloT = MathF.Max(0.0f, 1.0f - MathF.Abs(r - outerRadius) / 0.16f);
            result = BlendOver(result, new Color(accent.R, accent.G, accent.B, haloT * haloT * 0.34f));
        }

        // Crisp dark ink outer border (#0B1524)
        float outerInkMask = SmoothCoverage(r - (outerRadius + 0.040f), aa);
        if (outerInkMask > 0.0f)
        {
            result = BlendOver(result, new Color(DarkInk.R, DarkInk.G, DarkInk.B, outerInkMask * 0.98f));
        }

        // Crisp accent ring
        float accentBandMask = SmoothCoverage(r - outerRadius, aa);
        if (accentBandMask > 0.0f)
        {
            float topHighlight = Math.Clamp(0.5f - (y * 0.5f), 0.0f, 1.0f);
            Color ringCol = accent.Lerp(CyanBright, topHighlight * 0.22f);
            result = BlendOver(result, new Color(ringCol.R, ringCol.G, ringCol.B, accentBandMask));
        }

        // Inner dark ink hairline separating ring from token core
        float innerInkMask = SmoothCoverage(r - (outerRadius - 0.065f), aa);
        if (innerInkMask > 0.0f)
        {
            result = BlendOver(result, new Color(DarkInk.R, DarkInk.G, DarkInk.B, innerInkMask));
        }

        // Deep slate boardgame token core
        float coreRadius = outerRadius - 0.095f;
        float coreMask = SmoothCoverage(r - coreRadius, aa);
        if (coreMask > 0.0f)
        {
            float gradT = Math.Clamp((y + coreRadius) / (2.0f * coreRadius), 0.0f, 1.0f);
            Color coreCol = MedallionCore.Lerp(MedallionInner, gradT * 0.72f);
            result = BlendOver(result, new Color(coreCol.R, coreCol.G, coreCol.B, coreMask));
        }

        return result;
    }

    private static Color SampleResourceBadge(float x, float y, float aa, Color accent, ResourceKind kind)
    {
        Color result = SampleBoardgameTokenBase(x, y, aa, accent, outerRadius: 0.72f);

        float glyphMask = kind switch
        {
            ResourceKind.Food => MathF.Max(
                SmoothCoverage(SdSegment(x, y, 0.0f, 0.34f, 0.0f, -0.34f) - 0.045f, aa),
                MathF.Max(
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, -0.22f, -0.02f, 0.0f, 0.14f), aa),
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, 0.22f, -0.02f, 0.0f, 0.14f), aa))),
            ResourceKind.Materials => MathF.Max(
                SmoothCoverage(SdSegment(x, y, -0.24f, 0.28f, 0.22f, -0.18f) - 0.055f, aa),
                SmoothCoverage(SdSegment(x, y, -0.08f, -0.30f, 0.30f, 0.08f) - 0.065f, aa)),
            ResourceKind.Energy => MathF.Max(
                SmoothCoverage(SdTriangle(x, y, 0.08f, -0.36f, -0.22f, 0.04f, 0.06f, 0.04f), aa),
                SmoothCoverage(SdTriangle(x, y, -0.06f, 0.0f, 0.22f, 0.0f, -0.08f, 0.36f), aa)),
            ResourceKind.SpaceMetals => SmoothCoverage(SdDiamond(x, y, 0.32f, 0.32f), aa),
            ResourceKind.FusionFuel => MathF.Max(
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.14f), aa),
                SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.34f)) - 0.04f, aa)),
            _ => MathF.Max(
                SmoothCoverage(SdDiamond(x, y, 0.36f, 0.16f), aa),
                SmoothCoverage(SdDiamond(x, y, 0.16f, 0.36f), aa)),
        };

        if (glyphMask > 0.0f)
        {
            result = BlendOver(result, new Color(IconWhite.R, IconWhite.G, IconWhite.B, glyphMask));
        }

        return result;
    }
}
