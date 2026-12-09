using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Procedural flat-shaded low-poly mesh builder for flush beveled Pointy-Top hex tiles, terrain props,
/// cyan civilization borders, Jump Gate portals, stylized fog clouds, Settler wagons, Pioneer Camps,
/// Cities, and celestial bodies.
/// Uses Godot clockwise front-face winding with outward normals computed via (v2 - v0).Cross(v1 - v0).
/// </summary>
internal static class HexMeshBuilder
{
    private static readonly Color CyanFaction = Color.FromHtml("#22D3EE");
    private static readonly Color CyanDarkRim = new(0.06f, 0.38f, 0.48f);
    private static readonly Color WoodWarm = new(0.56f, 0.35f, 0.19f);
    private static readonly Color WoodDark = new(0.36f, 0.22f, 0.12f);
    private static readonly Color CreamLight = new(0.97f, 0.94f, 0.84f);
    private static readonly Color CreamShade = new(0.86f, 0.82f, 0.71f);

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
        int seed)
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
        Color baseTop = AdjustColorLuminance(plateauColor, tileBias);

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
        int seed)
    {
        ArgumentNullException.ThrowIfNull(surface);

        // Compute deterministic per-tile and per-wedge color nuance for living low-poly facets.
        uint hash = unchecked((uint)seed);
        float tileBias = (((hash & 0x1F) / 31.0f) - 0.5f) * 0.055f;
        Color baseTop = AdjustColorLuminance(plateauColor, tileBias);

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

    public static void AddPineCluster(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed,
        bool leaveCenterCorridorClear = false)
    {
        ArgumentNullException.ThrowIfNull(surface);

        ReadOnlySpan<(float Dx, float Dz, float Height, float Radius)> trees = leaveCenterCorridorClear
            ?
            [
                (-0.50f, -0.18f, 0.42f, 0.16f),
                (-0.42f, 0.18f, 0.34f, 0.14f),
                (-0.28f, -0.38f, 0.38f, 0.15f),
                (0.48f, 0.16f, 0.44f, 0.17f),
                (0.42f, -0.22f, 0.36f, 0.14f),
                (0.26f, 0.40f, 0.38f, 0.15f),
            ]
            :
            [
                (-0.34f, -0.26f, 0.48f, 0.18f),
                (0.28f, -0.28f, 0.42f, 0.16f),
                (0.02f, 0.26f, 0.52f, 0.20f),
                (-0.30f, 0.24f, 0.36f, 0.15f),
                (0.36f, 0.14f, 0.44f, 0.17f),
                (-0.04f, -0.36f, 0.38f, 0.15f),
                (-0.44f, 0.02f, 0.34f, 0.14f),
                (0.16f, -0.02f, 0.46f, 0.17f),
                (-0.14f, 0.04f, 0.40f, 0.16f),
            ];

        Color trunkColor = Color.FromHtml("#5C3A21");
        for (int i = 0; i < trees.Length; i++)
        {
            if (!leaveCenterCorridorClear && ((seed + i) & 0x7) == 7)
            {
                continue;
            }

            (float dx, float dz, float h, float r) = trees[i];
            float jitterX = (((seed >> (i * 2)) & 1) == 0 ? 1.0f : -1.0f) * 0.028f;
            float jitterZ = (((seed >> ((i * 2) + 1)) & 1) == 0 ? 1.0f : -1.0f) * 0.028f;
            Vector3 treeBase = tileTopCenter + new Vector3(dx + jitterX, 0.0f, dz + jitterZ);

            AddPrism(surface, treeBase, r * 0.24f, 0.10f, sides: 5, trunkColor, trunkColor);

            Color lowerGreen = i % 3 == 0
                ? Color.FromHtml("#1B5A20")
                : i % 3 == 1
                    ? Color.FromHtml("#246B26")
                    : Color.FromHtml("#2B792D");
            Color upperGreen = i % 2 == 0
                ? Color.FromHtml("#2E8534")
                : Color.FromHtml("#3A963C");

            AddCone(surface, treeBase + new Vector3(0.0f, 0.08f, 0.0f), r, h * 0.62f, sides: 6, lowerGreen);
            AddCone(surface, treeBase + new Vector3(0.0f, 0.08f + (h * 0.36f), 0.0f), r * 0.74f, h * 0.58f, sides: 6, upperGreen);
        }
    }

    public static void AddHillsMounds(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Color hillPrimary = Color.FromHtml("#7A8A45");
        Color hillSecondary = Color.FromHtml("#687739");
        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;

        AddCone(surface, tileTopCenter + new Vector3(-0.16f * flip, -0.02f, -0.10f), 0.46f, 0.22f, sides: 7, hillPrimary);
        AddCone(surface, tileTopCenter + new Vector3(0.24f * flip, -0.02f, 0.16f), 0.34f, 0.16f, sides: 7, hillSecondary);
    }

    public static void AddMountainPeaks(
        SurfaceTool surface,
        Vector3 tileTopCenter,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Color rockDark = Color.FromHtml("#464E58");
        Color rockLight = Color.FromHtml("#525B66");
        Color snowColor = Color.FromHtml("#DCE4EE");

        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        AddSnowCappedPeak(surface, tileTopCenter + new Vector3(-0.10f * flip, 0.0f, -0.05f), 0.56f, 0.84f, 0.60f, rockDark, snowColor);
        AddSnowCappedPeak(surface, tileTopCenter + new Vector3(0.28f * flip, 0.0f, 0.20f), 0.38f, 0.54f, 0.66f, rockLight, snowColor);
    }

    public static void AddHexOutline(
        SurfaceTool lineSurface,
        Vector3 center,
        float radius,
        float y,
        Color color)
    {
        ArgumentNullException.ThrowIfNull(lineSurface);

        for (int i = 0; i < 6; i++)
        {
            Vector3 c0 = center + HexGridLayout.GetCornerOffset(i, radius);
            Vector3 c1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            AddLineSegment(lineSurface, new Vector3(c0.X, y, c0.Z), new Vector3(c1.X, y, c1.Z), color);
        }
    }

    public static void AddHexHighlightRing(
        SurfaceTool surface,
        Vector3 center,
        float outerRadius,
        float innerRadius,
        float y,
        Color color)
    {
        ArgumentNullException.ThrowIfNull(surface);

        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, outerRadius);
            Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, outerRadius);
            Vector3 i0 = center + HexGridLayout.GetCornerOffset(i, innerRadius);
            Vector3 i1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, innerRadius);

            AddFlatQuad(
                surface,
                new Vector3(i1.X, y, i1.Z),
                new Vector3(i0.X, y, i0.Z),
                new Vector3(o0.X, y, o0.Z),
                new Vector3(o1.X, y, o1.Z),
                color);
        }
    }

    public static void AddSeamlessCloudFogTile(
        SurfaceTool solidCloudSurface,
        SurfaceTool mistSurface,
        Vector3 center,
        float radius,
        ReadOnlySpan<bool> edgeTouchesRevealed,
        ReadOnlySpan<float> edgeRevealedHeights,
        int seed,
        VisualSkin3DProfile? skin = null)
    {
        ArgumentNullException.ThrowIfNull(solidCloudSurface);
        ArgumentNullException.ThrowIfNull(mistSurface);

        bool volumetric = skin?.UseVolumetricCloudCanopy ?? false;
        Color sunlit = skin?.CloudSunlitColor ?? Color.FromHtml("#EDF3FA");
        Color midCloud = skin?.CloudMidColor ?? Color.FromHtml("#D6E3F2");
        Color shadowCloud = skin?.CloudShadowColor ?? Color.FromHtml("#BACBE0");

        // World-space continuous height & color ensures zero seams between neighboring cloud hexes.
        float overlapRadius = radius * 1.045f;
        float centerY = GetCloudHeight(center.X, center.Z);
        Color centerColor = GetCloudColor(center.X, center.Z, isHighlight: volumetric, shadowCloud, midCloud, sunlit);
        var centerVert = new Vector3(center.X, centerY, center.Z);

        // Compute whether each corner touches any revealed neighbor edge.
        Span<bool> cornerRevealed = stackalloc bool[6];
        Span<float> cornerTerrainY = stackalloc float[6];
        bool touchesAnyRevealed = false;

        for (int k = 0; k < 6; k++)
        {
            int prevEdge = (k + 5) % 6;
            bool revPrev = edgeTouchesRevealed[prevEdge];
            bool revNext = edgeTouchesRevealed[k];
            if (revPrev || revNext)
            {
                cornerRevealed[k] = true;
                touchesAnyRevealed = true;
                cornerTerrainY[k] = revPrev && revNext
                    ? MathF.Max(edgeRevealedHeights[prevEdge], edgeRevealedHeights[k])
                    : revPrev ? edgeRevealedHeights[prevEdge] : edgeRevealedHeights[k];
            }
        }

        if (!touchesAnyRevealed)
        {
            // Fully interior Unexplored tile: solid continuous undulating cloud blanket + billowing domes.
            for (int i = 0; i < 6; i++)
            {
                Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, overlapRadius);
                Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, overlapRadius);
                float y0 = GetCloudHeight(o0.X, o0.Z);
                float y1 = GetCloudHeight(o1.X, o1.Z);
                Color wedgeColor = GetCloudColor((center.X + o0.X + o1.X) / 3.0f, (center.Z + o0.Z + o1.Z) / 3.0f, isHighlight: volumetric, shadowCloud, midCloud, sunlit);
                AddFlatTriangle(
                    solidCloudSurface,
                    centerVert,
                    new Vector3(o0.X, y0, o0.Z),
                    new Vector3(o1.X, y1, o1.Z),
                    wedgeColor);
            }

            if (volumetric)
            {
                AddVolumetricCloudPuffs(solidCloudSurface, center, centerY, seed, inset: false, sunlit, midCloud, shadowCloud);
            }
            else
            {
                AddBillowingCloudPuffs(solidCloudSurface, center, centerY, seed, inset: false);
            }
        }
        else
        {
            // Border Unexplored tile: keep solid canopy over inner 0.78R (hiding any interior props)
            // and taper smoothly over the outermost 0.22R band into revealed coastline.
            const float innerRatio = 0.78f;

            for (int i = 0; i < 6; i++)
            {
                int nextIdx = (i + 1) % 6;
                Vector3 innerOff0 = HexGridLayout.GetCornerOffset(i, overlapRadius * innerRatio);
                Vector3 innerOff1 = HexGridLayout.GetCornerOffset(nextIdx, overlapRadius * innerRatio);
                Vector3 outerOff0 = HexGridLayout.GetCornerOffset(i, overlapRadius);
                Vector3 outerOff1 = HexGridLayout.GetCornerOffset(nextIdx, overlapRadius);

                float innerY0 = GetCloudHeight(center.X + innerOff0.X, center.Z + innerOff0.Z);
                float innerY1 = GetCloudHeight(center.X + innerOff1.X, center.Z + innerOff1.Z);
                var i0 = new Vector3(center.X + innerOff0.X, innerY0, center.Z + innerOff0.Z);
                var i1 = new Vector3(center.X + innerOff1.X, innerY1, center.Z + innerOff1.Z);

                float y0 = cornerRevealed[i]
                    ? MathF.Max(cornerTerrainY[i] + 0.22f, innerY0 - 0.34f)
                    : GetCloudHeight(center.X + outerOff0.X, center.Z + outerOff0.Z);
                float y1 = cornerRevealed[nextIdx]
                    ? MathF.Max(cornerTerrainY[nextIdx] + 0.22f, innerY1 - 0.34f)
                    : GetCloudHeight(center.X + outerOff1.X, center.Z + outerOff1.Z);

                var o0 = new Vector3(center.X + outerOff0.X, y0, center.Z + outerOff0.Z);
                var o1 = new Vector3(center.X + outerOff1.X, y1, center.Z + outerOff1.Z);

                AddFlatTriangle(solidCloudSurface, centerVert, i0, i1, centerColor);

                if (cornerRevealed[i] || cornerRevealed[nextIdx])
                {
                    Color innerCol = centerColor with { A = 0.90f };
                    Color outerCol0 = cornerRevealed[i] ? centerColor with { A = 0.0f } : centerColor with { A = 0.92f };
                    Color outerCol1 = cornerRevealed[nextIdx] ? centerColor with { A = 0.0f } : centerColor with { A = 0.92f };
                    AddGradientQuad(mistSurface, i1, i0, o0, o1, innerCol, innerCol, outerCol0, outerCol1);
                }
                else
                {
                    Color edgeCol = GetCloudColor((i0.X + o0.X + o1.X) / 3.0f, (i0.Z + o0.Z + o1.Z) / 3.0f, isHighlight: volumetric, shadowCloud, midCloud, sunlit);
                    AddFlatQuad(solidCloudSurface, i1, i0, o0, o1, edgeCol);
                }
            }

            if (volumetric)
            {
                AddVolumetricCloudPuffs(solidCloudSurface, center, centerY, seed, inset: true, sunlit, midCloud, shadowCloud);
            }
            else
            {
                AddBillowingCloudPuffs(solidCloudSurface, center, centerY, seed, inset: true);
            }
        }
    }

    public static void AddExploredMistTile(
        SurfaceTool mistSurface,
        Vector3 center,
        float radius,
        float height)
    {
        ArgumentNullException.ThrowIfNull(mistSurface);

        float overlapRadius = radius * 1.006f;
        float y = height + 0.025f;
        var mistColor = new Color(0.10f, 0.16f, 0.26f, 0.14f);
        var centerVert = new Vector3(center.X, y, center.Z);

        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, overlapRadius);
            Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, overlapRadius);
            AddFlatTriangle(
                mistSurface,
                centerVert,
                new Vector3(o0.X, y, o0.Z),
                new Vector3(o1.X, y, o1.Z),
                mistColor);
        }
    }

    public static void AddFlat2DCloudFogTile(
        SurfaceTool cloud2DSurface,
        Vector3 center,
        float radius,
        float y,
        ReadOnlySpan<bool> edgeTouchesRevealed,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(cloud2DSurface);

        Color brightCloud = Color.FromHtml("#F5F9FE");
        Color softRim = Color.FromHtml("#D8E4F2");
        float overlapRadius = radius * 1.045f;

        bool touchesRevealed = false;
        for (int i = 0; i < 6; i++)
        {
            if (edgeTouchesRevealed[i])
            {
                touchesRevealed = true;
                break;
            }
        }

        // Always lay down full flush hex base so Unexplored border corners and decals never leak through.
        var cVert = new Vector3(center.X, y, center.Z);
        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, radius);
            Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            AddFlatTriangle(
                cloud2DSurface,
                cVert,
                new Vector3(o0.X, y, o0.Z),
                new Vector3(o1.X, y, o1.Z),
                softRim);
        }

        if (!touchesRevealed)
        {
            uint puffHash = unchecked((uint)seed);
            float px = (((puffHash & 0x0F) / 15.0f) - 0.5f) * 0.36f;
            float pz = ((((puffHash >> 4) & 0x0F) / 15.0f) - 0.5f) * 0.36f;
            AddFlatDisc(cloud2DSurface, center + new Vector3(px, 0.0f, pz), radius * 0.88f, y + 0.015f, 14, brightCloud);
            return;
        }

        // Billowing crisp white cloud puffs around revealed edges (Art-Bible 3b).
        uint hash = unchecked((uint)seed);
        float jx = (((hash & 0x0F) / 15.0f) - 0.5f) * 0.22f;
        float jz = ((((hash >> 4) & 0x0F) / 15.0f) - 0.5f) * 0.22f;
        AddFlatDisc(cloud2DSurface, center + new Vector3(jx * 0.5f, 0.0f, jz * 0.5f), radius * 0.78f, y + 0.02f, 14, brightCloud);

        for (int i = 0; i < 6; i++)
        {
            if (!edgeTouchesRevealed[i])
            {
                Vector3 dir = HexGridLayout.GetEdgeMidpointOffset((HexDirection)i, radius * 0.65f);
                AddFlatDisc(cloud2DSurface, center + dir, radius * 0.72f, y + 0.010f, 12, brightCloud);
            }
        }
    }

    public static void AddSpaceNebulaFogSurface(
        SurfaceTool nebulaSurface,
        HexMapDimensions dimensions,
        float radius,
        int apronMargin,
        float y,
        Func<int, int, VisibilityState> getVisibility)
    {
        ArgumentNullException.ThrowIfNull(nebulaSurface);
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(getVisibility);

        bool IsUnexplored(HexCoord coord)
        {
            (int c, int r) = coord.ToOffset();
            return !dimensions.IsOffsetInBounds(c, r) || getVisibility(c, r) == VisibilityState.Unexplored;
        }

        bool TouchesRevealed(HexCoord coord)
        {
            for (int d = 0; d < 6; d++)
            {
                if (!IsUnexplored(coord.Neighbor((HexDirection)d)))
                {
                    return true;
                }
            }

            return false;
        }

        Span<float> cornerAlpha = stackalloc float[6];
        Span<Vector3> corners = stackalloc Vector3[6];

        for (int row = -apronMargin; row < dimensions.Height + apronMargin; row++)
        {
            for (int col = -apronMargin; col < dimensions.Width + apronMargin; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                bool selfUnexplored = IsUnexplored(coord);
                bool selfTouchesRevealed = selfUnexplored && TouchesRevealed(coord);

                float centerAlpha = !selfUnexplored
                    ? 0.0f
                    : (selfTouchesRevealed ? 0.48f : 1.0f);

                for (int k = 0; k < 6; k++)
                {
                    HexCoord nPrev = coord.Neighbor((HexDirection)((k + 5) % 6));
                    HexCoord nNext = coord.Neighbor((HexDirection)k);

                    int unexploredTouching =
                        (selfUnexplored ? 1 : 0) +
                        (IsUnexplored(nPrev) ? 1 : 0) +
                        (IsUnexplored(nNext) ? 1 : 0);

                    if (unexploredTouching == 0)
                    {
                        cornerAlpha[k] = 0.0f;
                    }
                    else if (unexploredTouching < 3)
                    {
                        cornerAlpha[k] = unexploredTouching == 1 ? 0.14f : 0.28f;
                    }
                    else if (selfTouchesRevealed || TouchesRevealed(nPrev) || TouchesRevealed(nNext))
                    {
                        cornerAlpha[k] = 0.90f;
                    }
                    else
                    {
                        cornerAlpha[k] = 1.0f;
                    }
                }

                Vector3 center = HexGridLayout.GetHexCenter(coord, radius, y);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 offset = HexGridLayout.GetCornerOffset(k, radius);
                    corners[k] = new Vector3(center.X + offset.X, y, center.Z + offset.Z);
                }

                for (int i = 0; i < 6; i++)
                {
                    int nextIdx = (i + 1) % 6;
                    float a0 = cornerAlpha[i];
                    float a1 = cornerAlpha[nextIdx];
                    if (centerAlpha <= 0.0f && a0 <= 0.0f && a1 <= 0.0f)
                    {
                        continue;
                    }

                    AddAlphaVertexTriangle(
                        nebulaSurface,
                        center,
                        corners[i],
                        corners[nextIdx],
                        centerAlpha,
                        a0,
                        a1);
                }
            }
        }
    }

    private static void AddAlphaVertexTriangle(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        float a0,
        float a1,
        float a2)
    {
        surface.SetNormal(Vector3.Up);
        surface.SetColor(new Color(1.0f, 1.0f, 1.0f, a0));
        surface.AddVertex(v0);

        surface.SetNormal(Vector3.Up);
        surface.SetColor(new Color(1.0f, 1.0f, 1.0f, a1));
        surface.AddVertex(v1);

        surface.SetNormal(Vector3.Up);
        surface.SetColor(new Color(1.0f, 1.0f, 1.0f, a2));
        surface.AddVertex(v2);
    }

    public static void AddStarfield(
        SurfaceTool surface,
        Vector3 minBounds,
        Vector3 maxBounds,
        float y,
        int starCount,
        int seed,
        bool galacticDustBand = false)
    {
        ArgumentNullException.ThrowIfNull(surface);

        uint state = unchecked((uint)seed) | 1u;
        float spanX = maxBounds.X - minBounds.X;
        float spanZ = maxBounds.Z - minBounds.Z;

        Color[] starPalette =
        [
            Color.FromHtml("#FFFFFF"),
            Color.FromHtml("#BAE6FD"),
            Color.FromHtml("#FEF08A"),
            Color.FromHtml("#A5C8FF"),
            Color.FromHtml("#FDBA74"),
            Color.FromHtml("#E0E7FF"),
        ];

        for (int i = 0; i < starCount; i++)
        {
            state = NextHash(state);
            float u = (state & 0xFFFF) / 65535.0f;
            state = NextHash(state);
            float v = (state & 0xFFFF) / 65535.0f;
            if (galacticDustBand && (i % 3 == 0))
            {
                // Concentrate a subtle luminous spiral dust-band diagonally across the sector
                v = Math.Clamp((u * 0.62f) + 0.19f + ((v - 0.5f) * 0.34f), 0.02f, 0.98f);
            }

            state = NextHash(state);
            float size = 0.052f + (((state & 0xFF) / 255.0f) * 0.088f);
            float brightness = 0.58f + ((((state >> 8) & 0xFF) / 255.0f) * 0.42f);
            float twinklePhase = 0.08f + ((((state >> 24) & 0xFF) / 255.0f) * 0.90f);
            Color baseCol = starPalette[(state >> 16) % (uint)starPalette.Length];
            Color col = new(baseCol.R * brightness, baseCol.G * brightness, baseCol.B * brightness, twinklePhase);

            float sx = minBounds.X + (u * spanX);
            float sz = minBounds.Z + (v * spanZ);

            var nw = new Vector3(sx - size, y, sz - size);
            var ne = new Vector3(sx + size, y, sz - size);
            var se = new Vector3(sx + size, y, sz + size);
            var sw = new Vector3(sx - size, y, sz + size);
            AddUvQuad(
                surface,
                nw,
                ne,
                se,
                sw,
                new Vector2(-1.0f, -1.0f),
                new Vector2(1.0f, -1.0f),
                new Vector2(1.0f, 1.0f),
                new Vector2(-1.0f, 1.0f),
                col);

            // Occasional 4-point hero sparkle cross for brightest stars
            if (brightness > 0.90f && (i % 17 == 0))
            {
                float arm = size * 2.4f;
                float thin = size * 0.36f;
                Color sparkle = baseCol with { A = twinklePhase };
                AddUvQuad(
                    surface,
                    new(sx, y, sz - arm),
                    new(sx + thin, y, sz),
                    new(sx, y, sz + arm),
                    new(sx - thin, y, sz),
                    new Vector2(0.0f, -1.0f),
                    new Vector2(0.38f, 0.0f),
                    new Vector2(0.0f, 1.0f),
                    new Vector2(-0.38f, 0.0f),
                    sparkle);
                AddUvQuad(
                    surface,
                    new(sx - arm, y, sz),
                    new(sx, y, sz - thin),
                    new(sx + arm, y, sz),
                    new(sx, y, sz + thin),
                    new Vector2(-1.0f, 0.0f),
                    new Vector2(0.0f, -0.38f),
                    new Vector2(1.0f, 0.0f),
                    new Vector2(0.0f, 0.38f),
                    sparkle);
            }
        }
    }

    private static void AddUvQuad(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector3 v3,
        Vector2 uv0,
        Vector2 uv1,
        Vector2 uv2,
        Vector2 uv3,
        Color color)
    {
        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv0);
        surface.SetColor(color);
        surface.AddVertex(v0);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv1);
        surface.SetColor(color);
        surface.AddVertex(v1);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv2);
        surface.SetColor(color);
        surface.AddVertex(v2);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv0);
        surface.SetColor(color);
        surface.AddVertex(v0);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv2);
        surface.SetColor(color);
        surface.AddVertex(v2);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv3);
        surface.SetColor(color);
        surface.AddVertex(v3);
    }

    public static void AddCloudFogTile(
        SurfaceTool fogSurface,
        Vector3 center,
        float radius,
        float y,
        int seed,
        bool isExploredOnly)
    {
        ArgumentNullException.ThrowIfNull(fogSurface);

        if (isExploredOnly)
        {
            AddExploredMistTile(fogSurface, center, radius, y - 0.14f);
            return;
        }

        Span<bool> noneRevealed = stackalloc bool[6];
        Span<float> zeroHeights = stackalloc float[6];
        AddSeamlessCloudFogTile(fogSurface, fogSurface, center, radius, noneRevealed, zeroHeights, seed);
    }

    public static void AddRibbonSegment(
        SurfaceTool surface,
        Vector3 start,
        Vector3 end,
        float halfWidth,
        float thickness,
        Color topColor,
        Color sideColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Vector3 delta = end - start;
        delta.Y = 0.0f;
        if (delta.LengthSquared() < 0.00001f)
        {
            return;
        }

        Vector3 forward = delta.Normalized();
        Vector3 right = new(-forward.Z, 0.0f, forward.X);

        Vector3 sL = start + (right * halfWidth);
        Vector3 sR = start - (right * halfWidth);
        Vector3 eR = end - (right * halfWidth);
        Vector3 eL = end + (right * halfWidth);

        float yBotS = start.Y;
        float yBotE = end.Y;
        float yTopS = start.Y + thickness;
        float yTopE = end.Y + thickness;

        var sLTop = new Vector3(sL.X, yTopS, sL.Z);
        var sRTop = new Vector3(sR.X, yTopS, sR.Z);
        var eRTop = new Vector3(eR.X, yTopE, eR.Z);
        var eLTop = new Vector3(eL.X, yTopE, eL.Z);

        var sLBot = new Vector3(sL.X, yBotS, sL.Z);
        var sRBot = new Vector3(sR.X, yBotS, sR.Z);
        var eRBot = new Vector3(eR.X, yBotE, eR.Z);
        var eLBot = new Vector3(eL.X, yBotE, eL.Z);

        // Top face (clockwise from +Y)
        AddFlatQuad(surface, sRTop, eRTop, eLTop, sLTop, topColor);
        if (thickness > 0.005f)
        {
            AddFlatQuad(surface, sLTop, eLTop, eLBot, sLBot, sideColor);
            AddFlatQuad(surface, eRTop, sRTop, sRBot, eRBot, sideColor);
            AddFlatQuad(surface, sRTop, sLTop, sLBot, sRBot, sideColor);
            AddFlatQuad(surface, eLTop, eRTop, eRBot, eLBot, sideColor);
        }
    }

    public static void AddPathArrowhead(
        SurfaceTool surface,
        Vector3 baseCenter,
        Vector3 tip,
        float halfWidth,
        float thickness,
        Color topColor,
        Color sideColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Vector3 delta = tip - baseCenter;
        delta.Y = 0.0f;
        if (delta.LengthSquared() < 0.00001f)
        {
            return;
        }

        Vector3 forward = delta.Normalized();
        Vector3 right = new(-forward.Z, 0.0f, forward.X);

        Vector3 bL = baseCenter + (right * halfWidth);
        Vector3 bR = baseCenter - (right * halfWidth);

        float yBotBase = baseCenter.Y;
        float yTopBase = baseCenter.Y + thickness;
        float yBotTip = tip.Y;
        float yTopTip = tip.Y + thickness;

        var bLTop = new Vector3(bL.X, yTopBase, bL.Z);
        var bRTop = new Vector3(bR.X, yTopBase, bR.Z);
        var tipTop = new Vector3(tip.X, yTopTip, tip.Z);

        var bLBot = new Vector3(bL.X, yBotBase, bL.Z);
        var bRBot = new Vector3(bR.X, yBotBase, bR.Z);
        var tipBot = new Vector3(tip.X, yBotTip, tip.Z);

        // Top face (clockwise from +Y)
        AddFlatTriangle(surface, bRTop, tipTop, bLTop, topColor);
        if (thickness > 0.005f)
        {
            AddFlatQuad(surface, bRTop, bLTop, bLBot, bRBot, sideColor);
            AddFlatQuad(surface, tipTop, bRTop, bRBot, tipBot, sideColor);
            AddFlatQuad(surface, bLTop, tipTop, tipBot, bLBot, sideColor);
        }
    }

    public static void AddHexCap(
        SurfaceTool surface,
        Vector3 center,
        float radius,
        float yBottom,
        float yTop,
        Color topColor,
        Color sideColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        var centerTop = new Vector3(center.X, yTop, center.Z);
        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = HexGridLayout.GetCornerOffset(i, radius);
            Vector3 o1 = HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            var t0 = new Vector3(center.X + o0.X, yTop, center.Z + o0.Z);
            var t1 = new Vector3(center.X + o1.X, yTop, center.Z + o1.Z);
            var b0 = new Vector3(center.X + o0.X, yBottom, center.Z + o0.Z);
            var b1 = new Vector3(center.X + o1.X, yBottom, center.Z + o1.Z);

            AddFlatTriangle(surface, centerTop, t0, t1, topColor);
            if (yTop - yBottom > 0.004f)
            {
                AddFlatQuad(surface, t1, t0, b0, b1, sideColor);
            }
        }
    }

    public static void AddBox(
        SurfaceTool surface,
        Vector3 center,
        Vector3 size,
        Color topColor,
        Color sideColor)
    {
        ArgumentNullException.ThrowIfNull(surface);

        float hx = size.X * 0.5f;
        float hy = size.Y * 0.5f;
        float hz = size.Z * 0.5f;

        var p000 = new Vector3(center.X - hx, center.Y - hy, center.Z - hz);
        var p100 = new Vector3(center.X + hx, center.Y - hy, center.Z - hz);
        var p101 = new Vector3(center.X + hx, center.Y - hy, center.Z + hz);
        var p001 = new Vector3(center.X - hx, center.Y - hy, center.Z + hz);

        var p010 = new Vector3(center.X - hx, center.Y + hy, center.Z - hz);
        var p110 = new Vector3(center.X + hx, center.Y + hy, center.Z - hz);
        var p111 = new Vector3(center.X + hx, center.Y + hy, center.Z + hz);
        var p011 = new Vector3(center.X - hx, center.Y + hy, center.Z + hz);

        // Top (+Y) & Bottom (-Y)
        AddFlatQuad(surface, p010, p110, p111, p011, topColor);
        AddFlatQuad(surface, p001, p101, p100, p000, sideColor);
        // Four exterior sides (+Z, -Z, -X, +X)
        AddFlatQuad(surface, p011, p111, p101, p001, sideColor);
        AddFlatQuad(surface, p110, p010, p000, p100, sideColor);
        AddFlatQuad(surface, p010, p011, p001, p000, sideColor);
        AddFlatQuad(surface, p111, p110, p100, p101, sideColor);
    }

    public static void AddFlatRing(
        SurfaceTool surface,
        Vector3 center,
        float innerRadius,
        float outerRadius,
        float y,
        int segments,
        Color color)
    {
        ArgumentNullException.ThrowIfNull(surface);

        for (int i = 0; i < segments; i++)
        {
            float a0 = MathF.Tau * i / segments;
            float a1 = MathF.Tau * ((i + 1) % segments) / segments;

            var i0 = new Vector3(center.X + (innerRadius * MathF.Cos(a0)), y, center.Z + (innerRadius * MathF.Sin(a0)));
            var i1 = new Vector3(center.X + (innerRadius * MathF.Cos(a1)), y, center.Z + (innerRadius * MathF.Sin(a1)));
            var o0 = new Vector3(center.X + (outerRadius * MathF.Cos(a0)), y, center.Z + (outerRadius * MathF.Sin(a0)));
            var o1 = new Vector3(center.X + (outerRadius * MathF.Cos(a1)), y, center.Z + (outerRadius * MathF.Sin(a1)));

            AddFlatQuad(surface, i1, i0, o0, o1, color);
        }
    }

    public static void AddSettlerWagon(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        var metalWheel = new Color(0.28f, 0.22f, 0.18f);
        var oxHide = new Color(0.46f, 0.28f, 0.16f);
        var oxDark = new Color(0.32f, 0.19f, 0.10f);
        var oxHorn = new Color(0.92f, 0.88f, 0.76f);

        // Glowing cyan faction base ring clearly readable in 2D and 3D across 360 rotation
        AddFlatRing(emissiveSurface, tileTopCenter, 0.34f, 0.45f, tileTopCenter.Y + 0.025f, 20, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.30f, 0.34f, tileTopCenter.Y + 0.025f, 20, CyanDarkRim);

        // Four chunky low-poly wheels (shifted slightly West so oxen fit cleanly on +X)
        Vector3 wagonOrigin = tileTopCenter + new Vector3(-0.10f, 0.0f, 0.0f);
        ReadOnlySpan<(float Dx, float Dz)> wheelOffsets =
        [
            (-0.14f, -0.14f),
            (0.14f, -0.14f),
            (-0.14f, 0.14f),
            (0.14f, 0.14f),
        ];
        foreach ((float wx, float wz) in wheelOffsets)
        {
            AddBox(
                shadedSurface,
                wagonOrigin + new Vector3(wx, 0.08f, wz),
                new Vector3(0.11f, 0.12f, 0.05f),
                WoodDark,
                metalWheel);
        }

        // Wooden wagon bed + hitch tongue pointing East (+X) toward oxen yoke
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.44f, 0.07f, 0.25f), WoodWarm, WoodDark);
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.32f, 0.12f, 0.0f), new Vector3(0.26f, 0.03f, 0.04f), WoodWarm, WoodDark);
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.42f, 0.13f, 0.0f), new Vector3(0.04f, 0.04f, 0.24f), WoodWarm, WoodDark);

        // Pair of low-poly oxen silhouettes hitched ahead of the wagon
        ReadOnlySpan<float> oxenZ = [-0.09f, 0.09f];
        foreach (float oz in oxenZ)
        {
            Vector3 oxCenter = wagonOrigin + new Vector3(0.42f, 0.0f, oz);
            AddBox(shadedSurface, oxCenter + new Vector3(0.0f, 0.11f, 0.0f), new Vector3(0.18f, 0.11f, 0.09f), oxHide, oxDark);
            AddBox(shadedSurface, oxCenter + new Vector3(0.11f, 0.13f, 0.0f), new Vector3(0.08f, 0.08f, 0.07f), oxHide, oxDark);
            AddBox(shadedSurface, oxCenter + new Vector3(0.13f, 0.18f, -0.04f), new Vector3(0.02f, 0.04f, 0.02f), oxHorn, oxHorn);
            AddBox(shadedSurface, oxCenter + new Vector3(0.13f, 0.18f, 0.04f), new Vector3(0.02f, 0.04f, 0.02f), oxHorn, oxHorn);
        }

        // Arched low-poly pioneer canvas canopy
        float baseY = wagonOrigin.Y + 0.175f;
        float midY = wagonOrigin.Y + 0.33f;
        float ridgeY = wagonOrigin.Y + 0.41f;
        float x0 = wagonOrigin.X - 0.20f;
        float x1 = wagonOrigin.X + 0.20f;
        const float zW = 0.125f;
        const float zMid = 0.105f;

        var flB = new Vector3(x1, baseY, wagonOrigin.Z - zW);
        var frB = new Vector3(x1, baseY, wagonOrigin.Z + zW);
        var blB = new Vector3(x0, baseY, wagonOrigin.Z - zW);
        var brB = new Vector3(x0, baseY, wagonOrigin.Z + zW);

        var flM = new Vector3(x1, midY, wagonOrigin.Z - zMid);
        var frM = new Vector3(x1, midY, wagonOrigin.Z + zMid);
        var blM = new Vector3(x0, midY, wagonOrigin.Z - zMid);
        var brM = new Vector3(x0, midY, wagonOrigin.Z + zMid);

        var fRidge = new Vector3(x1, ridgeY, wagonOrigin.Z);
        var bRidge = new Vector3(x0, ridgeY, wagonOrigin.Z);

        // Canopy sides & roof slopes (clockwise from outside)
        AddFlatQuad(shadedSurface, flM, blM, blB, flB, CreamShade);
        AddFlatQuad(shadedSurface, brM, frM, frB, brB, CreamShade);
        AddFlatQuad(shadedSurface, fRidge, bRidge, blM, flM, CreamLight);
        AddFlatQuad(shadedSurface, bRidge, fRidge, frM, brM, CreamLight);

        // Front (+X) & Back (-X) canvas caps
        AddFlatQuad(shadedSurface, frM, flM, flB, frB, WoodDark);
        AddFlatTriangle(shadedSurface, frM, fRidge, flM, WoodDark);
        AddFlatQuad(shadedSurface, blM, brM, brB, blB, CreamShade);
        AddFlatTriangle(shadedSurface, blM, bRidge, brM, CreamLight);

        // Survey flag mast + glowing double-sided cyan pennant on rear-left corner
        Vector3 flagBase = wagonOrigin + new Vector3(-0.18f, 0.17f, -0.14f);
        AddBox(shadedSurface, flagBase + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.025f, 0.44f, 0.025f), WoodWarm, WoodDark);
        Vector3 p0 = flagBase + new Vector3(0.0f, 0.43f, 0.0f);
        Vector3 p1 = flagBase + new Vector3(0.0f, 0.30f, 0.0f);
        Vector3 p2 = flagBase + new Vector3(-0.19f, 0.365f, 0.0f);
        AddFlatTriangle(emissiveSurface, p0, p1, p2, CyanFaction);
        AddFlatTriangle(emissiveSurface, p0, p2, p1, CyanFaction);
    }

    public static void AddPioneerCamp(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        // Glowing cyan camp perimeter ring
        AddFlatRing(emissiveSurface, tileTopCenter, 0.38f, 0.48f, tileTopCenter.Y + 0.024f, 20, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.34f, 0.38f, tileTopCenter.Y + 0.024f, 20, CyanDarkRim);

        // Stylized cream A-frame pioneer tent with timber ridge pole
        Vector3 tentCenter = tileTopCenter + new Vector3(-0.12f, 0.0f, -0.04f);
        float baseY = tentCenter.Y + 0.01f;
        float peakY = tentCenter.Y + 0.34f;
        float x0 = tentCenter.X - 0.22f;
        float x1 = tentCenter.X + 0.22f;
        float z0 = tentCenter.Z - 0.18f;
        float z1 = tentCenter.Z + 0.18f;

        var n0 = new Vector3(x0, baseY, z0);
        var n1 = new Vector3(x1, baseY, z0);
        var s0 = new Vector3(x0, baseY, z1);
        var s1 = new Vector3(x1, baseY, z1);
        var r0 = new Vector3(x0, peakY, tentCenter.Z);
        var r1 = new Vector3(x1, peakY, tentCenter.Z);

        AddFlatQuad(shadedSurface, r1, r0, n0, n1, CreamLight);
        AddFlatQuad(shadedSurface, r0, r1, s1, s0, CreamShade);
        AddFlatTriangle(shadedSurface, s1, r1, n1, WoodDark);
        AddFlatTriangle(shadedSurface, n0, r0, s0, CreamShade);
        AddBox(shadedSurface, tentCenter + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.48f, 0.03f, 0.03f), WoodWarm, WoodDark);

        // Stacked timber logs beside the tent
        Vector3 logBase = tileTopCenter + new Vector3(0.20f, 0.04f, 0.16f);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.0f, -0.05f), new Vector3(0.24f, 0.06f, 0.06f), WoodWarm, WoodDark);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.0f, 0.04f), new Vector3(0.24f, 0.06f, 0.06f), WoodWarm, WoodDark);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.055f, -0.005f), new Vector3(0.22f, 0.06f, 0.06f), WoodWarm, WoodDark);

        // Tall cyan banner flagpole
        Vector3 poleBase = tileTopCenter + new Vector3(0.22f, 0.01f, -0.18f);
        AddBox(shadedSurface, poleBase + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.035f, 0.68f, 0.035f), WoodWarm, WoodDark);
        Vector3 bTop = poleBase + new Vector3(0.0f, 0.67f, 0.0f);
        Vector3 bBot = poleBase + new Vector3(0.0f, 0.45f, 0.0f);
        Vector3 bTip = poleBase + new Vector3(0.26f, 0.56f, 0.0f);
        AddFlatTriangle(emissiveSurface, bTop, bTip, bBot, CyanFaction);
        AddFlatTriangle(emissiveSurface, bTop, bBot, bTip, CyanFaction);
    }

    public static void AddCity(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        var stoneLight = new Color(0.84f, 0.85f, 0.88f);
        var stoneDark = new Color(0.60f, 0.63f, 0.68f);
        var roofTerra = new Color(0.82f, 0.34f, 0.22f);
        var roofShade = new Color(0.64f, 0.24f, 0.15f);

        // Glowing cyan city ring
        AddFlatRing(emissiveSurface, tileTopCenter, 0.44f, 0.55f, tileTopCenter.Y + 0.025f, 24, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.39f, 0.44f, tileTopCenter.Y + 0.025f, 24, CyanDarkRim);

        // Central Citadel Keep + spire roof
        Vector3 keepCenter = tileTopCenter + new Vector3(0.0f, 0.0f, -0.04f);
        AddBox(shadedSurface, keepCenter + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.32f, 0.44f, 0.32f), stoneLight, stoneDark);
        AddBox(shadedSurface, keepCenter + new Vector3(0.0f, 0.46f, 0.0f), new Vector3(0.36f, 0.06f, 0.36f), stoneLight, stoneDark);
        AddCone(shadedSurface, keepCenter + new Vector3(0.0f, 0.49f, 0.0f), 0.24f, 0.26f, sides: 4, roofTerra);

        // Surrounding low-poly houses with terracotta pitched roofs
        ReadOnlySpan<(float Dx, float Dz, float W, float H, float D)> houses =
        [
            (-0.30f, 0.16f, 0.18f, 0.18f, 0.16f),
            (0.28f, 0.18f, 0.20f, 0.16f, 0.16f),
            (-0.26f, -0.22f, 0.16f, 0.15f, 0.15f),
            (0.28f, -0.18f, 0.17f, 0.17f, 0.15f),
        ];

        foreach ((float hx, float hz, float w, float h, float d) in houses)
        {
            Vector3 hc = tileTopCenter + new Vector3(hx, 0.0f, hz);
            AddBox(shadedSurface, hc + new Vector3(0.0f, h * 0.5f, 0.0f), new Vector3(w, h, d), CreamLight, CreamShade);
            AddCone(shadedSurface, hc + new Vector3(0.0f, h, 0.0f), MathF.Max(w, d) * 0.72f, 0.12f, sides: 4, roofShade);
        }

        // Tall glowing cyan citadel banner above keep
        Vector3 mastBase = keepCenter + new Vector3(0.0f, 0.74f, 0.0f);
        AddBox(shadedSurface, mastBase + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.03f, 0.32f, 0.03f), WoodWarm, WoodDark);
        Vector3 f0 = mastBase + new Vector3(0.0f, 0.31f, 0.0f);
        Vector3 f1 = mastBase + new Vector3(0.0f, 0.13f, 0.0f);
        Vector3 f2 = mastBase + new Vector3(0.26f, 0.22f, 0.0f);
        AddFlatTriangle(emissiveSurface, f0, f2, f1, CyanFaction);
        AddFlatTriangle(emissiveSurface, f0, f1, f2, CyanFaction);
    }

    public static void AddSpecializedSite(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter,
        SpecializedSiteKind kind)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        switch (kind)
        {
            case SpecializedSiteKind.Outpost:
                AddOutpostSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.SmallCity:
                AddCity(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.LargeCity:
                AddLargeCitySite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.BorderPost:
                AddBorderPostSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.IndustrialDistrict:
                AddIndustrialDistrictSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.SecretResearchFacility:
                AddSecretResearchFacilitySite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.IntelligenceHeadquarters:
                AddIntelligenceHqSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.MilitaryZone:
                AddMilitaryZoneSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
        }
    }

    private static void AddOutpostSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        AddFlatRing(emissive, pos, 0.36f, 0.45f, pos.Y + 0.024f, 18, CyanFaction);
        AddFlatRing(shaded, pos, 0.32f, 0.36f, pos.Y + 0.024f, 18, CyanDarkRim);

        // Timber watchtower + palisade corners
        AddBox(shaded, pos + new Vector3(-0.04f, 0.24f, 0.0f), new Vector3(0.20f, 0.48f, 0.20f), WoodWarm, WoodDark);
        AddBox(shaded, pos + new Vector3(-0.04f, 0.50f, 0.0f), new Vector3(0.26f, 0.06f, 0.26f), WoodWarm, WoodDark);
        AddCone(shaded, pos + new Vector3(-0.04f, 0.53f, 0.0f), 0.20f, 0.16f, 4, CreamLight);

        ReadOnlySpan<(float Dx, float Dz)> posts = [(-0.26f, -0.22f), (0.24f, -0.22f), (-0.26f, 0.22f), (0.24f, 0.22f)];
        foreach ((float px, float pz) in posts)
        {
            AddBox(shaded, pos + new Vector3(px, 0.10f, pz), new Vector3(0.06f, 0.20f, 0.06f), WoodWarm, WoodDark);
        }

        Vector3 mast = pos + new Vector3(0.22f, 0.0f, 0.18f);
        AddBox(shaded, mast + new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.03f, 0.56f, 0.03f), WoodWarm, WoodDark);
        AddFlatTriangle(emissive, mast + new Vector3(0.0f, 0.55f, 0.0f), mast + new Vector3(0.22f, 0.46f, 0.0f), mast + new Vector3(0.0f, 0.37f, 0.0f), CyanFaction);
        AddFlatTriangle(emissive, mast + new Vector3(0.0f, 0.55f, 0.0f), mast + new Vector3(0.0f, 0.37f, 0.0f), mast + new Vector3(0.22f, 0.46f, 0.0f), CyanFaction);
    }

    private static void AddLargeCitySite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var goldRing = Color.FromHtml("#FBBF24");
        var steelLight = new Color(0.76f, 0.82f, 0.88f);
        var steelDark = new Color(0.46f, 0.52f, 0.60f);
        var towerGlass = new Color(0.22f, 0.48f, 0.66f);

        AddFlatRing(emissive, pos, 0.48f, 0.60f, pos.Y + 0.026f, 24, goldRing);
        AddFlatRing(emissive, pos, 0.41f, 0.46f, pos.Y + 0.025f, 24, CyanFaction);

        // Grand central metropolis spire
        AddBox(shaded, pos + new Vector3(0.0f, 0.40f, 0.0f), new Vector3(0.28f, 0.80f, 0.28f), steelLight, towerGlass);
        AddBox(shaded, pos + new Vector3(0.0f, 0.84f, 0.0f), new Vector3(0.18f, 0.14f, 0.18f), steelLight, steelDark);
        AddCone(emissive, pos + new Vector3(0.0f, 0.91f, 0.0f), 0.12f, 0.24f, 4, goldRing);

        // Four urban district towers
        ReadOnlySpan<(float Dx, float Dz, float H)> blocks =
        [
            (-0.32f, -0.20f, 0.44f),
            (0.32f, -0.22f, 0.38f),
            (-0.30f, 0.26f, 0.36f),
            (0.30f, 0.24f, 0.48f),
        ];
        foreach ((float bx, float bz, float bh) in blocks)
        {
            AddBox(shaded, pos + new Vector3(bx, bh * 0.5f, bz), new Vector3(0.20f, bh, 0.20f), steelLight, steelDark);
        }
    }

    private static void AddBorderPostSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var emerald = Color.FromHtml("#34D399");
        var stoneLight = new Color(0.68f, 0.72f, 0.78f);
        var stoneDark = new Color(0.42f, 0.47f, 0.54f);

        AddFlatRing(emissive, pos, 0.38f, 0.48f, pos.Y + 0.024f, 20, emerald);
        AddBox(shaded, pos + new Vector3(-0.24f, 0.24f, 0.0f), new Vector3(0.18f, 0.48f, 0.22f), stoneLight, stoneDark);
        AddBox(shaded, pos + new Vector3(0.24f, 0.24f, 0.0f), new Vector3(0.18f, 0.48f, 0.22f), stoneLight, stoneDark);
        AddBox(shaded, pos + new Vector3(0.0f, 0.46f, 0.0f), new Vector3(0.66f, 0.10f, 0.18f), stoneLight, stoneDark);
        AddBox(emissive, pos + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.34f, 0.06f, 0.06f), emerald, emerald);
    }

    private static void AddIndustrialDistrictSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var amber = Color.FromHtml("#F59E0B");
        var brick = new Color(0.56f, 0.34f, 0.24f);
        var brickDark = new Color(0.38f, 0.22f, 0.16f);
        var steel = new Color(0.48f, 0.52f, 0.58f);

        AddFlatRing(emissive, pos, 0.40f, 0.50f, pos.Y + 0.024f, 20, amber);
        AddBox(shaded, pos + new Vector3(-0.08f, 0.15f, 0.04f), new Vector3(0.46f, 0.30f, 0.36f), steel, brick);
        AddBox(shaded, pos + new Vector3(0.22f, 0.34f, -0.18f), new Vector3(0.10f, 0.68f, 0.10f), brick, brickDark);
        AddBox(shaded, pos + new Vector3(0.06f, 0.29f, -0.22f), new Vector3(0.10f, 0.58f, 0.10f), brick, brickDark);
        AddBox(emissive, pos + new Vector3(0.22f, 0.69f, -0.18f), new Vector3(0.08f, 0.05f, 0.08f), amber, amber);
        AddBox(emissive, pos + new Vector3(-0.08f, 0.14f, 0.23f), new Vector3(0.28f, 0.08f, 0.04f), amber, amber);
    }

    private static void AddSecretResearchFacilitySite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        // Area 51: stealth black-slate dome + perimeter beacons + violet classified ring
        var violet = Color.FromHtml("#A855F7");
        var stealthDark = new Color(0.16f, 0.20f, 0.28f);
        var stealthPlate = new Color(0.28f, 0.34f, 0.44f);

        AddFlatRing(emissive, pos, 0.40f, 0.52f, pos.Y + 0.025f, 24, violet);
        AddFlatRing(emissive, pos, 0.28f, 0.33f, pos.Y + 0.025f, 24, CyanFaction);

        AddPrism(shaded, pos + new Vector3(0.0f, 0.02f, 0.0f), 0.34f, 0.10f, 8, stealthPlate, stealthDark);
        AddCone(shaded, pos + new Vector3(0.0f, 0.12f, 0.0f), 0.28f, 0.26f, 8, stealthPlate);
        AddBox(shaded, pos + new Vector3(0.0f, 0.42f, 0.0f), new Vector3(0.04f, 0.22f, 0.04f), stealthPlate, stealthDark);
        AddBox(emissive, pos + new Vector3(0.0f, 0.54f, 0.0f), new Vector3(0.09f, 0.07f, 0.09f), violet, violet);
    }

    private static void AddIntelligenceHqSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var obsidianTop = new Color(0.24f, 0.32f, 0.44f);
        var obsidianSide = new Color(0.12f, 0.18f, 0.28f);

        AddFlatRing(emissive, pos, 0.38f, 0.49f, pos.Y + 0.024f, 20, CyanFaction);
        AddBox(shaded, pos + new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.30f, 0.56f, 0.30f), obsidianTop, obsidianSide);
        AddBox(shaded, pos + new Vector3(-0.22f, 0.14f, 0.16f), new Vector3(0.16f, 0.28f, 0.16f), obsidianTop, obsidianSide);
        AddBox(shaded, pos + new Vector3(0.22f, 0.14f, -0.16f), new Vector3(0.16f, 0.28f, 0.16f), obsidianTop, obsidianSide);
        AddBox(emissive, pos + new Vector3(0.0f, 0.59f, 0.0f), new Vector3(0.18f, 0.07f, 0.18f), CyanFaction, CyanFaction);
    }

    private static void AddMilitaryZoneSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        var tacticalRed = Color.FromHtml("#F87171");
        var armorLight = new Color(0.42f, 0.46f, 0.42f);
        var armorDark = new Color(0.26f, 0.30f, 0.26f);

        AddFlatRing(emissive, pos, 0.42f, 0.52f, pos.Y + 0.025f, 16, tacticalRed);
        AddBox(shaded, pos + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.36f, 0.32f, 0.36f), armorLight, armorDark);

        ReadOnlySpan<(float Dx, float Dz)> turrets = [(-0.24f, -0.24f), (0.24f, -0.24f), (-0.24f, 0.24f), (0.24f, 0.24f)];
        foreach ((float tx, float tz) in turrets)
        {
            AddBox(shaded, pos + new Vector3(tx, 0.20f, tz), new Vector3(0.14f, 0.40f, 0.14f), armorLight, armorDark);
        }

        AddBox(emissive, pos + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.16f, 0.05f, 0.16f), tacticalRed, tacticalRed);
    }

    public static StandardMaterial3D CreateVertexColorMaterial(
        bool unshaded = false,
        float roughness = 0.85f,
        bool transparent = false,
        float emissionEnergy = 0.0f)
    {
        var material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = roughness,
            ShadingMode = unshaded
                ? BaseMaterial3D.ShadingModeEnum.Unshaded
                : BaseMaterial3D.ShadingModeEnum.PerPixel,
        };

        if (transparent)
        {
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        }

        if (emissionEnergy > 0.0f)
        {
            material.EmissionEnabled = true;
            material.Emission = CyanFaction;
            material.EmissionEnergyMultiplier = emissionEnergy;
        }

        return material;
    }

    public static void AddFlatTriangle(SurfaceTool surface, Vector3 v0, Vector3 v1, Vector3 v2, Color color)
    {
        ArgumentNullException.ThrowIfNull(surface);

        // Godot front faces are clockwise; (v2 - v0).Cross(v1 - v0) points toward the viewer.
        Vector3 normal = (v2 - v0).Cross(v1 - v0);
        normal = normal.LengthSquared() > 0.000001f ? normal.Normalized() : Vector3.Up;

        surface.SetNormal(normal);
        surface.SetColor(color);
        surface.AddVertex(v0);

        surface.SetNormal(normal);
        surface.SetColor(color);
        surface.AddVertex(v1);

        surface.SetNormal(normal);
        surface.SetColor(color);
        surface.AddVertex(v2);
    }

    public static void AddFlatQuad(SurfaceTool surface, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Color color)
    {
        AddFlatTriangle(surface, v0, v1, v2, color);
        AddFlatTriangle(surface, v0, v2, v3, color);
    }

    public static void AddLineSegment(SurfaceTool lineSurface, Vector3 start, Vector3 end, Color color)
    {
        ArgumentNullException.ThrowIfNull(lineSurface);
        lineSurface.SetColor(color);
        lineSurface.AddVertex(start);
        lineSurface.SetColor(color);
        lineSurface.AddVertex(end);
    }

    private static void AddSnowCappedPeak(
        SurfaceTool surface,
        Vector3 baseCenter,
        float radius,
        float height,
        float snowLineRatio,
        Color rockColor,
        Color snowColor)
    {
        const int sides = 5;
        float midY = baseCenter.Y + (height * snowLineRatio);
        float snowRadius = radius * (1.0f - snowLineRatio);
        var apex = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);

        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;

            var b0 = new Vector3(baseCenter.X + (radius * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (radius * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a1)));
            var m0 = new Vector3(baseCenter.X + (snowRadius * MathF.Cos(a0)), midY, baseCenter.Z + (snowRadius * MathF.Sin(a0)));
            var m1 = new Vector3(baseCenter.X + (snowRadius * MathF.Cos(a1)), midY, baseCenter.Z + (snowRadius * MathF.Sin(a1)));

            AddFlatQuad(surface, m1, m0, b0, b1, rockColor);
            AddFlatTriangle(surface, m1, apex, m0, snowColor);
        }
    }

    public static void AddCone(SurfaceTool surface, Vector3 baseCenter, float radius, float height, int sides, Color color)
    {
        var apex = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);
        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;
            var b0 = new Vector3(baseCenter.X + (radius * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (radius * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a1)));

            AddFlatTriangle(surface, b1, apex, b0, color);
        }
    }

    public static void AddPrism(
        SurfaceTool surface,
        Vector3 baseCenter,
        float radius,
        float height,
        int sides,
        Color topColor,
        Color sideColor)
    {
        var topCenter = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);
        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;
            var b0 = new Vector3(baseCenter.X + (radius * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (radius * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a1)));
            var t0 = new Vector3(b0.X, baseCenter.Y + height, b0.Z);
            var t1 = new Vector3(b1.X, baseCenter.Y + height, b1.Z);

            AddFlatTriangle(surface, topCenter, t0, t1, topColor);
            AddFlatQuad(surface, t1, t0, b0, b1, sideColor);
        }
    }

    private static float GetCloudHeight(float x, float z) =>
        1.26f
        + (0.08f * MathF.Sin((x * 0.62f) + (z * 0.38f)))
        + (0.05f * MathF.Cos((x * 1.18f) - (z * 0.87f)));

    private static Color GetCloudColor(
        float x,
        float z,
        bool isHighlight,
        Color? shadowColor = null,
        Color? midColor = null,
        Color? sunlitColor = null)
    {
        float wave = 0.5f + (0.5f * MathF.Sin((x * 0.55f) - (z * 0.48f)));
        Color baseTint = shadowColor ?? Color.FromHtml("#BACBE0");
        Color brightTint = isHighlight
            ? (sunlitColor ?? Color.FromHtml("#EDF3FA"))
            : (midColor ?? Color.FromHtml("#D6E3F2"));
        return baseTint.Lerp(brightTint, wave);
    }

    private static void AddVolumetricCloudPuffs(
        SurfaceTool surface,
        Vector3 center,
        float baseY,
        int seed,
        bool inset,
        Color sunlit,
        Color midCloud,
        Color shadowCloud)
    {
        uint hash = unchecked((uint)seed);
        float scale = inset ? 0.54f : 1.0f;
        float flipX = (hash & 1) == 0 ? 1.0f : -1.0f;
        float flipZ = (hash & 2) == 0 ? 1.0f : -1.0f;
        float jitterX = ((((hash >> 4) & 0x0F) / 15.0f) - 0.5f) * 0.24f * scale;
        float jitterZ = ((((hash >> 8) & 0x0F) / 15.0f) - 0.5f) * 0.24f * scale;

        Vector3 p1 = center + new Vector3((0.24f * flipX * scale) + jitterX, baseY + (0.04f * scale), (-0.16f * flipZ * scale) + jitterZ);
        AddFacetedCloudSphere(surface, p1, new Vector3(0.56f, 0.34f, 0.52f) * scale, subdivisions: 1, sunlit, shadowCloud);

        Vector3 p2 = center + new Vector3((-0.30f * flipX * scale) - (jitterX * 0.5f), baseY + (0.01f * scale), (0.24f * flipZ * scale) + (jitterZ * 0.5f));
        AddFacetedCloudSphere(surface, p2, new Vector3(0.46f, 0.28f, 0.44f) * scale, subdivisions: 1, midCloud, shadowCloud);

        if (!inset)
        {
            Vector3 p3 = center + new Vector3((-0.05f * flipX) + jitterZ, baseY + 0.14f, (-0.28f * flipZ) - jitterX);
            AddFacetedCloudSphere(surface, p3, new Vector3(0.40f, 0.26f, 0.38f), subdivisions: 1, sunlit, midCloud);
        }
    }

    public static void AddFacetedCloudSphere(
        SurfaceTool surface,
        Vector3 center,
        Vector3 radii,
        int subdivisions,
        Color upperColor,
        Color lowerColor)
    {
        ArgumentNullException.ThrowIfNull(surface);
        List<(Vector3 A, Vector3 B, Vector3 C)> tris = BuildIcosphereTriangles(subdivisions);
        foreach ((Vector3 a, Vector3 b, Vector3 c) in tris)
        {
            Vector3 va = center + new Vector3(a.X * radii.X, a.Y * radii.Y, a.Z * radii.Z);
            Vector3 vb = center + new Vector3(b.X * radii.X, b.Y * radii.Y, b.Z * radii.Z);
            Vector3 vc = center + new Vector3(c.X * radii.X, c.Y * radii.Y, c.Z * radii.Z);
            float avgNy = (a.Y + b.Y + c.Y) / 3.0f;
            float t = Math.Clamp((avgNy + 0.55f) / 1.25f, 0.0f, 1.0f);
            Color col = lowerColor.Lerp(upperColor, t);
            AddFlatTriangle(surface, va, vc, vb, col);
        }
    }

    public static Node3D CreateDetailedSunNode(Vector3 position, float radius, int seed)
    {
        var root = new Node3D { Name = "Sun", Position = position };

        using var coreSurface = new SurfaceTool();
        coreSurface.Begin(Mesh.PrimitiveType.Triangles);
        Color sunBright = Color.FromHtml("#FEF08A");
        Color sunMid = Color.FromHtml("#FACC15");
        Color sunWarm = Color.FromHtml("#F59E0B");

        int idx = 0;
        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(2))
        {
            uint h = NextHash(unchecked((uint)(seed ^ (idx * 2654435761u))));
            float s0 = 0.96f + ((h & 0x0F) / 15.0f * 0.08f);
            float s1 = 0.96f + (((h >> 4) & 0x0F) / 15.0f * 0.08f);
            float s2 = 0.96f + (((h >> 8) & 0x0F) / 15.0f * 0.08f);
            float mix = ((h >> 12) & 0xFF) / 255.0f;
            Color col = mix < 0.35f ? sunWarm.Lerp(sunMid, mix / 0.35f) : sunMid.Lerp(sunBright, (mix - 0.35f) / 0.65f);
            AddFlatTriangle(coreSurface, a * (radius * s0), c * (radius * s2), b * (radius * s1), col);
            idx++;
        }

        var coreMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.30f,
            EmissionEnabled = true,
            Emission = sunMid,
            EmissionEnergyMultiplier = 2.40f,
        };
        root.AddChild(new MeshInstance3D { Name = "SunCore", Mesh = coreSurface.Commit(), MaterialOverride = coreMat });

        // Multi-shell translucent solar corona for radiant glow matching 1a
        ReadOnlySpan<(string NodeName, float Scale, Color Tint, float Alpha)> coronas =
        [
            ("SunCoronaInner", 1.20f, Color.FromHtml("#FDE047"), 0.28f),
            ("SunCoronaOuter", 1.42f, Color.FromHtml("#FB923C"), 0.12f),
        ];
        foreach ((string coronaName, float cScale, Color cTint, float cAlpha) in coronas)
        {
            var coronaMat = new StandardMaterial3D
            {
                AlbedoColor = cTint with { A = cAlpha },
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                EmissionEnabled = true,
                Emission = cTint,
                EmissionEnergyMultiplier = 1.65f,
            };
            root.AddChild(new MeshInstance3D
            {
                Name = coronaName,
                Mesh = new SphereMesh { Radius = radius * cScale, Height = radius * cScale * 2.0f, Rings = 14, RadialSegments = 20 },
                MaterialOverride = coronaMat,
            });
        }

        var omni = new OmniLight3D
        {
            Name = "SolarOmniLight",
            LightColor = Color.FromHtml("#FFE7A8"),
            LightEnergy = 2.35f,
            OmniRange = 20.0f,
            OmniAttenuation = 0.85f,
        };
        root.AddChild(omni);

        return root;
    }

    public static Node3D CreateDetailedEarthNode(string name, Vector3 position, float radius, int seed)
    {
        var root = new Node3D { Name = name, Position = position };
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color oceanDeep = Color.FromHtml("#1D4ED8");
        Color oceanMid = Color.FromHtml("#2563EB");
        Color coastShelf = Color.FromHtml("#06B6D4");
        Color landLush = Color.FromHtml("#22C55E");
        Color landOlive = Color.FromHtml("#65A30D");
        Color landHigh = Color.FromHtml("#CA8A04");
        Color iceCap = Color.FromHtml("#F8FAFC");

        float seedPhase = (seed & 0xFF) * 0.04f;
        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(3))
        {
            Vector3 n = (a + b + c).Normalized();
            float polarThresh = 0.78f + (0.06f * MathF.Sin((n.X * 6.0f) + seedPhase));
            float continent = MathF.Sin((n.X * 3.1f) + seedPhase) * MathF.Cos((n.Z * 2.7f) - seedPhase)
                            + (0.52f * MathF.Sin((n.Y * 4.0f) - (n.X * 2.4f)))
                            + (0.32f * MathF.Cos((n.Z * 5.2f) + (n.Y * 3.6f)));

            Color facetColor;
            float rScale = 1.0f;
            if (MathF.Abs(n.Y) > polarThresh)
            {
                facetColor = iceCap;
                rScale = 1.015f;
            }
            else if (continent > 0.38f)
            {
                facetColor = landHigh;
                rScale = 1.032f;
            }
            else if (continent > 0.14f)
            {
                facetColor = continent > 0.25f ? landOlive : landLush;
                rScale = 1.020f;
            }
            else if (continent > 0.03f)
            {
                facetColor = coastShelf;
            }
            else
            {
                facetColor = continent > -0.25f ? oceanMid : oceanDeep;
            }

            AddFlatTriangle(surface, a * (radius * rScale), c * (radius * rScale), b * (radius * rScale), facetColor);
        }

        var globeMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.58f,
            EmissionEnabled = true,
            Emission = Color.FromHtml("#1E40AF"),
            EmissionEnergyMultiplier = 0.20f,
        };
        root.AddChild(new MeshInstance3D { Name = "EarthGlobe", Mesh = surface.Commit(), MaterialOverride = globeMat });

        // Drifting translucent white cloud shell (1.045x radius, rotating faster than globe)
        root.AddChild(new MeshInstance3D
        {
            Name = "EarthClouds",
            Mesh = new SphereMesh { Radius = radius * 1.045f, Height = radius * 2.09f, Rings = 16, RadialSegments = 24 },
            MaterialOverride = SpaceNebulaShaderFactory.CreateEarthCloudShellMaterial(),
        });

        // Soft cyan-blue Fresnel atmosphere rim shader matching 1a
        root.AddChild(new MeshInstance3D
        {
            Name = "EarthAtmosphere",
            Mesh = new SphereMesh { Radius = radius * 1.13f, Height = radius * 2.26f, Rings = 16, RadialSegments = 24 },
            MaterialOverride = SpaceNebulaShaderFactory.CreateEarthAtmosphereMaterial(),
        });

        return root;
    }

    public static Node3D CreateDetailedMoonNode(string name, Vector3 position, float radius, int seed)
    {
        var root = new Node3D { Name = name, Position = position };
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        // Deterministic crater centers distributed around the lunar sphere
        Vector3[] craterDirs =
        [
            new Vector3(0.45f, 0.55f, 0.70f).Normalized(),
            new Vector3(-0.62f, 0.35f, 0.70f).Normalized(),
            new Vector3(0.20f, -0.42f, 0.88f).Normalized(),
            new Vector3(-0.35f, -0.50f, -0.79f).Normalized(),
            new Vector3(0.75f, -0.25f, -0.61f).Normalized(),
            new Vector3(-0.78f, 0.45f, -0.43f).Normalized(),
            new Vector3(0.05f, 0.88f, -0.47f).Normalized(),
        ];

        Color lunarLight = Color.FromHtml("#DDE4EE");
        Color lunarMid = Color.FromHtml("#9CA6B5");
        Color lunarCrater = Color.FromHtml("#5B6575");

        static float EvaluateMoonDisplacement(Vector3 unitP, ReadOnlySpan<Vector3> dirs)
        {
            float d = 0.0f;
            for (int i = 0; i < dirs.Length; i++)
            {
                float angDist = MathF.Acos(Math.Clamp(unitP.Dot(dirs[i]), -1.0f, 1.0f));
                float bowlR = 0.24f + ((i % 3) * 0.08f);
                if (angDist < bowlR)
                {
                    d += -0.10f * (1.0f - (angDist / bowlR));
                }
                else if (angDist < bowlR * 1.32f)
                {
                    d += 0.045f;
                }
            }

            return 1.0f + d;
        }

        _ = seed;
        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(3))
        {
            float da = EvaluateMoonDisplacement(a, craterDirs);
            float db = EvaluateMoonDisplacement(b, craterDirs);
            float dc = EvaluateMoonDisplacement(c, craterDirs);
            float avgD = (da + db + dc) / 3.0f;
            Color col = avgD < 0.965f ? lunarCrater : (avgD > 1.015f ? lunarLight : lunarMid);
            AddFlatTriangle(surface, a * (radius * da), c * (radius * dc), b * (radius * db), col);
        }

        var moonMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.88f,
            EmissionEnabled = true,
            Emission = lunarMid,
            EmissionEnergyMultiplier = 0.14f,
        };
        root.AddChild(new MeshInstance3D { Name = "MoonMesh", Mesh = surface.Commit(), MaterialOverride = moonMat });
        return root;
    }

    public static Node3D CreateDetailedOuterPlanetNode(string name, Vector3 position, float radius, int variant)
    {
        int archetype = variant % 3;
        float tiltZ = archetype switch
        {
            0 => -10.0f,
            1 => 14.0f,
            _ => -18.0f,
        };
        var root = new Node3D
        {
            Name = name,
            Position = position,
            RotationDegrees = new Vector3(0.0f, 0.0f, tiltZ),
        };
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        // 0 = banded amber/cream Gas Giant with Saturn rings, 1 = rusty red Mars with polar cap, 2 = pale cyan Ice Giant
        (Color bandA, Color bandB, Color bandC, bool hasRings) = archetype switch
        {
            0 => (Color.FromHtml("#FEF3C7"), Color.FromHtml("#D97706"), Color.FromHtml("#92400E"), true),
            1 => (Color.FromHtml("#EA6A3B"), Color.FromHtml("#B43F22"), Color.FromHtml("#F8FAFC"), false),
            _ => (Color.FromHtml("#CFFAFE"), Color.FromHtml("#38BDF8"), Color.FromHtml("#0369A1"), false),
        };

        foreach ((Vector3 a, Vector3 b, Vector3 c) in BuildIcosphereTriangles(3))
        {
            Vector3 n = (a + b + c).Normalized();
            Color col;
            if (archetype == 1)
            {
                if (MathF.Abs(n.Y) > 0.81f)
                {
                    col = bandC;
                }
                else
                {
                    float patch = 0.5f + (0.5f * MathF.Sin((n.X * 6.5f) + (n.Z * 5.2f)) * MathF.Cos(n.Y * 4.2f));
                    col = bandA.Lerp(bandB, patch);
                }
            }
            else if (archetype == 0)
            {
                float band = 0.5f + (0.5f * MathF.Sin(n.Y * 14.0f));
                col = band < 0.32f ? bandC.Lerp(bandB, band / 0.32f) : bandB.Lerp(bandA, (band - 0.32f) / 0.68f);
            }
            else
            {
                float iceBand = 0.5f + (0.5f * MathF.Sin((n.Y * 9.0f) + (0.4f * MathF.Cos(n.X * 4.0f))));
                col = MathF.Abs(n.Y) > 0.78f ? bandA : bandB.Lerp(bandC, iceBand * 0.68f);
            }

            AddFlatTriangle(surface, a * radius, c * radius, b * radius, col);
        }

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = archetype == 1 ? 0.80f : 0.58f,
            EmissionEnabled = true,
            Emission = bandB,
            EmissionEnergyMultiplier = 0.18f,
        };
        root.AddChild(new MeshInstance3D { Name = "PlanetBody", Mesh = surface.Commit(), MaterialOverride = mat });

        if (archetype == 2)
        {
            ShaderMaterial iceRimMat = SpaceNebulaShaderFactory.CreateEarthAtmosphereMaterial();
            iceRimMat.SetShaderParameter("rim_color", Color.FromHtml("#A5F3FC"));
            iceRimMat.SetShaderParameter("rim_intensity", 0.90f);
            root.AddChild(new MeshInstance3D
            {
                Name = "IceAtmosphere",
                Mesh = new SphereMesh { Radius = radius * 1.10f, Height = radius * 2.20f, Rings = 12, RadialSegments = 18 },
                MaterialOverride = iceRimMat,
            });
        }

        if (hasRings)
        {
            using var ringSurf = new SurfaceTool();
            ringSurf.Begin(Mesh.PrimitiveType.Triangles);
            AddFlatRing(ringSurf, Vector3.Zero, radius * 1.32f, radius * 1.86f, 0.0f, 32, bandA with { A = 0.66f });
            AddFlatRing(ringSurf, Vector3.Zero, radius * 1.92f, radius * 2.18f, 0.0f, 32, bandB with { A = 0.44f });
            var ringMat = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Roughness = 0.52f,
                EmissionEnabled = true,
                Emission = bandA,
                EmissionEnergyMultiplier = 0.16f,
            };
            root.AddChild(new MeshInstance3D
            {
                Name = "PlanetaryRings",
                Mesh = ringSurf.Commit(),
                MaterialOverride = ringMat,
                RotationDegrees = new Vector3(22.0f, 0.0f, -12.0f),
            });
        }

        return root;
    }

    public static Node3D CreateSpaceJumpGateNode(string name, Vector3 position, float radius)
    {
        var root = new Node3D
        {
            Name = name,
            Position = position,
            RotationDegrees = new Vector3(22.0f, -26.0f, 10.0f),
        };

        var frameMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#334155"),
            Metallic = 0.68f,
            Roughness = 0.30f,
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "JumpGateChassis",
            Mesh = new TorusMesh { InnerRadius = radius * 0.78f, OuterRadius = radius, Rings = 28, RingSegments = 10 },
            MaterialOverride = frameMat,
        });

        var plasmaMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#22E8FF"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = Color.FromHtml("#22E8FF"),
            EmissionEnergyMultiplier = 2.45f,
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "JumpGatePlasmaRing",
            Mesh = new TorusMesh { InnerRadius = radius * 0.68f, OuterRadius = radius * 0.81f, Rings = 28, RingSegments = 8 },
            MaterialOverride = plasmaMat,
        });

        root.AddChild(new MeshInstance3D
        {
            Name = "JumpGatePortalDisc",
            Mesh = CreateUvDiscMesh(radius * 0.70f, 32),
            MaterialOverride = SpaceNebulaShaderFactory.CreateJumpGatePortalMaterial(),
        });

        return root;
    }

    public static Node3D CreateAsteroidOutpostNode(string name, Vector3 position, int seed)
    {
        var root = new Node3D { Name = name, Position = position };
        using var baseRockSurf = new SurfaceTool();
        baseRockSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var glowSurf = new SurfaceTool();
        glowSurf.Begin(Mesh.PrimitiveType.Triangles);

        Color rockLight = Color.FromHtml("#A8A29E");
        Color rockDark = Color.FromHtml("#57534E");
        Color metal = Color.FromHtml("#CBD5E1");
        Color metalDark = Color.FromHtml("#64748B");
        Color cyan = Color.FromHtml("#22E8FF");
        Color warmWindow = Color.FromHtml("#FEF08A");

        // Primary faceted asteroid body + illuminated orbital outpost dome & landing pad matching 1a top-left
        AddFacetedCloudSphere(baseRockSurf, new Vector3(0.0f, 0.04f, 0.0f), new Vector3(0.32f, 0.21f, 0.26f), subdivisions: 1, rockLight, rockDark);
        AddFlatRing(baseRockSurf, new Vector3(0.0f, 0.19f, 0.0f), 0.16f, 0.25f, 0.19f, 12, metalDark);
        AddBox(baseRockSurf, new Vector3(0.0f, 0.25f, 0.0f), new Vector3(0.20f, 0.14f, 0.20f), metal, metalDark);
        AddPrism(baseRockSurf, new Vector3(-0.04f, 0.32f, -0.02f), 0.08f, 0.13f, 6, metal, metalDark);
        AddBox(glowSurf, new Vector3(0.0f, 0.26f, 0.105f), new Vector3(0.11f, 0.032f, 0.012f), warmWindow, warmWindow);
        AddBox(glowSurf, new Vector3(0.105f, 0.26f, 0.0f), new Vector3(0.012f, 0.032f, 0.11f), warmWindow, warmWindow);

        root.AddChild(new MeshInstance3D
        {
            Name = "AsteroidOutpostBase",
            Mesh = baseRockSurf.Commit(),
            MaterialOverride = CreateVertexColorMaterial(roughness: 0.82f),
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "AsteroidOutpostWindows",
            Mesh = glowSurf.Commit(),
            MaterialOverride = CreateVertexColorMaterial(unshaded: true, emissionEnergy: 1.95f),
        });

        var radarPivot = new Node3D { Name = "OutpostRadarPivot", Position = new Vector3(-0.04f, 0.46f, -0.02f) };
        using var radarSurf = new SurfaceTool();
        radarSurf.Begin(Mesh.PrimitiveType.Triangles);
        AddBox(radarSurf, Vector3.Zero, new Vector3(0.09f, 0.025f, 0.025f), cyan, cyan);
        AddBox(radarSurf, new Vector3(0.0f, 0.025f, 0.0f), new Vector3(0.035f, 0.035f, 0.035f), cyan, cyan);
        radarPivot.AddChild(new MeshInstance3D
        {
            Name = "RadarBeaconMesh",
            Mesh = radarSurf.Commit(),
            MaterialOverride = CreateVertexColorMaterial(unshaded: true, emissionEnergy: 2.15f),
        });
        root.AddChild(radarPivot);

        // Orbiting tumbling satellite asteroid rocks
        var cluster = new Node3D { Name = "AsteroidCluster" };
        uint h = unchecked((uint)seed);
        ReadOnlySpan<(float Dx, float Dy, float Dz, float S)> chunks =
        [
            (-0.46f, 0.05f, -0.24f, 0.145f),
            (0.44f, 0.03f, 0.26f, 0.125f),
            (-0.30f, -0.01f, 0.40f, 0.105f),
            (0.36f, 0.09f, -0.34f, 0.115f),
            (0.08f, 0.02f, -0.46f, 0.095f),
        ];
        Material rockMat = CreateVertexColorMaterial(roughness: 0.88f);
        for (int i = 0; i < chunks.Length; i++)
        {
            (float dx, float dy, float dz, float s) = chunks[i];
            float j = (((h >> (i * 3)) & 0x07) / 7.0f - 0.5f) * 0.08f;
            using var chunkSurf = new SurfaceTool();
            chunkSurf.Begin(Mesh.PrimitiveType.Triangles);
            AddFacetedCloudSphere(chunkSurf, Vector3.Zero, new Vector3(s, s * 0.78f, s * 0.90f), 1, rockLight, rockDark);
            cluster.AddChild(new MeshInstance3D
            {
                Name = $"AsteroidRock_{i}",
                Position = new Vector3(dx + j, dy, dz - j),
                Mesh = chunkSurf.Commit(),
                MaterialOverride = rockMat,
            });
        }

        root.AddChild(cluster);
        return root;
    }

    public static ArrayMesh CreateUvDiscMesh(float radius, int segments)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < segments; i++)
        {
            float a0 = MathF.Tau * i / segments;
            float a1 = MathF.Tau * ((i + 1) % segments) / segments;
            var uv0 = new Vector2(MathF.Cos(a0), MathF.Sin(a0));
            var uv1 = new Vector2(MathF.Cos(a1), MathF.Sin(a1));

            var v0 = Vector3.Zero;
            var v1 = new Vector3(uv0.X * radius, 0.0f, uv0.Y * radius);
            var v2 = new Vector3(uv1.X * radius, 0.0f, uv1.Y * radius);

            surface.SetNormal(Vector3.Up);
            surface.SetUV(Vector2.Zero);
            surface.AddVertex(v0);

            surface.SetNormal(Vector3.Up);
            surface.SetUV(uv1);
            surface.AddVertex(v2);

            surface.SetNormal(Vector3.Up);
            surface.SetUV(uv0);
            surface.AddVertex(v1);
        }

        return surface.Commit();
    }

    public static ArrayMesh CreateCenteredUvQuadMesh(
        Vector3 minBounds,
        Vector3 maxBounds,
        float y,
        Vector3 uvCenter,
        float uvRadius)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        float invR = uvRadius > 0.001f ? 1.0f / uvRadius : 1.0f;
        Vector2 ToUv(float x, float z) => new((x - uvCenter.X) * invR, (z - uvCenter.Z) * invR);

        var v0 = new Vector3(minBounds.X, y, minBounds.Z);
        var v1 = new Vector3(maxBounds.X, y, minBounds.Z);
        var v2 = new Vector3(maxBounds.X, y, maxBounds.Z);
        var v3 = new Vector3(minBounds.X, y, maxBounds.Z);

        AddUvQuad(
            surface,
            v0,
            v1,
            v2,
            v3,
            ToUv(v0.X, v0.Z),
            ToUv(v1.X, v1.Z),
            ToUv(v2.X, v2.Z),
            ToUv(v3.X, v3.Z),
            Colors.White);

        return surface.Commit();
    }

    public static void AddHyperlaneRibbonSegment(
        SurfaceTool surface,
        Vector3 start,
        Vector3 end,
        float halfWidth,
        Color tintWithPhase,
        float phaseIndex)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Vector3 delta = end - start;
        delta.Y = 0.0f;
        float len = delta.Length();
        if (len < 0.001f)
        {
            return;
        }

        Vector3 forward = delta / len;
        Vector3 right = new(-forward.Z, 0.0f, forward.X);

        Vector3 sL = start + (right * halfWidth);
        Vector3 sR = start - (right * halfWidth);
        Vector3 eR = end - (right * halfWidth);
        Vector3 eL = end + (right * halfWidth);

        float uStart = phaseIndex * 1.7f;
        float uEnd = uStart + len;

        AddUvQuad(
            surface,
            sR,
            eR,
            eL,
            sL,
            new Vector2(uStart, -1.0f),
            new Vector2(uEnd, -1.0f),
            new Vector2(uEnd, 1.0f),
            new Vector2(uStart, 1.0f),
            tintWithPhase);
    }

    public static void AddStarGlowQuad(
        SurfaceTool surface,
        Vector3 center,
        float halfSize,
        Color colorWithPhase)
    {
        ArgumentNullException.ThrowIfNull(surface);

        AddUvQuad(
            surface,
            new Vector3(center.X - halfSize, center.Y, center.Z - halfSize),
            new Vector3(center.X + halfSize, center.Y, center.Z - halfSize),
            new Vector3(center.X + halfSize, center.Y, center.Z + halfSize),
            new Vector3(center.X - halfSize, center.Y, center.Z + halfSize),
            new Vector2(-1.0f, -1.0f),
            new Vector2(1.0f, -1.0f),
            new Vector2(1.0f, 1.0f),
            new Vector2(-1.0f, 1.0f),
            colorWithPhase);
    }

    public static Node3D CreateGalaxyStarSystemNode(
        string name,
        Vector3 position,
        Color starAlbedo,
        float starEmissive,
        float radius,
        int seed)
    {
        var root = new Node3D { Name = name, Position = position };

        var starMat = new StandardMaterial3D
        {
            AlbedoColor = starAlbedo,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = starAlbedo,
            EmissionEnergyMultiplier = starEmissive,
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "StarCore",
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2.0f, Rings = 14, RadialSegments = 20 },
            MaterialOverride = starMat,
        });

        uint h = unchecked((uint)seed);
        int planetCount = 1 + (int)(h & 1u);
        Color[] planetPalette =
        [
            Color.FromHtml("#38BDF8"),
            Color.FromHtml("#34D399"),
            Color.FromHtml("#FBBF24"),
            Color.FromHtml("#FB7185"),
            Color.FromHtml("#A78BFA"),
        ];

        for (int p = 0; p < planetCount; p++)
        {
            float orbitRadius = p == 0 ? 0.46f : 0.66f;
            float dotRadius = p == 0 ? 0.068f : 0.052f;
            float startAngle = (((h >> (p * 8)) & 0xFF) / 255.0f) * MathF.Tau;
            Color pColor = planetPalette[(int)((h >> (p * 4 + 2)) % (uint)planetPalette.Length)];

            var pivot = new Node3D
            {
                Name = $"OrbitPivot_{p}",
                Rotation = new Vector3(0.0f, startAngle, 0.0f),
            };
            var planetMat = new StandardMaterial3D
            {
                AlbedoColor = pColor,
                Roughness = 0.45f,
                EmissionEnabled = true,
                Emission = pColor,
                EmissionEnergyMultiplier = 1.15f,
            };
            pivot.AddChild(new MeshInstance3D
            {
                Name = $"MiniPlanet_{p}",
                Position = new Vector3(orbitRadius, -0.06f, 0.0f),
                Mesh = new SphereMesh { Radius = dotRadius, Height = dotRadius * 2.0f, Rings = 8, RadialSegments = 12 },
                MaterialOverride = planetMat,
            });
            root.AddChild(pivot);
        }

        return root;
    }

    private static List<(Vector3 A, Vector3 B, Vector3 C)> BuildIcosphereTriangles(int subdivisions)
    {
        float t = (1.0f + MathF.Sqrt(5.0f)) * 0.5f;
        Vector3[] baseVerts =
        [
            new Vector3(-1, t, 0).Normalized(), new Vector3(1, t, 0).Normalized(),
            new Vector3(-1, -t, 0).Normalized(), new Vector3(1, -t, 0).Normalized(),
            new Vector3(0, -1, t).Normalized(), new Vector3(0, 1, t).Normalized(),
            new Vector3(0, -1, -t).Normalized(), new Vector3(0, 1, -t).Normalized(),
            new Vector3(t, 0, -1).Normalized(), new Vector3(t, 0, 1).Normalized(),
            new Vector3(-t, 0, -1).Normalized(), new Vector3(-t, 0, 1).Normalized(),
        ];

        var tris = new List<(Vector3 A, Vector3 B, Vector3 C)>
        {
            (baseVerts[0], baseVerts[11], baseVerts[5]),
            (baseVerts[0], baseVerts[5], baseVerts[1]),
            (baseVerts[0], baseVerts[1], baseVerts[7]),
            (baseVerts[0], baseVerts[7], baseVerts[10]),
            (baseVerts[0], baseVerts[10], baseVerts[11]),
            (baseVerts[1], baseVerts[5], baseVerts[9]),
            (baseVerts[5], baseVerts[11], baseVerts[4]),
            (baseVerts[11], baseVerts[10], baseVerts[2]),
            (baseVerts[10], baseVerts[7], baseVerts[6]),
            (baseVerts[7], baseVerts[1], baseVerts[8]),
            (baseVerts[3], baseVerts[9], baseVerts[4]),
            (baseVerts[3], baseVerts[4], baseVerts[2]),
            (baseVerts[3], baseVerts[2], baseVerts[6]),
            (baseVerts[3], baseVerts[6], baseVerts[8]),
            (baseVerts[3], baseVerts[8], baseVerts[9]),
            (baseVerts[4], baseVerts[9], baseVerts[5]),
            (baseVerts[2], baseVerts[4], baseVerts[11]),
            (baseVerts[6], baseVerts[2], baseVerts[10]),
            (baseVerts[8], baseVerts[6], baseVerts[7]),
            (baseVerts[9], baseVerts[8], baseVerts[1]),
        };

        for (int s = 0; s < subdivisions; s++)
        {
            var next = new List<(Vector3 A, Vector3 B, Vector3 C)>(tris.Count * 4);
            foreach ((Vector3 a, Vector3 b, Vector3 c) in tris)
            {
                Vector3 ab = (a + b).Normalized();
                Vector3 bc = (b + c).Normalized();
                Vector3 ca = (c + a).Normalized();
                next.Add((a, ab, ca));
                next.Add((b, bc, ab));
                next.Add((c, ca, bc));
                next.Add((ab, bc, ca));
            }

            tris = next;
        }

        return tris;
    }

    private static void AddBillowingCloudPuffs(SurfaceTool surface, Vector3 center, float baseY, int seed, bool inset)
    {
        uint hash = unchecked((uint)seed);
        float scale = inset ? 0.56f : 1.0f;
        float flipX = (hash & 1) == 0 ? 1.0f : -1.0f;
        float flipZ = (hash & 2) == 0 ? 1.0f : -1.0f;
        float jitterX = ((((hash >> 4) & 0x0F) / 15.0f) - 0.5f) * 0.28f * scale;
        float jitterZ = ((((hash >> 8) & 0x0F) / 15.0f) - 0.5f) * 0.28f * scale;

        Vector3 p1 = center + new Vector3((0.26f * flipX * scale) + jitterX, baseY - 0.04f, (-0.18f * flipZ * scale) + jitterZ);
        Color c1Side = GetCloudColor(p1.X, p1.Z, isHighlight: false);
        Color c1Top = GetCloudColor(p1.X, p1.Z, isHighlight: true);
        AddCloudDome(surface, p1, 0.72f * scale, 0.34f * scale, c1Side, c1Top);

        if (!inset)
        {
            Vector3 p2 = center + new Vector3((-0.34f * flipX) - (jitterX * 0.6f), baseY - 0.05f, (0.28f * flipZ) + (jitterZ * 0.6f));
            Color c2Side = GetCloudColor(p2.X, p2.Z, isHighlight: false);
            Color c2Top = GetCloudColor(p2.X, p2.Z, isHighlight: true);
            AddCloudDome(surface, p2, 0.62f, 0.28f, c2Side, c2Top);
        }
    }

    private static void AddCloudDome(
        SurfaceTool surface,
        Vector3 baseCenter,
        float radius,
        float height,
        Color lowerColor,
        Color crownColor)
    {
        const int sides = 7;
        float midY = baseCenter.Y + (height * 0.56f);
        float midRadius = radius * 0.66f;
        var apex = new Vector3(baseCenter.X, baseCenter.Y + height, baseCenter.Z);

        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;

            var b0 = new Vector3(baseCenter.X + (radius * MathF.Cos(a0)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a0)));
            var b1 = new Vector3(baseCenter.X + (radius * MathF.Cos(a1)), baseCenter.Y, baseCenter.Z + (radius * MathF.Sin(a1)));
            var m0 = new Vector3(baseCenter.X + (midRadius * MathF.Cos(a0)), midY, baseCenter.Z + (midRadius * MathF.Sin(a0)));
            var m1 = new Vector3(baseCenter.X + (midRadius * MathF.Cos(a1)), midY, baseCenter.Z + (midRadius * MathF.Sin(a1)));

            AddFlatQuad(surface, m1, m0, b0, b1, lowerColor);
            AddFlatTriangle(surface, m1, apex, m0, crownColor);
        }
    }

    public static void AddFlatDisc(SurfaceTool surface, Vector3 center, float radius, float y, int segments, Color color)
    {
        var centerVert = new Vector3(center.X, y, center.Z);
        for (int i = 0; i < segments; i++)
        {
            float a0 = MathF.Tau * i / segments;
            float a1 = MathF.Tau * ((i + 1) % segments) / segments;
            var p0 = new Vector3(center.X + (radius * MathF.Cos(a0)), y, center.Z + (radius * MathF.Sin(a0)));
            var p1 = new Vector3(center.X + (radius * MathF.Cos(a1)), y, center.Z + (radius * MathF.Sin(a1)));
            AddFlatTriangle(surface, centerVert, p0, p1, color);
        }
    }

    private static void AddGradientQuad(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector3 v3,
        Color c0,
        Color c1,
        Color c2,
        Color c3)
    {
        AddGradientTriangle(surface, v0, v1, v2, c0, c1, c2);
        AddGradientTriangle(surface, v0, v2, v3, c0, c2, c3);
    }

    private static void AddGradientTriangle(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Color c0,
        Color c1,
        Color c2)
    {
        Vector3 normal = (v2 - v0).Cross(v1 - v0);
        normal = normal.LengthSquared() > 0.000001f ? normal.Normalized() : Vector3.Up;

        surface.SetNormal(normal);
        surface.SetColor(c0);
        surface.AddVertex(v0);

        surface.SetNormal(normal);
        surface.SetColor(c1);
        surface.AddVertex(v1);

        surface.SetNormal(normal);
        surface.SetColor(c2);
        surface.AddVertex(v2);
    }

    private static Color AdjustColorLuminance(Color color, float delta) =>
        new(
            Math.Clamp(color.R + delta, 0.0f, 1.0f),
            Math.Clamp(color.G + delta, 0.0f, 1.0f),
            Math.Clamp(color.B + delta, 0.0f, 1.0f),
            color.A);

    private static uint NextHash(uint x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return x;
    }
}
