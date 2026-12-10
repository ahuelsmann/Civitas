using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static void CollectJungleTileFlora(
        List<TreePlacement> jungleCanopyTarget,
        List<TreePlacement> junglePalmTarget,
        List<TreePlacement> jungleFernTarget,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        int seed,
        bool leaveCenterClear,
        ReadOnlySpan<bool> neighborIsWoodland,
        bool hasWoodlandNeighbor,
        TerrainVariant variant)
    {
        uint rng = unchecked((uint)(seed ^ 0x3A17)) | 1u;
        int canopyCount = leaveCenterClear ? 22 : (hasWoodlandNeighbor ? 28 : 22);
        float maxR = hasWoodlandNeighbor ? hexRadius * 1.04f : hexRadius * 0.76f;
        float baseAngle = ((rng & 0xFF) / 255.0f) * MathF.Tau;

        for (int i = 0; i < canopyCount; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 747796405u));
            float frac = (i + 0.35f) / canopyCount;
            float r = maxR * MathF.Sqrt(frac);
            if (leaveCenterClear && r < hexRadius * 0.36f)
            {
                continue;
            }

            float angleJitter = ((((rng >> 8) & 0xFF) / 255.0f) - 0.5f) * 0.40f;
            float angle = baseAngle + (i * 2.3999632f) + angleJitter;
            float dx = MathF.Cos(angle) * r;
            float dz = MathF.Sin(angle) * r;
            if (hasWoodlandNeighbor && r > hexRadius * 0.72f && !IsWoodlandBoundaryDirection(dx, dz, neighborIsWoodland))
            {
                continue;
            }

            float wx = hexCenter.X + dx;
            float wz = hexCenter.Z + dz;
            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            if (wy > 0.90f)
            {
                continue;
            }

            float scaleH = 0.88f + (((rng >> 16) & 0x3F) / 63.0f * 0.54f);
            float scaleW = 0.96f + (((rng >> 22) & 0x3F) / 63.0f * 0.42f);
            float yaw = ((rng >> 10) & 0xFF) / 255.0f * MathF.Tau;
            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(scaleW, scaleH, scaleW));
            var xform = new Transform3D(basis, new Vector3(wx, wy - 0.018f, wz));

            bool isPalm = ((i + variant.Index) % 4 == 0) || ((rng & 7) == 0);
            var placement = new TreePlacement
            {
                Transform = xform,
                FoliageColor = isPalm ? ResolveJunglePalmTint(rng) : ResolveJungleCanopyTint(rng),
                TrunkColor = ResolveTrunkTint(rng),
            };

            if (isPalm)
            {
                junglePalmTarget.Add(placement);
            }
            else
            {
                jungleCanopyTarget.Add(placement);
            }
        }

        // Giant tropical undergrowth ferns carpeting the jungle floor.
        int fernCount = leaveCenterClear ? 8 : 13;
        for (int i = 0; i < fernCount; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 2246822519u));
            float r = hexRadius * (0.14f + (0.64f * MathF.Sqrt((i + 0.5f) / fernCount)));
            if (leaveCenterClear && r < hexRadius * 0.36f)
            {
                continue;
            }

            float angle = baseAngle + (i * 2.3999632f) + 0.7f;
            float wx = hexCenter.X + (MathF.Cos(angle) * r);
            float wz = hexCenter.Z + (MathF.Sin(angle) * r);
            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            if (wy > 0.90f)
            {
                continue;
            }

            float fScale = 0.85f + (((rng >> 12) & 0x3F) / 63.0f * 0.55f);
            float yaw = ((rng >> 4) & 0xFF) / 255.0f * MathF.Tau;
            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(fScale, fScale, fScale));
            jungleFernTarget.Add(new TreePlacement
            {
                Transform = new Transform3D(basis, new Vector3(wx, wy - 0.010f, wz)),
                FoliageColor = ResolveJungleFernTint(rng),
                TrunkColor = Color.FromHtml("#2E5C27"),
            });
        }
    }

    private static ArrayMesh BuildJungleUmbrellaCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color deepBase = new(0.68f, 0.72f, 0.68f);
        Color midLeaf = new(0.88f, 0.92f, 0.86f);
        Color brightCrown = new(1.00f, 1.00f, 0.96f);

        // Multi-layered wide equatorial umbrella canopy + emergent secondary crown
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.195f, 0.095f, 0.195f), subdivisions: 1, midLeaf, deepBase);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(-0.04f, 0.33f, 0.03f), new Vector3(0.165f, 0.088f, 0.165f), subdivisions: 1, brightCrown, midLeaf);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.05f, 0.40f, -0.02f), new Vector3(0.105f, 0.068f, 0.105f), subdivisions: 1, brightCrown, midLeaf);
        return surface.Commit();
    }

    private static ArrayMesh BuildJunglePalmCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Vector3 crownBase = new(0.06f, 0.39f, 0.02f);
        Color frondBright = new(1.00f, 1.00f, 0.94f);
        Color frondDeep = new(0.74f, 0.80f, 0.72f);

        for (int f = 0; f < 6; f++)
        {
            float a = f * (MathF.Tau / 6.0f);
            float dx = MathF.Cos(a);
            float dz = MathF.Sin(a);
            float rx = -dz;
            float rz = dx;

            Vector3 arch = crownBase + new Vector3(dx * 0.11f, 0.055f, dz * 0.11f);
            Vector3 tip = crownBase + new Vector3(dx * 0.22f, -0.055f, dz * 0.22f);
            Vector3 sideL = arch + new Vector3(rx * 0.052f, -0.008f, rz * 0.052f);
            Vector3 sideR = arch - new Vector3(rx * 0.052f, 0.008f, rz * 0.052f);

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
            Vector3 next = new(0.06f * curve, 0.39f * t, 0.02f * curve);
            Vector3 mid = (prev + next) * 0.5f;
            float thick = MathF.Max(0.020f, 0.036f * (1.0f - (t * 0.40f)));
            HexMeshBuilder.AddBox(surface, mid, new Vector3(thick, (0.39f / segs) * 1.12f, thick), trunkLight, trunkDark);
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

            Vector3 mid = root + new Vector3(dx * 0.07f, 0.055f, dz * 0.07f);
            Vector3 tip = root + new Vector3(dx * 0.14f, 0.015f, dz * 0.14f);
            Vector3 sideL = mid + new Vector3(rx * 0.036f, 0.0f, rz * 0.036f);
            Vector3 sideR = mid - new Vector3(rx * 0.036f, 0.0f, rz * 0.036f);

            Color col = (f & 1) == 0 ? frondBright : frondDeep;
            HexMeshBuilder.AddFlatTriangle(surface, root, tip, sideL, col);
            HexMeshBuilder.AddFlatTriangle(surface, root, sideR, tip, col);
        }

        return surface.Commit();
    }

    private static Color ResolveJungleCanopyTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#28782B"),
            1 => Color.FromHtml("#368C32"),
            2 => Color.FromHtml("#1F6224"),
            _ => Color.FromHtml("#4A9936"),
        };

    private static Color ResolveJunglePalmTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#4B9436"),
            1 => Color.FromHtml("#5CA13D"),
            2 => Color.FromHtml("#3A7D2E"),
            _ => Color.FromHtml("#68A642"),
        };

    private static Color ResolveJungleFernTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#33802D"),
            1 => Color.FromHtml("#459436"),
            2 => Color.FromHtml("#296A26"),
            _ => Color.FromHtml("#58A23B"),
        };
}
