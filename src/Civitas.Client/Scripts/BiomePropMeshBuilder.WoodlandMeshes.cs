using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static ArrayMesh BuildConiferCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color tierLow = new(0.76f, 0.78f, 0.74f);
        Color tierMid = new(0.90f, 0.92f, 0.88f);
        Color tierTop = new(1.00f, 1.00f, 0.98f);

        HexMeshBuilder.AddCone(surface, new Vector3(0.0f, 0.085f, 0.0f), 0.175f, 0.26f, sides: 7, tierLow);
        HexMeshBuilder.AddCone(surface, new Vector3(0.0f, 0.225f, 0.0f), 0.140f, 0.25f, sides: 7, tierMid);
        HexMeshBuilder.AddCone(surface, new Vector3(0.0f, 0.365f, 0.0f), 0.095f, 0.24f, sides: 6, tierTop);
        return surface.Commit();
    }

    private static ArrayMesh BuildTallCypressCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color shade = new(0.74f, 0.78f, 0.74f);
        Color mid = new(0.90f, 0.94f, 0.88f);
        Color spire = new(1.00f, 1.00f, 0.96f);

        // Tall, slender Mediterranean/alpine spire (~0.84 total vertical reach)
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, 0.12f, 0.0f), 0.092f, 0.118f, 0.18f, sides: 7, mid, shade);
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, 0.29f, 0.0f), 0.115f, 0.085f, 0.24f, sides: 7, mid, shade);
        HexMeshBuilder.AddCone(surface, new Vector3(0.0f, 0.51f, 0.0f), 0.088f, 0.34f, sides: 7, spire);
        return surface.Commit();
    }

    private static ArrayMesh BuildBroadleafCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color shade = new(0.74f, 0.76f, 0.72f);
        Color bright = new(1.00f, 1.00f, 0.98f);

        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.0f, 0.27f, 0.0f), new Vector3(0.165f, 0.125f, 0.165f), subdivisions: 1, bright, shade);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.045f, 0.35f, -0.03f), new Vector3(0.118f, 0.092f, 0.118f), subdivisions: 1, bright, shade);
        return surface.Commit();
    }

    private static ArrayMesh BuildBroadAncientOakCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color shade = new(0.70f, 0.74f, 0.68f);
        Color mid = new(0.88f, 0.92f, 0.86f);
        Color crown = new(1.00f, 1.00f, 0.96f);

        // Multi-lobed broad oak crown (~0.64 tall with strong horizontal + vertical canopy presence)
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(-0.06f, 0.31f, 0.04f), new Vector3(0.185f, 0.125f, 0.175f), subdivisions: 1, mid, shade);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.08f, 0.34f, -0.05f), new Vector3(0.165f, 0.118f, 0.160f), subdivisions: 1, mid, shade);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.01f, 0.45f, 0.01f), new Vector3(0.155f, 0.125f, 0.155f), subdivisions: 1, crown, mid);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(-0.03f, 0.54f, -0.02f), new Vector3(0.105f, 0.085f, 0.105f), subdivisions: 1, crown, mid);
        return surface.Commit();
    }

    private static ArrayMesh BuildFloweringBlossomCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color leafShade = new(0.82f, 0.82f, 0.86f);
        Color blossomBright = new(1.00f, 0.96f, 0.98f);
        Color crest = new(1.00f, 1.00f, 1.00f);

        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.170f, 0.105f, 0.170f), subdivisions: 1, blossomBright, leafShade);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(-0.05f, 0.36f, 0.04f), new Vector3(0.120f, 0.085f, 0.120f), subdivisions: 1, crest, blossomBright);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.06f, 0.38f, -0.04f), new Vector3(0.105f, 0.075f, 0.105f), subdivisions: 1, crest, blossomBright);
        return surface.Commit();
    }

    private static ArrayMesh BuildTreeTrunkPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color upper = new(1.0f, 1.0f, 1.0f);
        Color lower = new(0.80f, 0.80f, 0.80f);
        HexMeshBuilder.AddTaperedFrustum(surface, Vector3.Zero, 0.040f, 0.020f, 0.24f, sides: 6, upper, lower);
        return surface.Commit();
    }

    private static ArrayMesh BuildJungleUmbrellaCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color deepBase = new(0.68f, 0.72f, 0.68f);
        Color midLeaf = new(0.88f, 0.92f, 0.86f);
        Color brightCrown = new(1.00f, 1.00f, 0.96f);

        // Multi-layered wide equatorial umbrella canopy + emergent secondary crown
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.0f, 0.26f, 0.0f), new Vector3(0.200f, 0.100f, 0.200f), subdivisions: 1, midLeaf, deepBase);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(-0.04f, 0.36f, 0.03f), new Vector3(0.170f, 0.095f, 0.170f), subdivisions: 1, brightCrown, midLeaf);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.05f, 0.44f, -0.02f), new Vector3(0.112f, 0.074f, 0.112f), subdivisions: 1, brightCrown, midLeaf);
        return surface.Commit();
    }

    private static ArrayMesh BuildJungleEmergentKapokCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color deepShade = new(0.62f, 0.68f, 0.64f);
        Color midCanopy = new(0.84f, 0.90f, 0.84f);
        Color sunlitCrown = new(1.00f, 1.00f, 0.96f);

        // Towering rainforest emergent tree (~0.92 total height) rising dramatically above understory
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(-0.05f, 0.48f, 0.04f), new Vector3(0.185f, 0.088f, 0.185f), subdivisions: 1, midCanopy, deepShade);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.06f, 0.64f, -0.04f), new Vector3(0.215f, 0.095f, 0.215f), subdivisions: 1, sunlitCrown, midCanopy);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.0f, 0.78f, 0.0f), new Vector3(0.160f, 0.085f, 0.160f), subdivisions: 1, sunlitCrown, midCanopy);
        // Hanging liana vine tendrils underneath upper canopy shelf
        HexMeshBuilder.AddBox(surface, new Vector3(0.12f, 0.46f, 0.06f), new Vector3(0.014f, 0.26f, 0.014f), deepShade, deepShade);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.11f, 0.44f, -0.07f), new Vector3(0.014f, 0.24f, 0.014f), deepShade, deepShade);
        return surface.Commit();
    }

    private static ArrayMesh BuildJungleEmergentTrunkPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color upper = new(1.0f, 1.0f, 0.96f);
        Color lower = new(0.76f, 0.74f, 0.70f);
        HexMeshBuilder.AddTaperedFrustum(surface, Vector3.Zero, 0.068f, 0.032f, 0.56f, sides: 6, upper, lower);
        return surface.Commit();
    }

    private static ArrayMesh BuildJunglePalmCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Vector3 crownBase = new(0.06f, 0.45f, 0.02f);
        Color frondBright = new(1.00f, 1.00f, 0.94f);
        Color frondDeep = new(0.74f, 0.80f, 0.72f);

        for (int f = 0; f < 6; f++)
        {
            float a = f * (MathF.Tau / 6.0f);
            float dx = MathF.Cos(a);
            float dz = MathF.Sin(a);
            float rx = -dz;
            float rz = dx;

            Vector3 arch = crownBase + new Vector3(dx * 0.12f, 0.060f, dz * 0.12f);
            Vector3 tip = crownBase + new Vector3(dx * 0.24f, -0.060f, dz * 0.24f);
            Vector3 sideL = arch + new Vector3(rx * 0.056f, -0.008f, rz * 0.056f);
            Vector3 sideR = arch - new Vector3(rx * 0.056f, 0.008f, rz * 0.056f);

            Color col = (f & 1) == 0 ? frondBright : frondDeep;
            HexMeshBuilder.AddFlatTriangle(surface, crownBase, tip, sideL, col);
            HexMeshBuilder.AddFlatTriangle(surface, crownBase, sideR, tip, col);
        }

        return surface.Commit();
    }

    private static ArrayMesh BuildJunglePalmTrunkPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color trunkLight = new(1.00f, 0.96f, 0.90f);
        Color trunkDark = new(0.76f, 0.72f, 0.68f);

        Vector3 prev = Vector3.Zero;
        const int segs = 4;
        for (int s = 1; s <= segs; s++)
        {
            float t = s / (float)segs;
            float curve = t * t;
            Vector3 next = new(0.06f * curve, 0.45f * t, 0.02f * curve);
            Vector3 mid = (prev + next) * 0.5f;
            float thick = MathF.Max(0.022f, 0.038f * (1.0f - (t * 0.40f)));
            HexMeshBuilder.AddBox(surface, mid, new Vector3(thick, (0.45f / segs) * 1.12f, thick), trunkLight, trunkDark);
            prev = next;
        }

        return surface.Commit();
    }

    private static ArrayMesh BuildJungleFernPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color frondBright = new(1.00f, 1.00f, 0.94f);
        Color frondDeep = new(0.72f, 0.78f, 0.70f);
        Vector3 root = new(0.0f, 0.025f, 0.0f);

        for (int f = 0; f < 5; f++)
        {
            float a = f * (MathF.Tau / 5.0f);
            float dx = MathF.Cos(a);
            float dz = MathF.Sin(a);
            float rx = -dz;
            float rz = dx;

            Vector3 mid = root + new Vector3(dx * 0.075f, 0.060f, dz * 0.075f);
            Vector3 tip = root + new Vector3(dx * 0.155f, 0.015f, dz * 0.155f);
            Vector3 sideL = mid + new Vector3(rx * 0.040f, 0.0f, rz * 0.040f);
            Vector3 sideR = mid - new Vector3(rx * 0.040f, 0.0f, rz * 0.040f);

            Color col = (f & 1) == 0 ? frondBright : frondDeep;
            HexMeshBuilder.AddFlatTriangle(surface, root, tip, sideL, col);
            HexMeshBuilder.AddFlatTriangle(surface, root, sideR, tip, col);
        }

        return surface.Commit();
    }
}
