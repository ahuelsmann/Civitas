using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static void AddSeamlessHexTile(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        float plateauHeight,
        ReadOnlySpan<float> neighborHeights,
        Color plateauColor,
        Color bevelColor,
        Color skirtColor,
        int seed,
        TerrainVariant variant = default)
    {
        ArgumentNullException.ThrowIfNull(surface);

        // Compute deterministic per-tile and per-wedge color nuance for living low-poly facets.
        uint hash = unchecked((uint)seed);
        float tileBias = (((hash & 0x1F) / 31.0f) - 0.5f) * 0.055f;
        Color baseTop = ApplyTerrainVariantTint(AdjustColorLuminance(plateauColor, tileBias), variant, isWater: false);

        // Compute shared corner heights across adjacent tiles of similar elevation so Land and Water
        // form continuous, gap-free surfaces without boardgame bevel trenches.
        Span<float> cornerTopHeights = stackalloc float[6];
        for (int k = 0; k < 6; k++)
        {
            float hPrev = neighborHeights[(k + 5) % 6];
            float hNext = neighborHeights[k];
            float sum = plateauHeight;
            int count = 1;

            if (MathF.Abs(hPrev - plateauHeight) < 0.11f)
            {
                sum += hPrev;
                count++;
            }

            if (MathF.Abs(hNext - plateauHeight) < 0.11f)
            {
                sum += hNext;
                count++;
            }

            cornerTopHeights[k] = sum / count;
        }

        float centerNoise = ((((hash >> 5) & 0x0F) / 15.0f) - 0.5f) * 0.028f;
        var innerCenter = new Vector3(center.X, plateauHeight + centerNoise, center.Z);
        const float cliffInnerScale = 0.90f;

        for (int i = 0; i < 6; i++)
        {
            int nextIdx = (i + 1) % 6;
            float nH = neighborHeights[i];
            float facetDelta = ((((hash >> (i * 3)) & 0x07) / 7.0f) - 0.5f) * 0.032f;
            Color wedgeColor = AdjustColorLuminance(baseTop, facetDelta);

            Vector3 outerOffset0 = HexGridLayout.GetCornerOffset(i, radius);
            Vector3 outerOffset1 = HexGridLayout.GetCornerOffset(nextIdx, radius);
            float yCorner0 = cornerTopHeights[i];
            float yCorner1 = cornerTopHeights[nextIdx];

            if (plateauHeight > nH + 0.11f)
            {
                // Coastal / ridge step-down edge: bevel smoothly down to the lower neighbor height.
                Vector3 innerOffset0 = outerOffset0 * cliffInnerScale;
                Vector3 innerOffset1 = outerOffset1 * cliffInnerScale;

                var i0 = new Vector3(center.X + innerOffset0.X, yCorner0, center.Z + innerOffset0.Z);
                var i1 = new Vector3(center.X + innerOffset1.X, yCorner1, center.Z + innerOffset1.Z);
                var o0 = new Vector3(center.X + outerOffset0.X, nH, center.Z + outerOffset0.Z);
                var o1 = new Vector3(center.X + outerOffset1.X, nH, center.Z + outerOffset1.Z);

                AddFlatTriangle(surface, innerCenter, i0, i1, wedgeColor);
                AddFlatQuad(surface, i1, i0, o0, o1, bevelColor);

                if (nH > 0.01f)
                {
                    var b0 = new Vector3(o0.X, 0.0f, o0.Z);
                    var b1 = new Vector3(o1.X, 0.0f, o1.Z);
                    AddFlatQuad(surface, o1, o0, b0, b1, skirtColor);
                }
            }
            else
            {
                // Seamless edge: flush vertex meeting neighboring tile with zero bevel trench.
                var o0 = new Vector3(center.X + outerOffset0.X, yCorner0, center.Z + outerOffset0.Z);
                var o1 = new Vector3(center.X + outerOffset1.X, yCorner1, center.Z + outerOffset1.Z);
                AddFlatTriangle(surface, innerCenter, o0, o1, wedgeColor);
            }
        }
    }

    public static void AddFlat2DHexTile(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        float y,
        Color color,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(surface);

        uint hash = unchecked((uint)seed);
        float tileBias = (((hash & 0x0F) / 15.0f) - 0.5f) * 0.025f;
        Color tinted = AdjustColorLuminance(color, tileBias);
        var centerVertex = new Vector3(center.X, y, center.Z);

        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, radius);
            Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            AddFlatTriangle(
                surface,
                centerVertex,
                new Vector3(o0.X, y, o0.Z),
                new Vector3(o1.X, y, o1.Z),
                tinted);
        }
    }

    public static void AddBeveledHexTile(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        float plateauHeight,
        float bevelDrop,
        Color plateauColor,
        Color bevelColor,
        Color skirtColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        const float innerScale = 0.88f;
        float topY = plateauHeight;
        float rimY = MathF.Max(0.02f, plateauHeight - bevelDrop);
        var innerCenter = new Vector3(center.X, topY, center.Z);

        for (int i = 0; i < 6; i++)
        {
            Vector3 outer0 = HexGridLayout.GetCornerOffset(i, radius);
            Vector3 outer1 = HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            Vector3 inner0 = outer0 * innerScale;
            Vector3 inner1 = outer1 * innerScale;

            var i0 = new Vector3(center.X + inner0.X, topY, center.Z + inner0.Z);
            var i1 = new Vector3(center.X + inner1.X, topY, center.Z + inner1.Z);
            var o0 = new Vector3(center.X + outer0.X, rimY, center.Z + outer0.Z);
            var o1 = new Vector3(center.X + outer1.X, rimY, center.Z + outer1.Z);
            var b0 = new Vector3(center.X + outer0.X, 0.0f, center.Z + outer0.Z);
            var b1 = new Vector3(center.X + outer1.X, 0.0f, center.Z + outer1.Z);

            // Top plateau triangle (clockwise when viewed from +Y)
            AddFlatTriangle(surface, innerCenter, i0, i1, plateauColor);

            // Bevel rim quad (clockwise when viewed from outside/+Y)
            AddFlatQuad(surface, i1, i0, o0, o1, bevelColor);

            // Vertical terrain skirt down to baseline (clockwise when viewed from outside)
            if (rimY > 0.005f)
            {
                AddFlatQuad(surface, o1, o0, b0, b1, skirtColor);
            }
        }
    }

    public static void AddShorelineRim(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        float elevation,
        HexDirection direction,
        Color rimColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        int dirIndex = (int)direction;
        Vector3 outer0 = center + HexGridLayout.GetCornerOffset(dirIndex, radius * 1.015f);
        Vector3 outer1 = center + HexGridLayout.GetCornerOffset((dirIndex + 1) % 6, radius * 1.015f);
        Vector3 inner0 = center + HexGridLayout.GetCornerOffset(dirIndex, radius * 0.84f);
        Vector3 inner1 = center + HexGridLayout.GetCornerOffset((dirIndex + 1) % 6, radius * 0.84f);

        float y = elevation + 0.028f;
        AddFlatQuad(
            surface,
            new Vector3(inner1.X, y, inner1.Z),
            new Vector3(inner0.X, y, inner0.Z),
            new Vector3(outer0.X, y, outer0.Z),
            new Vector3(outer1.X, y, outer1.Z),
            rimColor);
    }

    private static Color ApplyTerrainVariantTint(Color color, TerrainVariant variant, bool isWater)
    {
        float scale = isWater ? 0.45f : 0.75f;
        return (variant.Index & 3) switch
        {
            1 => new Color(
                Math.Clamp(color.R + (0.024f * scale), 0.04f, 0.78f),
                Math.Clamp(color.G + (0.018f * scale), 0.04f, 0.78f),
                Math.Clamp(color.B - (0.010f * scale), 0.04f, 0.78f),
                color.A),
            2 => new Color(
                Math.Clamp(color.R - (0.020f * scale), 0.04f, 0.78f),
                Math.Clamp(color.G - (0.008f * scale), 0.04f, 0.78f),
                Math.Clamp(color.B + (0.020f * scale), 0.04f, 0.78f),
                color.A),
            3 => new Color(
                Math.Clamp(color.R + (0.016f * scale), 0.04f, 0.78f),
                Math.Clamp(color.G - (0.010f * scale), 0.04f, 0.78f),
                Math.Clamp(color.B - (0.016f * scale), 0.04f, 0.78f),
                color.A),
            _ => color,
        };
    }
}
