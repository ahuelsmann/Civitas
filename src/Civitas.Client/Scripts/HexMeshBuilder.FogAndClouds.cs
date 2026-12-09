using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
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

}
