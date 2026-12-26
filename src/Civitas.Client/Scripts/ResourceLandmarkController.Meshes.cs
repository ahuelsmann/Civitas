using Godot;

namespace Civitas.Client;

internal sealed partial class ResourceLandmarkController
{
    private static bool TryGetNativePbrLandmarkMesh(ResourceLandmarkKind kind, out Mesh mesh)
    {
        string? nativeKey = kind switch
        {
            ResourceLandmarkKind.WheatStalk => "trellis_nordic_wheat",
            ResourceLandmarkKind.PastureCow => "trellis_nordic_cattle",
            ResourceLandmarkKind.PastureSheep => "trellis_nordic_sheep",
            ResourceLandmarkKind.ResourceDeer => "trellis_nordic_stag",
            ResourceLandmarkKind.IronOreSeam => "trellis_nordic_iron_ore",
            _ => null,
        };

        if (nativeKey is not null &&
            PropGlbMeshLibrary.TryGetNativePbrVariant(nativeKey, out Mesh nativeMesh) &&
            nativeMesh.GetSurfaceCount() > 0)
        {
            mesh = nativeMesh;
            return true;
        }

        mesh = null!;
        return false;
    }

    private static bool TryGetSculptedLandmarkMesh(ResourceLandmarkKind kind, out ArrayMesh mesh)
    {
        string? variantName = kind switch
        {
            ResourceLandmarkKind.PastureCow => "landmark_cow",
            ResourceLandmarkKind.PastureSheep => "landmark_sheep",
            ResourceLandmarkKind.PastureHorse => "landmark_horse",
            ResourceLandmarkKind.ResourceDeer => "landmark_deer",
            ResourceLandmarkKind.CoastalFish => "landmark_fish",
            ResourceLandmarkKind.CoastalShark => "landmark_shark",
            ResourceLandmarkKind.BreachingWhale => "landmark_whale",
            _ => null,
        };

        if (variantName is not null &&
            PropGlbMeshLibrary.TryGetVariant(variantName, out PropGlbMeshLibrary.PropMeshPair pair) &&
            pair.ShadedMesh.GetSurfaceCount() > 0)
        {
            mesh = pair.ShadedMesh;
            return true;
        }

        mesh = null!;
        return false;
    }

    private static ArrayMesh BuildLandmarkMesh(ResourceLandmarkKind kind)
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        switch (kind)
        {
            case ResourceLandmarkKind.WheatStalk:
                BuildWheatStalkClusterMesh(surf);
                break;
            case ResourceLandmarkKind.OasisPalm:
                BuildOasisPalmMesh(surf);
                break;
            case ResourceLandmarkKind.PastureCow:
                BuildPastureCowMesh(surf);
                break;
            case ResourceLandmarkKind.PastureSheep:
                BuildPastureSheepMesh(surf);
                break;
            case ResourceLandmarkKind.PastureHorse:
                BuildPastureHorseMesh(surf);
                break;
            case ResourceLandmarkKind.ResourceDeer:
                BuildResourceDeerMesh(surf);
                break;
            case ResourceLandmarkKind.CoastalFish:
                BuildCoastalFishMesh(surf);
                break;
            case ResourceLandmarkKind.CoastalShark:
                BuildCoastalSharkMesh(surf);
                break;
            case ResourceLandmarkKind.BreachingWhale:
                BuildBreachingWhaleMesh(surf);
                break;
            case ResourceLandmarkKind.DiscoveryMote:
                BuildDiscoveryMoteMesh(surf);
                break;
        }

        return surf.Commit();
    }

    private static void BuildWheatStalkClusterMesh(SurfaceTool surf)
    {
        Color stemWarm = Color.FromHtml("#7B6836");
        Color wheatGold = Color.FromHtml("#9E8342");
        Color wheatBright = Color.FromHtml("#B3974F");

        ReadOnlySpan<(float Ox, float Oz, float H)> stalks =
        [
            (0.0f, 0.0f, 0.30f),
            (-0.045f, 0.032f, 0.25f),
            (0.042f, -0.030f, 0.27f),
            (-0.025f, -0.042f, 0.23f),
        ];

        foreach ((float ox, float oz, float h) in stalks)
        {
            HexMeshBuilder.AddTaperedFrustum(surf, new Vector3(ox, 0.0f, oz), 0.011f, 0.007f, h * 0.78f, 5, stemWarm, stemWarm);
            HexMeshBuilder.AddCone(surf, new Vector3(ox, h * 0.68f, oz), 0.042f, h * 0.42f, 6, wheatGold);
            HexMeshBuilder.AddCone(surf, new Vector3(ox, h * 0.90f, oz), 0.024f, 0.06f, 5, wheatBright);
        }
    }

    private static void BuildOasisPalmMesh(SurfaceTool surf)
    {
        Color trunkLight = Color.FromHtml("#8A6848");
        Color trunkDark = Color.FromHtml("#634931");
        Color frondBright = Color.FromHtml("#658E4E");
        Color frondDeep = Color.FromHtml("#4A6E3C");
        Color coconut = Color.FromHtml("#5A3E28");

        const float height = 0.62f;
        const float leanX = 0.12f;
        const float leanZ = 0.07f;
        const int segments = 5;
        Vector3 prev = Vector3.Zero;
        float prevR = 0.036f;
        for (int s = 1; s <= segments; s++)
        {
            float t = s / (float)segments;
            float curve = t * t;
            Vector3 next = new(leanX * curve, height * t, leanZ * curve);
            float nextR = 0.036f * (1.0f - (t * 0.48f));
            HexMeshBuilder.AddTaperedFrustum(surf, prev, prevR, nextR, (next - prev).Length(), 7, trunkLight, trunkDark);
            prev = next;
            prevR = nextR;
        }

        HexMeshBuilder.AddFacetedCloudSphere(surf, prev + new Vector3(0.024f, -0.022f, 0.014f), new Vector3(0.024f, 0.022f, 0.024f), 1, coconut, trunkDark);
        HexMeshBuilder.AddFacetedCloudSphere(surf, prev + new Vector3(-0.022f, -0.026f, -0.014f), new Vector3(0.022f, 0.020f, 0.022f), 1, coconut, trunkDark);

        for (int f = 0; f < 7; f++)
        {
            float a = f * (MathF.Tau / 7.0f);
            float dx = MathF.Cos(a);
            float dz = MathF.Sin(a);
            float rx = -dz;
            float rz = dx;

            Vector3 mid1 = prev + new Vector3(dx * 0.10f, 0.07f, dz * 0.10f);
            Vector3 mid2 = prev + new Vector3(dx * 0.21f, 0.02f, dz * 0.21f);
            Vector3 tip = prev + new Vector3(dx * 0.29f, -0.07f, dz * 0.29f);
            Vector3 s1L = mid1 + new Vector3(rx * 0.054f, -0.008f, rz * 0.054f);
            Vector3 s1R = mid1 - new Vector3(rx * 0.054f, 0.008f, rz * 0.054f);
            Vector3 s2L = mid2 + new Vector3(rx * 0.036f, -0.014f, rz * 0.036f);
            Vector3 s2R = mid2 - new Vector3(rx * 0.036f, 0.014f, rz * 0.036f);

            Color frondColor = (f & 1) == 0 ? frondBright : frondDeep;
            AddFlatTriangle(surf, prev, mid1, s1L, frondColor);
            AddFlatTriangle(surf, prev, s1R, mid1, frondColor);
            AddFlatTriangle(surf, mid1, mid2, s2L, frondColor);
            AddFlatTriangle(surf, mid1, s2L, s1L, frondColor);
            AddFlatTriangle(surf, mid1, s1R, s2R, frondColor);
            AddFlatTriangle(surf, mid1, s2R, mid2, frondColor);
            AddFlatTriangle(surf, mid2, tip, s2L, frondColor);
            AddFlatTriangle(surf, mid2, s2R, tip, frondColor);
        }
    }

    private static void BuildPastureCowMesh(SurfaceTool surf)
    {
        Color coatWhite = Color.FromHtml("#EAE3D2");
        Color coatBrown = Color.FromHtml("#6E4228");
        Color horn = Color.FromHtml("#C9BA9B");

        ReadOnlySpan<(float X, float Z)> legs = [(-0.062f, -0.034f), (0.056f, -0.034f), (-0.062f, 0.034f), (0.056f, 0.034f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.030f, lz), new Vector3(0.024f, 0.060f, 0.024f), coatBrown, coatBrown);
        }

        // Broad barrel body + distinct dark shoulder/hip patch (facing +X).
        HexMeshBuilder.AddBox(surf, new Vector3(-0.008f, 0.088f, 0.0f), new Vector3(0.185f, 0.095f, 0.102f), coatWhite, coatBrown);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.025f, 0.096f, 0.0f), new Vector3(0.075f, 0.082f, 0.106f), coatBrown, coatBrown);
        // Neck & head + horns along +X.
        HexMeshBuilder.AddBox(surf, new Vector3(0.105f, 0.118f, 0.0f), new Vector3(0.075f, 0.072f, 0.074f), coatBrown, coatWhite);
        HexMeshBuilder.AddBox(surf, new Vector3(0.100f, 0.158f, -0.036f), new Vector3(0.018f, 0.024f, 0.018f), horn, horn);
        HexMeshBuilder.AddBox(surf, new Vector3(0.100f, 0.158f, 0.036f), new Vector3(0.018f, 0.024f, 0.018f), horn, horn);
        // Tail at -X.
        HexMeshBuilder.AddBox(surf, new Vector3(-0.108f, 0.082f, 0.0f), new Vector3(0.024f, 0.052f, 0.016f), coatBrown, coatBrown);
    }

    private static void BuildPastureSheepMesh(SurfaceTool surf)
    {
        Color woolTop = Color.FromHtml("#F2EFE6");
        Color woolSide = Color.FromHtml("#D6D0C4");
        Color faceDark = Color.FromHtml("#3C352E");

        ReadOnlySpan<(float X, float Z)> legs = [(-0.038f, -0.022f), (0.036f, -0.022f), (-0.038f, 0.022f), (0.036f, 0.022f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.020f, lz), new Vector3(0.016f, 0.040f, 0.016f), faceDark, faceDark);
        }

        // Fluffy rounded fleece + dark head facing +X.
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(-0.005f, 0.068f, 0.0f), new Vector3(0.075f, 0.052f, 0.058f), 1, woolTop, woolSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.074f, 0.086f, 0.0f), new Vector3(0.046f, 0.040f, 0.040f), faceDark, faceDark);
    }

    private static void BuildPastureHorseMesh(SurfaceTool surf)
    {
        Color coat = Color.FromHtml("#844C2B");
        Color shade = Color.FromHtml("#5E341C");
        Color mane = Color.FromHtml("#2B2018");

        ReadOnlySpan<(float X, float Z)> legs = [(-0.064f, -0.026f), (0.060f, -0.026f), (-0.064f, 0.026f), (0.060f, 0.026f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.038f, lz), new Vector3(0.020f, 0.076f, 0.020f), coat, shade);
        }

        // Sleek muscular torso, arched neck, head facing +X, flowing tail at -X.
        HexMeshBuilder.AddBox(surf, new Vector3(-0.004f, 0.098f, 0.0f), new Vector3(0.185f, 0.078f, 0.074f), coat, shade);
        HexMeshBuilder.AddBox(surf, new Vector3(0.090f, 0.146f, 0.0f), new Vector3(0.056f, 0.082f, 0.050f), coat, mane);
        HexMeshBuilder.AddBox(surf, new Vector3(0.128f, 0.178f, 0.0f), new Vector3(0.072f, 0.044f, 0.046f), coat, mane);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.105f, 0.096f, 0.0f), new Vector3(0.046f, 0.072f, 0.026f), mane, mane);
    }

    private static void BuildResourceDeerMesh(SurfaceTool surf)
    {
        Color russet = Color.FromHtml("#9A653D");
        Color belly = Color.FromHtml("#CAB69A");
        Color antler = Color.FromHtml("#D8CAAE");

        ReadOnlySpan<(float X, float Z)> legs = [(-0.052f, -0.022f), (0.048f, -0.022f), (-0.052f, 0.022f), (0.048f, 0.022f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.034f, lz), new Vector3(0.016f, 0.068f, 0.016f), russet, belly);
        }

        HexMeshBuilder.AddBox(surf, new Vector3(-0.004f, 0.086f, 0.0f), new Vector3(0.155f, 0.066f, 0.062f), russet, belly);
        HexMeshBuilder.AddBox(surf, new Vector3(0.078f, 0.132f, 0.0f), new Vector3(0.044f, 0.068f, 0.042f), russet, russet);
        HexMeshBuilder.AddBox(surf, new Vector3(0.104f, 0.158f, 0.0f), new Vector3(0.052f, 0.036f, 0.038f), russet, belly);
        // Antlers along +X head.
        HexMeshBuilder.AddBox(surf, new Vector3(0.088f, 0.194f, -0.026f), new Vector3(0.022f, 0.052f, 0.014f), antler, antler);
        HexMeshBuilder.AddBox(surf, new Vector3(0.088f, 0.194f, 0.026f), new Vector3(0.022f, 0.052f, 0.014f), antler, antler);
        HexMeshBuilder.AddBox(surf, new Vector3(0.095f, 0.212f, -0.034f), new Vector3(0.018f, 0.014f, 0.024f), antler, antler);
        HexMeshBuilder.AddBox(surf, new Vector3(0.095f, 0.212f, 0.034f), new Vector3(0.018f, 0.014f, 0.024f), antler, antler);
    }

    private static void BuildCoastalFishMesh(SurfaceTool surf)
    {
        Color fishTop = Color.FromHtml("#3A7CA0");
        Color fishSilver = Color.FromHtml("#CAD8E3");
        Color finGold = Color.FromHtml("#D6A84E");

        // Sleek fish facing +X with tail fin at -X.
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.01f, 0.0f, 0.0f), new Vector3(0.075f, 0.032f, 0.026f), 1, fishTop, fishSilver);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.075f, 0.005f, 0.0f), new Vector3(0.038f, 0.056f, 0.014f), finGold, fishTop);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.030f, 0.0f), new Vector3(0.040f, 0.022f, 0.010f), finGold, fishTop);
    }

    private static void BuildCoastalSharkMesh(SurfaceTool surf)
    {
        Color finDark = Color.FromHtml("#394654");
        Color finEdge = Color.FromHtml("#738496");
        Color wakeSoft = Color.FromHtml("#6FA8BF");

        // Swept dorsal fin + tail fin facing +X.
        var fFront = new Vector3(0.09f, 0.0f, 0.0f);
        var fBack = new Vector3(-0.08f, 0.0f, 0.0f);
        var fTip = new Vector3(-0.06f, 0.18f, 0.0f);
        var fLeft = new Vector3(0.0f, 0.0f, -0.024f);
        var fRight = new Vector3(0.0f, 0.0f, 0.024f);

        AddFlatTriangle(surf, fFront, fTip, fLeft, finDark);
        AddFlatTriangle(surf, fFront, fRight, fTip, finEdge);
        AddFlatTriangle(surf, fLeft, fTip, fBack, finDark);
        AddFlatTriangle(surf, fBack, fTip, fRight, finEdge);

        HexMeshBuilder.AddCone(surf, new Vector3(-0.18f, 0.0f, 0.0f), 0.026f, 0.095f, 4, finDark);
        HexMeshBuilder.AddRibbonSegment(surf, new Vector3(0.08f, 0.006f, 0.0f), new Vector3(-0.20f, 0.004f, -0.09f), 0.014f, 0.003f, wakeSoft, wakeSoft);
        HexMeshBuilder.AddRibbonSegment(surf, new Vector3(0.08f, 0.006f, 0.0f), new Vector3(-0.20f, 0.004f, 0.09f), 0.014f, 0.003f, wakeSoft, wakeSoft);
    }

    private static void BuildBreachingWhaleMesh(SurfaceTool surf)
    {
        Color whaleBack = Color.FromHtml("#284B70");
        Color whaleMid = Color.FromHtml("#3E6B94");
        Color whaleBelly = Color.FromHtml("#A8C0D4");
        Color mistSoft = Color.FromHtml("#CDE0EC");

        // Prominent arched whale facing +X with broad horizontal flukes at -X and blowhole spout.
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.04f, 0.075f, 0.0f), new Vector3(0.25f, 0.105f, 0.12f), 2, whaleBack, whaleBelly);
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(0.23f, 0.055f, 0.0f), new Vector3(0.125f, 0.082f, 0.10f), 1, whaleMid, whaleBelly);
        HexMeshBuilder.AddFacetedCloudSphere(surf, new Vector3(-0.18f, 0.080f, 0.0f), new Vector3(0.125f, 0.055f, 0.058f), 1, whaleBack, whaleMid);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.30f, 0.135f, -0.068f), new Vector3(0.082f, 0.022f, 0.115f), whaleBack, whaleMid);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.30f, 0.135f, 0.068f), new Vector3(0.082f, 0.022f, 0.115f), whaleBack, whaleMid);

        // Blowhole mist plume.
        HexMeshBuilder.AddCone(surf, new Vector3(0.18f, 0.16f, 0.0f), 0.024f, 0.14f, 5, mistSoft);
        HexMeshBuilder.AddCone(surf, new Vector3(0.20f, 0.22f, 0.0f), 0.042f, 0.09f, 5, mistSoft);
    }

    private static void BuildDiscoveryMoteMesh(SurfaceTool surf)
    {
        Color moteGold = new(0.98f, 0.84f, 0.36f, 0.85f);
        Color moteCyan = new(0.45f, 0.92f, 0.96f, 0.72f);

        HexMeshBuilder.AddCone(surf, new Vector3(0.0f, 0.0f, 0.0f), 0.026f, 0.042f, 4, moteGold);
        HexMeshBuilder.AddCone(surf, new Vector3(0.0f, -0.032f, 0.0f), 0.022f, 0.032f, 4, moteCyan);
    }

    private static void AddFlatTriangle(SurfaceTool surf, Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        Vector3 n = (c - a).Cross(b - a);
        n = n.LengthSquared() > 1e-6f ? n.Normalized() : Vector3.Up;
        HexMeshBuilder.AddSmoothTriangle(surf, a, b, c, n, n, n, color, color, color);
    }
}
