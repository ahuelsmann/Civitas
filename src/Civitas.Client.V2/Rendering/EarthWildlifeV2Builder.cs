using Civitas.Client.V2.World;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class EarthWildlifeV2Builder
{
    private enum WildlifeSpeciesV2
    {
        Horse = 0,
        Lion = 1,
        Crocodile = 2,
        Bear = 3,
        Wolf = 4,
    }

    private sealed class WildlifeAgent
    {
        public required Vector2 HomeXZ { get; init; }
        public required float PatrolRadius { get; init; }
        public required float Speed { get; init; }
        public required float Phase { get; init; }
        public required float Scale { get; init; }
    }

    private sealed class WildlifeGroup
    {
        public required WildlifeSpeciesV2 Species { get; init; }
        public required MultiMesh MultiMesh { get; init; }
        public required List<WildlifeAgent> Agents { get; init; }
    }

    private static readonly GlbCalibrationV2 WildlifeSunlitB2 = new(
        TargetHeight: 1.0f,
        Metallic: 0.0f,
        Roughness: 0.78f,
        BrightnessLift: 1.24f,
        SaturationBoost: 1.14f,
        GenerateLods: true,
        ShadowFillTint: new Color(0.84f, 0.78f, 0.66f));

    private readonly List<WildlifeGroup> _groups = [];
    private WorldRenderSnapshotV2? _snapshot;
    private double _elapsed;

    public Node3D BuildEarthWildlife(WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng, float densityMultiplier = 1.0f)
    {
        _groups.Clear();
        _snapshot = snapshot;
        _elapsed = 0.0;

        var root = new Node3D { Name = "EarthWildlifeV2" };
        if (!snapshot.IsRealEarth || snapshot.Theme != WorldThemeV2.Earth)
        {
            return root;
        }

        Vector2 startXZ = snapshot.HexToWorldXZ(snapshot.SettlerUnitHex);

        var horses = new List<WildlifeAgent>();
        var lions = new List<WildlifeAgent>();
        var crocs = new List<WildlifeAgent>();
        var bears = new List<WildlifeAgent>();
        var wolves = new List<WildlifeAgent>();

        // Curated visible wildlife near the starting region so the living ecosystem greets the player immediately
        TryAddCurated(horses, snapshot, startXZ + new Vector2(8.8f, -4.6f), 2.8f, 0.55f, 1.02f, ref rng);
        TryAddCurated(horses, snapshot, startXZ + new Vector2(10.6f, -3.2f), 2.4f, 0.50f, 0.94f, ref rng);
        TryAddCurated(horses, snapshot, startXZ + new Vector2(9.2f, -1.9f), 2.6f, 0.52f, 0.98f, ref rng);
        TryAddCurated(bears, snapshot, startXZ + new Vector2(-8.4f, -6.2f), 2.2f, 0.36f, 1.04f, ref rng);
        TryAddCurated(wolves, snapshot, startXZ + new Vector2(-10.2f, 4.8f), 3.0f, 0.62f, 0.96f, ref rng);
        TryAddCurated(wolves, snapshot, startXZ + new Vector2(-9.0f, 6.2f), 2.8f, 0.58f, 0.92f, ref rng);

        // Curated basking crocodile near nearest coastal/shore tile around start
        if (TryFindNearbyShore(snapshot, startXZ, out Vector2 shoreXZ))
        {
            AddAgent(crocs, shoreXZ, patrolRadius: 1.25f, speed: 0.22f, scale: 1.05f, ref rng);
        }

        float chanceScale = Mathf.Clamp(densityMultiplier, 0.65f, 1.35f);
        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                if ((center - startXZ).Length() < 9.5f) continue;

                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                float h = snapshot.SampleHeight(center.X, center.Y);
                if (h < snapshot.WaterLevel + 0.08f) continue;

                if (tk is TerrainKind.Plains or TerrainKind.Grassland && horses.Count < 48 && rng.NextFloat() < 0.022f * chanceScale)
                {
                    AddAgent(horses, center, 2.8f, 0.52f, rng.Range(0.92f, 1.12f), ref rng);
                    AddAgent(horses, center + new Vector2(1.4f, 0.9f), 2.5f, 0.48f, rng.Range(0.88f, 1.05f), ref rng);
                }
                else if (tk is TerrainKind.Desert or TerrainKind.Plains && lions.Count < 32 && rng.NextFloat() < 0.016f * chanceScale)
                {
                    AddAgent(lions, center, 2.4f, 0.42f, rng.Range(0.94f, 1.12f), ref rng);
                    if (rng.NextFloat() < 0.65f)
                    {
                        AddAgent(lions, center + new Vector2(-1.2f, 1.1f), 2.2f, 0.38f, rng.Range(0.88f, 1.02f), ref rng);
                    }
                }
                else if ((tk == TerrainKind.Marsh || (h < snapshot.WaterLevel + 0.55f && tk is TerrainKind.Grassland or TerrainKind.Desert or TerrainKind.Jungle)) &&
                         crocs.Count < 34 && rng.NextFloat() < 0.025f * chanceScale)
                {
                    AddAgent(crocs, center, 1.3f, 0.22f, rng.Range(0.90f, 1.15f), ref rng);
                }
                else if (tk is TerrainKind.Forest or TerrainKind.Tundra or TerrainKind.Hills && bears.Count < 28 && rng.NextFloat() < 0.014f * chanceScale)
                {
                    AddAgent(bears, center, 2.2f, 0.35f, rng.Range(0.92f, 1.14f), ref rng);
                }
                else if (tk is TerrainKind.Forest or TerrainKind.Tundra or TerrainKind.Hills && wolves.Count < 38 && rng.NextFloat() < 0.016f * chanceScale)
                {
                    AddAgent(wolves, center, 3.0f, 0.62f, rng.Range(0.90f, 1.08f), ref rng);
                    AddAgent(wolves, center + new Vector2(1.1f, -0.9f), 2.8f, 0.58f, rng.Range(0.86f, 1.02f), ref rng);
                }
            }
        }

        EmitSpecies(root, WildlifeSpeciesV2.Horse, "WildlifeHorsesV2", "res://assets/models_b2/b2_horse_lod1.glb", 1.56f, horses);
        EmitSpecies(root, WildlifeSpeciesV2.Lion, "WildlifeLionsV2", "res://assets/models_b2/b2_lion_lod1.glb", 1.18f, lions);
        EmitSpecies(root, WildlifeSpeciesV2.Crocodile, "WildlifeCrocodilesV2", "res://assets/models_b2/b2_crocodile_lod1.glb", 0.56f, crocs);
        EmitSpecies(root, WildlifeSpeciesV2.Bear, "WildlifeBearsV2", "res://assets/models_b2/b2_bear_lod1.glb", 1.38f, bears);
        EmitSpecies(root, WildlifeSpeciesV2.Wolf, "WildlifeWolvesV2", "res://assets/models_b2/b2_wolf_lod1.glb", 0.94f, wolves);

        UpdateAnimation(0.016);
        return root;
    }

    public void UpdateAnimation(double delta)
    {
        if (_snapshot is null || _groups.Count == 0) return;

        _elapsed += delta;
        float t = (float)_elapsed;

        foreach (WildlifeGroup group in _groups)
        {
            for (int i = 0; i < group.Agents.Count; i++)
            {
                WildlifeAgent a = group.Agents[i];
                float phaseT = (t * a.Speed) + a.Phase;

                float angle = phaseT * 0.45f;
                float nextAngle = angle + 0.08f;
                float bob = 0f;
                float pitch = 0f;

                if (group.Species == WildlifeSpeciesV2.Horse)
                {
                    // Gentle trotting with periodic grazing pauses
                    float cycle = phaseT % 5.0f;
                    bool grazing = cycle > 3.2f;
                    float moveT = grazing ? MathF.Floor(phaseT / 5.0f) * 3.2f + 3.2f : MathF.Floor(phaseT / 5.0f) * 3.2f + cycle;
                    angle = (moveT * 0.42f) + a.Phase;
                    nextAngle = angle + 0.08f;
                    bob = grazing ? 0f : MathF.Abs(MathF.Sin(phaseT * 7.2f)) * 0.08f;
                    pitch = grazing ? 0.14f + (MathF.Sin(phaseT * 2.2f) * 0.05f) : 0f;
                }
                else if (group.Species == WildlifeSpeciesV2.Crocodile)
                {
                    // Slow basking & gentle coastal glide
                    angle = (phaseT * 0.18f) + a.Phase;
                    nextAngle = angle + 0.06f;
                    pitch = 0f;
                }
                else
                {
                    // Prowling gait for Lions, Bears, Wolves
                    bob = MathF.Abs(MathF.Sin(phaseT * 5.6f)) * 0.055f;
                }

                Vector2 pos = a.HomeXZ + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * a.PatrolRadius);
                Vector2 ahead = a.HomeXZ + (new Vector2(MathF.Cos(nextAngle), MathF.Sin(nextAngle)) * a.PatrolRadius);
                float yaw = MathF.Atan2(ahead.X - pos.X, ahead.Y - pos.Y);
                float groundY = MathF.Max(_snapshot.SampleHeight(pos.X, pos.Y), _snapshot.WaterLevel + 0.03f);

                Basis basis = Basis.FromEuler(new Vector3(pitch, yaw, 0f)).Scaled(new Vector3(a.Scale, a.Scale, a.Scale));
                group.MultiMesh.SetInstanceTransform(i, new Transform3D(basis, new Vector3(pos.X, groundY + bob - 0.03f, pos.Y)));
            }
        }
    }

    private void EmitSpecies(Node3D root, WildlifeSpeciesV2 species, string name, string resPath, float targetHeight, List<WildlifeAgent> agents)
    {
        if (agents.Count == 0) return;

        ArrayMesh? mesh = GlbAssetLoaderV2.LoadCalibratedMesh(resPath, WildlifeSunlitB2 with { TargetHeight = targetHeight });
        if (mesh is null) return;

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
            LodBias = 0.55f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        _groups.Add(new WildlifeGroup { Species = species, MultiMesh = mm, Agents = agents });
    }

    private static void TryAddCurated(
        List<WildlifeAgent> list,
        WorldRenderSnapshotV2 snapshot,
        Vector2 pos,
        float patrolRadius,
        float speed,
        float scale,
        ref DeterministicRngV2 rng)
    {
        float h = snapshot.SampleHeight(pos.X, pos.Y);
        if (h < snapshot.WaterLevel + 0.12f) return;
        AddAgent(list, pos, patrolRadius, speed, scale, ref rng);
    }

    private static bool TryFindNearbyShore(WorldRenderSnapshotV2 snapshot, Vector2 origin, out Vector2 shoreXZ)
    {
        for (float r = 6.0f; r <= 20.0f; r += 2.0f)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = i * MathF.Tau / 16f;
                Vector2 p = origin + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * r);
                float h = snapshot.SampleHeight(p.X, p.Y);
                if (h >= snapshot.WaterLevel + 0.04f && h <= snapshot.WaterLevel + 0.42f)
                {
                    shoreXZ = p;
                    return true;
                }
            }
        }

        shoreXZ = Vector2.Zero;
        return false;
    }

    private static void AddAgent(List<WildlifeAgent> list, Vector2 homeXZ, float patrolRadius, float speed, float scale, ref DeterministicRngV2 rng)
    {
        list.Add(new WildlifeAgent
        {
            HomeXZ = homeXZ,
            PatrolRadius = patrolRadius,
            Speed = speed * rng.Range(0.86f, 1.16f),
            Phase = rng.Range(0f, MathF.Tau * 2f),
            Scale = scale,
        });
    }
}
