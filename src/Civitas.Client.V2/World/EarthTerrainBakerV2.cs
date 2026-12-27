using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client.V2.World;

internal static class EarthTerrainBakerV2
{
    private const float Sqrt3 = 1.7320508f;

    public static void BakeContinuousEarthHeightAndBiomes(
        int gridW,
        int gridH,
        int heightmapWidth,
        int heightmapHeight,
        float hexRadius,
        float waterLevel,
        float worldMinX,
        float worldMaxX,
        float worldMinZ,
        float worldMaxZ,
        Vector2 initialStartXZ,
        TerrainKind[] tileTerrains,
        bool[] riverTiles,
        float[] heights,
        Color[] biomeWeights0,
        Color[] biomeWeights1)
    {
        for (int gz = 0; gz < heightmapHeight; gz++)
        {
            float v = gz / (float)(heightmapHeight - 1);
            float z = Mathf.Lerp(worldMinZ, worldMaxZ, v);

            for (int gx = 0; gx < heightmapWidth; gx++)
            {
                float u = gx / (float)(heightmapWidth - 1);
                float x = Mathf.Lerp(worldMinX, worldMaxX, u);

                // Organic domain warp breaks hexagonal silhouettes into natural continents & coastlines
                float warpX = (Fbm((x * 0.085f) + 3.1f, (z * 0.085f) - 1.7f) - 0.5f) * 1.45f;
                float warpZ = (Fbm((x * 0.085f) - 5.4f, (z * 0.085f) + 4.2f) - 0.5f) * 1.45f;
                float wx = x + warpX;
                float wz = z + warpZ;

                float approxRowF = (wz / (hexRadius * 1.5f)) + ((gridH - 1) * 0.5f);
                int centerRow = (int)MathF.Round(approxRowF);
                float xShift = (centerRow & 1) * 0.5f;
                float approxColF = (wx / (hexRadius * Sqrt3)) + ((gridW - 1) * 0.5f) - xShift;
                int centerCol = (int)MathF.Round(approxColF);

                float weightSum = 0f;
                float elevSum = 0f;
                float grassW = 0f;
                float plainsW = 0f;
                float desertW = 0f;
                float snowW = 0f;
                float dirtW = 0f;
                float forestTintW = 0f;
                float riverW = 0f;

                float invSigmaSq = 1.0f / (hexRadius * hexRadius * 1.45f);

                for (int dr = -2; dr <= 2; dr++)
                {
                    int r = Math.Clamp(centerRow + dr, 0, gridH - 1);
                    for (int dc = -2; dc <= 2; dc++)
                    {
                        int c = centerCol + dc;
                        if (c < 0 || c >= gridW)
                        {
                            Vector2 edgeCenter = OffsetToWorldXZ(gridW, gridH, hexRadius, (c, r));
                            float dSqEdge = ((wx - edgeCenter.X) * (wx - edgeCenter.X)) + ((wz - edgeCenter.Y) * (wz - edgeCenter.Y));
                            float wEdge = MathF.Exp(-dSqEdge * invSigmaSq);
                            elevSum += -1.55f * wEdge;
                            dirtW += 0.25f * wEdge;
                            weightSum += wEdge;
                            continue;
                        }

                        Vector2 hCenter = OffsetToWorldXZ(gridW, gridH, hexRadius, (c, r));
                        float dx = wx - hCenter.X;
                        float dz = wz - hCenter.Y;
                        float dSq = (dx * dx) + (dz * dz);
                        float wt = MathF.Exp(-dSq * invSigmaSq);

                        int tileIdx = (r * gridW) + c;
                        TerrainKind tk = tileTerrains[tileIdx];
                        bool isRiver = riverTiles[tileIdx];

                        elevSum += GetBaseElevation(tk, x, z) * wt;
                        AccumulateBiomeWeights(tk, wt, ref grassW, ref plainsW, ref desertW, ref snowW, ref dirtW, ref forestTintW);
                        if (isRiver && !tk.IsWaterTerrain())
                        {
                            riverW += wt;
                        }

                        weightSum += wt;
                    }
                }

                float invSum = weightSum > 0.0001f ? 1.0f / weightSum : 1.0f;
                float hVal = elevSum * invSum;

                if (hVal > waterLevel + 0.05f)
                {
                    float detail = (Fbm((x * 0.19f) + 11.2f, (z * 0.19f) - 7.8f) - 0.5f) * 0.42f;
                    hVal += detail;
                }

                float riverMask = Mathf.Clamp(riverW * invSum, 0f, 1f);
                if (riverMask > 0.28f && hVal > waterLevel - 0.15f && hVal < 3.6f)
                {
                    float carve = Smoothstep(0.28f, 0.72f, riverMask);
                    hVal = Mathf.Lerp(hVal, waterLevel - 0.22f, carve * 0.72f);
                }

                // Gentle sunlit plateau around the starting Settler tile so camp & family sit cleanly
                float startDist = new Vector2(x - initialStartXZ.X, z - initialStartXZ.Y).Length();
                if (startDist < 4.2f)
                {
                    float flatT = 1.0f - Smoothstep(1.6f, 4.2f, startDist);
                    hVal = Mathf.Lerp(hVal, 1.18f, flatT * 0.85f);
                    dirtW += flatT * weightSum * 0.28f;
                }

                int idx = (gz * heightmapWidth) + gx;
                heights[idx] = hVal;

                float g = grassW * invSum;
                float p = plainsW * invSum;
                float d = desertW * invSum;
                float s = snowW * invSum;
                float dt = Mathf.Clamp(dirtW * invSum, 0f, 1f);
                float ft = Mathf.Clamp(forestTintW * invSum, 0f, 1f);

                float mainSum = g + p + d + s;
                if (mainSum < 0.0001f)
                {
                    g = 1f;
                    mainSum = 1f;
                }

                biomeWeights0[idx] = new Color(g / mainSum, p / mainSum, d / mainSum, s / mainSum);
                biomeWeights1[idx] = new Color(dt, ft, riverMask, 1f);
            }
        }
    }

    public static Image BuildFogImage(
        int gridW,
        int gridH,
        float hexRadius,
        float worldMinX,
        float worldMaxX,
        float worldMinZ,
        float worldMaxZ,
        ReadOnlySpan<VisibilityState> fogStates)
    {
        int imgW = gridW * 2;
        int imgH = gridH * 2;
        var img = Image.CreateEmpty(imgW, imgH, false, Image.Format.R8);

        for (int gz = 0; gz < imgH; gz++)
        {
            float v = gz / (float)(imgH - 1);
            float z = Mathf.Lerp(worldMinZ, worldMaxZ, v);
            for (int gx = 0; gx < imgW; gx++)
            {
                float u = gx / (float)(imgW - 1);
                float x = Mathf.Lerp(worldMinX, worldMaxX, u);

                float vis = SampleSmoothVisibility(x, z, gridW, gridH, hexRadius, fogStates);
                img.SetPixel(gx, gz, new Color(vis, vis, vis, 1f));
            }
        }

        return img;
    }

    public static Vector2 OffsetToWorldXZ(int gridW, int gridH, float hexRadius, (int Col, int Row) offset)
    {
        float xOffset = (offset.Row & 1) * 0.5f;
        float x = hexRadius * Sqrt3 * ((offset.Col - ((gridW - 1) * 0.5f)) + xOffset);
        float z = hexRadius * 1.5f * (offset.Row - ((gridH - 1) * 0.5f));
        return new Vector2(x, z);
    }

    private static float GetBaseElevation(TerrainKind tk, float x, float z)
    {
        float ridge = Fbm((x * 0.24f) + 5.7f, (z * 0.24f) - 3.3f);
        return tk switch
        {
            TerrainKind.Ocean => -1.60f,
            TerrainKind.Coast => -0.34f,
            TerrainKind.CoralReef => -0.22f,
            TerrainKind.Marsh => 0.62f,
            TerrainKind.Grassland => 1.05f + (ridge * 0.26f),
            TerrainKind.Plains => 1.08f + (ridge * 0.24f),
            TerrainKind.Oasis => 0.96f,
            TerrainKind.Forest => 1.22f + (ridge * 0.34f),
            TerrainKind.Jungle => 1.16f + (ridge * 0.30f),
            TerrainKind.Desert => 1.02f + (ridge * 0.25f),
            TerrainKind.DesertDunes => 1.45f + (ridge * 0.65f),
            TerrainKind.Tundra => 1.18f + (ridge * 0.32f),
            TerrainKind.Snow => 1.35f + (ridge * 0.42f),
            TerrainKind.Hills => 2.75f + (ridge * 1.15f),
            TerrainKind.Glacier => 3.85f + (ridge * 1.40f),
            TerrainKind.Mountain => 6.40f + (ridge * 3.10f),
            TerrainKind.Volcano => 7.20f + (ridge * 2.80f),
            _ => 1.05f,
        };
    }

    private static void AccumulateBiomeWeights(
        TerrainKind tk,
        float w,
        ref float grass,
        ref float plains,
        ref float desert,
        ref float snow,
        ref float dirt,
        ref float forestTint)
    {
        switch (tk)
        {
            case TerrainKind.Grassland:
            case TerrainKind.Oasis:
                grass += w;
                break;
            case TerrainKind.Forest:
            case TerrainKind.Jungle:
                grass += w;
                forestTint += w * 0.95f;
                break;
            case TerrainKind.Marsh:
                grass += w * 0.65f;
                plains += w * 0.35f;
                forestTint += w * 0.45f;
                break;
            case TerrainKind.Plains:
                plains += w;
                break;
            case TerrainKind.Hills:
                plains += w * 0.55f;
                grass += w * 0.45f;
                dirt += w * 0.22f;
                break;
            case TerrainKind.Desert:
            case TerrainKind.DesertDunes:
                desert += w;
                break;
            case TerrainKind.Tundra:
                snow += w * 0.52f;
                plains += w * 0.48f;
                break;
            case TerrainKind.Snow:
            case TerrainKind.Glacier:
                snow += w;
                break;
            case TerrainKind.Mountain:
            case TerrainKind.Volcano:
                snow += w * 0.45f;
                dirt += w * 0.35f;
                grass += w * 0.20f;
                break;
            case TerrainKind.Coast:
            case TerrainKind.CoralReef:
            case TerrainKind.Ocean:
                desert += w * 0.40f;
                dirt += w * 0.60f;
                break;
        }
    }

    private static float SampleSmoothVisibility(
        float x,
        float z,
        int gridW,
        int gridH,
        float hexRadius,
        ReadOnlySpan<VisibilityState> states)
    {
        float approxRowF = (z / (hexRadius * 1.5f)) + ((gridH - 1) * 0.5f);
        int centerRow = (int)MathF.Round(approxRowF);
        float xShift = (centerRow & 1) * 0.5f;
        float approxColF = (x / (hexRadius * Sqrt3)) + ((gridW - 1) * 0.5f) - xShift;
        int centerCol = (int)MathF.Round(approxColF);

        float sum = 0f;
        float wSum = 0f;
        float invSigmaSq = 1.0f / (hexRadius * hexRadius * 2.15f);

        for (int dr = -2; dr <= 2; dr++)
        {
            int r = Math.Clamp(centerRow + dr, 0, gridH - 1);
            for (int dc = -2; dc <= 2; dc++)
            {
                int c = Math.Clamp(centerCol + dc, 0, gridW - 1);
                Vector2 hc = OffsetToWorldXZ(gridW, gridH, hexRadius, (c, r));
                float dSq = ((x - hc.X) * (x - hc.X)) + ((z - hc.Y) * (z - hc.Y));
                float wt = MathF.Exp(-dSq * invSigmaSq);

                VisibilityState st = states[(r * gridW) + c];
                float v = st switch
                {
                    VisibilityState.Visible => 1.0f,
                    VisibilityState.Explored => 0.52f,
                    _ => 0.0f,
                };
                sum += v * wt;
                wSum += wt;
            }
        }

        return wSum > 0.0001f ? sum / wSum : 0.0f;
    }

    private static float Smoothstep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    private static float Fbm(float x, float z)
    {
        float v = 0f;
        v += 0.56f * ValueNoise(x, z);
        v += 0.29f * ValueNoise((x * 2.03f) + 17.1f, (z * 2.03f) - 9.4f);
        v += 0.15f * ValueNoise((x * 4.11f) - 6.3f, (z * 4.11f) + 21.8f);
        return v;
    }

    private static float ValueNoise(float x, float z)
    {
        int ix = (int)MathF.Floor(x);
        int iz = (int)MathF.Floor(z);
        float fx = x - ix;
        float fz = z - iz;
        fx = fx * fx * (3f - (2f * fx));
        fz = fz * fz * (3f - (2f * fz));

        float a = Hash(ix, iz);
        float b = Hash(ix + 1, iz);
        float c = Hash(ix, iz + 1);
        float d = Hash(ix + 1, iz + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
    }

    private static float Hash(int x, int z)
    {
        uint h = (uint)((x * 374761393) + (z * 668265263));
        h = (h ^ (h >> 13)) * 1274126177u;
        return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777216f;
    }
}
