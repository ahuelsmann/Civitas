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
            float shade = 0.90f + (((rng >> 22) & 0x1Fu) / 31.0f * 0.16f);
            var placement = new TreePlacement
            {
                Transform = new Transform3D(basis, new Vector3(wx, wy - 0.012f, wz)),
                FoliageColor = new Color(shade, shade * 1.02f, shade * 0.96f),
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

            propModelsRoot.AddChild(new MultiMeshInstance3D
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

            propModelsRoot.AddChild(new MultiMeshInstance3D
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
        // GLB trees already carry rich bark + foliage colors in vertex COLOR; keep instance tint near white
        // so bark stays brown/birch-pale while subtly shifting foliage hue per tree.
        if (string.Equals(variantName, "oak_broad_v2", StringComparison.Ordinal))
        {
            return new Color(
                Math.Clamp(0.85f + (sourceColor.R * 0.24f), 0.84f, 1.12f),
                Math.Clamp(0.84f + (sourceColor.G * 0.20f), 0.82f, 1.08f),
                Math.Clamp(0.80f + (sourceColor.B * 0.22f), 0.78f, 1.08f));
        }

        return new Color(
            Math.Clamp(0.88f + (sourceColor.R * 0.20f), 0.86f, 1.08f),
            Math.Clamp(0.88f + (sourceColor.G * 0.20f), 0.88f, 1.10f),
            Math.Clamp(0.88f + (sourceColor.B * 0.18f), 0.84f, 1.06f));
    }

    private static Color ResolveConiferTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#3C7E20"),
            1 => Color.FromHtml("#4B8F27"),
            2 => Color.FromHtml("#2F691A"),
            _ => Color.FromHtml("#54972C"),
        };

    private static Color ResolveBroadleafTint(uint rng, bool isJungle) =>
        isJungle
            ? (rng & 3) switch
            {
                0 => Color.FromHtml("#3B802E"),
                1 => Color.FromHtml("#4B9336"),
                2 => Color.FromHtml("#2F6D2A"),
                _ => Color.FromHtml("#5CA03B"),
            }
            : (rng & 3) switch
            {
                0 => Color.FromHtml("#649934"),
                1 => Color.FromHtml("#74A63B"),
                2 => Color.FromHtml("#50822B"),
                _ => Color.FromHtml("#988E3F"),
            };

    private static Color ResolveBlossomTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#F0A6B8"),
            1 => Color.FromHtml("#F5C878"),
            2 => Color.FromHtml("#E690AC"),
            _ => Color.FromHtml("#F6DEC4"),
        };

    private static Color ResolveTrunkTint(uint rng) =>
        (rng & 1) == 0 ? Color.FromHtml("#6B4B32") : Color.FromHtml("#573C27");
}
