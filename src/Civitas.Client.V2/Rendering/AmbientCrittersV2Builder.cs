using Civitas.Client.V2.World;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class AmbientCrittersV2Builder
{
    private enum CritterKindV2
    {
        Bunny = 0,
        Frog = 1,
        Snake = 2,
        Spider = 3,
        Scorpion = 4,
        Hedgehog = 5,
        Dragonfly = 6,
        MosquitoSwarm = 7,
    }

    private sealed class CritterAgent
    {
        public required int InstanceIndex { get; init; }
        public required Vector2 HomeXZ { get; init; }
        public required float PatrolRadius { get; init; }
        public required float Speed { get; init; }
        public required float Phase { get; init; }
        public required float Scale { get; init; }
    }

    private sealed class CritterGroup
    {
        public required CritterKindV2 Kind { get; init; }
        public required MultiMesh MultiMesh { get; init; }
        public required List<CritterAgent> Agents { get; init; }
    }

    private readonly List<CritterGroup> _groups = [];
    private WorldRenderSnapshotV2? _snapshot;
    private double _elapsed;

    public Node3D BuildCritters(WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng, float densityMultiplier = 1.0f)
    {
        _groups.Clear();
        _snapshot = snapshot;
        _elapsed = 0.0;

        var root = new Node3D { Name = "AmbientCrittersV2" };
        if (snapshot.Theme != WorldThemeV2.Earth)
        {
            return root;
        }

        Vector2 focusXZ = snapshot.IsRealEarth ? snapshot.HexToWorldXZ(snapshot.SettlerUnitHex) : Vector2.Zero;

        var bunnies = new List<CritterAgent>();
        var frogs = new List<CritterAgent>();
        var snakes = new List<CritterAgent>();
        var spiders = new List<CritterAgent>();
        var scorpions = new List<CritterAgent>();
        var hedgehogs = new List<CritterAgent>();
        var dragonflies = new List<CritterAgent>();
        var mosquitoes = new List<CritterAgent>();

        // Curated charming bunnies, frogs, hedgehogs & iridescent dragonflies right near the starting meadow / 0-Stadt clearing!
        Vector2[] heroBunnies =
        [
            focusXZ + new Vector2( 2.8f,  2.4f),
            focusXZ + new Vector2(-3.1f,  3.2f),
            focusXZ + new Vector2( 4.6f, -1.8f),
            focusXZ + new Vector2(-5.2f, -2.1f),
        ];
        foreach (Vector2 p in heroBunnies)
        {
            if (snapshot.SampleHeight(p.X, p.Y) > snapshot.WaterLevel + 0.14f)
            {
                AddAgent(bunnies, p, patrolRadius: 1.65f, speed: 1.15f, scale: rng.Range(0.92f, 1.12f), ref rng);
            }
        }

        Vector2[] heroFrogs =
        [
            focusXZ + new Vector2( 1.9f,  3.8f),
            focusXZ + new Vector2(-2.2f,  4.4f),
            focusXZ + new Vector2( 5.4f,  2.6f),
        ];
        foreach (Vector2 p in heroFrogs)
        {
            if (snapshot.SampleHeight(p.X, p.Y) > snapshot.WaterLevel + 0.05f)
            {
                AddAgent(frogs, p, patrolRadius: 1.25f, speed: 1.45f, scale: rng.Range(0.90f, 1.12f), ref rng);
            }
        }

        Vector2[] heroHedgehogs =
        [
            focusXZ + new Vector2(-4.4f,  1.2f),
            focusXZ + new Vector2( 3.6f, -3.4f),
        ];
        foreach (Vector2 p in heroHedgehogs)
        {
            if (snapshot.SampleHeight(p.X, p.Y) > snapshot.WaterLevel + 0.14f)
            {
                AddAgent(hedgehogs, p, patrolRadius: 1.45f, speed: 0.72f, scale: rng.Range(0.92f, 1.12f), ref rng);
            }
        }

        Vector2[] heroDragonflies =
        [
            focusXZ + new Vector2( 2.4f,  1.6f),
            focusXZ + new Vector2(-2.6f, -1.8f),
            focusXZ + new Vector2( 5.8f,  3.2f),
        ];
        foreach (Vector2 p in heroDragonflies)
        {
            AddAgent(dragonflies, p, patrolRadius: 2.2f, speed: 1.75f, scale: rng.Range(0.95f, 1.18f), ref rng);
        }

        AddAgent(mosquitoes, focusXZ + new Vector2(6.4f, 4.2f), patrolRadius: 0.75f, speed: 1.10f, scale: 1.0f, ref rng);

        if (snapshot.IsRealEarth)
        {
            float chanceScale = Mathf.Clamp(densityMultiplier, 0.55f, 1.45f);
            for (int row = 0; row < snapshot.GridHeight; row++)
            {
                for (int col = 0; col < snapshot.GridWidth; col++)
                {
                    TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                    Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                    float h = snapshot.SampleHeight(center.X, center.Y);
                    if (h < snapshot.WaterLevel + 0.10f) continue;

                    if (tk is TerrainKind.Grassland or TerrainKind.Forest && bunnies.Count < 140 && rng.NextFloat() < 0.055f * chanceScale)
                    {
                        AddAgent(bunnies, center, 1.8f, 1.1f, rng.Range(0.88f, 1.12f), ref rng);
                    }
                    else if ((tk == TerrainKind.Marsh || (snapshot.RiverTiles is not null && snapshot.RiverTiles[(row * snapshot.GridWidth) + col])) && frogs.Count < 90 && rng.NextFloat() < 0.12f * chanceScale)
                    {
                        AddAgent(frogs, center, 1.3f, 1.35f, rng.Range(0.88f, 1.12f), ref rng);
                    }
                    else if (tk is TerrainKind.Plains or TerrainKind.Desert && snakes.Count < 75 && rng.NextFloat() < 0.05f * chanceScale)
                    {
                        AddAgent(snakes, center, 2.0f, 0.95f, rng.Range(0.90f, 1.15f), ref rng);
                    }
                    else if (tk is TerrainKind.Desert or TerrainKind.DesertDunes && scorpions.Count < 65 && rng.NextFloat() < 0.08f * chanceScale)
                    {
                        AddAgent(scorpions, center, 1.5f, 1.25f, rng.Range(0.88f, 1.12f), ref rng);
                    }
                    else if (tk is TerrainKind.Hills or TerrainKind.Forest && spiders.Count < 65 && rng.NextFloat() < 0.045f * chanceScale)
                    {
                        AddAgent(spiders, center, 1.4f, 1.40f, rng.Range(0.88f, 1.12f), ref rng);
                    }
                    else if (tk is TerrainKind.Forest or TerrainKind.Grassland && hedgehogs.Count < 75 && rng.NextFloat() < 0.045f * chanceScale)
                    {
                        AddAgent(hedgehogs, center, 1.5f, 0.75f, rng.Range(0.88f, 1.12f), ref rng);
                    }
                    else if ((tk == TerrainKind.Marsh || h < snapshot.WaterLevel + 0.65f) && dragonflies.Count < 85 && rng.NextFloat() < 0.075f * chanceScale)
                    {
                        AddAgent(dragonflies, center, 2.4f, 1.65f, rng.Range(0.90f, 1.20f), ref rng);
                    }
                    else if ((tk == TerrainKind.Marsh || h < snapshot.WaterLevel + 0.45f) && mosquitoes.Count < 55 && rng.NextFloat() < 0.055f * chanceScale)
                    {
                        AddAgent(mosquitoes, center, 0.85f, 1.05f, rng.Range(0.85f, 1.20f), ref rng);
                    }
                }
            }
        }

        EmitGroup(root, CritterKindV2.Bunny, "CritterBunniesV2", BuildBunnyMesh(), bunnies);
        EmitGroup(root, CritterKindV2.Frog, "CritterFrogsV2", BuildFrogMesh(), frogs);
        EmitGroup(root, CritterKindV2.Snake, "CritterSnakesV2", BuildSnakeMesh(), snakes);
        EmitGroup(root, CritterKindV2.Spider, "CritterSpidersV2", BuildSpiderMesh(), spiders);
        EmitGroup(root, CritterKindV2.Scorpion, "CritterScorpionsV2", BuildScorpionMesh(), scorpions);
        EmitGroup(root, CritterKindV2.Hedgehog, "CritterHedgehogsV2", BuildHedgehogMesh(), hedgehogs);
        EmitGroup(root, CritterKindV2.Dragonfly, "CritterDragonfliesV2", BuildDragonflyMesh(), dragonflies);
        EmitGroup(root, CritterKindV2.MosquitoSwarm, "CritterMosquitoesV2", BuildMosquitoSwarmMesh(), mosquitoes);

        UpdateAnimation(0.016);
        return root;
    }

    public void UpdateAnimation(double delta)
    {
        if (_snapshot is null || _groups.Count == 0) return;

        _elapsed += delta;
        float t = (float)_elapsed;

        foreach (CritterGroup group in _groups)
        {
            for (int i = 0; i < group.Agents.Count; i++)
            {
                CritterAgent a = group.Agents[i];
                float phaseT = (t * a.Speed) + a.Phase;

                float angle = phaseT * 0.55f;
                float nextAngle = angle + 0.08f;
                float hopHeight = 0f;
                float pitch = 0f;
                float yawWiggle = 0f;

                if (group.Kind == CritterKindV2.Bunny)
                {
                    // Parabolic hop arcs with cute pause-and-sniff intervals
                    float cycle = phaseT % 2.4f;
                    float hopT = cycle < 1.1f ? cycle / 1.1f : 0f;
                    hopHeight = 4f * hopT * (1f - hopT) * 0.34f;
                    pitch = (0.5f - hopT) * 0.35f * (hopT > 0.01f ? 1f : 0f);
                    angle = (MathF.Floor(phaseT / 2.4f) + MathF.Min(cycle / 1.1f, 1f)) * 0.65f + a.Phase;
                    nextAngle = angle + 0.1f;
                }
                else if (group.Kind == CritterKindV2.Frog)
                {
                    // Playful emerald leaps near grass & water
                    float cycle = phaseT % 2.1f;
                    float leapT = cycle < 0.85f ? cycle / 0.85f : 0f;
                    hopHeight = 4f * leapT * (1f - leapT) * 0.38f;
                    pitch = (0.5f - leapT) * 0.48f * (leapT > 0.01f ? 1f : 0f);
                    angle = (MathF.Floor(phaseT / 2.1f) + MathF.Min(cycle / 0.85f, 1f)) * 0.72f + a.Phase;
                    nextAngle = angle + 0.1f;
                }
                else if (group.Kind == CritterKindV2.Snake)
                {
                    // Smooth sinusoidal S-curve slither
                    yawWiggle = MathF.Sin(phaseT * 4.5f) * 0.38f;
                }
                else if (group.Kind == CritterKindV2.Dragonfly)
                {
                    // Hovering & darting figure-8s over coasts, riverbanks & sunlit meadows
                    float ft = phaseT * 0.95f;
                    float xOff = MathF.Sin(ft) * a.PatrolRadius;
                    float zOff = MathF.Sin(ft * 2.0f) * (a.PatrolRadius * 0.55f);
                    float nxOff = MathF.Sin(ft + 0.08f) * a.PatrolRadius;
                    float nzOff = MathF.Sin((ft + 0.08f) * 2.0f) * (a.PatrolRadius * 0.55f);
                    Vector2 dPos = a.HomeXZ + new Vector2(xOff, zOff);
                    Vector2 dAhead = a.HomeXZ + new Vector2(nxOff, nzOff);
                    float dYaw = MathF.Atan2(dAhead.X - dPos.X, dAhead.Y - dPos.Y);
                    float dY = MathF.Max(_snapshot.SampleHeight(dPos.X, dPos.Y), _snapshot.WaterLevel) + 1.15f + (MathF.Sin(phaseT * 4.2f) * 0.24f);
                    Basis dBasis = Basis.FromEuler(new Vector3(0f, dYaw, MathF.Sin(phaseT * 18.0f) * 0.14f)).Scaled(new Vector3(a.Scale, a.Scale, a.Scale));
                    group.MultiMesh.SetInstanceTransform(i, new Transform3D(dBasis, new Vector3(dPos.X, dY, dPos.Y)));
                    continue;
                }
                else if (group.Kind == CritterKindV2.MosquitoSwarm)
                {
                    // Soft organic bobbing dance over damp shore edges & reeds
                    Vector2 mPos = a.HomeXZ + new Vector2(MathF.Sin(phaseT * 1.1f) * a.PatrolRadius, MathF.Cos(phaseT * 0.85f) * a.PatrolRadius);
                    float mY = MathF.Max(_snapshot.SampleHeight(mPos.X, mPos.Y), _snapshot.WaterLevel) + 0.88f + (MathF.Sin(phaseT * 2.8f) * 0.22f);
                    Basis mBasis = Basis.FromEuler(new Vector3(0f, phaseT * 1.4f, 0f)).Scaled(new Vector3(a.Scale, a.Scale, a.Scale));
                    group.MultiMesh.SetInstanceTransform(i, new Transform3D(mBasis, new Vector3(mPos.X, mY, mPos.Y)));
                    continue;
                }
                else if (group.Kind == CritterKindV2.Hedgehog)
                {
                    // Cute scurrying wobble with sniffing pauses
                    float scurry = (phaseT % 2.6f) < 1.8f ? 1f : 0f;
                    yawWiggle = scurry * MathF.Sin(phaseT * 12.0f) * 0.12f;
                }
                else
                {
                    // Lively scuttle bursts for cute spiders & scorpions
                    float burst = (phaseT % 1.8f) < 0.7f ? 1f : 0f;
                    yawWiggle = burst * MathF.Sin(phaseT * 14.0f) * 0.16f;
                }

                Vector2 pos = a.HomeXZ + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * a.PatrolRadius);
                Vector2 ahead = a.HomeXZ + (new Vector2(MathF.Cos(nextAngle), MathF.Sin(nextAngle)) * a.PatrolRadius);
                float yaw = MathF.Atan2(ahead.X - pos.X, ahead.Y - pos.Y) + yawWiggle;
                float groundY = _snapshot.SampleHeight(pos.X, pos.Y);

                Basis basis = Basis.FromEuler(new Vector3(pitch, yaw, 0f)).Scaled(new Vector3(a.Scale, a.Scale, a.Scale));
                group.MultiMesh.SetInstanceTransform(i, new Transform3D(basis, new Vector3(pos.X, groundY + hopHeight, pos.Y)));
            }
        }
    }

    private static void AddAgent(List<CritterAgent> list, Vector2 homeXZ, float patrolRadius, float speed, float scale, ref DeterministicRngV2 rng)
    {
        list.Add(new CritterAgent
        {
            InstanceIndex = list.Count,
            HomeXZ = homeXZ,
            PatrolRadius = patrolRadius,
            Speed = speed * rng.Range(0.85f, 1.18f),
            Phase = rng.Range(0f, MathF.Tau * 2f),
            Scale = scale,
        });
    }

    private void EmitGroup(Node3D root, CritterKindV2 kind, string name, ArrayMesh mesh, List<CritterAgent> agents)
    {
        if (agents.Count == 0) return;

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh,
            InstanceCount = agents.Count,
        };

        root.AddChild(new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = mm,
            VisibilityRangeEnd = 42.0f,
            VisibilityRangeEndMargin = 4.0f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        _groups.Add(new CritterGroup { Kind = kind, MultiMesh = mm, Agents = agents });
    }

    // 25%-figure-scale (~0.38m) Cute Sunlit B2 Stylized Critter Meshes (Vertex-colored, matte Burley!)
    private static ArrayMesh BuildBunnyMesh()
    {
        var st = BeginCritterSurface();
        Color fur = new(0.94f, 0.87f, 0.76f);
        Color tail = new(0.99f, 0.99f, 0.98f);
        Color earInner = new(0.96f, 0.72f, 0.72f);
        Color eye = new(0.14f, 0.12f, 0.12f);

        AddEllipsoid(st, new Vector3(0f, 0.13f, -0.02f), new Vector3(0.12f, 0.12f, 0.16f), fur);
        AddEllipsoid(st, new Vector3(0f, 0.24f, 0.12f), new Vector3(0.09f, 0.085f, 0.095f), fur);
        AddEllipsoid(st, new Vector3(0f, 0.13f, -0.18f), new Vector3(0.055f, 0.055f, 0.055f), tail);
        // Cute long upright ears
        AddEllipsoid(st, new Vector3(-0.045f, 0.37f, 0.10f), new Vector3(0.026f, 0.095f, 0.026f), fur);
        AddEllipsoid(st, new Vector3( 0.045f, 0.37f, 0.10f), new Vector3(0.026f, 0.095f, 0.026f), fur);
        AddEllipsoid(st, new Vector3(-0.045f, 0.36f, 0.115f), new Vector3(0.014f, 0.065f, 0.012f), earInner);
        AddEllipsoid(st, new Vector3( 0.045f, 0.36f, 0.115f), new Vector3(0.014f, 0.065f, 0.012f), earInner);
        // Bright dark eyes
        AddEllipsoid(st, new Vector3(-0.052f, 0.26f, 0.185f), new Vector3(0.016f, 0.016f, 0.016f), eye);
        AddEllipsoid(st, new Vector3( 0.052f, 0.26f, 0.185f), new Vector3(0.016f, 0.016f, 0.016f), eye);
        return CommitCritterSurface(st);
    }

    private static ArrayMesh BuildFrogMesh()
    {
        var st = BeginCritterSurface();
        Color green = new(0.24f, 0.80f, 0.36f);
        Color belly = new(0.76f, 0.94f, 0.56f);
        Color eyeYellow = new(0.98f, 0.92f, 0.32f);
        Color pupil = new(0.10f, 0.12f, 0.14f);

        AddEllipsoid(st, new Vector3(0f, 0.10f, 0f), new Vector3(0.13f, 0.09f, 0.14f), green);
        AddEllipsoid(st, new Vector3(0f, 0.06f, 0.04f), new Vector3(0.10f, 0.05f, 0.10f), belly);
        AddEllipsoid(st, new Vector3(-0.09f, 0.07f, -0.07f), new Vector3(0.05f, 0.055f, 0.07f), green);
        AddEllipsoid(st, new Vector3( 0.09f, 0.07f, -0.07f), new Vector3(0.05f, 0.055f, 0.07f), green);
        AddEllipsoid(st, new Vector3(-0.06f, 0.19f, 0.08f), new Vector3(0.036f, 0.036f, 0.036f), eyeYellow);
        AddEllipsoid(st, new Vector3( 0.06f, 0.19f, 0.08f), new Vector3(0.036f, 0.036f, 0.036f), eyeYellow);
        AddEllipsoid(st, new Vector3(-0.06f, 0.195f, 0.108f), new Vector3(0.018f, 0.018f, 0.018f), pupil);
        AddEllipsoid(st, new Vector3( 0.06f, 0.195f, 0.108f), new Vector3(0.018f, 0.018f, 0.018f), pupil);
        return CommitCritterSurface(st);
    }

    private static ArrayMesh BuildSnakeMesh()
    {
        var st = BeginCritterSurface();
        Color olive = new(0.68f, 0.74f, 0.28f);
        Color goldBand = new(0.95f, 0.78f, 0.30f);
        Color eye = new(0.12f, 0.10f, 0.10f);

        // Charming sinusoidal segmented snake body with raised head
        for (int i = 0; i < 6; i++)
        {
            float z = -0.22f + (i * 0.09f);
            float x = MathF.Sin(i * 1.15f) * 0.065f;
            float r = i == 5 ? 0.058f : 0.044f - (MathF.Abs(i - 2.5f) * 0.005f);
            float y = i == 5 ? 0.09f : 0.045f;
            AddEllipsoid(st, new Vector3(x, y, z), new Vector3(r, r * 0.85f, r * 1.35f), (i & 1) == 0 ? olive : goldBand);
        }

        AddEllipsoid(st, new Vector3(-0.032f, 0.115f, 0.25f), new Vector3(0.014f, 0.014f, 0.014f), eye);
        AddEllipsoid(st, new Vector3( 0.032f, 0.115f, 0.25f), new Vector3(0.014f, 0.014f, 0.014f), eye);
        return CommitCritterSurface(st);
    }

    private static ArrayMesh BuildSpiderMesh()
    {
        var st = BeginCritterSurface();
        Color body = new(0.56f, 0.34f, 0.22f);
        Color stripe = new(0.92f, 0.64f, 0.32f);
        Color eye = new(0.98f, 0.96f, 0.92f);

        AddEllipsoid(st, new Vector3(0f, 0.10f, -0.06f), new Vector3(0.10f, 0.085f, 0.11f), body);
        AddEllipsoid(st, new Vector3(0f, 0.12f, -0.06f), new Vector3(0.065f, 0.055f, 0.06f), stripe);
        AddEllipsoid(st, new Vector3(0f, 0.09f, 0.07f), new Vector3(0.065f, 0.06f, 0.065f), body);
        AddEllipsoid(st, new Vector3(-0.025f, 0.115f, 0.12f), new Vector3(0.018f, 0.018f, 0.018f), eye);
        AddEllipsoid(st, new Vector3( 0.025f, 0.115f, 0.12f), new Vector3(0.018f, 0.018f, 0.018f), eye);

        for (int s = -1; s <= 1; s += 2)
        {
            for (int l = 0; l < 4; l++)
            {
                float lz = -0.06f + (l * 0.045f);
                AddEllipsoid(st, new Vector3(s * 0.13f, 0.06f, lz), new Vector3(0.07f, 0.016f, 0.016f), body);
            }
        }

        return CommitCritterSurface(st);
    }

    private static ArrayMesh BuildScorpionMesh()
    {
        var st = BeginCritterSurface();
        Color amber = new(0.84f, 0.54f, 0.24f);
        Color tip = new(0.98f, 0.78f, 0.34f);

        AddEllipsoid(st, new Vector3(0f, 0.075f, 0f), new Vector3(0.085f, 0.055f, 0.13f), amber);
        // Cute raised curved scorpion tail
        AddEllipsoid(st, new Vector3(0f, 0.13f, -0.14f), new Vector3(0.038f, 0.045f, 0.045f), amber);
        AddEllipsoid(st, new Vector3(0f, 0.21f, -0.15f), new Vector3(0.032f, 0.045f, 0.038f), amber);
        AddEllipsoid(st, new Vector3(0f, 0.26f, -0.09f), new Vector3(0.028f, 0.028f, 0.042f), tip);
        // Cute front pincers
        AddEllipsoid(st, new Vector3(-0.095f, 0.075f, 0.15f), new Vector3(0.035f, 0.025f, 0.055f), tip);
        AddEllipsoid(st, new Vector3( 0.095f, 0.075f, 0.15f), new Vector3(0.035f, 0.025f, 0.055f), tip);
        return CommitCritterSurface(st);
    }

    private static ArrayMesh BuildHedgehogMesh()
    {
        var st = BeginCritterSurface();
        Color quills = new(0.46f, 0.30f, 0.19f);
        Color quillTip = new(0.76f, 0.62f, 0.46f);
        Color snout = new(0.88f, 0.76f, 0.62f);
        Color nose = new(0.14f, 0.10f, 0.10f);

        // Plump warm-brown spiky body + cute tan snout (~0.30m)
        AddEllipsoid(st, new Vector3(0f, 0.10f, -0.02f), new Vector3(0.11f, 0.095f, 0.135f), quills);
        AddEllipsoid(st, new Vector3(0f, 0.15f, -0.05f), new Vector3(0.085f, 0.055f, 0.095f), quillTip);
        AddEllipsoid(st, new Vector3(0f, 0.085f, 0.115f), new Vector3(0.062f, 0.055f, 0.072f), snout);
        AddEllipsoid(st, new Vector3(0f, 0.092f, 0.185f), new Vector3(0.018f, 0.018f, 0.018f), nose);
        AddEllipsoid(st, new Vector3(-0.042f, 0.112f, 0.145f), new Vector3(0.015f, 0.015f, 0.015f), nose);
        AddEllipsoid(st, new Vector3( 0.042f, 0.112f, 0.145f), new Vector3(0.015f, 0.015f, 0.015f), nose);
        return CommitCritterSurface(st);
    }

    private static ArrayMesh BuildDragonflyMesh()
    {
        var st = BeginCritterSurface();
        Color bodyTeal = new(0.16f, 0.88f, 0.92f);
        Color thoraxGold = new(0.96f, 0.80f, 0.28f);
        Color wingGlow = new(0.76f, 0.96f, 1.0f);

        AddEllipsoid(st, new Vector3(0f, 0f, -0.04f), new Vector3(0.022f, 0.022f, 0.18f), bodyTeal);
        AddEllipsoid(st, new Vector3(0f, 0.01f, 0.09f), new Vector3(0.036f, 0.032f, 0.055f), thoraxGold);
        // 4 outstretched iridescent wings
        AddEllipsoid(st, new Vector3(-0.15f, 0.02f, 0.06f), new Vector3(0.14f, 0.008f, 0.032f), wingGlow);
        AddEllipsoid(st, new Vector3( 0.15f, 0.02f, 0.06f), new Vector3(0.14f, 0.008f, 0.032f), wingGlow);
        AddEllipsoid(st, new Vector3(-0.13f, 0.015f, -0.01f), new Vector3(0.12f, 0.008f, 0.026f), wingGlow);
        AddEllipsoid(st, new Vector3( 0.13f, 0.015f, -0.01f), new Vector3(0.12f, 0.008f, 0.026f), wingGlow);

        st.GenerateNormals();
        ArrayMesh mesh = st.Commit();
        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            EmissionEnabled = true,
            Emission = new Color(0.24f, 0.88f, 0.92f),
            EmissionEnergyMultiplier = 0.55f,
            Roughness = 0.32f,
        };
        mesh.SurfaceSetMaterial(0, mat);
        return mesh;
    }

    private static ArrayMesh BuildMosquitoSwarmMesh()
    {
        var st = BeginCritterSurface();
        Color mote = new(0.90f, 0.84f, 0.62f, 0.72f);

        Vector3[] offsets =
        [
            new(-0.24f,  0.14f, -0.10f),
            new( 0.18f,  0.22f,  0.16f),
            new( 0.04f, -0.10f, -0.22f),
            new(-0.16f, -0.14f,  0.20f),
            new( 0.28f,  0.02f, -0.06f),
            new(-0.04f,  0.26f,  0.08f),
            new( 0.12f, -0.18f,  0.04f),
        ];
        foreach (Vector3 o in offsets)
        {
            AddEllipsoid(st, o, new Vector3(0.028f, 0.020f, 0.028f), mote);
        }

        st.GenerateNormals();
        ArrayMesh mesh = st.Commit();
        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };
        mesh.SurfaceSetMaterial(0, mat);
        return mesh;
    }

    private static SurfaceTool BeginCritterSurface()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        return st;
    }

    private static ArrayMesh CommitCritterSurface(SurfaceTool st)
    {
        st.GenerateNormals();
        ArrayMesh mesh = st.Commit();
        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.72f,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };
        mesh.SurfaceSetMaterial(0, mat);
        return mesh;
    }

    private static void AddEllipsoid(SurfaceTool st, Vector3 center, Vector3 radii, Color color)
    {
        const int rings = 5;
        const int segs = 8;

        for (int r = 0; r < rings; r++)
        {
            float phi0 = (r * MathF.PI) / rings;
            float phi1 = ((r + 1) * MathF.PI) / rings;
            for (int s = 0; s < segs; s++)
            {
                float t0 = (s * MathF.Tau) / segs;
                float t1 = ((s + 1) * MathF.Tau) / segs;

                Vector3 p00 = EllipsoidPoint(center, radii, phi0, t0);
                Vector3 p10 = EllipsoidPoint(center, radii, phi1, t0);
                Vector3 p11 = EllipsoidPoint(center, radii, phi1, t1);
                Vector3 p01 = EllipsoidPoint(center, radii, phi0, t1);

                st.SetColor(color); st.AddVertex(p00);
                st.SetColor(color); st.AddVertex(p10);
                st.SetColor(color); st.AddVertex(p11);

                st.SetColor(color); st.AddVertex(p00);
                st.SetColor(color); st.AddVertex(p11);
                st.SetColor(color); st.AddVertex(p01);
            }
        }
    }

    private static Vector3 EllipsoidPoint(Vector3 c, Vector3 r, float phi, float theta) =>
        c + new Vector3(
            r.X * MathF.Sin(phi) * MathF.Cos(theta),
            r.Y * MathF.Cos(phi),
            r.Z * MathF.Sin(phi) * MathF.Sin(theta));
}
