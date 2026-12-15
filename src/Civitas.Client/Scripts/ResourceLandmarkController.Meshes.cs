using Godot;

namespace Civitas.Client;

internal sealed partial class ResourceLandmarkController
{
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
        Color stemWarm = Color.FromHtml("#BA953C");
        Color wheatGold = Color.FromHtml("#E7C04B");
        Color wheatBright = Color.FromHtml("#F4D468");

        ReadOnlySpan<(float Ox, float Oz, float H)> stalks =
        [
            (0.0f, 0.0f, 0.30f),
            (-0.045f, 0.032f, 0.25f),
            (0.042f, -0.030f, 0.27f),
            (-0.025f, -0.042f, 0.23f),
        ];

        foreach ((float ox, float oz, float h) in stalks)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(ox, h * 0.38f, oz), new Vector3(0.018f, h * 0.76f, 0.018f), stemWarm, stemWarm);
            HexMeshBuilder.AddCone(surf, new Vector3(ox, h * 0.68f, oz), 0.042f, h * 0.42f, 5, wheatGold);
            HexMeshBuilder.AddBox(surf, new Vector3(ox, h * 0.94f, oz), new Vector3(0.032f, 0.06f, 0.032f), wheatBright, wheatGold);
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
        const int segments = 4;
        Vector3 prev = Vector3.Zero;
        for (int s = 1; s <= segments; s++)
        {
            float t = s / (float)segments;
            float curve = t * t;
            Vector3 next = new(leanX * curve, height * t, leanZ * curve);
            Vector3 mid = (prev + next) * 0.5f;
            float thick = MathF.Max(0.024f, 0.048f * (1.0f - (t * 0.45f)));
            HexMeshBuilder.AddBox(surf, mid, new Vector3(thick, (height / segments) * 1.12f, thick), trunkLight, trunkDark);
            prev = next;
        }

        HexMeshBuilder.AddBox(surf, prev + new Vector3(0.028f, -0.026f, 0.016f), new Vector3(0.044f, 0.044f, 0.044f), coconut, coconut);
        HexMeshBuilder.AddBox(surf, prev + new Vector3(-0.024f, -0.030f, -0.016f), new Vector3(0.040f, 0.040f, 0.040f), coconut, coconut);

        for (int f = 0; f < 5; f++)
        {
            float a = f * (MathF.Tau / 5.0f);
            float dx = MathF.Cos(a);
            float dz = MathF.Sin(a);
            float rx = -dz;
            float rz = dx;

            Vector3 tip = prev + new Vector3(dx * 0.27f, -0.04f, dz * 0.27f);
            Vector3 arch = prev + new Vector3(dx * 0.14f, 0.08f, dz * 0.14f);
            Vector3 sideL = arch + new Vector3(rx * 0.072f, -0.01f, rz * 0.072f);
            Vector3 sideR = arch - new Vector3(rx * 0.072f, 0.01f, rz * 0.072f);

            Color frondColor = (f & 1) == 0 ? frondBright : frondDeep;
            AddFlatTriangle(surf, prev, tip, sideL, frondColor);
            AddFlatTriangle(surf, prev, sideR, tip, frondColor);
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
