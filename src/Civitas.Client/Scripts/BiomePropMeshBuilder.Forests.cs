using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private readonly struct TreePlacement
    {
        public required Transform3D Transform { get; init; }
        public required Color FoliageColor { get; init; }
        public required Color TrunkColor { get; init; }
    }

    public static void AddContinuousWoodlandMultiMeshes(
        Node3D propModelsRoot,
        PlanetTurnSession session,
        PlanetMap planetMap,
        ContinuousTerrainField field,
        BorderGrid borderGrid,
        PlanetBodyKind bodyKind,
        int wrapMarginCols)
    {
        ArgumentNullException.ThrowIfNull(propModelsRoot);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(borderGrid);

        if (bodyKind is PlanetBodyKind.Moon or PlanetBodyKind.DesertWorld or PlanetBodyKind.Barren or PlanetBodyKind.Volcanic)
        {
            return;
        }

        HexMapDimensions dims = session.Dimensions;
        float hexRadius = field.HexRadius;
        int marginCols = dims.WrapsEastWest ? Math.Min(wrapMarginCols, dims.Width) : 0;
        const int ChunkCols = 16;
        const int ChunkRows = 16;

        var coniferChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var broadleafChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var jungleCanopyChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var junglePalmChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var jungleFernChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        Span<bool> neighborIsWoodland = stackalloc bool[6];

        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = -marginCols; col < dims.Width + marginCols; col++)
            {
                int canonicalCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : col;
                if (!dims.IsOffsetInBounds(canonicalCol, row))
                {
                    continue;
                }

                TerrainKind terrain = session.GetTerrain(canonicalCol, row);
                if (terrain is not (TerrainKind.Forest or TerrainKind.Jungle))
                {
                    continue;
                }

                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 hexCenter = HexGridLayout.GetHexCenter(visualCoord, hexRadius);
                bool leaveCenterClear = borderGrid.GetTile(canonicalCol, row).IsBorderTile;

                bool hasWoodlandNeighbor = false;
                for (int d = 0; d < 6; d++)
                {
                    bool isWoodland = false;
                    if (dims.TryResolveNeighbor(canonicalCoord, (HexDirection)d, out HexCoord nCoord))
                    {
                        (int nCol, int nRow) = nCoord.ToOffset();
                        TerrainKind nKind = session.GetTerrain(nCol, nRow);
                        isWoodland = nKind is TerrainKind.Forest or TerrainKind.Jungle;
                    }

                    neighborIsWoodland[d] = isWoodland;
                    hasWoodlandNeighbor |= isWoodland;
                }

                TerrainVariant variant = TerrainVariantCatalog.ResolveEffectiveVariant(
                    bodyKind,
                    terrain,
                    planetMap.GetTerrainVariant(canonicalCol, row));
                int seed = (canonicalCol * 73856093) ^ (row * 19349663) ^ (variant.Index * 7919);

                (int Col, int Row) chunkKey = ((int)MathF.Floor(col / (float)ChunkCols), row / ChunkRows);
                if (terrain == TerrainKind.Forest)
                {
                    if (!coniferChunks.TryGetValue(chunkKey, out List<TreePlacement>? chunkConifers))
                    {
                        chunkConifers = new List<TreePlacement>(256);
                        coniferChunks[chunkKey] = chunkConifers;
                    }

                    if (!broadleafChunks.TryGetValue(chunkKey, out List<TreePlacement>? chunkBroadleaf))
                    {
                        chunkBroadleaf = new List<TreePlacement>(256);
                        broadleafChunks[chunkKey] = chunkBroadleaf;
                    }

                    CollectForestTileTrees(
                        chunkConifers,
                        chunkBroadleaf,
                        field,
                        hexCenter,
                        hexRadius,
                        seed,
                        leaveCenterClear,
                        neighborIsWoodland,
                        hasWoodlandNeighbor,
                        variant);
                }
                else
                {
                    if (!jungleCanopyChunks.TryGetValue(chunkKey, out List<TreePlacement>? chunkCanopies))
                    {
                        chunkCanopies = new List<TreePlacement>(256);
                        jungleCanopyChunks[chunkKey] = chunkCanopies;
                    }

                    if (!junglePalmChunks.TryGetValue(chunkKey, out List<TreePlacement>? chunkPalms))
                    {
                        chunkPalms = new List<TreePlacement>(128);
                        junglePalmChunks[chunkKey] = chunkPalms;
                    }

                    if (!jungleFernChunks.TryGetValue(chunkKey, out List<TreePlacement>? chunkFerns))
                    {
                        chunkFerns = new List<TreePlacement>(128);
                        jungleFernChunks[chunkKey] = chunkFerns;
                    }

                    CollectJungleTileFlora(
                        chunkCanopies,
                        chunkPalms,
                        chunkFerns,
                        field,
                        hexCenter,
                        hexRadius,
                        seed,
                        leaveCenterClear,
                        neighborIsWoodland,
                        hasWoodlandNeighbor,
                        variant);
                }
            }
        }

        StandardMaterial3D? sharedMaterial = null;
        ArrayMesh? sharedTrunkMesh = null;
        ArrayMesh? sharedConiferMesh = null;
        ArrayMesh? sharedBroadleafMesh = null;
        ArrayMesh? sharedJungleUmbrellaMesh = null;
        ArrayMesh? sharedJunglePalmCanopyMesh = null;
        ArrayMesh? sharedJunglePalmTrunkMesh = null;
        ArrayMesh? sharedJungleFernMesh = null;

        foreach (((int cx, int cz), List<TreePlacement> chunkConifers) in coniferChunks)
        {
            if (chunkConifers.Count == 0)
            {
                continue;
            }

            sharedMaterial ??= CreateTreeMaterial();
            sharedTrunkMesh ??= BuildTreeTrunkPrototype();
            sharedConiferMesh ??= BuildConiferCanopyPrototype();
            AddTreeMultiMeshPair(
                propModelsRoot,
                $"ForestConiferCanopies_{cx}_{cz}",
                $"ForestConiferTrunks_{cx}_{cz}",
                sharedConiferMesh,
                sharedTrunkMesh,
                sharedMaterial,
                chunkConifers);
        }

        foreach (((int cx, int cz), List<TreePlacement> chunkBroadleaf) in broadleafChunks)
        {
            if (chunkBroadleaf.Count == 0)
            {
                continue;
            }

            sharedMaterial ??= CreateTreeMaterial();
            sharedTrunkMesh ??= BuildTreeTrunkPrototype();
            sharedBroadleafMesh ??= BuildBroadleafCanopyPrototype();
            AddTreeMultiMeshPair(
                propModelsRoot,
                $"WoodlandBroadleafCanopies_{cx}_{cz}",
                $"WoodlandBroadleafTrunks_{cx}_{cz}",
                sharedBroadleafMesh,
                sharedTrunkMesh,
                sharedMaterial,
                chunkBroadleaf);
        }

        foreach (((int cx, int cz), List<TreePlacement> chunkCanopies) in jungleCanopyChunks)
        {
            if (chunkCanopies.Count == 0)
            {
                continue;
            }

            sharedMaterial ??= CreateTreeMaterial();
            sharedTrunkMesh ??= BuildTreeTrunkPrototype();
            sharedJungleUmbrellaMesh ??= BuildJungleUmbrellaCanopyPrototype();
            AddTreeMultiMeshPair(
                propModelsRoot,
                $"JungleUmbrellaCanopies_{cx}_{cz}",
                $"JungleUmbrellaTrunks_{cx}_{cz}",
                sharedJungleUmbrellaMesh,
                sharedTrunkMesh,
                sharedMaterial,
                chunkCanopies);
        }

        foreach (((int cx, int cz), List<TreePlacement> chunkPalms) in junglePalmChunks)
        {
            if (chunkPalms.Count == 0)
            {
                continue;
            }

            sharedMaterial ??= CreateTreeMaterial();
            sharedJunglePalmCanopyMesh ??= BuildJunglePalmCanopyPrototype();
            sharedJunglePalmTrunkMesh ??= BuildJunglePalmTrunkPrototype();
            AddTreeMultiMeshPair(
                propModelsRoot,
                $"JunglePalmCanopies_{cx}_{cz}",
                $"JunglePalmTrunks_{cx}_{cz}",
                sharedJunglePalmCanopyMesh,
                sharedJunglePalmTrunkMesh,
                sharedMaterial,
                chunkPalms);
        }

        foreach (((int cx, int cz), List<TreePlacement> chunkFerns) in jungleFernChunks)
        {
            if (chunkFerns.Count == 0)
            {
                continue;
            }

            sharedMaterial ??= CreateTreeMaterial();
            sharedJungleFernMesh ??= BuildJungleFernPrototype();
            AddSingleMultiMesh(
                propModelsRoot,
                $"JungleUndergrowthFerns_{cx}_{cz}",
                sharedJungleFernMesh,
                sharedMaterial,
                chunkFerns);
        }
    }

    private static StandardMaterial3D CreateTreeMaterial()
    {
        StandardMaterial3D treeMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.84f);
        treeMaterial.MetallicSpecular = 0.08f;
        return treeMaterial;
    }

    private static void CollectForestTileTrees(
        List<TreePlacement> coniferTarget,
        List<TreePlacement> broadleafTarget,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        int seed,
        bool leaveCenterClear,
        ReadOnlySpan<bool> neighborIsWoodland,
        bool hasWoodlandNeighbor,
        TerrainVariant variant)
    {
        uint rng = unchecked((uint)seed) | 1u;
        int candidateCount = leaveCenterClear ? 22 : (hasWoodlandNeighbor ? 28 : 22);
        float maxR = hasWoodlandNeighbor ? hexRadius * 1.04f : hexRadius * 0.74f;
        float baseAngle = ((rng & 0xFF) / 255.0f) * MathF.Tau;
        bool hasBirchMix = (variant.Index & 3) is 1 or 2;

        for (int i = 0; i < candidateCount; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 2654435761u));
            float frac = (i + 0.40f) / candidateCount;
            float r = maxR * MathF.Sqrt(frac);
            float jitterR = (((rng & 0xFF) / 255.0f) - 0.5f) * 0.12f * hexRadius;
            r = Math.Clamp(r + jitterR, 0.05f, maxR);

            if (leaveCenterClear && r < hexRadius * 0.36f)
            {
                continue;
            }

            float angleJitter = ((((rng >> 8) & 0xFF) / 255.0f) - 0.5f) * 0.34f;
            float angle = baseAngle + (i * 2.3999632f) + angleJitter;
            float dx = MathF.Cos(angle) * r;
            float dz = MathF.Sin(angle) * r;

            if (hasWoodlandNeighbor && r > hexRadius * 0.72f && !IsWoodlandBoundaryDirection(dx, dz, neighborIsWoodland))
            {
                continue;
            }

            float wx = hexCenter.X + dx;
            float wz = hexCenter.Z + dz;
            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            if (wy > 0.92f)
            {
                continue;
            }

            float scaleH = 0.78f + (((rng >> 16) & 0x3F) / 63.0f * 0.48f);
            float scaleW = 0.82f + (((rng >> 22) & 0x3F) / 63.0f * 0.36f);
            float yaw = ((rng >> 10) & 0xFF) / 255.0f * MathF.Tau;

            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(scaleW, scaleH, scaleW));
            var xform = new Transform3D(basis, new Vector3(wx, wy - 0.018f, wz));

            bool useBroadleaf = hasBirchMix && ((rng & 3) == 0);
            Color foliageCol = useBroadleaf
                ? ResolveBroadleafTint(rng, isJungle: false)
                : ResolveConiferTint(rng);
            Color trunkCol = useBroadleaf && (variant.Index & 3) == 1
                ? Color.FromHtml("#B8B2A4")
                : ResolveTrunkTint(rng);

            var placement = new TreePlacement
            {
                Transform = xform,
                FoliageColor = foliageCol,
                TrunkColor = trunkCol,
            };

            if (useBroadleaf)
            {
                broadleafTarget.Add(placement);
            }
            else
            {
                coniferTarget.Add(placement);
            }
        }
    }

    private static bool IsWoodlandBoundaryDirection(float dx, float dz, ReadOnlySpan<bool> neighborIsWoodland)
    {
        float bestDot = float.MinValue;
        int bestDir = 0;
        for (int d = 0; d < 6; d++)
        {
            Vector3 dirVec = HexGridLayout.GetEdgeMidpointOffset((HexDirection)d, 1.0f);
            float dot = (dx * dirVec.X) + (dz * dirVec.Z);
            if (dot > bestDot)
            {
                bestDot = dot;
                bestDir = d;
            }
        }

        return neighborIsWoodland[bestDir];
    }

    private static void AddSingleMultiMesh(
        Node3D parent,
        string nodeName,
        ArrayMesh mesh,
        StandardMaterial3D treeMaterial,
        List<TreePlacement> placements)
    {
        var multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = placements.Count,
        };

        for (int i = 0; i < placements.Count; i++)
        {
            TreePlacement p = placements[i];
            multiMesh.SetInstanceTransform(i, p.Transform);
            multiMesh.SetInstanceColor(i, p.FoliageColor);
        }

        parent.AddChild(new MultiMeshInstance3D
        {
            Name = nodeName,
            Multimesh = multiMesh,
            MaterialOverride = treeMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void AddTreeMultiMeshPair(
        Node3D parent,
        string canopyName,
        string trunkName,
        ArrayMesh canopyMesh,
        ArrayMesh trunkMesh,
        StandardMaterial3D treeMaterial,
        List<TreePlacement> placements)
    {
        var canopyMultiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = canopyMesh,
            InstanceCount = placements.Count,
        };

        var trunkMultiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = trunkMesh,
            InstanceCount = placements.Count,
        };

        for (int i = 0; i < placements.Count; i++)
        {
            TreePlacement p = placements[i];
            canopyMultiMesh.SetInstanceTransform(i, p.Transform);
            canopyMultiMesh.SetInstanceColor(i, p.FoliageColor);

            trunkMultiMesh.SetInstanceTransform(i, p.Transform);
            trunkMultiMesh.SetInstanceColor(i, p.TrunkColor);
        }

        parent.AddChild(new MultiMeshInstance3D
        {
            Name = canopyName,
            Multimesh = canopyMultiMesh,
            MaterialOverride = treeMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        parent.AddChild(new MultiMeshInstance3D
        {
            Name = trunkName,
            Multimesh = trunkMultiMesh,
            MaterialOverride = treeMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static ArrayMesh BuildConiferCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color tierLow = new(0.76f, 0.78f, 0.74f);
        Color tierMid = new(0.90f, 0.92f, 0.88f);
        Color tierTop = new(1.00f, 1.00f, 0.98f);

        HexMeshBuilder.AddCone(surface, new Vector3(0.0f, 0.085f, 0.0f), 0.170f, 0.24f, sides: 7, tierLow);
        HexMeshBuilder.AddCone(surface, new Vector3(0.0f, 0.215f, 0.0f), 0.135f, 0.23f, sides: 7, tierMid);
        HexMeshBuilder.AddCone(surface, new Vector3(0.0f, 0.340f, 0.0f), 0.092f, 0.21f, sides: 6, tierTop);
        return surface.Commit();
    }

    private static ArrayMesh BuildBroadleafCanopyPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color shade = new(0.74f, 0.76f, 0.72f);
        Color bright = new(1.00f, 1.00f, 0.98f);

        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.0f, 0.26f, 0.0f), new Vector3(0.155f, 0.115f, 0.155f), subdivisions: 1, bright, shade);
        HexMeshBuilder.AddFacetedCloudSphere(surface, new Vector3(0.045f, 0.33f, -0.03f), new Vector3(0.110f, 0.085f, 0.110f), subdivisions: 1, bright, shade);
        return surface.Commit();
    }

    private static ArrayMesh BuildTreeTrunkPrototype()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color upper = new(1.0f, 1.0f, 1.0f);
        Color lower = new(0.80f, 0.80f, 0.80f);
        HexMeshBuilder.AddTaperedFrustum(surface, Vector3.Zero, 0.036f, 0.018f, 0.14f, sides: 6, upper, lower);
        return surface.Commit();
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

    private static Color ResolveTrunkTint(uint rng) =>
        (rng & 1) == 0 ? Color.FromHtml("#6B4B32") : Color.FromHtml("#573C27");
}
