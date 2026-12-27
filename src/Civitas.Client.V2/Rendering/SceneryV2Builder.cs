using System.Collections.Immutable;
using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal sealed class SceneryV2Builder
{
    private sealed class UnitGlideState
    {
        public required Node3D Node { get; init; }
        public required List<Vector2> Samples { get; init; }
        public required WorldRenderSnapshotV2 Snapshot { get; init; }
        public float Progress { get; set; }
        public float SpeedSamplesPerSec { get; init; }
    }

    private readonly CampfireV2Builder _campfire = new();
    private readonly LivingAnimationV2 _livingAnim = new();
    private readonly AmbientCrittersV2Builder _critters = new();
    private readonly EarthWildlifeV2Builder _wildlife = new();
    private readonly BiomeBirdsV2Builder _birds = new();
    private readonly Dictionary<int, Node3D> _unitNodes = [];
    private readonly HashSet<HexCoordV2> _builtSettlements = [];
    private readonly Dictionary<int, UnitGlideState> _activeGlides = [];

    private Node3D? _unitsRoot;
    private Node3D? _settlementsRoot;
    private MultiMeshInstance3D? _rivalBordersMesh;

    private ArrayMesh? _hutMesh;
    private ArrayMesh? _fatherMesh;
    private ArrayMesh? _motherMesh;
    private ArrayMesh? _childMesh;
    private ArrayMesh? _donkeyMesh;
    private ArrayMesh? _runeMesh;
    private ArrayMesh? _sheepMesh;

    public Node3D BuildScenery(WorldRenderSnapshotV2 snapshot, float critterDensity = 1.0f)
    {
        var root = new Node3D { Name = "SceneryV2" };
        var rng = new DeterministicRngV2(2026105u);
        _livingAnim.Clear();

        PreloadHeroMeshes();

        if (snapshot.IsRealEarth)
        {
            if (snapshot.Theme != WorldThemeV2.Earth)
            {
                ExoticWorldSceneryV2Builder.BuildExoticWorldScenery(root, snapshot, ref rng);
                root.AddChild(_birds.BuildBiomeBirds(snapshot, ref rng, critterDensity));
            }
            else
            {
                _unitsRoot = new Node3D { Name = "EarthUnitsV2" };
                _settlementsRoot = new Node3D { Name = "EarthSettlementsV2" };
                root.AddChild(_unitsRoot);
                root.AddChild(_settlementsRoot);

                SyncEarthUnitsAndSettlements(snapshot);
                EarthResourcesV2Builder.BuildEarthResources(root, snapshot, ref rng);
                StylizedCliffsAndPropsV2Builder.BuildAllCliffsAndProps(root, snapshot, ref rng);
                StylizedFoliageV2Builder.BuildAllFoliage(root, snapshot, ref rng);
                root.AddChild(_wildlife.BuildEarthWildlife(snapshot, ref rng, critterDensity));
                root.AddChild(_critters.BuildCritters(snapshot, ref rng, critterDensity));
                root.AddChild(_birds.BuildBiomeBirds(snapshot, ref rng, critterDensity));
            }
        }
        else
        {
            BuildCampfireAshDisc(root, snapshot, snapshot.CampfireXZ);
            root.AddChild(_campfire.BuildCampfire(snapshot));
            BuildHeroSettlementAndFamily(root, snapshot);
            BuildRuneStoneRing(root, snapshot, Vector2.Zero);
            BuildSheepFlock(root, snapshot, new Vector2(-6.35f, -2.0f));
            StylizedCliffsAndPropsV2Builder.BuildAllCliffsAndProps(root, snapshot, ref rng);
            StylizedFoliageV2Builder.BuildAllFoliage(root, snapshot, ref rng);
            root.AddChild(_critters.BuildCritters(snapshot, ref rng, critterDensity));
        }

        // Release temporary glTF import buffers/textures immediately
        GC.Collect();
        GC.WaitForPendingFinalizers();

        return root;
    }

    public void SyncEarthUnitsAndSettlements(WorldRenderSnapshotV2 snapshot)
    {
        if (!snapshot.IsRealEarth || _unitsRoot is null || _settlementsRoot is null)
        {
            return;
        }

        // 1. Sync active mobile units
        var aliveIds = new HashSet<int>();
        if (!snapshot.Units.IsDefaultOrEmpty)
        {
            foreach (UnitRenderStateV2 u in snapshot.Units)
            {
                aliveIds.Add(u.UnitId);
                if (!_unitNodes.TryGetValue(u.UnitId, out Node3D? node))
                {
                    node = CreateUnitNode(u);
                    _unitsRoot.AddChild(node);
                    _unitNodes[u.UnitId] = node;
                    PositionUnitNode(node, u.WorldXZ, snapshot);
                }
                else if (!_activeGlides.ContainsKey(u.UnitId))
                {
                    PositionUnitNode(node, u.WorldXZ, snapshot);
                }
            }
        }

        var toRemove = new List<int>();
        foreach ((int id, Node3D node) in _unitNodes)
        {
            if (!aliveIds.Contains(id))
            {
                toRemove.Add(id);
                _activeGlides.Remove(id);
                node.QueueFree();
            }
        }

        foreach (int id in toRemove)
        {
            _unitNodes.Remove(id);
        }

        // 2. Spawn any newly founded Ur-Siedlungen (player & rival)
        if (!snapshot.Settlements.IsDefaultOrEmpty)
        {
            foreach (SettlementRenderStateV2 s in snapshot.Settlements)
            {
                if (_builtSettlements.Add(s.Hex))
                {
                    if (s.IsPlayerOwned)
                    {
                        SpawnEarthUrSiedlung(_settlementsRoot, snapshot, s.WorldXZ);
                    }
                    else
                    {
                        SpawnRivalOutpost(_settlementsRoot, snapshot, s.WorldXZ, ResolveFactionColor(s.OwnerCivId));
                    }
                }
            }
        }

        // 3. Single batched MultiMesh for rival territory borders (1 draw call)
        SyncRivalBorders(snapshot);
    }

    private void SyncRivalBorders(WorldRenderSnapshotV2 snapshot)
    {
        if (_settlementsRoot is null) return;
        if (_rivalBordersMesh is not null && GodotObject.IsInstanceValid(_rivalBordersMesh))
        {
            _rivalBordersMesh.QueueFree();
            _rivalBordersMesh = null;
        }

        if (snapshot.RivalBorders.IsDefaultOrEmpty) return;

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.65f,
            EmissionEnabled = true,
            Emission = new Color(0.28f, 0.16f, 0.22f),
            EmissionEnergyMultiplier = 0.45f,
        };
        var postMesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.16f, Height = 0.72f, RadialSegments = 6, Material = mat };
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = postMesh,
            InstanceCount = snapshot.RivalBorders.Length,
        };

        for (int i = 0; i < snapshot.RivalBorders.Length; i++)
        {
            RivalBorderMarkerV2 m = snapshot.RivalBorders[i];
            float y = snapshot.SampleHeight(m.WorldXZ.X, m.WorldXZ.Y);
            mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, new Vector3(m.WorldXZ.X, y + 0.36f, m.WorldXZ.Y)));
            mm.SetInstanceColor(i, ResolveFactionColor(m.OwnerCivId));
        }

        _rivalBordersMesh = new MultiMeshInstance3D
        {
            Name = "RivalTerritoryBordersV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _settlementsRoot.AddChild(_rivalBordersMesh);
    }

    private Node3D CreateUnitNode(UnitRenderStateV2 u)
    {
        Node3D group = CreateSettlerFamilyUnitNode(u.UnitId);
        if (!u.IsPlayerOwned)
        {
            Color factionColor = ResolveFactionColor(u.OwnerCivId);
            var flagMat = new StandardMaterial3D
            {
                AlbedoColor = factionColor,
                EmissionEnabled = true,
                Emission = factionColor,
                EmissionEnergyMultiplier = 0.65f,
                Roughness = 0.5f,
            };
            group.AddChild(new MeshInstance3D
            {
                Name = "RivalUnitBanner",
                Mesh = new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.06f, Height = 0.7f, RadialSegments = 8 },
                MaterialOverride = flagMat,
                Position = new Vector3(0f, 2.35f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        return group;
    }

    private void SpawnRivalOutpost(Node3D parent, WorldRenderSnapshotV2 snapshot, Vector2 xz, Color color)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y);
        if (_hutMesh is not null)
        {
            parent.AddChild(new MeshInstance3D
            {
                Name = $"RivalOutpostHut_{xz.X:F0}_{xz.Y:F0}",
                Mesh = _hutMesh,
                Position = new Vector3(xz.X, y - 0.04f, xz.Y),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        AddFactionBanner(parent, snapshot, xz, color, height: 3.1f);
    }

    private static void AddFactionBanner(Node3D parent, WorldRenderSnapshotV2 snapshot, Vector2 xz, Color color, float height)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y);
        var mat = new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 0.55f,
            Roughness = 0.45f,
        };
        parent.AddChild(new MeshInstance3D
        {
            Name = $"RivalSettlementBanner_{xz.X:F0}_{xz.Y:F0}",
            Mesh = new BoxMesh { Size = new Vector3(0.75f, 0.48f, 0.10f) },
            MaterialOverride = mat,
            Position = new Vector3(xz.X, y + height, xz.Y),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static Color ResolveFactionColor(string ownerCivId)
    {
        int hash = StringComparer.Ordinal.GetHashCode(ownerCivId ?? string.Empty);
        return (Math.Abs(hash) % 3) switch
        {
            0 => new Color(0.88f, 0.26f, 0.30f),
            1 => new Color(0.64f, 0.34f, 0.90f),
            _ => new Color(0.92f, 0.54f, 0.20f),
        };
    }

    public void StartUnitGlide(int unitId, ImmutableArray<HexCoordV2> pathHexes, WorldRenderSnapshotV2 snapshot)
    {
        if (pathHexes.IsDefaultOrEmpty || pathHexes.Length < 2 || !_unitNodes.TryGetValue(unitId, out Node3D? node))
        {
            return;
        }

        var ctrl = new List<Vector2>(pathHexes.Length);
        foreach (HexCoordV2 h in pathHexes)
        {
            ctrl.Add(snapshot.HexToWorldXZ(h));
        }

        List<Vector2> samples = TacticalOverlayV2.SampleCatmullRom(ctrl, samplesPerSegment: 14);
        _livingAnim.SetNodeMoving(node, true);
        _activeGlides[unitId] = new UnitGlideState
        {
            Node = node,
            Samples = samples,
            Snapshot = snapshot,
            Progress = 0f,
            SpeedSamplesPerSec = 26f,
        };
    }

    public void UpdateAnimation(double delta)
    {
        _campfire.UpdateAnimation(delta);
        _livingAnim.Update(delta);
        _wildlife.UpdateAnimation(delta);
        _critters.UpdateAnimation(delta);
        _birds.UpdateAnimation(delta);

        if (_activeGlides.Count == 0)
        {
            return;
        }

        float dt = (float)delta;
        var finished = new List<int>();
        foreach ((int unitId, UnitGlideState glide) in _activeGlides)
        {
            if (!GodotObject.IsInstanceValid(glide.Node))
            {
                finished.Add(unitId);
                continue;
            }

            glide.Progress += dt * glide.SpeedSamplesPerSec;
            int maxIdx = glide.Samples.Count - 1;
            if (glide.Progress >= maxIdx)
            {
                PositionUnitNode(glide.Node, glide.Samples[maxIdx], glide.Snapshot);
                _livingAnim.SetNodeMoving(glide.Node, false);
                finished.Add(unitId);
                continue;
            }

            int idx = (int)MathF.Floor(glide.Progress);
            float t = glide.Progress - idx;
            Vector2 pos = glide.Samples[idx].Lerp(glide.Samples[idx + 1], t);
            PositionUnitNode(glide.Node, pos, glide.Snapshot);
        }

        foreach (int id in finished)
        {
            _activeGlides.Remove(id);
        }
    }

    private void PreloadHeroMeshes()
    {
        _hutMesh ??= GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_hut_lod0.glb", GlbAssetLoaderV2.HeroB2Default with { TargetHeight = 2.65f });
        _fatherMesh ??= GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_father_lod0.glb", GlbAssetLoaderV2.HeroB2Default with { TargetHeight = 1.56f });
        _motherMesh ??= GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_mother_lod0.glb", GlbAssetLoaderV2.HeroB2Default with { TargetHeight = 1.46f });
        // Child fix: warm shadow-fill calibration so tunic & face stay bright and sunlit
        _childMesh ??= GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_child_lod0.glb", GlbAssetLoaderV2.HeroChildB2 with { TargetHeight = 1.04f });
        _donkeyMesh ??= GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_donkey_lod0.glb", GlbAssetLoaderV2.HeroB2Default with { TargetHeight = 1.32f });
        _runeMesh ??= GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_runestone_lod0.glb", GlbAssetLoaderV2.SunlitStoneB2 with { TargetHeight = 1.52f });
        _sheepMesh ??= GlbAssetLoaderV2.LoadCalibratedMesh("res://assets/models_b2/b2_sheep_lod0.glb", GlbAssetLoaderV2.BrightWoolB2 with { TargetHeight = 0.84f });
    }

    private Node3D CreateSettlerFamilyUnitNode(int unitId)
    {
        var group = new Node3D { Name = $"SettlerFamilyUnit_{unitId}" };
        _livingAnim.Register(group, LivingMotionKindV2.UnitCluster, unitId * 0.7f);

        // Warm storybook Settler Family cluster; Child rotated to face Mother & camera warmly
        RegisterAnimatedChild(group, "B2SettlerFather", _fatherMesh, new Vector3(0.45f, -0.02f, -0.15f), -24f, LivingMotionKindV2.HumanIdle, 0.2f);
        RegisterAnimatedChild(group, "B2SettlerMother", _motherMesh, new Vector3(-0.68f, -0.02f, 0.42f), 58f, LivingMotionKindV2.HumanIdle, 1.4f);
        RegisterAnimatedChild(group, "B2SettlerChild", _childMesh, new Vector3(0.08f, -0.02f, 0.62f), -132f, LivingMotionKindV2.HumanIdle, 2.5f);
        RegisterAnimatedChild(group, "B2PackDonkey", _donkeyMesh, new Vector3(-1.35f, -0.03f, -0.42f), 38f, LivingMotionKindV2.DonkeyIdle, 0.9f);
        RegisterAnimatedChild(group, "B2CampSheepA", _sheepMesh, new Vector3(1.22f, -0.02f, 0.48f), -45f, LivingMotionKindV2.SheepGraze, 0.5f);
        RegisterAnimatedChild(group, "B2CampSheepB", _sheepMesh, new Vector3(1.55f, -0.02f, -0.35f), 25f, LivingMotionKindV2.SheepGraze, 2.2f);

        return group;
    }

    private void RegisterAnimatedChild(Node3D parent, string name, ArrayMesh? mesh, Vector3 localPos, float yawDeg, LivingMotionKindV2 motion, float phase)
    {
        if (mesh is null) return;
        var mi = new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = localPos,
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        parent.AddChild(mi);
        _livingAnim.Register(mi, motion, phase);
    }

    private void SpawnEarthUrSiedlung(Node3D parent, WorldRenderSnapshotV2 snapshot, Vector2 centerXZ)
    {
        var camp = new Node3D { Name = $"EarthUrSiedlung_{centerXZ.X:F0}_{centerXZ.Y:F0}" };
        parent.AddChild(camp);

        Vector2 hutXZ = centerXZ + new Vector2(-2.25f, -1.15f);
        Vector2 fireXZ = centerXZ + new Vector2(1.05f, 0.75f);

        // B2 Ur-Huette + crackling campfire + ash disc
        BuildCampfireAshDisc(camp, snapshot, fireXZ);
        camp.AddChild(_campfire.BuildCampfireAt(snapshot, fireXZ));

        PlaceMeshOnTerrain(camp, snapshot, "B2NordicHut", _hutMesh, hutXZ, yawDeg: 46f, sink: 0.04f);

        // Settled family with generous natural breathing room around the hearth
        PlaceMeshOnTerrain(camp, snapshot, "B2SettlerFather", _fatherMesh, centerXZ + new Vector2(-0.25f, -0.55f), yawDeg: -26f, sink: 0.02f);
        PlaceMeshOnTerrain(camp, snapshot, "B2SettlerMother", _motherMesh, centerXZ + new Vector2(-1.85f, 1.35f), yawDeg: 60f, sink: 0.02f);
        PlaceMeshOnTerrain(camp, snapshot, "B2SettlerChild", _childMesh, centerXZ + new Vector2(-0.35f, 1.65f), yawDeg: -135f, sink: 0.02f);
        PlaceMeshOnTerrain(camp, snapshot, "B2PackDonkey", _donkeyMesh, centerXZ + new Vector2(-4.45f, 0.45f), yawDeg: 36f, sink: 0.03f);

        // 4 sunlit B2 Rune Stones framing the wider hearth clearing
        BuildRuneStoneRing(camp, snapshot, centerXZ);

        // 3 split-log benches around the campfire
        StylizedCampPropsV2Builder.BuildCampPropsAt(camp, snapshot, fireXZ);

        // Grazing B2 sheep flock on the sunlit meadow beside the settlement
        BuildSheepFlock(camp, snapshot, centerXZ + new Vector2(-5.4f, -3.2f));
    }

    private void BuildHeroSettlementAndFamily(Node3D root, WorldRenderSnapshotV2 snapshot)
    {
        var heroes = new Node3D { Name = "B2HeroesV2" };
        root.AddChild(heroes);

        PlaceMeshOnTerrain(heroes, snapshot, "B2NordicHut", _hutMesh, snapshot.SettlementCenterXZ, yawDeg: 50f, sink: 0.04f);
        PlaceMeshOnTerrain(heroes, snapshot, "B2SettlerFather", _fatherMesh, new Vector2(0.25f, 0.45f), yawDeg: -28f, sink: 0.02f);
        PlaceMeshOnTerrain(heroes, snapshot, "B2SettlerMother", _motherMesh, new Vector2(-1.52f, 2.05f), yawDeg: 62f, sink: 0.02f);
        // Child orientation fix: face bright front & terracotta-cream tunic toward Mother & camera
        PlaceMeshOnTerrain(heroes, snapshot, "B2SettlerChild", _childMesh, new Vector2(-0.18f, 1.98f), yawDeg: -135f, sink: 0.02f);
        PlaceMeshOnTerrain(heroes, snapshot, "B2PackDonkey", _donkeyMesh, new Vector2(-3.95f, 0.45f), yawDeg: 36f, sink: 0.03f);
    }

    private void BuildRuneStoneRing(Node3D root, WorldRenderSnapshotV2 snapshot, Vector2 originXZ)
    {
        if (_runeMesh is null)
        {
            return;
        }

        (Vector2 relXZ, float yawDeg, Vector3 scale, float leanX, float leanZ)[] stones =
        [
            (new(-4.15f,  2.45f),  16f, new(0.92f, 0.86f, 0.88f),  3.2f, -2.5f),
            (new(-1.85f,  4.85f), -18f, new(1.04f, 0.94f, 0.96f), -2.8f,  3.4f),
            (new( 4.25f,  3.45f), -56f, new(0.88f, 1.04f, 0.92f),  3.6f,  2.2f),
            (new( 3.95f, -2.45f), -78f, new(1.08f, 1.12f, 1.00f), -2.4f, -3.5f),
        ];

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = _runeMesh,
            InstanceCount = stones.Length,
        };

        for (int i = 0; i < stones.Length; i++)
        {
            (Vector2 relXZ, float yawDeg, Vector3 s, float leanX, float leanZ) = stones[i];
            Vector2 xz = originXZ + relXZ;
            float y = snapshot.SampleHeight(xz.X, xz.Y) - 0.08f;
            Basis b = Basis.FromEuler(new Vector3(Mathf.DegToRad(leanX), Mathf.DegToRad(yawDeg), Mathf.DegToRad(leanZ)))
                .Scaled(s);
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(xz.X, y, xz.Y)));
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "B2RuneStonesMultiMeshV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private void BuildSheepFlock(Node3D root, WorldRenderSnapshotV2 snapshot, Vector2 flockCenter)
    {
        if (_sheepMesh is null)
        {
            return;
        }

        (Vector2 relXZ, float yawDeg, float scale)[] flock =
        [
            (new(-1.40f,  0.55f),   22f, 1.02f),
            (new(-0.55f, -0.25f),   68f, 0.96f),
            (new( 0.65f, -1.15f), -115f, 1.04f),
            (new( 1.45f, -0.45f),  -48f, 0.94f),
            (new(-0.20f,  1.15f),  105f, 0.98f),
        ];

        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = _sheepMesh,
            InstanceCount = flock.Length,
        };

        for (int i = 0; i < flock.Length; i++)
        {
            (Vector2 relXZ, float yawDeg, float s) = flock[i];
            Vector2 xz = flockCenter + relXZ;
            float y = MathF.Max(snapshot.SampleHeight(xz.X, xz.Y), snapshot.WaterLevel + 0.08f) - 0.02f;
            Basis b = Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(yawDeg), 0f)).Scaled(new Vector3(s, s, s));
            mm.SetInstanceTransform(i, new Transform3D(b, new Vector3(xz.X, y, xz.Y)));
        }

        root.AddChild(new MultiMeshInstance3D
        {
            Name = "B2GrazingSheepFlockV2",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void PositionUnitNode(Node3D node, Vector2 xz, WorldRenderSnapshotV2 snapshot)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y);
        node.Position = new Vector3(xz.X, y, xz.Y);
    }

    private static void AddMeshChild(Node3D parent, string name, ArrayMesh? mesh, Vector3 localPos, float yawDeg)
    {
        if (mesh is null)
        {
            return;
        }

        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = localPos,
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void PlaceMeshOnTerrain(
        Node3D parent,
        WorldRenderSnapshotV2 snapshot,
        string name,
        ArrayMesh? mesh,
        Vector2 xz,
        float yawDeg,
        float sink)
    {
        if (mesh is null)
        {
            return;
        }

        float y = snapshot.SampleHeight(xz.X, xz.Y) - sink;
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildCampfireAshDisc(Node3D root, WorldRenderSnapshotV2 snapshot, Vector2 centerXZ)
    {
        const int segments = 20;
        const float radius = 0.88f;
        const float yOffset = 0.022f;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Vector3 centerPos = new(centerXZ.X, snapshot.SampleHeight(centerXZ.X, centerXZ.Y) + yOffset, centerXZ.Y);
        var ashCenter = new Color(0.16f, 0.13f, 0.11f, 0.85f);
        var ashEdge = new Color(0.16f, 0.13f, 0.11f, 0.0f);

        for (int i = 0; i < segments; i++)
        {
            float a0 = i * MathF.Tau / segments;
            float a1 = (i + 1) * MathF.Tau / segments;
            Vector2 p0 = centerXZ + (new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius);
            Vector2 p1 = centerXZ + (new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius);

            st.SetColor(ashCenter);
            st.SetNormal(Vector3.Up);
            st.AddVertex(centerPos);

            st.SetColor(ashEdge);
            st.SetNormal(Vector3.Up);
            st.AddVertex(new Vector3(p0.X, snapshot.SampleHeight(p0.X, p0.Y) + yOffset, p0.Y));

            st.SetColor(ashEdge);
            st.SetNormal(Vector3.Up);
            st.AddVertex(new Vector3(p1.X, snapshot.SampleHeight(p1.X, p1.Y) + yOffset, p1.Y));
        }

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.95f,
            Metallic = 0f,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        root.AddChild(new MeshInstance3D
        {
            Name = "CampfireAshDecalV2",
            Mesh = st.Commit(),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
