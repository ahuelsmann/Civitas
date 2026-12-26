using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    internal readonly struct TreePlacement
    {
        public required Transform3D Transform { get; init; }
        public required Color FoliageColor { get; init; }
        public required Color TrunkColor { get; init; }
    }

    internal sealed record WoodlandPlacementBatch(
        Dictionary<(int Col, int Row), List<TreePlacement>> ConiferChunks,
        Dictionary<(int Col, int Row), List<TreePlacement>> BroadleafChunks,
        Dictionary<(int Col, int Row), List<TreePlacement>> JungleCanopyChunks,
        Dictionary<(int Col, int Row), List<TreePlacement>> JunglePalmChunks,
        Dictionary<(int Col, int Row), List<TreePlacement>> JungleFernChunks,
        Dictionary<(int Col, int Row), List<TreePlacement>>? TallCypressChunks = null,
        Dictionary<(int Col, int Row), List<TreePlacement>>? BroadOakChunks = null,
        Dictionary<(int Col, int Row), List<TreePlacement>>? FloweringBlossomChunks = null,
        Dictionary<(int Col, int Row), List<TreePlacement>>? JungleEmergentChunks = null,
        Dictionary<(int Col, int Row), List<TreePlacement>>? PineAltChunks = null,
        ForestUndergrowthBatch? ForestUndergrowth = null);

    /// <summary>
    /// Captures an immutable row-major border-tile mask on the caller thread so background woodland
    /// preparation never reads mutable <see cref="BorderGrid"/> state.
    /// </summary>
    public static bool[] SnapshotBorderTiles(BorderGrid borderGrid)
    {
        ArgumentNullException.ThrowIfNull(borderGrid);
        HexMapDimensions dims = borderGrid.Dimensions;
        var mask = new bool[dims.TotalTiles];
        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                mask[(row * dims.Width) + col] = borderGrid.GetTile(col, row).IsBorderTile;
            }
        }

        return mask;
    }

    /// <summary>
    /// Computes all woodland <see cref="TreePlacement"/> instances purely in C# without touching Godot nodes,
    /// safe for background <see cref="Task"/> offloading.
    /// </summary>
    public static WoodlandPlacementBatch? CollectContinuousWoodlandPlacements(
        TerrainKind[] terrainSnapshot,
        PlanetMap planetMap,
        ContinuousTerrainField field,
        bool[] borderTileSnapshot,
        PlanetBodyKind bodyKind,
        int wrapMarginCols,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(terrainSnapshot);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(borderTileSnapshot);
        cancellationToken.ThrowIfCancellationRequested();

        if (bodyKind is PlanetBodyKind.Moon or PlanetBodyKind.DesertWorld or PlanetBodyKind.Barren or PlanetBodyKind.Volcanic ||
            string.Equals(planetMap.PlanetArchetypeId, "planet.bio_alien_world", StringComparison.Ordinal))
        {
            return null;
        }

        HexMapDimensions dims = planetMap.Dimensions;
        float hexRadius = field.HexRadius;
        int marginCols = dims.WrapsEastWest ? Math.Min(wrapMarginCols, dims.Width) : 0;
        const int ChunkSize = PlanetSceneryRoot.ChunkSize;

        var coniferChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var pineAltChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var tallCypressChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var broadleafChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var broadOakChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var floweringBlossomChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var jungleCanopyChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var jungleEmergentChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var junglePalmChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var jungleFernChunks = new Dictionary<(int Col, int Row), List<TreePlacement>>();
        var forestUndergrowth = new ForestUndergrowthBatch(
            new Dictionary<(int Col, int Row), List<TreePlacement>>(),
            new Dictionary<(int Col, int Row), List<TreePlacement>>(),
            new Dictionary<(int Col, int Row), List<TreePlacement>>(),
            new Dictionary<(int Col, int Row), List<TreePlacement>>());
        Span<bool> neighborIsWoodland = stackalloc bool[6];

        for (int row = 0; row < dims.Height; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int col = -marginCols; col < dims.Width + marginCols; col++)
            {
                int canonicalCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : col;
                if (!dims.IsOffsetInBounds(canonicalCol, row))
                {
                    continue;
                }

                TerrainKind terrain = terrainSnapshot[(row * dims.Width) + canonicalCol];
                if (terrain is not (TerrainKind.Forest or TerrainKind.Jungle))
                {
                    continue;
                }

                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 hexCenter = HexGridLayout.GetHexCenter(visualCoord, hexRadius);
                bool leaveCenterClear = borderTileSnapshot[(row * dims.Width) + canonicalCol];

                bool hasWoodlandNeighbor = false;
                for (int d = 0; d < 6; d++)
                {
                    bool isWoodland = false;
                    if (dims.TryResolveNeighbor(canonicalCoord, (HexDirection)d, out HexCoord nCoord))
                    {
                        (int nCol, int nRow) = nCoord.ToOffset();
                        TerrainKind nKind = terrainSnapshot[(nRow * dims.Width) + nCol];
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

                (int Col, int Row) chunkKey = ((int)MathF.Floor(col / (float)ChunkSize), row / ChunkSize);
                if (terrain == TerrainKind.Forest)
                {
                    List<TreePlacement> chunkConifers = GetOrCreateTreeChunk(coniferChunks, chunkKey, 192);
                    List<TreePlacement> chunkPineAlt = GetOrCreateTreeChunk(pineAltChunks, chunkKey, 96);
                    List<TreePlacement> chunkCypress = GetOrCreateTreeChunk(tallCypressChunks, chunkKey, 96);
                    List<TreePlacement> chunkBroadleaf = GetOrCreateTreeChunk(broadleafChunks, chunkKey, 128);
                    List<TreePlacement> chunkBroadOak = GetOrCreateTreeChunk(broadOakChunks, chunkKey, 96);
                    List<TreePlacement> chunkBlossom = GetOrCreateTreeChunk(floweringBlossomChunks, chunkKey, 48);

                    CollectForestTileTrees(
                        chunkConifers,
                        chunkPineAlt,
                        chunkCypress,
                        chunkBroadleaf,
                        chunkBroadOak,
                        chunkBlossom,
                        field,
                        hexCenter,
                        hexRadius,
                        seed,
                        leaveCenterClear,
                        neighborIsWoodland,
                        hasWoodlandNeighbor,
                        variant);

                    CollectForestUndergrowth(
                        forestUndergrowth,
                        chunkKey,
                        field,
                        hexCenter,
                        hexRadius,
                        seed,
                        leaveCenterClear);
                }
                else
                {
                    List<TreePlacement> chunkCanopies = GetOrCreateTreeChunk(jungleCanopyChunks, chunkKey, 192);
                    List<TreePlacement> chunkEmergents = GetOrCreateTreeChunk(jungleEmergentChunks, chunkKey, 64);
                    List<TreePlacement> chunkPalms = GetOrCreateTreeChunk(junglePalmChunks, chunkKey, 128);
                    List<TreePlacement> chunkFerns = GetOrCreateTreeChunk(jungleFernChunks, chunkKey, 128);
                    List<TreePlacement> chunkNordicConifers = GetOrCreateTreeChunk(coniferChunks, chunkKey, 192);

                    CollectJungleTileFlora(
                        chunkCanopies,
                        chunkEmergents,
                        chunkPalms,
                        chunkFerns,
                        chunkNordicConifers,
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

        return new WoodlandPlacementBatch(
            coniferChunks,
            broadleafChunks,
            jungleCanopyChunks,
            junglePalmChunks,
            jungleFernChunks,
            tallCypressChunks,
            broadOakChunks,
            floweringBlossomChunks,
            jungleEmergentChunks,
            pineAltChunks,
            forestUndergrowth);
    }

    /// <summary>
    /// Attaches precomputed <see cref="WoodlandPlacementBatch"/> instances to <see cref="MultiMeshInstance3D"/>
    /// nodes strictly on the Godot main thread.
    /// </summary>
    public static void AttachContinuousWoodlandMultiMeshes(
        Node3D propModelsRoot,
        WoodlandPlacementBatch? batch,
        ShaderMaterial? sharedPropMaterial = null,
        ShaderMaterial? sharedMicroScatterMaterial = null,
        ShaderMaterial? sharedJungleFoliageMaterial = null,
        ShaderMaterial? sharedJungleBarkMaterial = null,
        ShaderMaterial? sharedFoliageCardMaterial = null)
    {
        ArgumentNullException.ThrowIfNull(propModelsRoot);
        if (batch is null)
        {
            return;
        }

        ShaderMaterial propMat = sharedPropMaterial ?? PropPbrShaderFactory.CreatePropPbrMaterial(defaultLayer: PropPbrLayer.LushFoliage, defaultUvScale: 2.2f);
        ShaderMaterial microMat = sharedMicroScatterMaterial ?? PropPbrShaderFactory.CreatePropPbrMaterial(defaultLayer: PropPbrLayer.MossyBoulder, defaultUvScale: 2.2f);
        ShaderMaterial foliageMat = sharedJungleFoliageMaterial ?? PropPbrShaderFactory.CreatePropPbrMaterial(defaultLayer: PropPbrLayer.LushFoliage, defaultUvScale: 2.2f);
        ShaderMaterial barkMat = sharedJungleBarkMaterial ?? PropPbrShaderFactory.CreatePropPbrMaterial(defaultLayer: PropPbrLayer.TreeBark, defaultUvScale: 2.4f);
        ShaderMaterial cardMat = sharedFoliageCardMaterial ?? FoliageCardFactory.CreateMaterial();

        ArrayMesh? sharedTrunkMesh = null;
        ArrayMesh? sharedConiferMesh = null;
        ArrayMesh? sharedTallCypressMesh = null;
        ArrayMesh? sharedBroadleafMesh = null;
        ArrayMesh? sharedBroadOakMesh = null;
        ArrayMesh? sharedFloweringBlossomMesh = null;
        ArrayMesh? sharedJungleUmbrellaMesh = null;
        ArrayMesh? sharedJungleEmergentMesh = null;
        ArrayMesh? sharedJungleEmergentTrunkMesh = null;
        ArrayMesh? sharedJunglePalmCanopyMesh = null;
        ArrayMesh? sharedJunglePalmTrunkMesh = null;
        ArrayMesh? sharedJungleFernMesh = null;

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.ConiferChunks, "cc0_style4_nordic_pine", "ForestPineV1", propMat, tintAsNeutralMultiplier: true) &&
            !TryAttachGlbTreeChunks(propModelsRoot, batch.ConiferChunks, "pine_tall_v1", "ForestPineV1", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(propModelsRoot, batch.ConiferChunks, "ForestConifer", () => foliageMat, () => barkMat, () => sharedConiferMesh ??= BuildConiferCanopyPrototype(), () => sharedTrunkMesh ??= BuildTreeTrunkPrototype());
        }

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.PineAltChunks, "cc0_style4_nordic_pine", "ForestPineV2", propMat, tintAsNeutralMultiplier: true) &&
            !TryAttachGlbTreeChunks(propModelsRoot, batch.PineAltChunks, "pine_tall_v2", "ForestPineV2", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(propModelsRoot, batch.PineAltChunks, "ForestPineAlt", () => foliageMat, () => barkMat, () => sharedConiferMesh ??= BuildConiferCanopyPrototype(), () => sharedTrunkMesh ??= BuildTreeTrunkPrototype());
        }

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.TallCypressChunks, "cc0_style4_nordic_pine", "ForestCypress", propMat, tintAsNeutralMultiplier: true) &&
            !TryAttachGlbTreeChunks(propModelsRoot, batch.TallCypressChunks, "cypress_slender_v1", "ForestCypress", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(propModelsRoot, batch.TallCypressChunks, "ForestTallCypress", () => foliageMat, () => barkMat, () => sharedTallCypressMesh ??= BuildTallCypressCanopyPrototype(), () => sharedTrunkMesh ??= BuildTreeTrunkPrototype());
        }

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.BroadleafChunks, "birch_olive_v1", "ForestBirchOlive", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(propModelsRoot, batch.BroadleafChunks, "WoodlandBroadleaf", () => foliageMat, () => barkMat, () => sharedBroadleafMesh ??= BuildBroadleafCanopyPrototype(), () => sharedTrunkMesh ??= BuildTreeTrunkPrototype());
        }

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.BroadOakChunks, "oak_broad_v1", "ForestOakV1", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(propModelsRoot, batch.BroadOakChunks, "WoodlandBroadOak", () => foliageMat, () => barkMat, () => sharedBroadOakMesh ??= BuildBroadAncientOakCanopyPrototype(), () => sharedTrunkMesh ??= BuildTreeTrunkPrototype());
        }

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.FloweringBlossomChunks, "oak_broad_v2", "ForestOakV2", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(propModelsRoot, batch.FloweringBlossomChunks, "WoodlandFloweringBlossom", () => foliageMat, () => barkMat, () => sharedFloweringBlossomMesh ??= BuildFloweringBlossomCanopyPrototype(), () => sharedTrunkMesh ??= BuildTreeTrunkPrototype());
        }

        if (batch.ForestUndergrowth is { } undergrowth)
        {
            _ = TryAttachFoliageCardChunks(propModelsRoot, undergrowth.FernChunks, FoliageCardFactory.FernFrondLayer, 0.28f, 0.24f, "MicroScatter_ForestFerns", cardMat);
            _ = TryAttachGlbTreeChunks(propModelsRoot, undergrowth.BushChunks, "bush_cluster_v1", "MicroScatter_ForestBushes", microMat, tintAsNeutralMultiplier: false);
            _ = TryAttachGlbTreeChunks(propModelsRoot, undergrowth.LogChunks, "fallen_log_v1", "MicroScatter_ForestLogs", microMat, tintAsNeutralMultiplier: false);
            if (!TryAttachGlbTreeChunks(propModelsRoot, undergrowth.BoulderChunks, "cc0_style4_mossy_boulder", "MicroScatter_ForestBoulders", microMat, tintAsNeutralMultiplier: false))
            {
                _ = TryAttachGlbTreeChunks(propModelsRoot, undergrowth.BoulderChunks, "boulder_outcrop_v1", "MicroScatter_ForestBoulders", microMat, tintAsNeutralMultiplier: false);
            }
        }

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.JungleCanopyChunks, "jungle_umbrella_v1", "JungleUmbrella", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(
                propModelsRoot,
                batch.JungleUmbrellaChunksProxy(),
                "JungleUmbrella",
                () => foliageMat,
                () => barkMat,
                () => sharedJungleUmbrellaMesh ??= BuildJungleUmbrellaCanopyPrototype(),
                () => sharedTrunkMesh ??= BuildTreeTrunkPrototype());
        }

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.JungleEmergentChunks, "jungle_kapok_v1", "JungleEmergentKapok", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(
                propModelsRoot,
                batch.JungleEmergentChunks,
                "JungleEmergentKapok",
                () => foliageMat,
                () => barkMat,
                () => sharedJungleEmergentMesh ??= BuildJungleEmergentKapokCanopyPrototype(),
                () => sharedJungleEmergentTrunkMesh ??= BuildJungleEmergentTrunkPrototype());
        }

        if (!TryAttachGlbTreeChunks(propModelsRoot, batch.JunglePalmChunks, "jungle_palm_v1", "JunglePalm", propMat, tintAsNeutralMultiplier: true))
        {
            AttachWoodlandChunkPairs(
                propModelsRoot,
                batch.JunglePalmChunks,
                "JunglePalm",
                () => foliageMat,
                () => barkMat,
                () => sharedJunglePalmCanopyMesh ??= BuildJunglePalmCanopyPrototype(),
                () => sharedJunglePalmTrunkMesh ??= BuildJunglePalmTrunkPrototype());
        }

        if (!TryAttachFoliageCardChunks(propModelsRoot, batch.JungleFernChunks, FoliageCardFactory.FernFrondLayer, 0.30f, 0.26f, "MicroScatter_JungleFerns", cardMat))
        {
            foreach (((int cx, int cz), List<TreePlacement> chunkFerns) in batch.JungleFernChunks)
            {
                if (chunkFerns.Count == 0)
                {
                    continue;
                }

                sharedJungleFernMesh ??= BuildJungleFernPrototype();
                AddSingleMultiMesh(
                    PlanetSceneryRoot.PlacementParent(propModelsRoot, cx, cz),
                    $"JungleUndergrowthFerns_{cx}_{cz}",
                    sharedJungleFernMesh,
                    foliageMat,
                    chunkFerns);
            }
        }
    }

    private static List<TreePlacement> GetOrCreateTreeChunk(
        Dictionary<(int Col, int Row), List<TreePlacement>> dict,
        (int Col, int Row) key,
        int initialCapacity)
    {
        if (!dict.TryGetValue(key, out List<TreePlacement>? list))
        {
            list = new List<TreePlacement>(initialCapacity);
            dict[key] = list;
        }

        return list;
    }

    private static Dictionary<(int Col, int Row), List<TreePlacement>> JungleUmbrellaChunksProxy(this WoodlandPlacementBatch batch) =>
        batch.JungleCanopyChunks;

    private static void AttachWoodlandChunkPairs(
        Node3D propModelsRoot,
        Dictionary<(int Col, int Row), List<TreePlacement>>? chunks,
        string namePrefix,
        Func<Material> getCanopyMaterial,
        Func<Material> getTrunkMaterial,
        Func<ArrayMesh> getCanopy,
        Func<ArrayMesh> getTrunk)
    {
        if (chunks is null || chunks.Count == 0)
        {
            return;
        }

        Material canopyMat = getCanopyMaterial();
        Material trunkMat = getTrunkMaterial();
        ArrayMesh canopy = getCanopy();
        ArrayMesh trunk = getTrunk();
        foreach (((int cx, int cz), List<TreePlacement> list) in chunks)
        {
            if (list.Count == 0)
            {
                continue;
            }

            AddTreeMultiMeshPair(
                PlanetSceneryRoot.PlacementParent(propModelsRoot, cx, cz),
                $"{namePrefix}Canopies_{cx}_{cz}",
                $"{namePrefix}Trunks_{cx}_{cz}",
                canopy,
                trunk,
                canopyMat,
                trunkMat,
                list);
        }
    }

    public static void AddContinuousWoodlandMultiMeshes(
        Node3D propModelsRoot,
        PlanetTurnSession session,
        PlanetMap planetMap,
        ContinuousTerrainField field,
        BorderGrid borderGrid,
        PlanetBodyKind bodyKind,
        int wrapMarginCols,
        ShaderMaterial? sharedPropMaterial = null,
        ShaderMaterial? sharedMicroScatterMaterial = null,
        ShaderMaterial? sharedJungleFoliageMaterial = null,
        ShaderMaterial? sharedJungleBarkMaterial = null,
        ShaderMaterial? sharedFoliageCardMaterial = null)
    {
        ArgumentNullException.ThrowIfNull(propModelsRoot);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(borderGrid);

        WoodlandPlacementBatch? batch = CollectContinuousWoodlandPlacements(
            ContinuousTerrainField.SnapshotTerrain(session),
            planetMap,
            field,
            SnapshotBorderTiles(borderGrid),
            bodyKind,
            wrapMarginCols);
        AttachContinuousWoodlandMultiMeshes(
            propModelsRoot,
            batch,
            sharedPropMaterial,
            sharedMicroScatterMaterial,
            sharedJungleFoliageMaterial,
            sharedJungleBarkMaterial,
            sharedFoliageCardMaterial);
    }

    private static void CollectForestTileTrees(
        List<TreePlacement> coniferTarget,
        List<TreePlacement> pineAltTarget,
        List<TreePlacement> tallCypressTarget,
        List<TreePlacement> broadleafTarget,
        List<TreePlacement> broadOakTarget,
        List<TreePlacement> blossomTarget,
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
        int candidateCount = leaveCenterClear ? 20 : (hasWoodlandNeighbor ? 26 : 20);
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

            // Wide vertical height range (0.76..1.48) creates a sculpted, varied forest skyline.
            float scaleH = 0.76f + (((rng >> 16) & 0x3F) / 63.0f * 0.72f);
            float scaleW = 0.80f + (((rng >> 22) & 0x3F) / 63.0f * 0.40f);
            float yaw = ((rng >> 10) & 0xFF) / 255.0f * MathF.Tau;

            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(scaleW, scaleH, scaleW));
            var xform = new Transform3D(basis, new Vector3(wx, wy - 0.018f, wz));

            uint speciesRoll = (rng >> 3) % 100u;
            bool isBirch = hasBirchMix && ((rng & 7u) == 0u);
            if (speciesRoll < 6u)
            {
                blossomTarget.Add(new TreePlacement
                {
                    Transform = xform,
                    FoliageColor = ResolveBlossomTint(rng),
                    TrunkColor = ResolveTrunkTint(rng),
                });
            }
            else if (speciesRoll < 24u)
            {
                broadOakTarget.Add(new TreePlacement
                {
                    Transform = xform,
                    FoliageColor = ResolveBroadleafTint(rng, isJungle: false),
                    TrunkColor = ResolveTrunkTint(rng),
                });
            }
            else if (isBirch || speciesRoll < 35u)
            {
                broadleafTarget.Add(new TreePlacement
                {
                    Transform = xform,
                    FoliageColor = ResolveBroadleafTint(rng, isJungle: false),
                    TrunkColor = isBirch ? Color.FromHtml("#D2CCB8") : ResolveTrunkTint(rng),
                });
            }
            else if (speciesRoll < 53u)
            {
                tallCypressTarget.Add(new TreePlacement
                {
                    Transform = xform,
                    FoliageColor = ResolveConiferTint(rng),
                    TrunkColor = ResolveTrunkTint(rng),
                });
            }
            else if (speciesRoll < 75u)
            {
                pineAltTarget.Add(new TreePlacement
                {
                    Transform = xform,
                    FoliageColor = ResolveConiferTint(rng),
                    TrunkColor = ResolveTrunkTint(rng),
                });
            }
            else
            {
                coniferTarget.Add(new TreePlacement
                {
                    Transform = xform,
                    FoliageColor = ResolveConiferTint(rng),
                    TrunkColor = ResolveTrunkTint(rng),
                });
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
        Material treeMaterial,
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
        Material canopyMaterial,
        Material trunkMaterial,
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
            MaterialOverride = canopyMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        parent.AddChild(new MultiMeshInstance3D
        {
            Name = trunkName,
            Multimesh = trunkMultiMesh,
            MaterialOverride = trunkMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }
}
