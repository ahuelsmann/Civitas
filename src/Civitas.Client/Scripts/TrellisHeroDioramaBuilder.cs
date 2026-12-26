using Godot;

namespace Civitas.Client;

/// <summary>
/// Loads and composes the Style-4 Microsoft TRELLIS (MIT) PBR <c>.glb</c> hero models into the live
/// Civitas Planet map for both the Stone-Age Settler-Family unit (Father, Mother, Child, Donkey, Sheep)
/// and the Stage-1 Ur-Siedlung settlement (Nordic A-frame Hut + Megalithic Stone Circle + Hearth Campfire).
/// Caches only <see cref="RefCounted"/> <see cref="Mesh"/> slices so zero <see cref="Node"/> or RID leaks occur on exit.
/// </summary>
internal static class TrellisHeroDioramaBuilder
{
    private const string HutPath = "res://assets/models/showcase/trellis_nordic_hut.glb";
    private const string MegalithPath = "res://assets/models/showcase/trellis_nordic_megalith.glb";
    private const string FatherPath = "res://assets/models/showcase/trellis_nordic_father.glb";
    private const string MotherPath = "res://assets/models/showcase/trellis_nordic_mother.glb";
    private const string ChildPath = "res://assets/models/showcase/trellis_nordic_child.glb";
    private const string DonkeyPath = "res://assets/models/showcase/trellis_nordic_donkey.glb";
    private const string SheepPath = "res://assets/models/showcase/trellis_nordic_sheep.glb";

    private sealed record MeshPart(Mesh Mesh, Transform3D LocalTransform);
    private sealed record CachedGlbMeshSet(List<MeshPart> Parts, Aabb Bounds);

    private static readonly object CacheLock = new();
    private static readonly Dictionary<string, CachedGlbMeshSet?> MeshCache = new(StringComparer.Ordinal);

    private static readonly Color PlayerRing = Color.FromHtml("#3C9CB0");
    private static readonly Color PlayerRingDark = Color.FromHtml("#235D6B");
    private static readonly Color RivalRing = Color.FromHtml("#7E3D36");
    private static readonly Color RivalRingDark = Color.FromHtml("#4A231F");
    private static readonly Color BronzeCurb = Color.FromHtml("#635B49");
    private static readonly Color BronzeCurbShade = Color.FromHtml("#3D392F");

    public static Node3D? TryBuildSettlerFamilyDiorama(string nodeName, bool hasFireTech, bool isPlayerUnit)
    {
        if (!AreAllAssetsPresent(FatherPath, MotherPath, ChildPath, DonkeyPath, SheepPath))
        {
            return null;
        }

        var group = new Node3D { Name = nodeName };

        // Subtle tactical faction ring on the ground
        Color outerRing = isPlayerUnit ? PlayerRing : RivalRing;
        Color innerRing = isPlayerUnit ? PlayerRingDark : RivalRingDark;
        group.AddChild(BuildFlatRingNode($"{nodeName}_Ring", 0.365f, 0.42f, outerRing, innerRing));

        bool ok = true;
        ok &= AddNormalizedTrellisModel(group, FatherPath, "TrellisFather", new Vector3(-0.09f, 0.0f, 0.12f), 0.28f, 0.36f);
        ok &= AddNormalizedTrellisModel(group, MotherPath, "TrellisMother", new Vector3(0.10f, 0.0f, 0.07f), -0.24f, 0.33f);
        ok &= AddNormalizedTrellisModel(group, ChildPath, "TrellisChild", new Vector3(0.22f, 0.0f, 0.15f), -0.45f, 0.22f);
        ok &= AddNormalizedTrellisModel(group, DonkeyPath, "TrellisDonkey", new Vector3(-0.22f, 0.0f, -0.10f), 0.62f, 0.27f);
        ok &= AddNormalizedTrellisModel(group, SheepPath, "TrellisSheep", new Vector3(0.18f, 0.0f, -0.10f), -0.85f, 0.19f);

        if (!ok)
        {
            group.QueueFree();
            return null;
        }

        if (hasFireTech)
        {
            group.AddChild(BuildTorchFlameNode($"{nodeName}_TorchFlame", new Vector3(-0.15f, 0.29f, 0.15f)));
        }

        return group;
    }

    public static Node3D? TryBuildUrSiedlungDiorama(string nodeName, bool hasFireTech)
    {
        if (!AreAllAssetsPresent(HutPath, MegalithPath))
        {
            return null;
        }

        var group = new Node3D { Name = nodeName };

        // Subtle weathered bronze/slate perimeter curb
        group.AddChild(BuildFlatRingNode($"{nodeName}_Curb", 0.405f, 0.448f, BronzeCurb, BronzeCurbShade));

        bool ok = true;
        ok &= AddNormalizedTrellisModel(group, HutPath, "TrellisNordicHut", new Vector3(-0.20f, 0.0f, 0.03f), 0.56f, 0.38f);
        ok &= AddNormalizedTrellisModel(group, MegalithPath, "TrellisMegalith", new Vector3(0.20f, 0.0f, -0.16f), -0.58f, 0.34f);

        if (!ok)
        {
            group.QueueFree();
            return null;
        }

        group.AddChild(BuildCampfireNode($"{nodeName}_Campfire", new Vector3(0.06f, 0.0f, 0.22f), hasFireTech));
        return group;
    }

    /// <summary>
    /// Builds the larger, higher-detail Style-4 City-scale (<c>MapScale.City</c>) Ur-Siedlung centerpiece:
    /// real baked-PBR Nordic A-frame Hut + Megalithic Stone Circle + glowing campfire hearth with rising smoke
    /// and hut chimney smoke plume, sized for a <c>CityHexRadius = 1.0</c> village clearing.
    /// </summary>
    public static Node3D? TryBuildCityUrSiedlungCenterpiece(string nodeName, bool hasFireTech)
    {
        if (!AreAllAssetsPresent(HutPath, MegalithPath))
        {
            return null;
        }

        var group = new Node3D { Name = nodeName };

        bool ok = true;
        ok &= AddNormalizedTrellisModel(group, HutPath, "CityTrellisNordicHut", new Vector3(-0.74f, 0.0f, -0.02f), 0.56f, 1.18f);
        ok &= AddNormalizedTrellisModel(group, MegalithPath, "CityTrellisMegalith", new Vector3(0.72f, 0.0f, -0.34f), -0.58f, 0.96f);

        if (!ok)
        {
            group.QueueFree();
            return null;
        }

        Node3D campfire = BuildCampfireNode($"{nodeName}_Campfire", new Vector3(-0.04f, 0.0f, 0.54f), hasFireTech, scale: 1.92f);
        group.AddChild(campfire);

        if (hasFireTech)
        {
            group.AddChild(BuildChimneySmokePlume($"{nodeName}_HutSmoke", new Vector3(-0.72f, 1.06f, -0.02f)));
            group.AddChild(new OmniLight3D
            {
                Name = $"{nodeName}_HearthGlow",
                Position = new Vector3(-0.04f, 0.46f, 0.54f),
                LightColor = Color.FromHtml("#FF8C32"),
                LightEnergy = 2.05f,
                OmniRange = 4.20f,
                OmniAttenuation = 1.25f,
                ShadowEnabled = false,
            });
            group.AddChild(new OmniLight3D
            {
                Name = $"{nodeName}_HutDoorGlow",
                Position = new Vector3(-0.56f, 0.32f, 0.20f),
                LightColor = Color.FromHtml("#FF7A24"),
                LightEnergy = 0.85f,
                OmniRange = 1.85f,
                OmniAttenuation = 1.40f,
                ShadowEnabled = false,
            });
        }

        return group;
    }

    private static bool AreAllAssetsPresent(params string[] resPaths)
    {
        foreach (string resPath in resPaths)
        {
            string globalPath = ProjectSettings.GlobalizePath(resPath);
            if (!File.Exists(globalPath))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AddNormalizedTrellisModel(
        Node3D parent,
        string resPath,
        string name,
        Vector3 localPos,
        float yaw,
        float targetHeight)
    {
        CachedGlbMeshSet? meshSet = GetOrLoadMeshSet(resPath);
        if (meshSet is null || meshSet.Parts.Count == 0)
        {
            return false;
        }

        Aabb bounds = meshSet.Bounds;
        float rawHeight = MathF.Max(0.05f, bounds.Size.Y);
        float scale = targetHeight / rawHeight;

        var wrapper = new Node3D
        {
            Name = name,
            Position = localPos,
            Rotation = new Vector3(0.0f, yaw, 0.0f),
        };

        var inner = new Node3D
        {
            Name = $"{name}_Root",
            Scale = new Vector3(scale, scale, scale),
            Position = new Vector3(
                -(bounds.Position.X + bounds.Size.X * 0.5f) * scale,
                -bounds.Position.Y * scale,
                -(bounds.Position.Z + bounds.Size.Z * 0.5f) * scale),
        };

        for (int i = 0; i < meshSet.Parts.Count; i++)
        {
            MeshPart part = meshSet.Parts[i];
            inner.AddChild(new MeshInstance3D
            {
                Name = $"{name}_Mesh_{i}",
                Mesh = part.Mesh,
                Transform = part.LocalTransform,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }

        wrapper.AddChild(inner);
        parent.AddChild(wrapper);
        return true;
    }

    private static CachedGlbMeshSet? GetOrLoadMeshSet(string resPath)
    {
        lock (CacheLock)
        {
            if (MeshCache.TryGetValue(resPath, out CachedGlbMeshSet? cached))
            {
                return cached;
            }

            string globalPath = ProjectSettings.GlobalizePath(resPath);
            if (!File.Exists(globalPath))
            {
                MeshCache[resPath] = null;
                return null;
            }

            using var doc = new GltfDocument();
            using var state = new GltfState();
            Error err = doc.AppendFromFile(globalPath, state);
            if (err != Error.Ok)
            {
                GD.PushWarning($"TrellisHeroDioramaBuilder: Failed to load '{resPath}' ({err}).");
                MeshCache[resPath] = null;
                return null;
            }

            Node? generated = doc.GenerateScene(state);
            if (generated is not Node3D sceneRoot)
            {
                generated?.Free();
                MeshCache[resPath] = null;
                return null;
            }

            var parts = new List<MeshPart>();
            bool hasBounds = false;
            Aabb bounds = default;

            void Walk(Node current, Transform3D parentXform)
            {
                Transform3D xform = current is Node3D n3 ? parentXform * n3.Transform : parentXform;
                if (current is MeshInstance3D mi && mi.Mesh is not null)
                {
                    parts.Add(new MeshPart(mi.Mesh, xform));
                    Aabb local = mi.Mesh.GetAabb();
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = xform * local.GetEndpoint(i);
                        bounds = hasBounds ? bounds.Expand(corner) : new Aabb(corner, Vector3.Zero);
                        hasBounds = true;
                    }
                }

                foreach (Node child in current.GetChildren())
                {
                    Walk(child, xform);
                }
            }

            Walk(sceneRoot, Transform3D.Identity);
            sceneRoot.Free();

            CachedGlbMeshSet? entry = parts.Count > 0
                ? new CachedGlbMeshSet(parts, hasBounds ? bounds : new Aabb(Vector3.Zero, Vector3.One))
                : null;
            MeshCache[resPath] = entry;
            return entry;
        }
    }

    private static MeshInstance3D BuildFlatRingNode(string name, float innerRadius, float outerRadius, Color outerColor, Color innerColor)
    {
        float midRadius = (innerRadius + outerRadius) * 0.5f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        HexMeshBuilder.AddFlatRing(st, new Vector3(0.0f, 0.006f, 0.0f), midRadius, outerRadius, 0.012f, 24, outerColor);
        HexMeshBuilder.AddFlatRing(st, new Vector3(0.0f, 0.006f, 0.0f), innerRadius, midRadius, 0.012f, 24, innerColor);
        st.GenerateNormals();
        ArrayMesh mesh = st.Commit();

        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.88f,
            Metallic = 0.0f,
        };

        return new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static Node3D BuildTorchFlameNode(string name, Vector3 pos)
    {
        var torch = new Node3D { Name = name, Position = pos };
        var flameMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#FF9428"),
            EmissionEnabled = true,
            Emission = Color.FromHtml("#FF6E1A"),
            EmissionEnergyMultiplier = 3.2f,
            Roughness = 0.9f,
        };
        torch.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.026f, Height = 0.068f, RadialSegments = 8, Rings = 5 },
            MaterialOverride = flameMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        return torch;
    }

    private static Node3D BuildCampfireNode(string name, Vector3 pos, bool hasFireTech, float scale = 1.0f)
    {
        var hearth = new Node3D
        {
            Name = name,
            Position = pos,
            Scale = new Vector3(scale, scale, scale),
        };

        var stoneMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#5B5E60"),
            Roughness = 0.92f,
            Metallic = 0.0f,
        };
        for (int i = 0; i < 8; i++)
        {
            float a = (i / 8.0f) * MathF.Tau;
            hearth.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.024f, Height = 0.032f, RadialSegments = 6, Rings = 4 },
                MaterialOverride = stoneMat,
                Position = new Vector3(MathF.Cos(a) * 0.088f, 0.012f, MathF.Sin(a) * 0.088f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        if (hasFireTech)
        {
            var emberMat = new StandardMaterial3D
            {
                AlbedoColor = Color.FromHtml("#3A1406"),
                EmissionEnabled = true,
                Emission = Color.FromHtml("#FF4A0A"),
                EmissionEnergyMultiplier = 3.4f,
                Roughness = 0.9f,
            };
            hearth.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.056f, BottomRadius = 0.068f, Height = 0.016f, RadialSegments = 10 },
                MaterialOverride = emberMat,
                Position = new Vector3(0.0f, 0.008f, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });

            var flameMat = new StandardMaterial3D
            {
                AlbedoColor = Color.FromHtml("#FF9B2A"),
                EmissionEnabled = true,
                Emission = Color.FromHtml("#FF7414"),
                EmissionEnergyMultiplier = 3.8f,
                Roughness = 0.8f,
            };
            hearth.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.044f, Height = 0.115f, RadialSegments = 7 },
                MaterialOverride = flameMat,
                Position = new Vector3(0.0f, 0.062f, 0.0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });

            var smokeMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.76f, 0.80f, 0.84f, 0.24f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            };
            for (int i = 0; i < 3; i++)
            {
                float t = (i + 1) / 3.0f;
                hearth.AddChild(new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = 0.028f + t * 0.026f, Height = 0.046f + t * 0.036f, RadialSegments = 7, Rings = 5 },
                    MaterialOverride = smokeMat,
                    Position = new Vector3(t * 0.025f, 0.15f + t * 0.16f, -t * 0.018f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }

        return hearth;
    }

    private static Node3D BuildChimneySmokePlume(string name, Vector3 pos)
    {
        var plume = new Node3D { Name = name, Position = pos };
        var smokeMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.74f, 0.79f, 0.84f, 0.22f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };
        for (int i = 0; i < 5; i++)
        {
            float t = i / 4.0f;
            float r = 0.065f + (t * 0.115f);
            plume.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = r, Height = r * 1.45f, RadialSegments = 8, Rings = 5 },
                MaterialOverride = smokeMat,
                Position = new Vector3(t * 0.22f, t * 0.72f, -t * 0.12f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        return plume;
    }
}
