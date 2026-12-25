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
        bool leaveCenterClear,
        bool hasWoodlandNeighbor)
    {
        uint rng = unchecked((uint)(seed ^ 0x57A11F03)) | 1u;
        float worldHeight = MathF.Max(1.0f, (field.Dimensions.Height - 1) * field.RowSpacing);
        float centerY = field.SampleSurfaceHeight(hexCenter.X, hexCenter.Z);
        ContinuousTerrainField.EarthWoodlandSample centerInfo = ContinuousTerrainField.EvaluateEarthWoodlandInfo(
            hexCenter.X, hexCenter.Z, field.WrapPeriodX, worldHeight, centerY);
        int extraRockBoost = centerInfo.RockBreakthroughMask > 0.25f ? 2 : 0;
        int count = (leaveCenterClear ? 2 : 4) + extraRockBoost;

        for (int i = 0; i < count; i++)
        {
            rng = NextHash(rng ^ ((uint)(i + 5) * 2654435761u));
            float r = leaveCenterClear
                ? hexRadius * (0.52f + (((rng >> 8) & 0x3Fu) / 63.0f * 0.24f))
                : hexRadius * (0.14f + (((rng >> 8) & 0x3Fu) / 63.0f * 0.62f));
            float angle = ((rng & 0xFFu) / 255.0f * MathF.Tau) + (i * 2.3999632f);
            float wx = hexCenter.X + (MathF.Cos(angle) * r);
            float wz = hexCenter.Z + (MathF.Sin(angle) * r);
            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            if (wy > 1.45f)
            {
                continue;
            }

            ContinuousTerrainField.EarthWoodlandSample localInfo = ContinuousTerrainField.EvaluateEarthWoodlandInfo(
                wx, wz, field.WrapPeriodX, worldHeight, wy);
            bool inClearing = hasWoodlandNeighbor && localInfo.ClearingMask > 0.35f;
            bool inRockBreak = localInfo.RockBreakthroughMask > 0.25f;

            float scale = (inRockBreak ? 1.05f : 0.80f) + (((rng >> 16) & 0x3Fu) / 63.0f * 0.48f);
            float yaw = ((rng >> 10) & 0xFFu) / 255.0f * MathF.Tau;
            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(scale, scale, scale));
            float shade = 0.88f + (((rng >> 22) & 0x1Fu) / 31.0f * 0.20f);
            var placement = new TreePlacement
            {
                Transform = new Transform3D(basis, new Vector3(wx, wy - 0.012f, wz)),
                FoliageColor = new Color(shade, shade * 1.02f, shade * 0.96f),
                TrunkColor = Colors.White,
            };

            uint roll = (rng >> 3) % 100u;
            if (inRockBreak && roll < 65u)
            {
                GetOrCreateTreeChunk(undergrowth.BoulderChunks, chunkKey, 32).Add(placement);
            }
            else if (inClearing && roll < 42u)
            {
                GetOrCreateTreeChunk(undergrowth.BushChunks, chunkKey, 64).Add(placement);
            }
            else if (roll < 36u)
            {
                GetOrCreateTreeChunk(undergrowth.FernChunks, chunkKey, 64).Add(placement);
            }
            else if (roll < 68u)
            {
                GetOrCreateTreeChunk(undergrowth.BushChunks, chunkKey, 64).Add(placement);
            }
            else if (roll < 84u)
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
        // GLB foliage vertex colors carry strong green (G >> R, B); amplify target R/B channel ratios
        // so deep spruce, cool blue-pine, sunlit olive, and warm autumn gold/russet read vividly in overview.
        // PropPbrShaderFactory keeps PropPbrLayer.TreeBark warm brown regardless of canopy tint.
        float rBoost = sourceColor.R > sourceColor.G * 0.92f
            ? 0.65f + (sourceColor.R * 1.55f)
            : 0.20f + (sourceColor.R * 1.45f);
        float gMult = 0.34f + (sourceColor.G * 1.15f);
        float bMult = 0.18f + (sourceColor.B * 1.45f);

        if (string.Equals(variantName, "oak_broad_v2", StringComparison.Ordinal))
        {
            rBoost = MathF.Max(rBoost, 0.85f);
        }

        return new Color(
            Math.Clamp(rBoost, 0.26f, 1.95f),
            Math.Clamp(gMult, 0.40f, 1.25f),
            Math.Clamp(bMult, 0.20f, 1.28f));
    }

    private static Color ResolveConiferTint(uint rng) =>
        (rng & 7) switch
        {
            0 => Color.FromHtml("#225224"),
            1 => Color.FromHtml("#2B6330"),
            2 => Color.FromHtml("#1B4426"),
            3 => Color.FromHtml("#356E34"),
            4 => Color.FromHtml("#275942"),
            5 => Color.FromHtml("#3D7A2E"),
            6 => Color.FromHtml("#214B22"),
            _ => Color.FromHtml("#447F36"),
        };

    private static Color ResolveBroadleafTint(uint rng, bool isJungle, float autumnBias = 0.0f)
    {
        if (isJungle)
        {
            if (autumnBias > 0.28f && ((rng >> 5) & 3u) < 2u)
            {
                return (rng & 3) switch
                {
                    0 => Color.FromHtml("#A2AE38"),
                    1 => Color.FromHtml("#C4A036"),
                    2 => Color.FromHtml("#7FA638"),
                    _ => Color.FromHtml("#B88C32"),
                };
            }

            return (rng & 7) switch
            {
                0 => Color.FromHtml("#154C2C"),
                1 => Color.FromHtml("#2B7D2E"),
                2 => Color.FromHtml("#123F28"),
                3 => Color.FromHtml("#5DA638"),
                4 => Color.FromHtml("#1E6444"),
                5 => Color.FromHtml("#7DB03D"),
                6 => Color.FromHtml("#1F5E24"),
                _ => Color.FromHtml("#3C8D32"),
            };
        }

        if (autumnBias > 0.25f && ((rng >> 5) & 3u) < 2u)
        {
            return (rng & 3) switch
            {
                0 => Color.FromHtml("#C88E34"),
                1 => Color.FromHtml("#B66E2B"),
                2 => Color.FromHtml("#D4A842"),
                _ => Color.FromHtml("#9E8D36"),
            };
        }

        return (rng & 7) switch
        {
            0 => Color.FromHtml("#3E842D"),
            1 => Color.FromHtml("#5B9834"),
            2 => Color.FromHtml("#2E6D26"),
            3 => Color.FromHtml("#7CA83A"),
            4 => Color.FromHtml("#4C8E30"),
            5 => Color.FromHtml("#8EB03F"),
            6 => Color.FromHtml("#35782B"),
            _ => Color.FromHtml("#A59C3C"),
        };
    }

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
