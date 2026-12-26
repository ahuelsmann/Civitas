using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    internal sealed record ForestUndergrowthBatch(
        Dictionary<(int Col, int Row), List<TreePlacement>> FernChunks,
        Dictionary<(int Col, int Row), List<TreePlacement>> BushChunks,
        Dictionary<(int Col, int Row), List<TreePlacement>> LogChunks,
        Dictionary<(int Col, int Row), List<TreePlacement>> BoulderChunks);

    private static void CollectForestUndergrowth(
        ForestUndergrowthBatch undergrowth,
        (int Col, int Row) chunkKey,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        int seed,
        bool leaveCenterClear)
    {
        uint rng = unchecked((uint)(seed ^ 0x57A11F03)) | 1u;
        int count = leaveCenterClear ? 2 : 4;

        for (int i = 0; i < count; i++)
        {
            rng = NextHash(rng ^ ((uint)(i + 5) * 2654435761u));
            float r = leaveCenterClear
                ? hexRadius * (0.52f + (((rng >> 8) & 0x3Fu) / 63.0f * 0.24f))
                : hexRadius * (0.16f + (((rng >> 8) & 0x3Fu) / 63.0f * 0.58f));
            float angle = ((rng & 0xFFu) / 255.0f * MathF.Tau) + (i * 2.3999632f);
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

            float scale = 0.80f + (((rng >> 16) & 0x3Fu) / 63.0f * 0.42f);
            float yaw = ((rng >> 10) & 0xFFu) / 255.0f * MathF.Tau;
            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(scale, scale, scale));
            float shade = 0.62f + (((rng >> 22) & 0x1Fu) / 31.0f * 0.16f);
            var placement = new TreePlacement
            {
                Transform = new Transform3D(basis, new Vector3(wx, wy - 0.012f, wz)),
                FoliageColor = new Color(shade * 0.82f, shade * 0.90f, shade * 0.84f),
                TrunkColor = Colors.White,
            };

            uint roll = (rng >> 3) % 100u;
            if (roll < 38u)
            {
                GetOrCreateTreeChunk(undergrowth.FernChunks, chunkKey, 64).Add(placement);
            }
            else if (roll < 70u)
            {
                GetOrCreateTreeChunk(undergrowth.BushChunks, chunkKey, 64).Add(placement);
            }
            else if (roll < 86u)
            {
                GetOrCreateTreeChunk(undergrowth.LogChunks, chunkKey, 32).Add(placement);
            }
            else
            {
                GetOrCreateTreeChunk(undergrowth.BoulderChunks, chunkKey, 32).Add(placement);
            }
        }
    }

    private static bool TryAttachGlbTreeChunks(
        Node3D propModelsRoot,
        Dictionary<(int Col, int Row), List<TreePlacement>>? chunks,
        string glbVariantName,
        string nodePrefix,
        Material propMaterial,
        bool tintAsNeutralMultiplier)
    {
        if (chunks is null || chunks.Count == 0)
        {
            return true;
        }

        if (PropGlbMeshLibrary.TryGetNativePbrVariant(glbVariantName, out Mesh nativeMesh) &&
            nativeMesh.GetSurfaceCount() > 0)
        {
            AttachNativePbrTreeChunks(propModelsRoot, chunks, nativeMesh, nodePrefix);
            return true;
        }

        if (!PropGlbMeshLibrary.TryGetVariant(glbVariantName, out PropGlbMeshLibrary.PropMeshPair pair) ||
            pair.ShadedMesh.GetSurfaceCount() == 0)
        {
            return false;
        }

        foreach (((int cx, int cz), List<TreePlacement> list) in chunks)
        {
            if (list.Count == 0)
            {
                continue;
            }

            var multiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = pair.ShadedMesh,
                InstanceCount = list.Count,
            };

            var minB = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var maxB = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            for (int i = 0; i < list.Count; i++)
            {
                TreePlacement p = list[i];
                multiMesh.SetInstanceTransform(i, p.Transform);
                Color col = tintAsNeutralMultiplier
                    ? ResolveSubtleGlbTreeTint(p.FoliageColor, glbVariantName)
                    : p.FoliageColor;
                multiMesh.SetInstanceColor(i, col);

                Vector3 o = p.Transform.Origin;
                minB = new Vector3(MathF.Min(minB.X, o.X), MathF.Min(minB.Y, o.Y), MathF.Min(minB.Z, o.Z));
                maxB = new Vector3(MathF.Max(maxB.X, o.X), MathF.Max(maxB.Y, o.Y), MathF.Max(maxB.Z, o.Z));
            }

            PlanetSceneryRoot.PlacementParent(propModelsRoot, cx, cz).AddChild(new MultiMeshInstance3D
            {
                Name = $"{nodePrefix}_{cx}_{cz}",
                Multimesh = multiMesh,
                MaterialOverride = propMaterial,
                CustomAabb = new Aabb(minB - new Vector3(1.5f, 1.5f, 1.5f), (maxB - minB) + new Vector3(3.0f, 3.8f, 3.0f)),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }

        return true;
    }

    private static void AttachNativePbrTreeChunks(
        Node3D propModelsRoot,
        Dictionary<(int Col, int Row), List<TreePlacement>> chunks,
        Mesh nativeMesh,
        string nodePrefix)
    {
        foreach (((int cx, int cz), List<TreePlacement> list) in chunks)
        {
            if (list.Count == 0)
            {
                continue;
            }

            var multiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = nativeMesh,
                InstanceCount = list.Count,
            };

            var minB = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var maxB = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            for (int i = 0; i < list.Count; i++)
            {
                TreePlacement p = list[i];
                multiMesh.SetInstanceTransform(i, p.Transform);
                // Keep near-white multiplier so authentic PolyHaven CC0 PBR textures render at full fidelity
                // with subtle natural per-instance variation.
                float v = Math.Clamp(0.84f + (p.FoliageColor.G * 0.16f), 0.84f, 1.0f);
                multiMesh.SetInstanceColor(i, new Color(v, Math.Min(1.0f, v * 1.02f), v * 0.98f));

                Vector3 o = p.Transform.Origin;
                minB = new Vector3(MathF.Min(minB.X, o.X), MathF.Min(minB.Y, o.Y), MathF.Min(minB.Z, o.Z));
                maxB = new Vector3(MathF.Max(maxB.X, o.X), MathF.Max(maxB.Y, o.Y), MathF.Max(maxB.Z, o.Z));
            }

            PlanetSceneryRoot.PlacementParent(propModelsRoot, cx, cz).AddChild(new MultiMeshInstance3D
            {
                Name = $"{nodePrefix}_{cx}_{cz}",
                Multimesh = multiMesh,
                CustomAabb = new Aabb(minB - new Vector3(1.5f, 1.5f, 1.5f), (maxB - minB) + new Vector3(3.0f, 3.8f, 3.0f)),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }
    }

    private static bool TryAttachFoliageCardChunks(
        Node3D propModelsRoot,
        Dictionary<(int Col, int Row), List<TreePlacement>>? chunks,
        int cardLayer,
        float width,
        float height,
        string nodePrefix,
        Material cardMaterial)
    {
        if (chunks is null || chunks.Count == 0)
        {
            return true;
        }

        ArrayMesh cardMesh = FoliageCardFactory.GetCrossedCardMesh(cardLayer, width, height);
        foreach (((int cx, int cz), List<TreePlacement> list) in chunks)
        {
            if (list.Count == 0)
            {
                continue;
            }

            var multiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = cardMesh,
                InstanceCount = list.Count,
            };

            var minB = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var maxB = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

            for (int i = 0; i < list.Count; i++)
            {
                TreePlacement p = list[i];
                multiMesh.SetInstanceTransform(i, p.Transform);
                multiMesh.SetInstanceColor(i, p.FoliageColor);

                Vector3 o = p.Transform.Origin;
                minB = new Vector3(MathF.Min(minB.X, o.X), MathF.Min(minB.Y, o.Y), MathF.Min(minB.Z, o.Z));
                maxB = new Vector3(MathF.Max(maxB.X, o.X), MathF.Max(maxB.Y, o.Y), MathF.Max(maxB.Z, o.Z));
            }

            PlanetSceneryRoot.PlacementParent(propModelsRoot, cx, cz).AddChild(new MultiMeshInstance3D
            {
                Name = $"{nodePrefix}_{cx}_{cz}",
                Multimesh = multiMesh,
                MaterialOverride = cardMaterial,
                CustomAabb = new Aabb(minB - new Vector3(1.5f, 1.5f, 1.5f), (maxB - minB) + new Vector3(3.0f, 3.5f, 3.0f)),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        return true;
    }

    private static Color ResolveSubtleGlbTreeTint(Color sourceColor, string variantName)
    {
        // Shift GLB tree vertex colors toward deep, weathered Nordic moss/pine and muted highland bark.
        if (string.Equals(variantName, "pine_tall_v1", StringComparison.Ordinal) ||
            string.Equals(variantName, "pine_tall_v2", StringComparison.Ordinal) ||
            string.Equals(variantName, "cypress_slender_v1", StringComparison.Ordinal))
        {
            return new Color(
                Math.Clamp(0.28f + (sourceColor.R * 0.14f), 0.26f, 0.42f),
                Math.Clamp(0.36f + (sourceColor.G * 0.14f), 0.34f, 0.50f),
                Math.Clamp(0.32f + (sourceColor.B * 0.14f), 0.30f, 0.46f));
        }

        if (string.Equals(variantName, "oak_broad_v2", StringComparison.Ordinal))
        {
            return new Color(
                Math.Clamp(0.34f + (sourceColor.R * 0.14f), 0.32f, 0.48f),
                Math.Clamp(0.38f + (sourceColor.G * 0.14f), 0.36f, 0.52f),
                Math.Clamp(0.32f + (sourceColor.B * 0.12f), 0.30f, 0.44f));
        }

        if (string.Equals(variantName, "jungle_umbrella_v1", StringComparison.Ordinal) ||
            string.Equals(variantName, "jungle_kapok_v1", StringComparison.Ordinal) ||
            string.Equals(variantName, "jungle_palm_v1", StringComparison.Ordinal))
        {
            return new Color(
                Math.Clamp(0.54f + (sourceColor.R * 0.18f), 0.52f, 0.72f),
                Math.Clamp(0.58f + (sourceColor.G * 0.18f), 0.56f, 0.76f),
                Math.Clamp(0.50f + (sourceColor.B * 0.16f), 0.48f, 0.68f));
        }

        return new Color(
            Math.Clamp(0.32f + (sourceColor.R * 0.14f), 0.30f, 0.46f),
            Math.Clamp(0.37f + (sourceColor.G * 0.14f), 0.35f, 0.51f),
            Math.Clamp(0.32f + (sourceColor.B * 0.12f), 0.30f, 0.44f));
    }

    private static Color ResolveConiferTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#1B2D1F"),
            1 => Color.FromHtml("#223624"),
            2 => Color.FromHtml("#17261A"),
            _ => Color.FromHtml("#293E29"),
        };

    private static Color ResolveBroadleafTint(uint rng, bool isJungle) =>
        isJungle
            ? (rng & 3) switch
            {
                0 => Color.FromHtml("#285224"),
                1 => Color.FromHtml("#32602B"),
                2 => Color.FromHtml("#20461E"),
                _ => Color.FromHtml("#3A682E"),
            }
            : (rng & 3) switch
            {
                0 => Color.FromHtml("#243420"),
                1 => Color.FromHtml("#2C3D26"),
                2 => Color.FromHtml("#1C2A19"),
                _ => Color.FromHtml("#3A3828"),
            };

    private static Color ResolveBlossomTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#8C6A6E"),
            1 => Color.FromHtml("#8E7A58"),
            2 => Color.FromHtml("#7B5E66"),
            _ => Color.FromHtml("#968878"),
        };

    private static Color ResolveTrunkTint(uint rng) =>
        (rng & 1) == 0 ? Color.FromHtml("#6B4B32") : Color.FromHtml("#573C27");
}
