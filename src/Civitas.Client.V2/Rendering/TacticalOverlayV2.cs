using System.Collections.Immutable;
using System.Globalization;
using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class TacticalOverlayV2
{
    private static readonly HexCoordV2[] HexNeighborDirs =
    [
        new(1, 0),
        new(0, 1),
        new(-1, 1),
        new(-1, 0),
        new(0, -1),
        new(1, -1),
    ];

    public static Node3D BuildOverlay(WorldRenderSnapshotV2 snapshot)
    {
        var root = new Node3D { Name = "TacticalOverlayV2" };
        RebuildOverlayChildren(root, snapshot, snapshot.ReachableHexes, snapshot.PlannedPathHexes, totalMpCost: 1);
        return root;
    }

    public static void UpdateOverlay(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        ImmutableArray<HexCoordV2> reachableHexes,
        ImmutableArray<HexCoordV2> plannedPathHexes,
        int totalMpCost)
    {
        foreach (Node child in root.GetChildren())
        {
            child.QueueFree();
        }

        RebuildOverlayChildren(root, snapshot, reachableHexes, plannedPathHexes, totalMpCost);
    }

    private static void RebuildOverlayChildren(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        ImmutableArray<HexCoordV2> reachableHexes,
        ImmutableArray<HexCoordV2> plannedPathHexes,
        int totalMpCost)
    {
        if (!reachableHexes.IsDefaultOrEmpty)
        {
            BuildReachableContour(root, snapshot, reachableHexes);
        }

        if (!plannedPathHexes.IsDefaultOrEmpty && plannedPathHexes.Length >= 2)
        {
            BuildMovementPathSpline(root, snapshot, plannedPathHexes, totalMpCost);
        }
    }

    private static void BuildReachableContour(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        ImmutableArray<HexCoordV2> reachableHexes)
    {
        var reachableSet = new HashSet<HexCoordV2>(reachableHexes);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const float ribbonWidth = 0.055f;
        const float yLift = 0.088f;
        const int edgeSubdivs = 4;
        bool anyEdges = false;

        foreach (HexCoordV2 hex in reachableHexes)
        {
            Vector2 center = snapshot.HexToWorldXZ(hex);
            for (int side = 0; side < 6; side++)
            {
                HexCoordV2 neighbor = new(hex.Q + HexNeighborDirs[side].Q, hex.R + HexNeighborDirs[side].R);
                if (reachableSet.Contains(neighbor))
                {
                    continue;
                }

                // Pointy-top hex corners for this outer boundary edge
                float a0 = Mathf.DegToRad((60f * side) - 30f);
                float a1 = Mathf.DegToRad((60f * (side + 1)) - 30f);
                Vector2 c0 = center + (new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * snapshot.HexRadius);
                Vector2 c1 = center + (new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * snapshot.HexRadius);

                for (int s = 0; s < edgeSubdivs; s++)
                {
                    float t0 = s / (float)edgeSubdivs;
                    float t1 = (s + 1) / (float)edgeSubdivs;
                    EmitDrapedRibbonSegment(st, snapshot, c0.Lerp(c1, t0), c0.Lerp(c1, t1), ribbonWidth, yLift);
                    anyEdges = true;
                }
            }
        }

        if (!anyEdges)
        {
            return;
        }

        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.95f, 0.80f, 0.42f, 0.72f),
            EmissionEnabled = true,
            Emission = new Color(0.94f, 0.76f, 0.32f),
            EmissionEnergyMultiplier = 1.20f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "ReachableOuterContourV2",
            Mesh = st.Commit(),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static void BuildMovementPathSpline(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        ImmutableArray<HexCoordV2> plannedPathHexes,
        int totalMpCost)
    {
        var controlPoints = new List<Vector2>(plannedPathHexes.Length);
        foreach (HexCoordV2 hex in plannedPathHexes)
        {
            controlPoints.Add(snapshot.HexToWorldXZ(hex));
        }

        List<Vector2> samples = SampleCatmullRom(controlPoints, samplesPerSegment: 10);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < samples.Count - 1; i++)
        {
            EmitDrapedRibbonSegment(st, snapshot, samples[i], samples[i + 1], halfWidth: 0.052f, yLift: 0.115f);
        }

        var splineMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.42f, 0.88f, 0.98f, 0.78f),
            EmissionEnabled = true,
            Emission = new Color(0.32f, 0.82f, 0.96f),
            EmissionEnergyMultiplier = 1.30f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "MovementPathSplineV2",
            Mesh = st.Commit(),
            MaterialOverride = splineMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        // Turn-cost pip at destination hex
        var pipMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.08f, 0.14f, 0.20f, 0.94f),
            EmissionEnabled = true,
            Emission = new Color(0.24f, 0.74f, 0.90f),
            EmissionEnergyMultiplier = 0.90f,
            Roughness = 0.4f,
        };
        var pipMesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.24f, Height = 0.06f, RadialSegments = 16, Material = pipMat };

        Vector2 endPt = controlPoints[^1];
        float endY = snapshot.SampleHeight(endPt.X, endPt.Y) + 0.14f;
        int displayCost = Math.Max(totalMpCost, 1);

        root.AddChild(new MeshInstance3D
        {
            Name = "PathDestinationPipDisc",
            Mesh = pipMesh,
            Position = new Vector3(endPt.X, endY, endPt.Y),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        root.AddChild(new Label3D
        {
            Name = "PathDestinationPipLabel",
            Text = $"{displayCost} MP",
            Position = new Vector3(endPt.X, endY + 0.26f, endPt.Y),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 40,
            OutlineSize = 10,
            Modulate = new Color(0.95f, 0.98f, 1.0f),
            OutlineModulate = new Color(0.05f, 0.09f, 0.14f),
        });
    }

    internal static List<Vector2> SampleCatmullRom(List<Vector2> pts, int samplesPerSegment)
    {
        var result = new List<Vector2>(pts.Count * samplesPerSegment);
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector2 p0 = pts[Math.Max(i - 1, 0)];
            Vector2 p1 = pts[i];
            Vector2 p2 = pts[i + 1];
            Vector2 p3 = pts[Math.Min(i + 2, pts.Count - 1)];

            for (int s = 0; s < samplesPerSegment; s++)
            {
                float t = s / (float)samplesPerSegment;
                result.Add(EvalCatmullRom(p0, p1, p2, p3, t));
            }
        }

        result.Add(pts[^1]);
        return result;
    }

    private static Vector2 EvalCatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * ((2f * p1)
            + ((-p0 + p2) * t)
            + (((2f * p0) - (5f * p1) + (4f * p2) - p3) * t2)
            + ((-p0 + (3f * p1) - (3f * p2) + p3) * t3));
    }

    private static void EmitDrapedRibbonSegment(
        SurfaceTool st,
        WorldRenderSnapshotV2 snapshot,
        Vector2 a,
        Vector2 b,
        float halfWidth,
        float yLift)
    {
        Vector2 dir = (b - a).Normalized();
        if (dir.LengthSquared() < 0.0001f)
        {
            return;
        }

        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 aL = a - (perp * halfWidth);
        Vector2 aR = a + (perp * halfWidth);
        Vector2 bL = b - (perp * halfWidth);
        Vector2 bR = b + (perp * halfWidth);

        Vector3 vaL = new(aL.X, snapshot.SampleHeight(aL.X, aL.Y) + yLift, aL.Y);
        Vector3 vaR = new(aR.X, snapshot.SampleHeight(aR.X, aR.Y) + yLift, aR.Y);
        Vector3 vbL = new(bL.X, snapshot.SampleHeight(bL.X, bL.Y) + yLift, bL.Y);
        Vector3 vbR = new(bR.X, snapshot.SampleHeight(bR.X, bR.Y) + yLift, bR.Y);

        st.SetNormal(Vector3.Up);
        st.AddVertex(vaL);
        st.SetNormal(Vector3.Up);
        st.AddVertex(vaR);
        st.SetNormal(Vector3.Up);
        st.AddVertex(vbL);

        st.SetNormal(Vector3.Up);
        st.AddVertex(vaR);
        st.SetNormal(Vector3.Up);
        st.AddVertex(vbR);
        st.SetNormal(Vector3.Up);
        st.AddVertex(vbL);
    }
}
