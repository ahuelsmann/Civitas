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
        float tileBias = (((hash & 0x1F) / 31.0f) - 0.5f) * 0.024f;
        Color baseTop = ApplyTerrainVariantTint(AdjustColorLuminance(plateauColor, tileBias), variant, selfIsWater);

        // Compute deterministic periodic world-space coastal corner & midpoint contours (0 seams across tiles & E-W wrap).
        Span<Vector3> outerCorners = stackalloc Vector3[6];
        Span<Vector3> outerCornerNormals = stackalloc Vector3[6];
        Span<Vector3> cornerLandOutDirs = stackalloc Vector3[6];
        Span<float> cornerHeights = stackalloc float[6];
        Span<bool> cornerIsCoast = stackalloc bool[6];
        Span<Vector3> edgeMidpoints = stackalloc Vector3[6];
        Span<Vector3> edgeMidNormals = stackalloc Vector3[6];
        Span<float> edgeMidHeights = stackalloc float[6];
        Span<bool> edgeIsCoast = stackalloc bool[6];

        float centerSpacing = MathF.Sqrt(3.0f) * radius;
        float reliefAmp = terrain == TerrainKind.Hills ? 0.072f : 0.044f;

        for (int k = 0; k < 6; k++)
        {
            TerrainKind nPrev = neighborTerrains[(k + 5) % 6];
            TerrainKind nNext = neighborTerrains[k];
            bool prevWater = IsWaterTerrain(nPrev);
            bool nextWater = IsWaterTerrain(nNext);
            bool anyWater = selfIsWater || prevWater || nextWater;
            bool anyLand = !selfIsWater || !prevWater || !nextWater;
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

                // World-space symmetric direction from corner k toward water centers (identical on all 3 touching hexes).
                Vector3 seaVec = Vector3.Zero;
                if (selfIsWater)
                {
                    seaVec -= HexGridLayout.GetCornerOffset(k, 1.0f);
                }

                if (prevWater)
                {
                    seaVec += HexGridLayout.GetCornerOffset((k + 5) % 6, 1.0f);
                }

                if (nextWater)
                {
                    seaVec += HexGridLayout.GetCornerOffset((k + 1) % 6, 1.0f);
                }

                seaVec.Y = 0.0f;
                cornerLandOutDirs[k] = seaVec.LengthSquared() > 0.0001f ? -seaVec.Normalized() : Vector3.Zero;
            }

            if (selfIsWater)
            {
                cornerHeights[k] = plateauHeight;
                outerCornerNormals[k] = Vector3.Up;
            }
            else if (isCoastCorner)
            {
                // Extend coastal land edges cleanly beneath the 0.065 water plane to eliminate shoreline gaps.
                cornerHeights[k] = 0.044f;
                Vector3 seaHoriz = -cornerLandOutDirs[k] * 0.28f;
                outerCornerNormals[k] = (Vector3.Up + seaHoriz).Normalized();
            }
            else
            {
                float hPrev = neighborHeights[(k + 5) % 6];
                float hNext = neighborHeights[k];
                float sumH = plateauHeight;
                int countH = 1;
                if (!float.IsNaN(hPrev))
                {
                    sumH += hPrev;
                    countH++;
                }

                if (!float.IsNaN(hNext))
                {
                    sumH += hNext;
                    countH++;
                }

                float avgH = sumH / countH;
                float effPrev = float.IsNaN(hPrev) ? avgH : hPrev;
                float effNext = float.IsNaN(hNext) ? avgH : hNext;
                cornerHeights[k] = avgH + EvaluatePeriodicLandRelief(wx, wz, wrapPeriodX, 0.042f);

                Vector3 dPrev = HexGridLayout.GetEdgeMidpointOffset((HexDirection)((k + 5) % 6), 1.0f);
                Vector3 dNext = HexGridLayout.GetEdgeMidpointOffset((HexDirection)k, 1.0f);
                var pPrev = new Vector3(dPrev.X * centerSpacing, effPrev - plateauHeight, dPrev.Z * centerSpacing);
                var pNext = new Vector3(dNext.X * centerSpacing, effNext - plateauHeight, dNext.Z * centerSpacing);
                Vector3 macroN = pNext.Cross(pPrev);
                if (macroN.Y < 0.0f)
                {
                    macroN = -macroN;
                }

                macroN = macroN.LengthSquared() > 0.0001f ? macroN.Normalized() : Vector3.Up;
                (float dHx, float dHz) = EvaluatePeriodicLandReliefGradient(wx, wz, wrapPeriodX, 0.042f);
                Vector3 reliefN = new(-dHx, 1.0f, -dHz);
                outerCornerNormals[k] = (Vector3.Up.Lerp(macroN, 0.55f) + (reliefN - Vector3.Up)).Normalized();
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
                // Always orient displacement Land -> Water so adjacent land & water tiles match identically.
                if (selfIsWater)
                {
                    dir = -dir;
                }

                float bulge = EvaluatePeriodicEdgeWave(mx, mz, wrapPeriodX, radius * 0.165f);
                mx += dir.X * bulge;
                mz += dir.Z * bulge;
            }

            float my;
            if (selfIsWater)
            {
                my = plateauHeight;
                edgeMidNormals[i] = Vector3.Up;
            }
            else if (isCoastEdge)
            {
                my = 0.044f;
                Vector3 outward = HexGridLayout.GetEdgeMidpointOffset((HexDirection)i, 1.0f);
                Vector3 dir = new Vector3(outward.X, 0.0f, outward.Z).Normalized();
                edgeMidNormals[i] = (Vector3.Up + (dir * 0.28f)).Normalized();
            }
            else
            {
                my = ((c0.Y + c1.Y) * 0.5f) + EvaluatePeriodicLandRelief(mx, mz, wrapPeriodX, 0.018f);
                (float dHx, float dHz) = EvaluatePeriodicLandReliefGradient(mx, mz, wrapPeriodX, 0.018f);
                Vector3 avgCornerN = (outerCornerNormals[i] + outerCornerNormals[nextIdx]) * 0.5f;
                edgeMidNormals[i] = (avgCornerN + new Vector3(-dHx, 0.0f, -dHz)).Normalized();
            }

            edgeMidpoints[i] = new Vector3(mx, my, mz);
            edgeMidHeights[i] = my;
        }

        // Macro slope across the hex interior for smooth rolling hill/plateau continuity.
        float macroGradX = 0.0f;
        float macroGradZ = 0.0f;
        if (!selfIsWater)
        {
            for (int d = 0; d < 6; d++)
            {
                if (float.IsNaN(neighborHeights[d]))
                {
                    continue;
                }

                Vector3 dir = HexGridLayout.GetEdgeMidpointOffset((HexDirection)d, 1.0f);
                float dh = (neighborHeights[d] - plateauHeight) / centerSpacing;
                macroGradX += dir.X * dh;
                macroGradZ += dir.Z * dh;
            }

            macroGradX /= 3.0f;
            macroGradZ /= 3.0f;
        }

        // Inner ring at 0.54R with continuous smooth normals eliminating pie-slice facets.
        float centerRelief = selfIsWater
            ? (((hash >> 5) & 0x0F) / 15.0f - 0.5f) * 0.004f
            : EvaluatePeriodicLandRelief(center.X, center.Z, wrapPeriodX, reliefAmp);
        var innerCenter = new Vector3(center.X, plateauHeight + centerRelief, center.Z);
        Vector3 innerCenterNormal = Vector3.Up;
        if (!selfIsWater)
        {
            (float cDx, float cDz) = EvaluatePeriodicLandReliefGradient(center.X, center.Z, wrapPeriodX, reliefAmp);
            innerCenterNormal = new Vector3(-(cDx + (macroGradX * 0.45f)), 1.0f, -(cDz + (macroGradZ * 0.45f))).Normalized();
        }

        Span<Vector3> innerRing = stackalloc Vector3[6];
        Span<Vector3> innerRingNormals = stackalloc Vector3[6];
        for (int k = 0; k < 6; k++)
        {
            Vector3 inOff = HexGridLayout.GetCornerOffset(k, radius * 0.54f);
            float ix = center.X + inOff.X;
            float iz = center.Z + inOff.Z;
            float iy = selfIsWater
                ? plateauHeight + ((((hash >> (k * 2)) & 0x03) - 1.5f) * 0.002f)
                : plateauHeight + EvaluatePeriodicLandRelief(ix, iz, wrapPeriodX, reliefAmp * 0.92f);
            innerRing[k] = new Vector3(ix, iy, iz);

            if (selfIsWater)
            {
                innerRingNormals[k] = Vector3.Up;
            }
            else
            {
                (float iDx, float iDz) = EvaluatePeriodicLandReliefGradient(ix, iz, wrapPeriodX, reliefAmp * 0.92f);
                innerRingNormals[k] = new Vector3(-(iDx + (macroGradX * 0.35f)), 1.0f, -(iDz + (macroGradZ * 0.35f))).Normalized();
            }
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

        // Polar/desert/volcanic beaches stay warm sandstone or soft frost shore within HDR albedo headroom.
        Color shoreTop = terrain is TerrainKind.Snow or TerrainKind.Glacier
            ? Color.FromHtml("#B9BFC6")
            : terrain == TerrainKind.Tundra
                ? Color.FromHtml("#9DA79D")
                : skin.BeachSandTopColor;
        Color shoreSlope = terrain is TerrainKind.Snow or TerrainKind.Glacier
            ? Color.FromHtml("#9EA9B5")
            : terrain == TerrainKind.Tundra
                ? Color.FromHtml("#838D85")
                : skin.BeachSandSlopeColor;

        Color centerColor = selfIsWater
            ? baseTop
            : AdjustColorLuminance(baseTop, EvaluatePeriodicLandRelief(innerCenter.X, innerCenter.Z, wrapPeriodX, 0.016f));

        for (int i = 0; i < 6; i++)
        {
            int nextIdx = (i + 1) % 6;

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

                AddSmoothTriangle(
                    targetSurface,
                    innerCenter, i0, i1,
                    Vector3.Up, Vector3.Up, Vector3.Up,
                    cCenter with { A = sCenter },
                    cIn0 with { A = sIn0 },
                    cIn1 with { A = sIn1 });

                AddSmoothTriangle(
                    targetSurface,
                    i0, o0, m0,
                    Vector3.Up, Vector3.Up, Vector3.Up,
                    cIn0 with { A = sIn0 },
                    cO0 with { A = sO0 },
                    cM0 with { A = sM0 });
                AddSmoothTriangle(
                    targetSurface,
                    i0, m0, i1,
                    Vector3.Up, Vector3.Up, Vector3.Up,
                    cIn0 with { A = sIn0 },
                    cM0 with { A = sM0 },
                    cIn1 with { A = sIn1 });
                AddSmoothTriangle(
                    targetSurface,
                    i1, m0, o1,
                    Vector3.Up, Vector3.Up, Vector3.Up,
                    cIn1 with { A = sIn1 },
                    cM0 with { A = sM0 },
                    cO1 with { A = sO1 });

                // Extend coastal water apron horizontally beneath the rising sand beach slope (zero gaps at 32° pitch).
                if (edgeIsCoast[i])
                {
                    const float shoreOverlap = 0.085f;
                    Vector3 outward = HexGridLayout.GetEdgeMidpointOffset((HexDirection)i, 1.0f);
                    Vector3 edgeOutDir = new Vector3(outward.X, 0.0f, outward.Z).Normalized();
                    Vector3 o0Ext = o0 + (cornerLandOutDirs[i] * shoreOverlap);
                    Vector3 o1Ext = o1 + (cornerLandOutDirs[nextIdx] * shoreOverlap);
                    Vector3 m0Ext = m0 + (edgeOutDir * shoreOverlap);

                    Color col0 = cO0 with { A = sO0 };
                    Color colM = cM0 with { A = sM0 };
                    Color col1 = cO1 with { A = sO1 };

                    AddSmoothTriangle(targetSurface, o0, o0Ext, m0Ext, Vector3.Up, Vector3.Up, Vector3.Up, col0, col0, colM);
                    AddSmoothTriangle(targetSurface, o0, m0Ext, m0, Vector3.Up, Vector3.Up, Vector3.Up, col0, colM, colM);
                    AddSmoothTriangle(targetSurface, m0, m0Ext, o1Ext, Vector3.Up, Vector3.Up, Vector3.Up, colM, colM, col1);
                    AddSmoothTriangle(targetSurface, m0, o1Ext, o1, Vector3.Up, Vector3.Up, Vector3.Up, colM, col1, col1);
                }
            }
            else
            {
                Vector3 nCenter = innerCenterNormal;
                Vector3 ni0 = innerRingNormals[i];
                Vector3 ni1 = innerRingNormals[nextIdx];
                Vector3 no0 = outerCornerNormals[i];
                Vector3 no1 = outerCornerNormals[nextIdx];
                Vector3 nm0 = edgeMidNormals[i];

                Color ci0 = AdjustColorLuminance(baseTop, EvaluatePeriodicLandRelief(i0.X, i0.Z, wrapPeriodX, 0.016f));
                Color ci1 = AdjustColorLuminance(baseTop, EvaluatePeriodicLandRelief(i1.X, i1.Z, wrapPeriodX, 0.016f));
                Color co0 = AdjustColorLuminance(baseTop, EvaluatePeriodicLandRelief(o0.X, o0.Z, wrapPeriodX, 0.016f));
                Color co1 = AdjustColorLuminance(baseTop, EvaluatePeriodicLandRelief(o1.X, o1.Z, wrapPeriodX, 0.016f));
                Color cm0 = AdjustColorLuminance(baseTop, EvaluatePeriodicLandRelief(m0.X, m0.Z, wrapPeriodX, 0.016f));

                AddSmoothTriangle(targetSurface, innerCenter, i0, i1, nCenter, ni0, ni1, centerColor, ci0, ci1);

                if (edgeIsCoast[i] || cornerIsCoast[i] || cornerIsCoast[nextIdx])
                {
                    // Sculpt warm sandy beach terrace sloping smoothly beneath the water plane (zero gaps or color steps).
                    Vector3 b0 = cornerIsCoast[i] ? i0.Lerp(o0, 0.56f) with { Y = 0.135f } : o0;
                    Vector3 b1 = cornerIsCoast[nextIdx] ? i1.Lerp(o1, 0.56f) with { Y = 0.135f } : o1;
                    Vector3 iMid = (i0 + i1) * 0.5f;
                    Vector3 bm = edgeIsCoast[i] ? iMid.Lerp(m0, 0.56f) with { Y = 0.135f } : m0;

                    Vector3 nb0 = cornerIsCoast[i] ? ni0.Lerp(no0, 0.50f).Normalized() : no0;
                    Vector3 nb1 = cornerIsCoast[nextIdx] ? ni1.Lerp(no1, 0.50f).Normalized() : no1;
                    Vector3 nbm = edgeIsCoast[i] ? ((ni0 + ni1) * 0.5f).Lerp(nm0, 0.50f).Normalized() : nm0;

                    Color cb0 = cornerIsCoast[i] ? shoreTop : co0;
                    Color cb1 = cornerIsCoast[nextIdx] ? shoreTop : co1;
                    Color cbm = edgeIsCoast[i] ? shoreTop : cm0;

                    AddSmoothTriangle(targetSurface, i0, b0, bm, ni0, nb0, nbm, ci0, cb0, cbm);
                    AddSmoothTriangle(targetSurface, i0, bm, i1, ni0, nbm, ni1, ci0, cbm, ci1);
                    AddSmoothTriangle(targetSurface, i1, bm, b1, ni1, nbm, nb1, ci1, cbm, cb1);

                    if (cornerIsCoast[i])
                    {
                        AddSmoothTriangle(targetSurface, b0, o0, m0, nb0, no0, nm0, cb0, shoreSlope, edgeIsCoast[i] ? shoreSlope : cbm);
                    }

                    if (edgeIsCoast[i])
                    {
                        AddSmoothTriangle(targetSurface, b0, m0, bm, nb0, nm0, nbm, cb0, shoreSlope, cbm);
                        AddSmoothTriangle(targetSurface, bm, m0, o1, nbm, nm0, no1, cbm, shoreSlope, shoreSlope);
                    }

                    if (cornerIsCoast[nextIdx])
                    {
                        AddSmoothTriangle(targetSurface, bm, o1, b1, nbm, no1, nb1, edgeIsCoast[i] ? cbm : cm0, shoreSlope, cb1);
                    }
                }
                else
                {
                    AddSmoothTriangle(targetSurface, i0, o0, m0, ni0, no0, nm0, ci0, co0, cm0);
                    AddSmoothTriangle(targetSurface, i0, m0, i1, ni0, nm0, ni1, ci0, cm0, ci1);
                    AddSmoothTriangle(targetSurface, i1, m0, o1, ni1, nm0, no1, ci1, cm0, co1);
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

    private static (float DHx, float DHz) EvaluatePeriodicLandReliefGradient(float wx, float wz, float wrapPeriodX, float amplitude)
    {
        float kX = wrapPeriodX > 0.01f ? (MathF.Tau / wrapPeriodX) : 0.25f;
        float phaseX = wx * kX;
        float a = (phaseX * 6.0f) + (wz * 1.15f);
        float b = (phaseX * 11.0f) - (wz * 1.85f);

        float cosA = MathF.Cos(a);
        float sinB = MathF.Sin(b);
        float dHx = ((cosA * 6.0f * kX * 0.58f) - (sinB * 11.0f * kX * 0.42f)) * amplitude;
        float dHz = ((cosA * 1.15f * 0.58f) + (sinB * 1.85f * 0.42f)) * amplitude;
        return (dHx, dHz);
    }
}
