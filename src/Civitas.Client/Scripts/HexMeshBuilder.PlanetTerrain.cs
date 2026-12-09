using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static void AddOrganicPlanetHexTile(
        SurfaceTool landSurface,
        SurfaceTool waterSurface,
        SurfaceTool coastGlowSurface,
        Vector3 center,
        float radius,
        TerrainKind terrain,
        ReadOnlySpan<TerrainKind> neighborTerrains,
        ReadOnlySpan<float> neighborHeights,
        float plateauHeight,
        Color plateauColor,
        Color bevelColor,
        Color skirtColor,
        VisualSkin3DProfile skin,
        float wrapPeriodX,
        int seed,
        TerrainVariant variant = default)
    {
        ArgumentNullException.ThrowIfNull(landSurface);
        ArgumentNullException.ThrowIfNull(waterSurface);
        ArgumentNullException.ThrowIfNull(coastGlowSurface);
        ArgumentNullException.ThrowIfNull(skin);

        static bool IsWaterTerrain(TerrainKind kind) => kind.IsWaterTerrain();

        bool selfIsWater = IsWaterTerrain(terrain);
        SurfaceTool targetSurface = selfIsWater ? waterSurface : landSurface;
        uint hash = unchecked((uint)seed);
        float tileBias = (((hash & 0x1F) / 31.0f) - 0.5f) * 0.045f;
        Color baseTop = ApplyTerrainVariantTint(AdjustColorLuminance(plateauColor, tileBias), variant, selfIsWater);

        // Compute deterministic periodic world-space coastal corner & midpoint contours (0 seams across tiles & E-W wrap).
        Span<Vector3> outerCorners = stackalloc Vector3[6];
        Span<float> cornerHeights = stackalloc float[6];
        Span<bool> cornerIsCoast = stackalloc bool[6];
        Span<Vector3> edgeMidpoints = stackalloc Vector3[6];
        Span<float> edgeMidHeights = stackalloc float[6];
        Span<bool> edgeIsCoast = stackalloc bool[6];

        for (int k = 0; k < 6; k++)
        {
            TerrainKind nPrev = neighborTerrains[(k + 5) % 6];
            TerrainKind nNext = neighborTerrains[k];
            bool anyWater = selfIsWater || IsWaterTerrain(nPrev) || IsWaterTerrain(nNext);
            bool anyLand = !selfIsWater || !IsWaterTerrain(nPrev) || !IsWaterTerrain(nNext);
            bool isCoastCorner = anyWater && anyLand;
            cornerIsCoast[k] = isCoastCorner;

            Vector3 rawOffset = HexGridLayout.GetCornerOffset(k, radius);
            float wx = center.X + rawOffset.X;
            float wz = center.Z + rawOffset.Z;
            if (isCoastCorner)
            {
                (float dx, float dz) = EvaluatePeriodicCoastPerturb(wx, wz, wrapPeriodX, radius * 0.145f);
                wx += dx;
                wz += dz;
            }

            if (selfIsWater)
            {
                cornerHeights[k] = plateauHeight;
            }
            else if (isCoastCorner)
            {
                cornerHeights[k] = 0.088f;
            }
            else
            {
                float hPrev = neighborHeights[(k + 5) % 6];
                float hNext = neighborHeights[k];
                float avgH = (plateauHeight + hPrev + hNext) / 3.0f;
                cornerHeights[k] = avgH + EvaluatePeriodicLandRelief(wx, wz, wrapPeriodX, 0.042f);
            }

            outerCorners[k] = new Vector3(wx, cornerHeights[k], wz);
        }

        for (int i = 0; i < 6; i++)
        {
            int nextIdx = (i + 1) % 6;
            bool isCoastEdge = selfIsWater != IsWaterTerrain(neighborTerrains[i]);
            edgeIsCoast[i] = isCoastEdge;

            Vector3 c0 = outerCorners[i];
            Vector3 c1 = outerCorners[nextIdx];
            float mx = (c0.X + c1.X) * 0.5f;
            float mz = (c0.Z + c1.Z) * 0.5f;

            if (isCoastEdge)
            {
                Vector3 outward = HexGridLayout.GetEdgeMidpointOffset((HexDirection)i, 1.0f);
                Vector3 dir = new Vector3(outward.X, 0.0f, outward.Z).Normalized();
                float bulge = EvaluatePeriodicEdgeWave(mx, mz, wrapPeriodX, radius * 0.165f);
                mx += dir.X * bulge;
                mz += dir.Z * bulge;
            }

            float my;
            if (selfIsWater)
            {
                my = plateauHeight;
            }
            else if (isCoastEdge)
            {
                my = 0.088f;
            }
            else
            {
                my = ((c0.Y + c1.Y) * 0.5f) + EvaluatePeriodicLandRelief(mx, mz, wrapPeriodX, 0.018f);
            }

            edgeMidpoints[i] = new Vector3(mx, my, mz);
            edgeMidHeights[i] = my;
        }

        // Inner faceted ring at 0.54R for rolling low-poly triangles matching Art-Bible 1a/1b
        float centerRelief = selfIsWater
            ? (((hash >> 5) & 0x0F) / 15.0f - 0.5f) * 0.008f
            : EvaluatePeriodicLandRelief(center.X, center.Z, wrapPeriodX, terrain == TerrainKind.Hills ? 0.075f : 0.048f);
        var innerCenter = new Vector3(center.X, plateauHeight + centerRelief, center.Z);

        Span<Vector3> innerRing = stackalloc Vector3[6];
        for (int k = 0; k < 6; k++)
        {
            Vector3 inOff = HexGridLayout.GetCornerOffset(k, radius * 0.54f);
            float ix = center.X + inOff.X;
            float iz = center.Z + inOff.Z;
            float iy = selfIsWater
                ? plateauHeight + ((((hash >> (k * 2)) & 0x03) - 1.5f) * 0.004f)
                : plateauHeight + EvaluatePeriodicLandRelief(ix, iz, wrapPeriodX, terrain == TerrainKind.Hills ? 0.068f : 0.044f);
            innerRing[k] = new Vector3(ix, iy, iz);
        }

        bool touchesAnyLand = false;
        bool touchesAnyCoast = false;
        for (int i = 0; i < 6; i++)
        {
            if (edgeIsCoast[i] || cornerIsCoast[i])
            {
                touchesAnyLand = true;
            }

            if (neighborTerrains[i] is TerrainKind.Coast or TerrainKind.CoralReef)
            {
                touchesAnyCoast = true;
            }
        }

        static (Color Col, float Shallow) GetWaterSample(TerrainKind kind, VisualSkin3DProfile profile) =>
            kind switch
            {
                TerrainKind.CoralReef => (profile.GetTerrainStyle(TerrainKind.CoralReef).Top, 0.80f),
                TerrainKind.Coast => (profile.GetTerrainStyle(TerrainKind.Coast).Top, 0.48f),
                _ => (profile.GetTerrainStyle(TerrainKind.Ocean).Top, 0.06f),
            };

        float waterCenterShallow = terrain switch
        {
            TerrainKind.CoralReef => 0.80f,
            TerrainKind.Coast => touchesAnyLand ? 0.52f : 0.40f,
            _ => touchesAnyLand ? 0.34f : (touchesAnyCoast ? 0.14f : 0.06f),
        };

        Span<Color> cornerWaterColor = stackalloc Color[6];
        Span<float> cornerWaterShallow = stackalloc float[6];
        Span<Color> edgeWaterColor = stackalloc Color[6];
        Span<float> edgeWaterShallow = stackalloc float[6];
        if (selfIsWater)
        {
            (Color selfWCol, _) = GetWaterSample(terrain, skin);
            Color coastTint = skin.GetTerrainStyle(TerrainKind.Coast).Top;
            for (int k = 0; k < 6; k++)
            {
                TerrainKind nPrev = neighborTerrains[(k + 5) % 6];
                TerrainKind nNext = neighborTerrains[k];
                int waterCount = 1;
                (Color sumCol, float sumS) = GetWaterSample(terrain, skin);
                if (IsWaterTerrain(nPrev))
                {
                    (Color cP, float sP) = GetWaterSample(nPrev, skin);
                    sumCol += cP;
                    sumS += sP;
                    waterCount++;
                }

                if (IsWaterTerrain(nNext))
                {
                    (Color cN, float sN) = GetWaterSample(nNext, skin);
                    sumCol += cN;
                    sumS += sN;
                    waterCount++;
                }

                Color avgCol = sumCol / waterCount;
                float avgS = sumS / waterCount;
                cornerWaterColor[k] = cornerIsCoast[k] ? avgCol.Lerp(coastTint, 0.5f) : avgCol;
                cornerWaterShallow[k] = cornerIsCoast[k] ? 1.0f : avgS;
            }

            for (int i = 0; i < 6; i++)
            {
                TerrainKind nEdge = neighborTerrains[i];
                if (edgeIsCoast[i] || !IsWaterTerrain(nEdge))
                {
                    edgeWaterColor[i] = selfWCol.Lerp(coastTint, 0.5f);
                    edgeWaterShallow[i] = 1.0f;
                }
                else
                {
                    (Color cE, float sE) = GetWaterSample(nEdge, skin);
                    edgeWaterColor[i] = selfWCol.Lerp(cE, 0.5f);
                    edgeWaterShallow[i] = (GetWaterSample(terrain, skin).Shallow + sE) * 0.5f;
                }
            }
        }

        // Polar/desert/volcanic beaches stay crisp golden sand or frosty white shore.
        Color shoreTop = terrain is TerrainKind.Snow or TerrainKind.Glacier
            ? Color.FromHtml("#D8EAF5")
            : terrain == TerrainKind.Tundra
                ? Color.FromHtml("#B6C2B4")
                : skin.BeachSandTopColor;
        Color shoreSlope = terrain is TerrainKind.Snow or TerrainKind.Glacier
            ? Color.FromHtml("#B5D1E4")
            : terrain == TerrainKind.Tundra
                ? Color.FromHtml("#94A296")
                : skin.BeachSandSlopeColor;

        for (int i = 0; i < 6; i++)
        {
            int nextIdx = (i + 1) % 6;
            float facetDeltaA = ((((hash >> (i * 3)) & 0x07) / 7.0f) - 0.5f) * 0.036f;
            float facetDeltaB = ((((hash >> ((i * 3 + 7) % 24)) & 0x07) / 7.0f) - 0.5f) * 0.034f;
            Color innerColor = AdjustColorLuminance(baseTop, facetDeltaA);
            Color outerColor = AdjustColorLuminance(baseTop, facetDeltaB);

            Vector3 i0 = innerRing[i];
            Vector3 i1 = innerRing[nextIdx];
            Vector3 o0 = outerCorners[i];
            Vector3 o1 = outerCorners[nextIdx];
            Vector3 m0 = edgeMidpoints[i];

            if (selfIsWater)
            {
                Color cCenter = plateauColor;
                float sCenter = waterCenterShallow;
                Color cO0 = cornerWaterColor[i];
                Color cO1 = cornerWaterColor[nextIdx];
                Color cM0 = edgeWaterColor[i];
                float sO0 = cornerWaterShallow[i];
                float sO1 = cornerWaterShallow[nextIdx];
                float sM0 = edgeWaterShallow[i];

                Color cIn0 = cCenter.Lerp(cO0.Lerp(cornerWaterColor[(i + 5) % 6], 0.5f), 0.34f);
                Color cIn1 = cCenter.Lerp(cO1.Lerp(cO0, 0.5f), 0.34f);
                float sIn0 = Mathf.Lerp(sCenter, (sO0 + cornerWaterShallow[(i + 5) % 6]) * 0.5f, 0.36f);
                float sIn1 = Mathf.Lerp(sCenter, (sO1 + sO0) * 0.5f, 0.36f);
                if (cornerIsCoast[i])
                {
                    sIn0 = MathF.Max(sIn0, 0.62f);
                }

                if (cornerIsCoast[nextIdx])
                {
                    sIn1 = MathF.Max(sIn1, 0.62f);
                }

                AddGradientTriangle(
                    targetSurface,
                    innerCenter, i0, i1,
                    cCenter with { A = sCenter },
                    cIn0 with { A = sIn0 },
                    cIn1 with { A = sIn1 });

                AddGradientTriangle(
                    targetSurface,
                    i0, o0, m0,
                    cIn0 with { A = sIn0 },
                    cO0 with { A = sO0 },
                    cM0 with { A = sM0 });
                AddGradientTriangle(
                    targetSurface,
                    i0, m0, i1,
                    cIn0 with { A = sIn0 },
                    cM0 with { A = sM0 },
                    cIn1 with { A = sIn1 });
                AddGradientTriangle(
                    targetSurface,
                    i1, m0, o1,
                    cIn1 with { A = sIn1 },
                    cM0 with { A = sM0 },
                    cO1 with { A = sO1 });
            }
            else
            {
                AddFlatTriangle(targetSurface, innerCenter, i0, i1, innerColor);

                if (edgeIsCoast[i] || cornerIsCoast[i] || cornerIsCoast[nextIdx])
                {
                    // Sculpt golden sandy beach terrace sloping smoothly from meadow down to water edge
                    Vector3 b0 = cornerIsCoast[i] ? i0.Lerp(o0, 0.58f) with { Y = 0.145f } : o0;
                    Vector3 b1 = cornerIsCoast[nextIdx] ? i1.Lerp(o1, 0.58f) with { Y = 0.145f } : o1;
                    Vector3 iMid = (i0 + i1) * 0.5f;
                    Vector3 bm = edgeIsCoast[i] ? iMid.Lerp(m0, 0.58f) with { Y = 0.145f } : m0;

                    Color beachUpper = AdjustColorLuminance(shoreTop, facetDeltaA * 0.5f);
                    Color beachLower = AdjustColorLuminance(shoreSlope, facetDeltaB * 0.5f);

                    AddFlatTriangle(targetSurface, i0, b0, bm, outerColor);
                    AddFlatTriangle(targetSurface, i0, bm, i1, innerColor);
                    AddFlatTriangle(targetSurface, i1, bm, b1, outerColor);

                    AddFlatTriangle(targetSurface, b0, o0, m0, beachUpper);
                    AddFlatTriangle(targetSurface, b0, m0, bm, beachLower);
                    AddFlatTriangle(targetSurface, bm, m0, o1, beachUpper);
                    AddFlatTriangle(targetSurface, bm, o1, b1, beachLower);
                }
                else
                {
                    AddFlatTriangle(targetSurface, i0, o0, m0, outerColor);
                    AddFlatTriangle(targetSurface, i0, m0, i1, AdjustColorLuminance(innerColor, -0.012f));
                    AddFlatTriangle(targetSurface, i1, m0, o1, outerColor);
                }
            }

            // Smooth turquoise shallow water shelf + animated surf are rendered directly by WaterShaderFactory
            // on waterSurface via vertex COLOR.a shallowness (eliminating harsh spiky coast glow triangles).
            _ = coastGlowSurface;
        }
    }

    private static (float Dx, float Dz) EvaluatePeriodicCoastPerturb(float wx, float wz, float wrapPeriodX, float amplitude)
    {
        float phaseX = wrapPeriodX > 0.01f ? wx * (MathF.Tau / wrapPeriodX) : wx * 0.25f;
        float dx = MathF.Sin((phaseX * 7.0f) + (wz * 1.45f)) * amplitude * 0.65f
                 + MathF.Cos((phaseX * 13.0f) - (wz * 2.15f)) * amplitude * 0.35f;
        float dz = MathF.Cos((phaseX * 9.0f) - (wz * 1.75f)) * amplitude * 0.65f
                 + MathF.Sin((phaseX * 15.0f) + (wz * 2.35f)) * amplitude * 0.35f;
        return (dx, dz);
    }

    private static float EvaluatePeriodicEdgeWave(float wx, float wz, float wrapPeriodX, float amplitude)
    {
        float phaseX = wrapPeriodX > 0.01f ? wx * (MathF.Tau / wrapPeriodX) : wx * 0.25f;
        return (MathF.Sin((phaseX * 11.0f) + (wz * 2.30f)) * 0.62f
              + MathF.Cos((phaseX * 19.0f) - (wz * 1.65f)) * 0.38f) * amplitude;
    }

    private static float EvaluatePeriodicLandRelief(float wx, float wz, float wrapPeriodX, float amplitude)
    {
        float phaseX = wrapPeriodX > 0.01f ? wx * (MathF.Tau / wrapPeriodX) : wx * 0.25f;
        return (MathF.Sin((phaseX * 6.0f) + (wz * 1.15f)) * 0.58f
              + MathF.Cos((phaseX * 11.0f) - (wz * 1.85f)) * 0.42f) * amplitude;
    }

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
        float scale = isWater ? 0.55f : 1.0f;
        return (variant.Index & 3) switch
        {
            1 => new Color(
                Math.Clamp(color.R + (0.028f * scale), 0.0f, 1.0f),
                Math.Clamp(color.G + (0.022f * scale), 0.0f, 1.0f),
                Math.Clamp(color.B - (0.010f * scale), 0.0f, 1.0f),
                color.A),
            2 => new Color(
                Math.Clamp(color.R - (0.022f * scale), 0.0f, 1.0f),
                Math.Clamp(color.G - (0.008f * scale), 0.0f, 1.0f),
                Math.Clamp(color.B + (0.024f * scale), 0.0f, 1.0f),
                color.A),
            3 => new Color(
                Math.Clamp(color.R + (0.018f * scale), 0.0f, 1.0f),
                Math.Clamp(color.G - (0.012f * scale), 0.0f, 1.0f),
                Math.Clamp(color.B - (0.018f * scale), 0.0f, 1.0f),
                color.A),
            _ => color,
        };
    }

}
