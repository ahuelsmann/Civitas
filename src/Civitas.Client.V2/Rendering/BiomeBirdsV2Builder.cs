using Civitas.Client.V2.World;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class BiomeBirdsV2Builder
{
    private enum BirdKindV2
    {
        Seagull = 0,
        Eagle = 1,
        Songbird = 2,
        ExoGlider = 3,
    }

    private sealed class BirdAgent
    {
        public required Vector2 CenterXZ { get; init; }
        public required float OrbitRadiusX { get; init; }
        public required float OrbitRadiusZ { get; init; }
        public required float BaseAltitude { get; init; }
        public required float AngularSpeed { get; init; }
        public required float Phase { get; init; }
        public required float Scale { get; init; }
        public required float Direction { get; init; }
    }

    private sealed class BirdGroup
    {
        public required MultiMesh MultiMesh { get; init; }
        public required List<BirdAgent> Agents { get; init; }
    }

    private readonly List<BirdGroup> _groups = [];
    private double _elapsed;

    public Node3D BuildBiomeBirds(WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng, float densityMultiplier = 1.0f)
    {
        _groups.Clear();
        _elapsed = 0.0;

        var root = new Node3D { Name = "BiomeBirdsV2" };
        if (snapshot.Theme is WorldThemeV2.Mars or WorldThemeV2.Moon)
        {
            return root;
        }

        Vector2 focusXZ = snapshot.IsRealEarth ? snapshot.HexToWorldXZ(snapshot.SettlerUnitHex) : Vector2.Zero;

        if (snapshot.Theme == WorldThemeV2.Exoplanet)
        {
            var gliders = new List<BirdAgent>();
            // Curated bioluminescent manta-gliders soaring visibly over the Exoplanet colony & lagoons
            for (int i = 0; i < 8; i++)
            {
                Vector2 offset = new(rng.Range(-14f, 14f), rng.Range(-14f, 14f));
                gliders.Add(new BirdAgent
                {
                    CenterXZ = focusXZ + offset,
                    OrbitRadiusX = rng.Range(7.5f, 16.0f),
                    OrbitRadiusZ = rng.Range(6.0f, 13.5f),
                    BaseAltitude = rng.Range(6.2f, 11.5f),
                    AngularSpeed = rng.Range(0.22f, 0.38f),
                    Phase = rng.Range(0f, MathF.Tau),
                    Scale = rng.Range(0.95f, 1.45f),
                    Direction = (i & 1) == 0 ? 1f : -1f,
                });
            }

            int extra = (int)(26 * Mathf.Clamp(densityMultiplier, 0.7f, 1.4f));
            for (int i = 0; i < extra; i++)
            {
                gliders.Add(new BirdAgent
                {
                    CenterXZ = new Vector2(
                        rng.Range(snapshot.WorldMinX * 0.75f, snapshot.WorldMaxX * 0.75f),
                        rng.Range(snapshot.WorldMinZ * 0.75f, snapshot.WorldMaxZ * 0.75f)),
                    OrbitRadiusX = rng.Range(9.0f, 18.0f),
                    OrbitRadiusZ = rng.Range(7.5f, 15.0f),
                    BaseAltitude = rng.Range(6.5f, 12.5f),
                    AngularSpeed = rng.Range(0.20f, 0.36f),
                    Phase = rng.Range(0f, MathF.Tau),
                    Scale = rng.Range(0.90f, 1.40f),
                    Direction = rng.NextFloat() < 0.5f ? 1f : -1f,
                });
            }

            EmitBirdGroup(root, BirdKindV2.ExoGlider, "ExoAlienGlidersV2", gliders, ref rng);
            UpdateAnimation(0.016);
            return root;
        }

        // Earth / 0-Stadt birds: Seagulls (coasts), Eagles (mountains/highlands), Songbirds (forests/meadows)
        var seagulls = new List<BirdAgent>();
        var eagles = new List<BirdAgent>();
        var songbirds = new List<BirdAgent>();

        // Curated soaring birds near focus so Earth & 0-Stadt skies feel alive right away
        for (int i = 0; i < 6; i++)
        {
            songbirds.Add(new BirdAgent
            {
                CenterXZ = focusXZ + new Vector2(rng.Range(-8f, 8f), rng.Range(-8f, 8f)),
                OrbitRadiusX = rng.Range(4.5f, 10.0f),
                OrbitRadiusZ = rng.Range(4.0f, 9.0f),
                BaseAltitude = rng.Range(4.2f, 7.6f),
                AngularSpeed = rng.Range(0.42f, 0.68f),
                Phase = rng.Range(0f, MathF.Tau),
                Scale = rng.Range(0.85f, 1.15f),
                Direction = (i & 1) == 0 ? 1f : -1f,
            });
        }

        if (snapshot.IsRealEarth)
        {
            for (int i = 0; i < 5; i++)
            {
                seagulls.Add(new BirdAgent
                {
                    CenterXZ = focusXZ + new Vector2(rng.Range(-12f, 14f), rng.Range(-12f, 14f)),
                    OrbitRadiusX = rng.Range(7.5f, 14.5f),
                    OrbitRadiusZ = rng.Range(6.5f, 12.5f),
                    BaseAltitude = rng.Range(6.8f, 10.5f),
                    AngularSpeed = rng.Range(0.28f, 0.44f),
                    Phase = rng.Range(0f, MathF.Tau),
                    Scale = rng.Range(0.92f, 1.22f),
                    Direction = (i & 1) == 0 ? 1f : -1f,
                });
            }

            float scaleMul = Mathf.Clamp(densityMultiplier, 0.7f, 1.35f);
            for (int row = 0; row < snapshot.GridHeight; row += 2)
            {
                for (int col = 0; col < snapshot.GridWidth; col += 2)
                {
                    TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                    Vector2 c = snapshot.OffsetToWorldXZ(col, row);

                    if (tk is TerrainKind.Coast or TerrainKind.Ocean && seagulls.Count < (int)(44 * scaleMul) && rng.NextFloat() < 0.035f)
                    {
                        seagulls.Add(new BirdAgent
                        {
                            CenterXZ = c,
                            OrbitRadiusX = rng.Range(7f, 14f),
                            OrbitRadiusZ = rng.Range(6f, 12f),
                            BaseAltitude = rng.Range(6.5f, 10.5f),
                            AngularSpeed = rng.Range(0.26f, 0.42f),
                            Phase = rng.Range(0f, MathF.Tau),
                            Scale = rng.Range(0.90f, 1.20f),
                            Direction = rng.NextFloat() < 0.5f ? 1f : -1f,
                        });
                    }
                    else if (tk is TerrainKind.Mountain or TerrainKind.Hills or TerrainKind.Volcano && eagles.Count < (int)(26 * scaleMul) && rng.NextFloat() < 0.055f)
                    {
                        eagles.Add(new BirdAgent
                        {
                            CenterXZ = c,
                            OrbitRadiusX = rng.Range(9f, 16f),
                            OrbitRadiusZ = rng.Range(8f, 14f),
                            BaseAltitude = rng.Range(10.5f, 15.5f),
                            AngularSpeed = rng.Range(0.18f, 0.30f),
                            Phase = rng.Range(0f, MathF.Tau),
                            Scale = rng.Range(1.05f, 1.35f),
                            Direction = rng.NextFloat() < 0.5f ? 1f : -1f,
                        });
                    }
                    else if (tk is TerrainKind.Forest or TerrainKind.Grassland && songbirds.Count < (int)(46 * scaleMul) && rng.NextFloat() < 0.030f)
                    {
                        songbirds.Add(new BirdAgent
                        {
                            CenterXZ = c,
                            OrbitRadiusX = rng.Range(4.5f, 9.5f),
                            OrbitRadiusZ = rng.Range(4.0f, 8.5f),
                            BaseAltitude = rng.Range(4.5f, 8.0f),
                            AngularSpeed = rng.Range(0.45f, 0.72f),
                            Phase = rng.Range(0f, MathF.Tau),
                            Scale = rng.Range(0.85f, 1.15f),
                            Direction = rng.NextFloat() < 0.5f ? 1f : -1f,
                        });
                    }
                }
            }
        }

        EmitBirdGroup(root, BirdKindV2.Seagull, "BiomeSeagullsV2", seagulls, ref rng);
        EmitBirdGroup(root, BirdKindV2.Eagle, "BiomeEaglesV2", eagles, ref rng);
        EmitBirdGroup(root, BirdKindV2.Songbird, "BiomeSongbirdsV2", songbirds, ref rng);

        UpdateAnimation(0.016);
        return root;
    }

    public void UpdateAnimation(double delta)
    {
        if (_groups.Count == 0) return;
        _elapsed += delta;
        float t = (float)_elapsed;

        foreach (BirdGroup group in _groups)
        {
            for (int i = 0; i < group.Agents.Count; i++)
            {
                BirdAgent a = group.Agents[i];
                float theta = (t * a.AngularSpeed * a.Direction) + a.Phase;
                float nextTheta = theta + (0.06f * a.Direction);

                float x = a.CenterXZ.X + (MathF.Cos(theta) * a.OrbitRadiusX);
                float z = a.CenterXZ.Y + (MathF.Sin(theta) * a.OrbitRadiusZ);
                float y = a.BaseAltitude + (MathF.Sin((theta * 2.0f) + a.Phase) * 0.75f);

                float nx = a.CenterXZ.X + (MathF.Cos(nextTheta) * a.OrbitRadiusX);
                float nz = a.CenterXZ.Y + (MathF.Sin(nextTheta) * a.OrbitRadiusZ);
                float yaw = MathF.Atan2(nx - x, nz - z);
                float bank = -0.26f * a.Direction;

                Basis b = Basis.FromEuler(new Vector3(0f, yaw, bank)).Scaled(new Vector3(a.Scale, a.Scale, a.Scale));
                group.MultiMesh.SetInstanceTransform(i, new Transform3D(b, new Vector3(x, y, z)));
            }
        }
    }

    private void EmitBirdGroup(Node3D root, BirdKindV2 kind, string name, List<BirdAgent> agents, ref DeterministicRngV2 rng)
    {
        if (agents.Count == 0) return;

        ArrayMesh mesh = BuildBirdMesh(kind);
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = mesh,
            InstanceCount = agents.Count,
        };

        for (int i = 0; i < agents.Count; i++)
        {
            mm.SetInstanceCustomData(i, new Color(rng.Range(0f, MathF.Tau), rng.Range(0.85f, 1.25f), 0f, 1f));
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        _groups.Add(new BirdGroup { MultiMesh = mm, Agents = agents });
    }

    private static ArrayMesh BuildBirdMesh(BirdKindV2 kind)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        (float span, float bodyLen, Color bodyCol, Color wingCol, Color tipCol, float flapSpeed, float flapAmp, float glideBias, float emission) = kind switch
        {
            BirdKindV2.Seagull => (0.95f, 0.58f, new Color(0.96f, 0.97f, 0.99f), new Color(0.92f, 0.95f, 0.98f), new Color(0.24f, 0.28f, 0.34f), 8.2f, 0.44f, 0.35f, 0.0f),
            BirdKindV2.Eagle => (1.42f, 0.78f, new Color(0.46f, 0.30f, 0.18f), new Color(0.58f, 0.40f, 0.24f), new Color(0.94f, 0.92f, 0.86f), 5.4f, 0.28f, 0.62f, 0.0f),
            BirdKindV2.ExoGlider => (1.58f, 0.92f, new Color(0.22f, 0.96f, 0.98f), new Color(0.42f, 0.82f, 1.0f), new Color(0.96f, 0.36f, 0.92f), 4.6f, 0.36f, 0.48f, 1.35f),
            _ => (0.56f, 0.38f, new Color(0.22f, 0.78f, 0.88f), new Color(0.96f, 0.78f, 0.26f), new Color(0.94f, 0.42f, 0.30f), 14.5f, 0.65f, 0.10f, 0.0f),
        };

        // Sleek stylized fuselage diamond (pointing +Z)
        Vector3 nose = new(0f, 0.02f, bodyLen * 0.65f);
        Vector3 tail = new(0f, 0.01f, -bodyLen * 0.65f);
        Vector3 midL = new(-0.10f * span, 0.04f, 0.05f);
        Vector3 midR = new( 0.10f * span, 0.04f, 0.05f);

        EmitTri(st, nose, midR, tail, bodyCol);
        EmitTri(st, nose, tail, midL, bodyCol);

        // Swept inner & outer wing panels (symmetrical along X for vertex-shader flapping)
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 rootFront = new(s * 0.06f * span, 0.03f, bodyLen * 0.22f);
            Vector3 rootBack = new(s * 0.06f * span, 0.02f, -bodyLen * 0.24f);
            Vector3 elbowFront = new(s * 0.54f * span, 0.08f, bodyLen * 0.12f);
            Vector3 elbowBack = new(s * 0.50f * span, 0.06f, -bodyLen * 0.20f);
            Vector3 wingTip = new(s * span, 0.04f, -bodyLen * 0.12f);

            EmitTri(st, rootFront, elbowFront, elbowBack, wingCol);
            EmitTri(st, rootFront, elbowBack, rootBack, wingCol);
            EmitTri(st, elbowFront, wingTip, elbowBack, tipCol);
        }

        st.GenerateNormals();
        ArrayMesh mesh = st.Commit();

        var shader = GD.Load<Shader>("res://Shaders/flapping_bird_v2.gdshader");
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("flap_speed", flapSpeed);
        mat.SetShaderParameter("flap_amplitude", flapAmp);
        mat.SetShaderParameter("glide_bias", glideBias);
        mat.SetShaderParameter("emission_strength", emission);
        mesh.SurfaceSetMaterial(0, mat);
        return mesh;
    }

    private static void EmitTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Color col)
    {
        st.SetColor(col); st.AddVertex(a);
        st.SetColor(col); st.AddVertex(b);
        st.SetColor(col); st.AddVertex(c);
    }
}
