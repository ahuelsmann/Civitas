using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    internal readonly struct ClusterPlacement
    {
        public required Transform3D Transform { get; init; }
        public required Color ShadedColor { get; init; }
        public required Color EmissiveColor { get; init; }
    }

    internal sealed record ExoticClusterPlacementBatch(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> Chunks,
        PlanetVisualArchetype Archetype);

    public static ExoticClusterPlacementBatch? CollectContinuousExoticAndTerrainClusterPlacements(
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

        PlanetVisualTheme theme = PlanetVisualArchetypeCatalog.Resolve(
            planetMap.PlanetArchetypeId,
            planetMap.Kind,
            bodyKind);

        HexMapDimensions dims = planetMap.Dimensions;
        float hexRadius = field.HexRadius;
        int marginCols = dims.WrapsEastWest ? Math.Min(wrapMarginCols, dims.Width) : 0;
        const int ChunkSize = PlanetSceneryRoot.ChunkSize;

        var chunks = new Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>>();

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
                bool leaveCenterClear = borderTileSnapshot[(row * dims.Width) + canonicalCol];
                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                Vector3 hexCenter = HexGridLayout.GetHexCenter(visualCoord, hexRadius);
                TerrainVariant variant = TerrainVariantCatalog.ResolveEffectiveVariant(
                    bodyKind,
                    terrain,
                    planetMap.GetTerrainVariant(canonicalCol, row));
                int seed = (canonicalCol * 73856093) ^ (row * 19349663) ^ (variant.Index * 7919) ^ 0x45584F54;
                int chunkX = (int)MathF.Floor(col / (float)ChunkSize);
                int chunkZ = row / ChunkSize;

                CollectTileClustersForArchetype(
                    chunks,
                    planetMap,
                    terrainSnapshot,
                    theme.Archetype,
                    bodyKind,
                    terrain,
                    field,
                    canonicalCol,
                    row,
                    hexCenter,
                    hexRadius,
                    seed,
                    leaveCenterClear,
                    chunkX,
                    chunkZ);
            }
        }

        return chunks.Count == 0
            ? null
            : new ExoticClusterPlacementBatch(chunks, theme.Archetype);
    }

    public static void AttachContinuousExoticAndTerrainClusterMultiMeshes(
        Node3D propModelsRoot,
        ExoticClusterPlacementBatch? batch,
        ShaderMaterial? sharedPropMaterial = null,
        ShaderMaterial? sharedMicroScatterMaterial = null,
        ShaderMaterial? sharedFoliageCardMaterial = null,
        bool allowCoastalLighthouses = false)
    {
        ArgumentNullException.ThrowIfNull(propModelsRoot);
        if (batch is null || batch.Chunks.Count == 0)
        {
            return;
        }

        StandardMaterial3D? stoneMaterial = null;
        StandardMaterial3D? glossyMaterial = null;
        ShaderMaterial? propPbrMat = sharedPropMaterial;
        ShaderMaterial? microScatterMat = sharedMicroScatterMaterial;
        ShaderMaterial? foliageCardMat = sharedFoliageCardMaterial;
        ShaderMaterial? emissiveMaterial = null;
        var prototypes = new Dictionary<BiomeClusterKind, ClusterPrototypePair>();

        foreach (((BiomeClusterKind kind, int cx, int cz), List<ClusterPlacement> placements) in batch.Chunks)
        {
            if (placements.Count == 0 ||
                (kind == BiomeClusterKind.CoastalLighthouse && !allowCoastalLighthouses) ||
                TryAttachNativePbrClusterMultiMesh(propModelsRoot, kind, cx, cz, placements))
            {
                continue;
            }

            if (!prototypes.TryGetValue(kind, out ClusterPrototypePair proto))
            {
                proto = BuildClusterPrototype(kind);
                prototypes[kind] = proto;
            }

            bool isMicroScatter = IsMicroScatterClusterKind(kind);
            bool isGlossyCrystalOrIce = kind is
                BiomeClusterKind.CrystalCathedral or
                BiomeClusterKind.CrystalOutcrop or
                BiomeClusterKind.CryoIceArch or
                BiomeClusterKind.CryoIceSpireCluster;
            bool isTexturedStoneAgeProp = IsStoneAgePropPbrClusterKind(kind) || kind is
                BiomeClusterKind.WoodenWindmill or BiomeClusterKind.GrasslandFloweringGrove or
                BiomeClusterKind.MountainWaterfall or BiomeClusterKind.CoastalLighthouse or BiomeClusterKind.CoralReefAtoll;

            Material shadedMat = isGlossyCrystalOrIce
                ? (glossyMaterial ??= CreateClusterMaterial(roughness: 0.28f, specular: 0.68f))
                : IsFoliageCardClusterKind(kind)
                    ? (foliageCardMat ??= FoliageCardFactory.CreateMaterial())
                    : isMicroScatter
                        ? (microScatterMat ??= PropPbrShaderFactory.CreatePropPbrMaterial(defaultLayer: PropPbrLayer.MossyBoulder, defaultUvScale: 2.2f))
                        : isTexturedStoneAgeProp
                            ? (propPbrMat ??= PropPbrShaderFactory.CreatePropPbrMaterial(defaultLayer: PropPbrLayer.GraniteRock, defaultUvScale: 1.8f))
                            : (stoneMaterial ??= CreateClusterMaterial(roughness: 0.72f, specular: 0.22f));

            if (proto.ShadedMesh.GetSurfaceCount() > 0)
            {
                string nodePrefix = isMicroScatter ? "MicroScatter_" : "ExoticCluster_";
                AddClusterMultiMesh(
                    PlanetSceneryRoot.PlacementParent(propModelsRoot, cx, cz),
                    $"{nodePrefix}{kind}_{cx}_{cz}_Shaded",
                    proto.ShadedMesh,
                    shadedMat,
                    placements,
                    useEmissiveColor: false);
            }

            if (proto.EmissiveMesh is { } emMesh && emMesh.GetSurfaceCount() > 0)
            {
                emissiveMaterial ??= UnitPbrMaterialLibrary.GetEmissiveMaterial(1.55f);
                AddClusterMultiMesh(
                    PlanetSceneryRoot.PlacementParent(propModelsRoot, cx, cz),
                    $"ExoticCluster_{kind}_{cx}_{cz}_Glow",
                    emMesh,
                    emissiveMaterial,
                    placements,
                    useEmissiveColor: true);
            }
        }
    }

    public static void AddContinuousExoticAndTerrainClusterMultiMeshes(
        Node3D propModelsRoot,
        PlanetTurnSession session,
        PlanetMap planetMap,
        ContinuousTerrainField field,
        BorderGrid borderGrid,
        PlanetBodyKind bodyKind,
        int wrapMarginCols,
        ShaderMaterial? sharedPropMaterial = null,
        ShaderMaterial? sharedMicroScatterMaterial = null,
        ShaderMaterial? sharedFoliageCardMaterial = null,
        bool allowCoastalLighthouses = false)
    {
        ArgumentNullException.ThrowIfNull(propModelsRoot);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(borderGrid);

        ExoticClusterPlacementBatch? batch = CollectContinuousExoticAndTerrainClusterPlacements(
            ContinuousTerrainField.SnapshotTerrain(session),
            planetMap,
            field,
            SnapshotBorderTiles(borderGrid),
            bodyKind,
            wrapMarginCols);
        AttachContinuousExoticAndTerrainClusterMultiMeshes(
            propModelsRoot, batch, sharedPropMaterial, sharedMicroScatterMaterial, sharedFoliageCardMaterial, allowCoastalLighthouses);
    }

    private static StandardMaterial3D CreateClusterMaterial(float roughness, float specular)
    {
        UnitPbrMaterialLibrary.UnitGpuTextureSet stoneTex = UnitPbrMaterialLibrary.GetTextureSet(UnitMaterialClass.CarvedStone);
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            NormalEnabled = true,
            NormalTexture = stoneTex.Normal,
            NormalScale = 0.55f,
            Roughness = roughness,
            MetallicSpecular = specular,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = Vector3.One * 1.4f,
            Uv1TriplanarSharpness = 5.0f,
        };
    }

    private static void AddClusterMultiMesh(
        Node3D parent,
        string nodeName,
        ArrayMesh mesh,
        Material material,
        List<ClusterPlacement> placements,
        bool useEmissiveColor)
    {
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = placements.Count,
        };

        var minB = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var maxB = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

        for (int i = 0; i < placements.Count; i++)
        {
            ClusterPlacement p = placements[i];
            mm.SetInstanceTransform(i, p.Transform);
            mm.SetInstanceColor(i, useEmissiveColor ? p.EmissiveColor : p.ShadedColor);

            Vector3 o = p.Transform.Origin;
            minB = new Vector3(MathF.Min(minB.X, o.X), MathF.Min(minB.Y, o.Y), MathF.Min(minB.Z, o.Z));
            maxB = new Vector3(MathF.Max(maxB.X, o.X), MathF.Max(maxB.Y, o.Y), MathF.Max(maxB.Z, o.Z));
        }

        parent.AddChild(new MultiMeshInstance3D
        {
            Name = nodeName,
            Multimesh = mm,
            MaterialOverride = material,
            CustomAabb = new Aabb(minB - new Vector3(1.5f, 1.5f, 1.5f), (maxB - minB) + new Vector3(3.0f, 3.5f, 3.0f)),
            CastShadow = useEmissiveColor ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    private static void CollectTileClustersForArchetype(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        PlanetMap planetMap,
        TerrainKind[] terrainSnapshot,
        PlanetVisualArchetype archetype,
        PlanetBodyKind bodyKind,
        TerrainKind terrain,
        ContinuousTerrainField field,
        int canonicalCol,
        int row,
        Vector3 hexCenter,
        float hexRadius,
        int seed,
        bool leaveCenterClear,
        int chunkX,
        int chunkZ)
    {
        if (planetMap.GetResourceDeposit(canonicalCol, row).HasValue)
        {
            return;
        }

        uint rng = unchecked((uint)seed) | 1u;
        float tileBaseAngle = ((rng & 0xFFu) / 255.0f) * MathF.Tau;
        Span<Vector3> tileOccupied = stackalloc Vector3[8];
        int tileOccupiedCount = 0;

        if (terrain.IsWaterTerrain())
        {
            CollectTerrestrialAndCoastalClusters(
                chunks,
                planetMap,
                terrainSnapshot,
                archetype,
                bodyKind,
                terrain,
                field,
                canonicalCol,
                row,
                hexCenter,
                hexRadius,
                tileBaseAngle,
                rng,
                leaveCenterClear,
                chunkX,
                chunkZ);
            return;
        }

        switch (archetype)
        {
            case PlanetVisualArchetype.CrystalWorld:
                CollectCrystalWorldClusters(chunks, terrain, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, tileOccupied, ref tileOccupiedCount, chunkX, chunkZ);
                break;

            case PlanetVisualArchetype.LavaWorld:
            case PlanetVisualArchetype.VolcanicMoon:
                CollectLavaWorldClusters(chunks, archetype, terrain, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, tileOccupied, ref tileOccupiedCount, chunkX, chunkZ);
                break;

            case PlanetVisualArchetype.BioAlienWorld:
                CollectBioAlienClusters(chunks, terrain, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, tileOccupied, ref tileOccupiedCount, chunkX, chunkZ);
                break;

            case PlanetVisualArchetype.CryoWorld:
            case PlanetVisualArchetype.IceMoon:
            case PlanetVisualArchetype.RingedIceGiant:
            case PlanetVisualArchetype.Uranus:
            case PlanetVisualArchetype.Neptune:
                CollectCryoWorldClusters(chunks, terrain, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, tileOccupied, ref tileOccupiedCount, chunkX, chunkZ);
                break;

            case PlanetVisualArchetype.BasaltMoon:
            case PlanetVisualArchetype.DesertMoon:
                CollectExoticMoonClusters(chunks, archetype == PlanetVisualArchetype.DesertMoon, terrain, field, hexCenter, hexRadius, tileBaseAngle, rng, leaveCenterClear, chunkX, chunkZ);
                break;

            default:
                CollectTerrestrialAndCoastalClusters(
                    chunks,
                    planetMap,
                    terrainSnapshot,
                    archetype,
                    bodyKind,
                    terrain,
                    field,
                    canonicalCol,
                    row,
                    hexCenter,
                    hexRadius,
                    tileBaseAngle,
                    rng,
                    leaveCenterClear,
                    chunkX,
                    chunkZ);
                break;
        }
    }

    private static void CollectCrystalWorldClusters(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        TerrainKind terrain,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        Span<Vector3> tileOccupied,
        ref int tileOccupiedCount,
        int chunkX,
        int chunkZ)
    {
        bool isHeroTile = terrain is TerrainKind.Mountain or TerrainKind.Hills or TerrainKind.Oasis;
        if (!isHeroTile && (rng % 100u) >= 68u)
        {
            return;
        }

        int count = isHeroTile ? (leaveCenterClear ? 2 : 3) : (leaveCenterClear ? 2 : 3);
        for (int i = 0; i < count; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 2654435761u));
            bool useCathedral = !leaveCenterClear && i == 0 && (isHeroTile || terrain == TerrainKind.Mountain);
            BiomeClusterKind kind = useCathedral ? BiomeClusterKind.CrystalCathedral : BiomeClusterKind.CrystalOutcrop;
            float baseScale = useCathedral ? 0.90f : (leaveCenterClear ? 0.62f : 0.78f);
            float s = baseScale * (0.82f + (((rng >> 16) & 0x3F) / 63.0f * 0.36f));
            float footprintR = (useCathedral ? 0.44f : 0.34f) * s;
            if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, i, count, leaveCenterClear, footprintR, tileOccupied, ref tileOccupiedCount, out float wx, out float wz))
            {
                continue;
            }
            float wy = field.SampleSurfaceHeight(wx, wz);

            float yaw = ((rng >> 8) & 0xFF) / 255.0f * MathF.Tau;

            bool isAmber = terrain is TerrainKind.Desert or TerrainKind.DesertDunes && (rng & 3u) == 0u;
            bool isTeal = terrain == TerrainKind.Oasis;
            Color shadedCol = isTeal
                ? Color.FromHtml("#2AD4C8")
                : isAmber
                    ? Color.FromHtml("#E69628")
                    : ((rng & 1u) == 0u ? Color.FromHtml("#9A4CE8") : Color.FromHtml("#B862F2"));
            Color glowCol = isTeal
                ? Color.FromHtml("#66FFE8")
                : isAmber
                    ? Color.FromHtml("#FFD258")
                    : Color.FromHtml("#E694FF");

            AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, shadedCol, glowCol);
        }
    }

    private static void CollectLavaWorldClusters(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        PlanetVisualArchetype archetype,
        TerrainKind terrain,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        Span<Vector3> tileOccupied,
        ref int tileOccupiedCount,
        int chunkX,
        int chunkZ)
    {
        if (terrain == TerrainKind.Volcano)
        {
            return;
        }

        bool isMountainOrHills = terrain is TerrainKind.Mountain or TerrainKind.Hills;
        if (!isMountainOrHills && (rng % 100u) >= 65u)
        {
            return;
        }

        int count = isMountainOrHills ? 2 : (leaveCenterClear ? 1 : 2);
        for (int i = 0; i < count; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 2246822519u));
            bool useCaldera = !leaveCenterClear && ((terrain == TerrainKind.Hills && i == 0 && (rng % 3u) == 0u) || (terrain == TerrainKind.DesertDunes && (rng % 4u) == 0u));
            BiomeClusterKind kind = useCaldera ? BiomeClusterKind.ObsidianCalderaVent : BiomeClusterKind.BasaltPillarCluster;
            float baseScale = leaveCenterClear ? 0.64f : (useCaldera ? 0.85f : 0.92f);
            float s = baseScale * (0.80f + (((rng >> 16) & 0x3F) / 63.0f * 0.36f));
            float footprintR = (useCaldera ? 0.50f : 0.46f) * s;
            if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, i, count, leaveCenterClear, footprintR, tileOccupied, ref tileOccupiedCount, out float wx, out float wz))
            {
                continue;
            }
            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            float yaw = ((rng >> 8) & 0xFF) / 255.0f * MathF.Tau;

            Color shadedCol = archetype == PlanetVisualArchetype.VolcanicMoon
                ? Color.FromHtml("#5A3E24")
                : Color.FromHtml("#2F272B");
            Color glowCol = (rng & 1u) == 0u ? Color.FromHtml("#FF6B1A") : Color.FromHtml("#FFB428");

            AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, shadedCol, glowCol);
        }
    }

    private static void CollectBioAlienClusters(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        TerrainKind terrain,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        Span<Vector3> tileOccupied,
        ref int tileOccupiedCount,
        int chunkX,
        int chunkZ)
    {
        bool isDenseFlora = terrain is TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Marsh or TerrainKind.Oasis;
        bool isLightFlora = terrain is TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Hills or TerrainKind.Mountain;
        if (!isDenseFlora && (!isLightFlora || (rng % 100u) >= 58u))
        {
            return;
        }

        int count = isDenseFlora ? (leaveCenterClear ? 3 : 5) : (leaveCenterClear ? 1 : 2);
        for (int i = 0; i < count; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 747796405u));
            bool useCoral = terrain is TerrainKind.Hills or TerrainKind.Mountain || (i % 3 == 2);
            BiomeClusterKind kind = useCoral ? BiomeClusterKind.BioCoralSpire : BiomeClusterKind.BioMushroomGrove;
            float baseScale = leaveCenterClear ? 0.48f : (isDenseFlora ? 0.86f : 0.78f);
            float s = baseScale * (0.76f + (((rng >> 16) & 0x3F) / 63.0f * 0.40f));
            float footprintR = (useCoral ? 0.48f : 0.55f) * s;
            if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, i, count, leaveCenterClear, footprintR, tileOccupied, ref tileOccupiedCount, out float wx, out float wz))
            {
                continue;
            }
            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            float yaw = ((rng >> 8) & 0xFF) / 255.0f * MathF.Tau;

            Color capCol = (rng % 3u) switch
            {
                0u => Color.FromHtml("#18B89A"),
                1u => Color.FromHtml("#2CD48C"),
                _ => Color.FromHtml("#7C4CE0"),
            };
            Color glowCol = (rng % 3u) switch
            {
                0u => Color.FromHtml("#38FFE0"),
                1u => Color.FromHtml("#68FF9E"),
                _ => Color.FromHtml("#D278FF"),
            };

            AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, capCol, glowCol);
        }
    }

    private static void CollectCryoWorldClusters(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        TerrainKind terrain,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        Span<Vector3> tileOccupied,
        ref int tileOccupiedCount,
        int chunkX,
        int chunkZ)
    {
        bool isHero = terrain is TerrainKind.Glacier or TerrainKind.Hills or TerrainKind.Mountain;
        if (!isHero && (rng % 100u) >= 52u)
        {
            return;
        }

        int count = isHero ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 2654435761u));
            bool useArch = !leaveCenterClear && isHero && i == 0 && (rng % 3u) == 0u;
            BiomeClusterKind kind = useArch ? BiomeClusterKind.CryoIceArch : BiomeClusterKind.CryoIceSpireCluster;
            float baseScale = leaveCenterClear ? 0.64f : (useArch ? 0.96f : 0.88f);
            float s = baseScale * (0.80f + (((rng >> 16) & 0x3F) / 63.0f * 0.36f));
            float footprintR = (useArch ? 0.64f : 0.46f) * s;
            if (!TrySampleSpacedPlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, i, count, leaveCenterClear, footprintR, tileOccupied, ref tileOccupiedCount, out float wx, out float wz))
            {
                continue;
            }
            float wy = field.SampleSurfaceHeight(wx, wz);
            float yaw = ((rng >> 8) & 0xFF) / 255.0f * MathF.Tau;

            Color iceCol = (rng & 1u) == 0u ? Color.FromHtml("#98DCF8") : Color.FromHtml("#CBEFFF");
            Color glowCol = Color.FromHtml("#70E0FF");
            AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, iceCol, glowCol);
        }
    }

    private static void CollectExoticMoonClusters(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        bool isRust,
        TerrainKind terrain,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        bool leaveCenterClear,
        int chunkX,
        int chunkZ)
    {
        rng = NextHash(rng ^ 0x4D4F4F4Eu);
        if (terrain is not (TerrainKind.Hills or TerrainKind.Desert or TerrainKind.Mountain) || (rng % 100u) >= 42u)
        {
            return;
        }

        (float wx, float wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, 0, 1, leaveCenterClear);
        float wy = field.SampleSurfaceHeight(wx, wz);
        bool useMonolith = !leaveCenterClear && ((rng >> 4) % 4u) == 0u;
        BiomeClusterKind kind = useMonolith ? BiomeClusterKind.AncientStoneMonolith : BiomeClusterKind.TerrestrialBoulderOutcrop;
        float s = leaveCenterClear
            ? 0.58f + (((rng >> 16) & 0x3F) / 63.0f * 0.16f)
            : 0.85f + (((rng >> 16) & 0x3F) / 63.0f * 0.35f);
        float yaw = ((rng >> 8) & 0xFF) / 255.0f * MathF.Tau;
        Color col = isRust ? Color.FromHtml("#A85B38") : Color.FromHtml("#556275");
        Color glow = isRust ? Color.FromHtml("#FF9B42") : Color.FromHtml("#5AD8F0");
        AddClusterEntry(chunks, kind, chunkX, chunkZ, wx, wy - 0.02f, wz, yaw, s, col, glow);
    }

    private static bool TrySampleSpacedPlacementCoords(
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        int index,
        int total,
        bool leaveCenterClear,
        float footprintRadius,
        Span<Vector3> occupied,
        ref int occupiedCount,
        out float wx,
        out float wz)
    {
        (wx, wz) = SamplePlacementCoords(hexCenter, hexRadius, tileBaseAngle, rng, index, total, leaveCenterClear);
        for (int k = 0; k < occupiedCount; k++)
        {
            float dx = wx - occupied[k].X;
            float dz = wz - occupied[k].Y;
            float minDist = occupied[k].Z + footprintRadius + 0.06f;
            if ((dx * dx) + (dz * dz) < (minDist * minDist))
            {
                return false;
            }
        }

        if (occupiedCount < occupied.Length)
        {
            occupied[occupiedCount++] = new Vector3(wx, wz, footprintRadius);
        }

        return true;
    }

    private static (float Wx, float Wz) SamplePlacementCoords(
        Vector3 hexCenter,
        float hexRadius,
        float tileBaseAngle,
        uint rng,
        int index,
        int total,
        bool leaveCenterClear)
    {
        if (leaveCenterClear)
        {
            // Keep edge-midpoint border crossing corridors clear by anchoring strictly to Pointy-Top hex corner sectors (-90 deg + k*60 deg).
            int cornerStart = (int)(rng % 6u);
            int cornerIdx = (cornerStart + (index * 2)) % 6;
            float cornerAngle = (-MathF.PI * 0.5f) + (cornerIdx * (MathF.Tau / 6.0f));
            float cornerJitter = ((((rng >> 14) & 0xFFu) / 255.0f) - 0.5f) * 0.14f;
            float cornerR = hexRadius * (0.64f + ((((rng >> 8) & 0x3Fu) / 63.0f) * 0.12f));
            return (hexCenter.X + (MathF.Cos(cornerAngle + cornerJitter) * cornerR), hexCenter.Z + (MathF.Sin(cornerAngle + cornerJitter) * cornerR));
        }

        float jitter = ((((rng >> 14) & 0xFFu) / 255.0f) - 0.5f) * (MathF.Tau / Math.Max(4, total * 2));
        float angle = tileBaseAngle + (index * (MathF.Tau / MathF.Max(1, total))) + jitter;
        float minR = total > 1 ? hexRadius * 0.28f : hexRadius * 0.14f;
        float maxR = hexRadius * 0.74f;
        float t = ((rng >> 8) & 0x3Fu) / 63.0f;
        float r = minR + (t * (maxR - minR));
        return (hexCenter.X + (MathF.Cos(angle) * r), hexCenter.Z + (MathF.Sin(angle) * r));
    }

    private static void AddClusterEntry(
        Dictionary<(BiomeClusterKind Kind, int Cx, int Cz), List<ClusterPlacement>> chunks,
        BiomeClusterKind kind, int chunkX, int chunkZ,
        float wx, float wy, float wz, float yaw, float scale,
        Color shadedColor, Color emissiveColor)
    {
        var key = (kind, chunkX, chunkZ);
        if (!chunks.TryGetValue(key, out List<ClusterPlacement>? list))
        {
            list = new List<ClusterPlacement>(64);
            chunks[key] = list;
        }

        var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(scale, scale, scale));
        list.Add(new ClusterPlacement
        {
            Transform = new Transform3D(basis, new Vector3(wx, wy, wz)),
            ShadedColor = shadedColor,
            EmissiveColor = emissiveColor,
        });
    }
}
