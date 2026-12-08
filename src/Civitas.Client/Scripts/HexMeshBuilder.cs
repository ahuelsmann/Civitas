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
    private static readonly Color CyanFaction = new(0.16f, 0.90f, 1.00f);
    private static readonly Color CyanDarkRim = new(0.06f, 0.38f, 0.48f);
    private static readonly Color WoodWarm = new(0.56f, 0.35f, 0.19f);
    private static readonly Color WoodDark = new(0.36f, 0.22f, 0.12f);
    private static readonly Color CreamLight = new(0.97f, 0.94f, 0.84f);
    private static readonly Color CreamShade = new(0.86f, 0.82f, 0.71f);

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
                (-0.46f, -0.14f, 0.42f, 0.16f),
                (0.46f, 0.16f, 0.44f, 0.17f),
            ]
            :
            [
                (-0.28f, -0.18f, 0.46f, 0.18f),
                (0.24f, -0.22f, 0.40f, 0.16f),
                (0.02f, 0.24f, 0.50f, 0.20f),
                (-0.22f, 0.22f, 0.36f, 0.15f),
            ];

        Color trunkColor = Color.FromHtml("#5C3A21");
        for (int i = 0; i < trees.Length; i++)
        {
            if (!leaveCenterCorridorClear && ((seed + i) & 0x3) == 3 && i == 3)
            {
                continue;
            }

            (float dx, float dz, float h, float r) = trees[i];
            float jitterX = (((seed >> (i * 2)) & 1) == 0 ? 1.0f : -1.0f) * 0.03f;
            float jitterZ = (((seed >> ((i * 2) + 1)) & 1) == 0 ? 1.0f : -1.0f) * 0.03f;
            Vector3 treeBase = tileTopCenter + new Vector3(dx + jitterX, 0.0f, dz + jitterZ);

            AddPrism(surface, treeBase, r * 0.24f, 0.10f, sides: 5, trunkColor, trunkColor);

            Color lowerGreen = i % 2 == 0
                ? Color.FromHtml("#1F5E22")
                : Color.FromHtml("#256B28");
            Color upperGreen = Color.FromHtml("#2E7D32");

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
        int seed)
    {
        ArgumentNullException.ThrowIfNull(solidCloudSurface);
        ArgumentNullException.ThrowIfNull(mistSurface);

        // World-space continuous height & color ensures zero seams between neighboring cloud hexes.
        float overlapRadius = radius * 1.045f;
        float centerY = GetCloudHeight(center.X, center.Z);
        Color centerColor = GetCloudColor(center.X, center.Z, isHighlight: false);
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
                Color wedgeColor = GetCloudColor((center.X + o0.X + o1.X) / 3.0f, (center.Z + o0.Z + o1.Z) / 3.0f, isHighlight: false);
                AddFlatTriangle(
                    solidCloudSurface,
                    centerVert,
                    new Vector3(o0.X, y0, o0.Z),
                    new Vector3(o1.X, y1, o1.Z),
                    wedgeColor);
            }

            AddBillowingCloudPuffs(solidCloudSurface, center, centerY, seed, inset: false);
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
                    ? cornerTerrainY[i] + 0.06f
                    : GetCloudHeight(center.X + outerOff0.X, center.Z + outerOff0.Z);
                float y1 = cornerRevealed[nextIdx]
                    ? cornerTerrainY[nextIdx] + 0.06f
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
                    Color edgeCol = GetCloudColor((i0.X + o0.X + o1.X) / 3.0f, (i0.Z + o0.Z + o1.Z) / 3.0f, isHighlight: false);
                    AddFlatQuad(solidCloudSurface, i1, i0, o0, o1, edgeCol);
                }
            }

            AddBillowingCloudPuffs(solidCloudSurface, center, centerY, seed, inset: true);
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
        float y = height + 0.045f;
        var mistColor = new Color(0.11f, 0.17f, 0.26f, 0.22f);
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

    public static void AddSeamlessCosmicNebulaTile(
        SurfaceTool nebulaSurface,
        SurfaceTool nebulaGlowSurface,
        Vector3 center,
        float radius,
        ReadOnlySpan<bool> edgeTouchesRevealed,
        int seed,
        Color deepColor,
        Color midColor,
        Color highlightColor)
    {
        ArgumentNullException.ThrowIfNull(nebulaSurface);
        ArgumentNullException.ThrowIfNull(nebulaGlowSurface);

        float overlapRadius = radius * 1.055f;
        float centerY = 0.08f + (0.04f * MathF.Sin((center.X * 0.55f) + (center.Z * 0.45f)));
        var centerVert = new Vector3(center.X, centerY, center.Z);

        Span<bool> cornerRevealed = stackalloc bool[6];
        bool touchesRevealed = false;
        for (int k = 0; k < 6; k++)
        {
            if (edgeTouchesRevealed[(k + 5) % 6] || edgeTouchesRevealed[k])
            {
                cornerRevealed[k] = true;
                touchesRevealed = true;
            }
        }

        if (!touchesRevealed)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, overlapRadius);
                Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, overlapRadius);
                AddFlatTriangle(
                    nebulaSurface,
                    centerVert,
                    new Vector3(o0.X, 0.06f, o0.Z),
                    new Vector3(o1.X, 0.06f, o1.Z),
                    deepColor);
            }

            // Soft layered purple nebula billows overlapping adjacent tiles
            uint hash = unchecked((uint)seed);
            float fx = (((hash & 0x0F) / 15.0f) - 0.5f) * 0.45f;
            float fz = ((((hash >> 4) & 0x0F) / 15.0f) - 0.5f) * 0.45f;
            AddCloudDome(nebulaGlowSurface, center + new Vector3(fx, 0.08f, fz), radius * 0.85f, 0.16f, midColor with { A = 0.58f }, highlightColor with { A = 0.45f });
        }
        else
        {
            const float innerRatio = 0.36f;
            for (int i = 0; i < 6; i++)
            {
                int nextIdx = (i + 1) % 6;
                Vector3 inner0 = center + HexGridLayout.GetCornerOffset(i, overlapRadius * innerRatio);
                Vector3 inner1 = center + HexGridLayout.GetCornerOffset(nextIdx, overlapRadius * innerRatio);
                Vector3 outer0 = center + HexGridLayout.GetCornerOffset(i, overlapRadius);
                Vector3 outer1 = center + HexGridLayout.GetCornerOffset(nextIdx, overlapRadius);

                var i0 = new Vector3(inner0.X, 0.06f, inner0.Z);
                var i1 = new Vector3(inner1.X, 0.06f, inner1.Z);
                var o0 = new Vector3(outer0.X, 0.01f, outer0.Z);
                var o1 = new Vector3(outer1.X, 0.01f, outer1.Z);

                AddFlatTriangle(nebulaGlowSurface, centerVert, i0, i1, midColor with { A = 0.72f });
                Color c0 = cornerRevealed[i] ? deepColor with { A = 0.0f } : deepColor with { A = 0.88f };
                Color c1 = cornerRevealed[nextIdx] ? deepColor with { A = 0.0f } : deepColor with { A = 0.88f };
                AddGradientQuad(nebulaGlowSurface, i1, i0, o0, o1, midColor with { A = 0.65f }, midColor with { A = 0.65f }, c0, c1);
            }
        }
    }

    public static void AddStarfield(
        SurfaceTool surface,
        Vector3 minBounds,
        Vector3 maxBounds,
        float y,
        int starCount,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(surface);

        uint state = unchecked((uint)seed) | 1u;
        float spanX = maxBounds.X - minBounds.X;
        float spanZ = maxBounds.Z - minBounds.Z;

        Color[] starPalette =
        [
            Color.FromHtml("#FFFFFF"),
            Color.FromHtml("#CFE6FF"),
            Color.FromHtml("#FFF1CF"),
            Color.FromHtml("#A5C8FF"),
            Color.FromHtml("#FFDFA6"),
        ];

        for (int i = 0; i < starCount; i++)
        {
            state = NextHash(state);
            float u = (state & 0xFFFF) / 65535.0f;
            state = NextHash(state);
            float v = (state & 0xFFFF) / 65535.0f;
            state = NextHash(state);
            float size = 0.032f + (((state & 0xFF) / 255.0f) * 0.065f);
            float brightness = 0.45f + ((((state >> 8) & 0xFF) / 255.0f) * 0.55f);
            Color baseCol = starPalette[(state >> 16) % (uint)starPalette.Length];
            Color col = new(baseCol.R * brightness, baseCol.G * brightness, baseCol.B * brightness, 0.95f);

            float sx = minBounds.X + (u * spanX);
            float sz = minBounds.Z + (v * spanZ);

            var n = new Vector3(sx, y, sz - size);
            var e = new Vector3(sx + size, y, sz);
            var s = new Vector3(sx, y, sz + size);
            var w = new Vector3(sx - size, y, sz);
            AddFlatQuad(surface, n, e, s, w, col);
        }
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

    public static void AddCosmicNebulaFogTile(
        SurfaceTool fogSurface,
        Vector3 center,
        float radius,
        float y,
        int seed,
        Color baseColor,
        Color puffColor)
    {
        ArgumentNullException.ThrowIfNull(fogSurface);

        AddHexCap(fogSurface, center, radius * 1.04f, y - 0.04f, y, baseColor, baseColor);
        float flip = (seed & 1) == 0 ? 1.0f : -1.0f;
        AddHexCap(fogSurface, center + new Vector3(0.16f * flip, 0.0f, 0.10f * flip), radius * 0.68f, y, y + 0.09f, puffColor, baseColor);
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

    private static Color GetCloudColor(float x, float z, bool isHighlight)
    {
        float wave = 0.5f + (0.5f * MathF.Sin((x * 0.55f) - (z * 0.48f)));
        Color baseTint = Color.FromHtml("#BACBE0");
        Color brightTint = isHighlight ? Color.FromHtml("#EDF3FA") : Color.FromHtml("#D6E3F2");
        return baseTint.Lerp(brightTint, wave);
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

    private static void AddFlatDisc(SurfaceTool surface, Vector3 center, float radius, float y, int segments, Color color)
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
