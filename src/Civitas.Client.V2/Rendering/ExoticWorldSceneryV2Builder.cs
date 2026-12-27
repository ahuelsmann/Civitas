using Civitas.Client.V2.World;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client.V2.Rendering;

internal static class ExoticWorldSceneryV2Builder
{
    private const int ChunksX = 4;
    private const int ChunksZ = 2;
    private const int TotalChunks = ChunksX * ChunksZ;

    // Generous, non-overlapping geodesic dome offsets (center-to-center >= 8.4m so solar panels never touch)
    private static readonly (Vector2 RelXZ, float YawDeg, bool IsMain, string Name)[] DomeLayout =
    [
        (new( 0.0f, -0.6f),  22f, true,  "PrimaryHabitatDome"),
        (new( 7.6f, -4.6f), -34f, false, "HydroponicsDome"),
        (new(-6.9f,  4.0f),  58f, false, "ResearchDome"),
    ];

    public static void BuildExoticWorldScenery(Node3D root, WorldRenderSnapshotV2 snapshot, ref DeterministicRngV2 rng)
    {
        Vector2 baseXZ = snapshot.HexToWorldXZ(snapshot.SettlerUnitHex);
        Vector2[] domeCenters = BuildColonyOutpostDomes(root, snapshot, baseXZ);

        switch (snapshot.Theme)
        {
            case WorldThemeV2.Mars:
                BuildTintedBoulders(root, snapshot, baseXZ, domeCenters, new Color(1.18f, 0.68f, 0.48f), ref rng);
                break;

            case WorldThemeV2.Moon:
                BuildTintedBoulders(root, snapshot, baseXZ, domeCenters, new Color(0.86f, 0.88f, 0.94f), ref rng);
                break;

            case WorldThemeV2.Exoplanet:
                BuildExoplanetSporeForests(root, snapshot, baseXZ, domeCenters, ref rng);
                BuildExoplanetCrystalSpires(root, snapshot, baseXZ, domeCenters, ref rng);
                BuildTintedBoulders(root, snapshot, baseXZ, domeCenters, new Color(0.62f, 0.56f, 0.90f), ref rng);
                break;
        }
    }

    private static Vector2[] BuildColonyOutpostDomes(Node3D root, WorldRenderSnapshotV2 snapshot, Vector2 baseXZ)
    {
        var centers = new Vector2[DomeLayout.Length];
        for (int i = 0; i < DomeLayout.Length; i++)
        {
            centers[i] = baseXZ + DomeLayout[i].RelXZ;
        }

        ArrayMesh? domeMain = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_mars_dome_lod0.glb",
            GlbAssetLoaderV2.ColonyDomeB2 with { TargetHeight = 3.55f });
        ArrayMesh? domeSide = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_mars_dome_lod0.glb",
            GlbAssetLoaderV2.ColonyDomeB2 with { TargetHeight = 2.40f });

        if (domeMain is null)
        {
            return centers;
        }

        var outpost = new Node3D { Name = "ColonyOutpostDomesV2" };
        root.AddChild(outpost);

        for (int i = 0; i < DomeLayout.Length; i++)
        {
            (_, float yawDeg, bool isMain, string name) = DomeLayout[i];
            ArrayMesh? mesh = isMain ? domeMain : domeSide;
            if (mesh is null) continue;
            PlaceDome(outpost, snapshot, name, mesh, centers[i], yawDeg);
        }

        // Pressurized metallic/white transit walkways connecting the 3 domes + compact landing pad & beacon
        BuildPressurizedWalkwaysAndPad(outpost, snapshot, baseXZ, centers);

        Color beaconColor = snapshot.Theme == WorldThemeV2.Exoplanet
            ? new Color(0.32f, 0.96f, 0.94f)
            : new Color(1.0f, 0.78f, 0.46f);
        outpost.AddChild(new OmniLight3D
        {
            Name = "OutpostBeaconLightV2",
            Position = new Vector3(baseXZ.X, snapshot.SampleHeight(baseXZ.X, baseXZ.Y) + 3.2f, baseXZ.Y),
            LightColor = beaconColor,
            LightEnergy = 2.5f,
            OmniRange = 18.0f,
            OmniAttenuation = 1.35f,
            ShadowEnabled = false,
        });

        return centers;
    }

    private static void BuildExoplanetSporeForests(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        Vector2 baseXZ,
        Vector2[] domeCenters,
        ref DeterministicRngV2 rng)
    {
        ArrayMesh? sporeMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_exo_spore_tree_lod0.glb",
            GlbAssetLoaderV2.ExoBiolumB2 with { TargetHeight = 3.70f });
        if (sporeMesh is null) return;

        var chunks = CreateColoredChunks();
        var placedPositions = new List<Vector2>(256);
        const float minSpacingSq = 5.8f * 5.8f;
        EnableMeshInstanceColor(sporeMesh);

        // Airy scenic alien grove framing the wide bioluminescent clearing (12-17m out)
        Vector2[] curated =
        [
            baseXZ + new Vector2(-13.8f, -6.5f),
            baseXZ + new Vector2(-9.2f, -12.4f),
            baseXZ + new Vector2(13.6f, -9.8f),
            baseXZ + new Vector2(15.2f,  1.2f),
            baseXZ + new Vector2(-14.8f,  6.4f),
        ];
        foreach (Vector2 p in curated)
        {
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (h < snapshot.WaterLevel + 0.14f) continue;
            float s = rng.Range(0.88f, 1.18f);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s, s * rng.Range(0.95f, 1.15f), s));
            chunks[ResolveChunkIndex(p, snapshot)].Add((new Transform3D(b, new Vector3(p.X, h - 0.10f, p.Y)), SampleExoFloraTint(p, snapshot)));
            placedPositions.Add(p);
        }

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                bool spawn = tk switch
                {
                    TerrainKind.Forest or TerrainKind.Jungle => rng.NextFloat() < 0.56f,
                    TerrainKind.Grassland or TerrainKind.Plains => rng.NextFloat() < 0.18f,
                    _ => false,
                };
                if (!spawn) continue;

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                float a = rng.Range(0f, MathF.Tau);
                Vector2 p = center + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * rng.Range(0.2f, snapshot.HexRadius * 0.72f));

                if (IsInOpenCompoundZone(p, baseXZ, domeCenters, compoundRadius: 12.5f)) continue;
                if (IsTooClose(p, placedPositions, minSpacingSq)) continue;

                float h = snapshot.SampleHeight(p.X, p.Y);
                if (h < snapshot.WaterLevel + 0.24f || h > 5.0f) continue;

                float s = rng.Range(0.76f, 1.24f);
                Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.04f, 0.04f), rng.Range(0f, MathF.Tau), rng.Range(-0.04f, 0.04f)))
                    .Scaled(new Vector3(s, s * rng.Range(0.92f, 1.18f), s));
                chunks[ResolveChunkIndex(p, snapshot)].Add((new Transform3D(b, new Vector3(p.X, h - 0.12f, p.Y)), SampleExoFloraTint(p, snapshot)));
                placedPositions.Add(p);
            }
        }

        EmitColoredChunks(root, "ExoSporeTree", sporeMesh, chunks, castShadows: true, visEnd: 98.0f);
    }

    private static void BuildExoplanetCrystalSpires(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        Vector2 baseXZ,
        Vector2[] domeCenters,
        ref DeterministicRngV2 rng)
    {
        ArrayMesh? crystalMesh = GlbAssetLoaderV2.LoadCalibratedMesh(
            "res://assets/models_b2/b2_exo_crystal_lod0.glb",
            GlbAssetLoaderV2.ExoBiolumB2 with { TargetHeight = 2.45f, BrightnessLift = 1.32f });
        if (crystalMesh is null) return;

        var chunks = CreateColoredChunks();
        var placedPositions = new List<Vector2>(192);
        const float minSpacingSq = 4.8f * 4.8f;
        EnableMeshInstanceColor(crystalMesh);

        // Dignified outer crystal spire landmarks framing the glowing clearing
        Vector2[] curated =
        [
            baseXZ + new Vector2( 11.8f, -1.4f),
            baseXZ + new Vector2(-11.4f, -2.6f),
            baseXZ + new Vector2(  2.2f, -12.0f),
            baseXZ + new Vector2( 10.2f,  7.6f),
        ];
        foreach (Vector2 p in curated)
        {
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (h < snapshot.WaterLevel + 0.10f) continue;
            float s = rng.Range(0.85f, 1.22f);
            Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.06f, 0.06f), rng.Range(0f, MathF.Tau), rng.Range(-0.06f, 0.06f)))
                .Scaled(new Vector3(s, s * rng.Range(0.95f, 1.22f), s));
            chunks[ResolveChunkIndex(p, snapshot)].Add((new Transform3D(b, new Vector3(p.X, h - 0.08f, p.Y)), SampleExoFloraTint(p, snapshot)));
            placedPositions.Add(p);
        }

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                bool spawn = (tk is TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.Volcano && rng.NextFloat() < 0.52f) ||
                             (tk is TerrainKind.Grassland or TerrainKind.Plains && rng.NextFloat() < 0.11f);
                if (!spawn) continue;

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                float a = rng.Range(0f, MathF.Tau);
                Vector2 p = center + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * rng.Range(0.2f, snapshot.HexRadius * 0.7f));

                if (IsInOpenCompoundZone(p, baseXZ, domeCenters, compoundRadius: 11.8f)) continue;
                if (IsTooClose(p, placedPositions, minSpacingSq)) continue;

                float h = snapshot.SampleHeight(p.X, p.Y);
                if (h < snapshot.WaterLevel + 0.16f) continue;

                float s = tk is TerrainKind.Mountain or TerrainKind.Volcano
                    ? rng.Range(1.10f, 1.55f)
                    : rng.Range(0.68f, 1.15f);
                Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.08f, 0.08f), rng.Range(0f, MathF.Tau), rng.Range(-0.08f, 0.08f)))
                    .Scaled(new Vector3(s, s * rng.Range(0.95f, 1.25f), s));
                chunks[ResolveChunkIndex(p, snapshot)].Add((new Transform3D(b, new Vector3(p.X, h - 0.10f, p.Y)), SampleExoFloraTint(p, snapshot)));
                placedPositions.Add(p);
            }
        }

        EmitColoredChunks(root, "ExoCrystalSpire", crystalMesh, chunks, castShadows: true, visEnd: 105.0f);
    }

    private static void BuildTintedBoulders(
        Node3D root,
        WorldRenderSnapshotV2 snapshot,
        Vector2 baseXZ,
        Vector2[] domeCenters,
        Color rockTint,
        ref DeterministicRngV2 rng)
    {
        var rockMat = new StandardMaterial3D
        {
            AlbedoColor = rockTint,
            AlbedoTexture = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_cliff_albedo.png", maxSize: 512),
            NormalEnabled = true,
            NormalTexture = GlbAssetLoaderV2.LoadTexture2D("res://assets/textures_b2/b2_cliff_normal.png", maxSize: 512),
            Roughness = 0.86f,
            Metallic = 0.0f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };

        ArrayMesh? rock1 = GlbAssetLoaderV2.LoadMegaKitMesh(
            "res://assets/megakit/Rock_Medium_1.gltf",
            new MegaKitLoadOptionsV2(TargetHeight: 1.0f, GenerateLods: true, OverrideMaterial: rockMat));
        if (rock1 is null) return;

        var chunks = CreateChunks();
        var placedPositions = new List<Vector2>(256);
        const float minSpacingSq = 5.2f * 5.2f;

        // Loose natural outer-rim boulder clusters (13-17m away so sunlit dunes breathe!)
        Vector2[] curated =
        [
            baseXZ + new Vector2(-13.2f, -7.8f),
            baseXZ + new Vector2( 14.5f, -7.2f),
            baseXZ + new Vector2( 13.8f,  6.2f),
            baseXZ + new Vector2(-13.6f,  8.4f),
        ];
        foreach (Vector2 p in curated)
        {
            float h = snapshot.SampleHeight(p.X, p.Y);
            if (snapshot.Theme == WorldThemeV2.Exoplanet && h < snapshot.WaterLevel + 0.15f) continue;
            float s = rng.Range(1.25f, 2.05f);
            Basis b = Basis.FromEuler(new Vector3(0f, rng.Range(0f, MathF.Tau), 0f)).Scaled(new Vector3(s * 1.25f, s * 0.85f, s));
            chunks[ResolveChunkIndex(p, snapshot)].Add(new Transform3D(b, new Vector3(p.X, h - 0.25f, p.Y)));
            placedPositions.Add(p);
        }

        for (int row = 0; row < snapshot.GridHeight; row++)
        {
            for (int col = 0; col < snapshot.GridWidth; col++)
            {
                TerrainKind tk = snapshot.GetTerrainAtOffset(col, row);
                bool spawn = tk is TerrainKind.Mountain or TerrainKind.Hills or TerrainKind.Volcano ||
                             (snapshot.Theme is WorldThemeV2.Mars or WorldThemeV2.Moon && rng.NextFloat() < 0.16f);
                if (!spawn) continue;

                Vector2 center = snapshot.OffsetToWorldXZ(col, row);
                if (IsInOpenCompoundZone(center, baseXZ, domeCenters, compoundRadius: 11.8f)) continue;
                if (IsTooClose(center, placedPositions, minSpacingSq)) continue;

                float h = snapshot.SampleHeight(center.X, center.Y);
                if (snapshot.Theme == WorldThemeV2.Exoplanet && h < snapshot.WaterLevel + 0.25f) continue;

                bool isMtn = tk is TerrainKind.Mountain or TerrainKind.Volcano;
                float sx = isMtn ? rng.Range(2.4f, 3.8f) : rng.Range(1.1f, 2.0f);
                float sy = isMtn ? rng.Range(2.0f, 3.4f) : rng.Range(0.75f, 1.35f);
                float sz = isMtn ? rng.Range(2.1f, 3.3f) : rng.Range(1.0f, 1.8f);
                Basis b = Basis.FromEuler(new Vector3(rng.Range(-0.08f, 0.08f), rng.Range(0f, MathF.Tau), rng.Range(-0.08f, 0.08f)))
                    .Scaled(new Vector3(sx, sy, sz));
                chunks[ResolveChunkIndex(center, snapshot)].Add(new Transform3D(b, new Vector3(center.X, h - (sy * 0.24f), center.Y)));
                placedPositions.Add(center);
            }
        }

        EmitChunks(root, "ExoticBoulder", rock1, chunks, castShadows: true, visEnd: 110.0f);
    }

    private static void PlaceDome(Node3D parent, WorldRenderSnapshotV2 snapshot, string name, ArrayMesh mesh, Vector2 xz, float yawDeg)
    {
        float y = snapshot.SampleHeight(xz.X, xz.Y) - 0.08f;
        parent.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = new Vector3(xz.X, y, xz.Y),
            RotationDegrees = new Vector3(0f, yawDeg, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void BuildPressurizedWalkwaysAndPad(
        Node3D outpost,
        WorldRenderSnapshotV2 snapshot,
        Vector2 baseXZ,
        Vector2[] centers)
    {
        var tubeMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.84f, 0.87f, 0.90f),
            Metallic = 0.25f,
            Roughness = 0.42f,
        };
        var accentMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.34f, 0.40f),
            Metallic = 0.35f,
            Roughness = 0.55f,
        };
        Color beaconGlow = snapshot.Theme == WorldThemeV2.Exoplanet
            ? new Color(0.28f, 0.96f, 0.94f)
            : new Color(1.0f, 0.72f, 0.30f);
        var beaconMat = new StandardMaterial3D
        {
            AlbedoColor = beaconGlow,
            EmissionEnabled = true,
            Emission = beaconGlow,
            EmissionEnergyMultiplier = 2.6f,
            Roughness = 0.25f,
        };

        // Connect PrimaryHabitatDome (0) to HydroponicsDome (1) and ResearchDome (2)
        for (int i = 1; i < centers.Length; i++)
        {
            Vector2 a = centers[0];
            Vector2 b = centers[i];
            Vector2 mid = (a + b) * 0.5f;
            float dist = (b - a).Length();
            float len = MathF.Max(1.0f, dist - 3.6f);
            float yaw = MathF.Atan2(b.X - a.X, b.Y - a.Y);
            float y = snapshot.SampleHeight(mid.X, mid.Y) + 0.52f;

            outpost.AddChild(new MeshInstance3D
            {
                Name = $"TransitWalkway_{i}",
                Mesh = new BoxMesh { Size = new Vector3(0.85f, 0.72f, len) },
                MaterialOverride = tubeMat,
                Position = new Vector3(mid.X, y, mid.Y),
                Rotation = new Vector3(0f, yaw, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }

        // Compact octagonal landing pad + warm beacon tower southeast of PrimaryHabitatDome
        Vector2 padXZ = baseXZ + new Vector2(4.4f, 4.8f);
        float maxPadGround = MathF.Max(
            MathF.Max(snapshot.SampleHeight(padXZ.X, padXZ.Y), snapshot.SampleHeight(padXZ.X + 2.4f, padXZ.Y)),
            MathF.Max(snapshot.SampleHeight(padXZ.X - 2.4f, padXZ.Y), snapshot.SampleHeight(padXZ.X, padXZ.Y + 2.4f)));
        float padTopY = maxPadGround + 0.18f;
        outpost.AddChild(new MeshInstance3D
        {
            Name = "ColonyLandingPadV2",
            Mesh = new CylinderMesh { TopRadius = 2.65f, BottomRadius = 3.05f, Height = 0.72f, RadialSegments = 8 },
            MaterialOverride = accentMat,
            Position = new Vector3(padXZ.X, padTopY - 0.36f, padXZ.Y),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
        outpost.AddChild(new MeshInstance3D
        {
            Name = "ColonyLandingPadRingV2",
            Mesh = new TorusMesh { InnerRadius = 1.95f, OuterRadius = 2.22f, Rings = 16, RingSegments = 8 },
            MaterialOverride = beaconMat,
            Position = new Vector3(padXZ.X, padTopY + 0.03f, padXZ.Y),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        outpost.AddChild(new MeshInstance3D
        {
            Name = "ColonyBeaconMastV2",
            Mesh = new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.18f, Height = 2.8f, RadialSegments = 8 },
            MaterialOverride = tubeMat,
            Position = new Vector3(padXZ.X + 2.8f, padTopY + 1.2f, padXZ.Y - 1.4f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
        outpost.AddChild(new MeshInstance3D
        {
            Name = "ColonyBeaconOrbV2",
            Mesh = new SphereMesh { Radius = 0.26f, RadialSegments = 12, Rings = 8 },
            MaterialOverride = beaconMat,
            Position = new Vector3(padXZ.X + 2.8f, padTopY + 2.75f, padXZ.Y - 1.4f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static bool IsInOpenCompoundZone(Vector2 p, Vector2 baseXZ, Vector2[] domeCenters, float compoundRadius)
    {
        if ((p - baseXZ).Length() < compoundRadius) return true;
        if (MathF.Abs(p.X - baseXZ.X) < 8.5f && p.Y > baseXZ.Y - 1.0f && p.Y < baseXZ.Y + 14.0f) return true;

        foreach (Vector2 dc in domeCenters)
        {
            if ((p - dc).Length() < 6.2f) return true;
        }

        return false;
    }

    private static bool IsTooClose(Vector2 p, List<Vector2> existing, float minDistSq)
    {
        for (int i = 0; i < existing.Count; i++)
        {
            if ((p - existing[i]).LengthSquared() < minDistSq) return true;
        }

        return false;
    }

    private static List<Transform3D>[] CreateChunks()
    {
        var chunks = new List<Transform3D>[TotalChunks];
        for (int i = 0; i < TotalChunks; i++) chunks[i] = [];
        return chunks;
    }

    private static List<(Transform3D Xform, Color Tint)>[] CreateColoredChunks()
    {
        var chunks = new List<(Transform3D, Color)>[TotalChunks];
        for (int i = 0; i < TotalChunks; i++) chunks[i] = [];
        return chunks;
    }

    private static void EnableMeshInstanceColor(ArrayMesh mesh)
    {
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            if (mesh.SurfaceGetMaterial(s) is ShaderMaterial sm)
            {
                sm.SetShaderParameter("use_instance_color", true);
            }
        }
    }

    private static Color SampleExoFloraTint(Vector2 worldXZ, WorldRenderSnapshotV2 snapshot)
    {
        float u = Mathf.Clamp((worldXZ.X - snapshot.WorldMinX) / (snapshot.WorldMaxX - snapshot.WorldMinX), 0f, 0.9999f);
        float v = Mathf.Clamp((worldXZ.Y - snapshot.WorldMinZ) / (snapshot.WorldMaxZ - snapshot.WorldMinZ), 0f, 0.9999f);
        int gx = Math.Clamp((int)(u * (snapshot.HeightmapWidth - 1)), 0, snapshot.HeightmapWidth - 1);
        int gz = Math.Clamp((int)(v * (snapshot.HeightmapHeight - 1)), 0, snapshot.HeightmapHeight - 1);
        Color bw = snapshot.BiomeWeights[(gz * snapshot.HeightmapWidth) + gx];

        // Distinct regional alien flora palettes: Turquoise-Cyan, Amethyst-Magenta, Golden-Amber Thermal
        if (bw.A > 0.34f) return new Color(1.18f, 0.88f, 0.44f); // Warm golden-amber thermal biome
        if (bw.G > 0.32f) return new Color(1.12f, 0.62f, 1.24f); // Amethyst-magenta highland biome
        return new Color(0.84f, 1.12f, 1.08f);                    // Bioluminescent turquoise coast
    }

    private static void EmitColoredChunks(
        Node3D root,
        string prefix,
        ArrayMesh mesh,
        List<(Transform3D Xform, Color Tint)>[] chunks,
        bool castShadows,
        float visEnd)
    {
        for (int c = 0; c < chunks.Length; c++)
        {
            List<(Transform3D Xform, Color Tint)> list = chunks[c];
            if (list.Count == 0) continue;

            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = mesh,
                InstanceCount = list.Count,
            };
            for (int i = 0; i < list.Count; i++)
            {
                mm.SetInstanceTransform(i, list[i].Xform);
                mm.SetInstanceColor(i, list[i].Tint);
            }

            root.AddChild(new MultiMeshInstance3D
            {
                Name = $"{prefix}_C{c}",
                Multimesh = mm,
                LodBias = 0.55f,
                VisibilityRangeEnd = visEnd,
                VisibilityRangeEndMargin = 8.0f,
                CastShadow = castShadows
                    ? GeometryInstance3D.ShadowCastingSetting.On
                    : GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private static int ResolveChunkIndex(Vector2 xz, WorldRenderSnapshotV2 snapshot)
    {
        float u = Mathf.Clamp((xz.X - snapshot.WorldMinX) / (snapshot.WorldMaxX - snapshot.WorldMinX), 0f, 0.9999f);
        float v = Mathf.Clamp((xz.Y - snapshot.WorldMinZ) / (snapshot.WorldMaxZ - snapshot.WorldMinZ), 0f, 0.9999f);
        int cx = Math.Clamp((int)(u * ChunksX), 0, ChunksX - 1);
        int cz = Math.Clamp((int)(v * ChunksZ), 0, ChunksZ - 1);
        return (cz * ChunksX) + cx;
    }

    private static void EmitChunks(
        Node3D root,
        string prefix,
        ArrayMesh mesh,
        List<Transform3D>[] chunks,
        bool castShadows,
        float visEnd)
    {
        for (int c = 0; c < chunks.Length; c++)
        {
            List<Transform3D> list = chunks[c];
            if (list.Count == 0) continue;

            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                InstanceCount = list.Count,
            };
            for (int i = 0; i < list.Count; i++) mm.SetInstanceTransform(i, list[i]);

            root.AddChild(new MultiMeshInstance3D
            {
                Name = $"{prefix}_C{c}",
                Multimesh = mm,
                LodBias = 0.55f,
                VisibilityRangeEnd = visEnd,
                VisibilityRangeEndMargin = 8.0f,
                CastShadow = castShadows
                    ? GeometryInstance3D.ShadowCastingSetting.On
                    : GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }
}
