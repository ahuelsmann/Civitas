using System.Globalization;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum ResourceLandmarkKind
{
    WheatStalk = 0,
    OasisPalm = 1,
    PastureCow = 2,
    PastureSheep = 3,
    PastureHorse = 4,
    ResourceDeer = 5,
    CoastalFish = 6,
    CoastalShark = 7,
    BreachingWhale = 8,
    DiscoveryMote = 9,
    IronOreSeam = 10,
}

/// <summary>
/// Builds and caches GPU-instanced (<see cref="MultiMeshInstance3D"/>) living 3D resource landmarks:
/// swaying golden wheat fields, swaying oasis palms, grazing cattle/sheep/horse/deer herds,
/// circling coastal fish shoals &amp; sharks, breaching whales, and shimmering discovery motes.
/// </summary>
internal sealed partial class ResourceLandmarkController : IDisposable
{
    private readonly ShaderMaterial _cropWindMaterial;
    private readonly ShaderMaterial _herdGrazingMaterial;
    private readonly ShaderMaterial _marineLifeMaterial;
    private readonly ShaderMaterial _discoveryMoteMaterial;
    private readonly Dictionary<ResourceLandmarkKind, Mesh> _meshes = [];
    private readonly HashSet<ResourceLandmarkKind> _libraryOwnedKinds = [];
    private readonly HashSet<ResourceLandmarkKind> _nativePbrKinds = [];
    private readonly Dictionary<Node3D, string> _rootCacheKeys = new(ReferenceEqualityComparer.Instance);
    private bool _disposed;

    public ResourceLandmarkController()
    {
        _cropWindMaterial = ResourceLandmarkShaderFactory.CreateCropWindMaterial();
        _herdGrazingMaterial = ResourceLandmarkShaderFactory.CreateHerdGrazingMaterial();
        _marineLifeMaterial = ResourceLandmarkShaderFactory.CreateMarineLifeMaterial();
        _discoveryMoteMaterial = ResourceLandmarkShaderFactory.CreateDiscoveryMoteMaterial();

        foreach (ResourceLandmarkKind kind in Enum.GetValues<ResourceLandmarkKind>())
        {
            if (TryGetNativePbrLandmarkMesh(kind, out Mesh nativePbrMesh))
            {
                _meshes[kind] = nativePbrMesh;
                _libraryOwnedKinds.Add(kind);
                _nativePbrKinds.Add(kind);
            }
            else if (TryGetSculptedLandmarkMesh(kind, out ArrayMesh glbMesh))
            {
                _meshes[kind] = glbMesh;
                _libraryOwnedKinds.Add(kind);
            }
            else
            {
                _meshes[kind] = BuildLandmarkMesh(kind);
            }
        }
    }

    public void PopulateLivingResources(
        Node3D root,
        PlanetTurnSession session,
        PlanetMap planetMap,
        ContinuousTerrainField? terrainField,
        BorderGrid borderGrid,
        PlanetBodyKind bodyKind,
        int wrapMarginCols,
        Func<int, int, VisibilityState> visibilityResolver,
        Func<TerrainKind, float> fallbackHeightResolver,
        IReadOnlySet<HexCoord> occupiedCoords,
        bool isSymbolic2DMode = false)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(borderGrid);
        ArgumentNullException.ThrowIfNull(visibilityResolver);
        ArgumentNullException.ThrowIfNull(fallbackHeightResolver);
        ArgumentNullException.ThrowIfNull(occupiedCoords);

        if (_disposed || isSymbolic2DMode)
        {
            return;
        }

        ulong sig = ComputePopulationSignature(session, borderGrid, visibilityResolver, occupiedCoords, bodyKind, wrapMarginCols);
        string cacheKey = string.Create(
            CultureInfo.InvariantCulture,
            $"{planetMap.Seed.Value}:{session.Dimensions.Width}x{session.Dimensions.Height}:{sig}");
        if (_rootCacheKeys.TryGetValue(root, out string? existingKey) &&
            string.Equals(existingKey, cacheKey, StringComparison.Ordinal) &&
            root.GetChildCount() > 0)
        {
            return;
        }

        _rootCacheKeys[root] = cacheKey;
        ClearChildren(root);

        var batches = new Dictionary<ResourceLandmarkKind, List<(Transform3D Transform, Color Custom)>>();
        foreach (ResourceLandmarkKind kind in Enum.GetValues<ResourceLandmarkKind>())
        {
            batches[kind] = [];
        }

        HexMapDimensions dims = session.Dimensions;
        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = -wrapMarginCols; col < dims.Width + wrapMarginCols; col++)
            {
                int canonicalCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : col;
                if (visibilityResolver(canonicalCol, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, WorldMapSceneBuilder.PlanetHexRadius);

                TerrainKind terrain = session.GetTerrain(canonicalCol, row);
                TileBorderState borderState = borderGrid.GetTile(canonicalCol, row);
                TileImprovementKind improvement = session.GetTileImprovement(canonicalCol, row);
                TileResourceDeposit? deposit = session.GetResourceDeposit(canonicalCol, row);
                bool hasCenterOccupant = occupiedCoords.Contains(canonicalCoord);
                bool leaveCenterClear = borderState.IsBorderTile || hasCenterOccupant || improvement != TileImprovementKind.None;

                if (terrain == TerrainKind.Oasis && bodyKind == PlanetBodyKind.Terrestrial)
                {
                    TerrainVariant variant = TerrainVariantCatalog.ResolveEffectiveVariant(
                        bodyKind,
                        terrain,
                        planetMap.GetTerrainVariant(canonicalCol, row));
                    int terrainSeed = (canonicalCol * 73856093) ^ (row * 19349663);
                    AddOasisLivingPalmsAndMotes(
                        batches,
                        center,
                        terrainSeed,
                        leaveCenterClear,
                        variant,
                        terrainField,
                        fallbackHeightResolver);
                }

                if (deposit is not { } activeDeposit)
                {
                    continue;
                }

                bool skipRawDepositProp =
                    (improvement == TileImprovementKind.OilWell && activeDeposit.Flavor == ResourceDepositFlavor.Oil) ||
                    (improvement == TileImprovementKind.Plantation && activeDeposit.Flavor == ResourceDepositFlavor.Grapes);
                if (skipRawDepositProp)
                {
                    continue;
                }

                int depositSeed = (canonicalCol * 73856093) ^ (row * 19349663) ^ ((int)activeDeposit.Flavor * 83492791);
                bool offsetFromCenter =
                    hasCenterOccupant ||
                    improvement != TileImprovementKind.None ||
                    borderState.IsBorderTile ||
                    terrain is TerrainKind.Mountain or TerrainKind.Volcano or TerrainKind.Glacier or TerrainKind.Oasis or TerrainKind.Forest or TerrainKind.Jungle;

                uint h = unchecked((uint)depositSeed);
                float angle = (h & 0xFF) / 256.0f * MathF.Tau;
                Vector3 depositCenter = offsetFromCenter
                    ? center + new Vector3(0.40f * MathF.Cos(angle), 0.0f, 0.36f * MathF.Sin(angle))
                    : center;

                PopulateDepositLandmarks(
                    batches,
                    activeDeposit.Flavor,
                    terrain,
                    depositCenter,
                    offsetFromCenter,
                    h,
                    terrainField,
                    fallbackHeightResolver,
                    useNativeWheatCluster: _nativePbrKinds.Contains(ResourceLandmarkKind.WheatStalk),
                    useNativeIronOre: _nativePbrKinds.Contains(ResourceLandmarkKind.IronOreSeam));
            }
        }

        foreach ((ResourceLandmarkKind kind, List<(Transform3D Transform, Color Custom)> entries) in batches)
        {
            if (entries.Count == 0 || !_meshes.TryGetValue(kind, out Mesh? mesh))
            {
                continue;
            }

            bool isNativePbr = _nativePbrKinds.Contains(kind);
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = false,
                UseCustomData = !isNativePbr,
                Mesh = mesh,
                InstanceCount = entries.Count,
            };

            var minBounds = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var maxBounds = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < entries.Count; i++)
            {
                mm.SetInstanceTransform(i, entries[i].Transform);
                if (!isNativePbr)
                {
                    mm.SetInstanceCustomData(i, entries[i].Custom);
                }

                Vector3 origin = entries[i].Transform.Origin;
                minBounds = new Vector3(MathF.Min(minBounds.X, origin.X), MathF.Min(minBounds.Y, origin.Y), MathF.Min(minBounds.Z, origin.Z));
                maxBounds = new Vector3(MathF.Max(maxBounds.X, origin.X), MathF.Max(maxBounds.Y, origin.Y), MathF.Max(maxBounds.Z, origin.Z));
            }

            const float padXZ = 0.90f;
            const float padBottom = 0.75f;
            const float padTop = 1.35f;
            var aabbPos = minBounds - new Vector3(padXZ, padBottom, padXZ);
            var aabbSize = (maxBounds - minBounds) + new Vector3(padXZ * 2.0f, padBottom + padTop, padXZ * 2.0f);
            Material? mat = isNativePbr ? null : ResolveMaterial(kind);

            var node = new MultiMeshInstance3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"LivingResource_{kind}"),
                Multimesh = mm,
                MaterialOverride = mat,
                CustomAabb = new Aabb(aabbPos, aabbSize),
                CastShadow = kind == ResourceLandmarkKind.DiscoveryMote
                    ? GeometryInstance3D.ShadowCastingSetting.Off
                    : GeometryInstance3D.ShadowCastingSetting.On,
            };
            root.AddChild(node);
        }
    }

    public void InvalidateCache() => _rootCacheKeys.Clear();

    public void InvalidateRoot(Node3D? root)
    {
        if (root is not null)
        {
            _rootCacheKeys.Remove(root);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach ((ResourceLandmarkKind kind, Mesh mesh) in _meshes)
        {
            if (!_libraryOwnedKinds.Contains(kind))
            {
                mesh.Dispose();
            }
        }

        _meshes.Clear();
        _libraryOwnedKinds.Clear();
        _nativePbrKinds.Clear();
        _cropWindMaterial.Dispose();
        _herdGrazingMaterial.Dispose();
        _marineLifeMaterial.Dispose();
        _discoveryMoteMaterial.Dispose();
    }

    private ShaderMaterial ResolveMaterial(ResourceLandmarkKind kind) =>
        kind switch
        {
            ResourceLandmarkKind.WheatStalk or ResourceLandmarkKind.OasisPalm => _cropWindMaterial,
            ResourceLandmarkKind.PastureCow or ResourceLandmarkKind.PastureSheep or ResourceLandmarkKind.PastureHorse or ResourceLandmarkKind.ResourceDeer => _herdGrazingMaterial,
            ResourceLandmarkKind.CoastalFish or ResourceLandmarkKind.CoastalShark or ResourceLandmarkKind.BreachingWhale => _marineLifeMaterial,
            ResourceLandmarkKind.DiscoveryMote => _discoveryMoteMaterial,
            _ => _cropWindMaterial,
        };

    private static void PopulateDepositLandmarks(
        Dictionary<ResourceLandmarkKind, List<(Transform3D Transform, Color Custom)>> batches,
        ResourceDepositFlavor flavor,
        TerrainKind terrain,
        Vector3 depositCenter,
        bool offsetFromCenter,
        uint hash,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        bool useNativeWheatCluster,
        bool useNativeIronOre)
    {
        switch (flavor)
        {
            case ResourceDepositFlavor.Wheat:
                AddWheatFieldStalks(batches[ResourceLandmarkKind.WheatStalk], depositCenter, offsetFromCenter, hash, terrain, terrainField, fallbackHeightResolver, useNativeWheatCluster);
                break;

            case ResourceDepositFlavor.Iron:
                if (useNativeIronOre)
                {
                    AddIronOreSeams(batches[ResourceLandmarkKind.IronOreSeam], depositCenter, offsetFromCenter, hash, terrain, terrainField, fallbackHeightResolver);
                }
                break;

            case ResourceDepositFlavor.Cattle:
                AddLivestockHerd(batches[ResourceLandmarkKind.PastureCow], depositCenter, offsetFromCenter, hash, count: offsetFromCenter ? 2 : 3, spread: offsetFromCenter ? 0.16f : 0.28f, minScale: 0.92f, maxScale: 1.15f, speed: 1.4f, amp: 0.016f, terrain, terrainField, fallbackHeightResolver);
                AddLivestockHerd(batches[ResourceLandmarkKind.PastureSheep], depositCenter, offsetFromCenter, hash ^ 0x51F3U, count: offsetFromCenter ? 1 : 2, spread: offsetFromCenter ? 0.18f : 0.30f, minScale: 0.88f, maxScale: 1.08f, speed: 1.7f, amp: 0.014f, terrain, terrainField, fallbackHeightResolver);
                break;

            case ResourceDepositFlavor.Horses:
                AddLivestockHerd(batches[ResourceLandmarkKind.PastureHorse], depositCenter, offsetFromCenter, hash, count: offsetFromCenter ? 2 : 3, spread: offsetFromCenter ? 0.17f : 0.30f, minScale: 0.95f, maxScale: 1.18f, speed: 1.55f, amp: 0.018f, terrain, terrainField, fallbackHeightResolver);
                break;

            case ResourceDepositFlavor.Deer:
                AddLivestockHerd(batches[ResourceLandmarkKind.ResourceDeer], depositCenter, offsetFromCenter, hash, count: offsetFromCenter ? 2 : 3, spread: offsetFromCenter ? 0.17f : 0.30f, minScale: 0.92f, maxScale: 1.14f, speed: 1.65f, amp: 0.016f, terrain, terrainField, fallbackHeightResolver);
                break;

            case ResourceDepositFlavor.Bananas:
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], depositCenter + new Vector3(-0.04f, 0.0f, 0.0f), heightScale: 0.86f, yaw: (hash & 0xF) * 0.4f, hash, terrain, terrainField, fallbackHeightResolver);
                break;

            case ResourceDepositFlavor.Fish:
            case ResourceDepositFlavor.TunaSchools:
                AddCoastalFishShoal(batches[ResourceLandmarkKind.CoastalFish], depositCenter, offsetFromCenter, hash, count: flavor == ResourceDepositFlavor.TunaSchools ? 7 : 5, terrain, terrainField, fallbackHeightResolver);
                break;

            case ResourceDepositFlavor.Sharks:
                AddCirclingShark(batches[ResourceLandmarkKind.CoastalShark], depositCenter, offsetFromCenter, hash, terrain, terrainField, fallbackHeightResolver);
                break;

            case ResourceDepositFlavor.Whales:
                AddBreachingWhale(batches[ResourceLandmarkKind.BreachingWhale], depositCenter, hash, terrain, terrainField, fallbackHeightResolver);
                break;

            case ResourceDepositFlavor.AncientRuins:
            case ResourceDepositFlavor.AncientTreasure:
            case ResourceDepositFlavor.Gold:
            case ResourceDepositFlavor.Gems:
            case ResourceDepositFlavor.Helium3Craters:
            case ResourceDepositFlavor.AnomalyCrystals:
                AddDiscoveryMotes(batches[ResourceLandmarkKind.DiscoveryMote], depositCenter, hash, count: 4, terrain, terrainField, fallbackHeightResolver);
                break;
        }
    }

    private static void AddOasisLivingPalmsAndMotes(
        Dictionary<ResourceLandmarkKind, List<(Transform3D Transform, Color Custom)>> batches,
        Vector3 tileCenter,
        int seed,
        bool leaveCenterClear,
        TerrainVariant variant,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        uint h = unchecked((uint)(seed ^ (variant.Index * 7919)));
        int variantSlot = variant.Index & 3;
        Vector3 poolCenter = leaveCenterClear ? tileCenter + new Vector3(-0.32f, 0.0f, 0.24f) : tileCenter + new Vector3(-0.04f, 0.0f, 0.04f);
        float poolRadius = leaveCenterClear ? 0.22f : (variantSlot == 2 ? 0.38f : 0.30f);
        float flip = (h & 1) == 0 ? 1.0f : -1.0f;

        switch (variantSlot)
        {
            case 1:
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(-poolRadius * 0.85f * flip, 0.0f, -poolRadius * 0.45f), 0.96f, 0.3f, h, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(poolRadius * 0.85f * flip, 0.0f, poolRadius * 0.45f), 0.90f, 2.4f, h + 17U, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                break;
            case 2:
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(poolRadius * 0.72f * flip, 0.0f, -poolRadius * 0.68f), 1.08f, 0.8f, h, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(-poolRadius * 0.82f * flip, 0.0f, poolRadius * 0.50f), 0.86f, 3.1f, h + 17U, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(poolRadius * 0.50f * flip, 0.0f, poolRadius * 0.78f), 0.78f, 4.7f, h + 43U, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                break;
            case 3:
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(poolRadius * 0.70f * flip, 0.0f, -poolRadius * 0.65f), 1.18f, 1.2f, h + 7U, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                break;
            default:
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(poolRadius * 0.75f * flip, 0.0f, -poolRadius * 0.70f), 1.02f, 0.4f, h, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(-poolRadius * 0.85f * flip, 0.0f, poolRadius * 0.52f), 0.84f, 2.6f, h + 17U, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                if (!leaveCenterClear)
                {
                    AddWindPalm(batches[ResourceLandmarkKind.OasisPalm], poolCenter + new Vector3(poolRadius * 0.55f * flip, 0.0f, poolRadius * 0.78f), 0.76f, 4.9f, h + 43U, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
                }
                break;
        }

        AddDiscoveryMotes(batches[ResourceLandmarkKind.DiscoveryMote], poolCenter, h, count: 2, TerrainKind.Oasis, terrainField, fallbackHeightResolver);
    }

    private static void AddWindPalm(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 pos,
        float heightScale,
        float yaw,
        uint hash,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        float y = SampleHeight(pos.X, pos.Z, terrain, terrainField, fallbackHeightResolver);
        Basis basis = Basis.FromEuler(new Vector3(0.0f, yaw, 0.0f)).Scaled(new Vector3(heightScale, heightScale, heightScale));
        float phase = (hash & 0x7F) / 128.0f * MathF.Tau;
        list.Add((new Transform3D(basis, new Vector3(pos.X, y, pos.Z)), new Color(phase, 1.45f, 0.036f, 1.0f)));
    }

    private static void AddWheatFieldStalks(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 center,
        bool offsetFromCenter,
        uint hash,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        bool useNativeWheatCluster)
    {
        int count = useNativeWheatCluster
            ? (offsetFromCenter ? 3 : 5)
            : (offsetFromCenter ? 7 : 12);
        float maxRadius = offsetFromCenter ? 0.24f : 0.42f;
        for (int i = 0; i < count; i++)
        {
            uint s = NextHash(hash ^ ((uint)(i + 1) * 2654435761U));
            float a = useNativeWheatCluster
                ? ((hash & 0xFF) / 256.0f * MathF.Tau) + (i * (MathF.Tau / count))
                : ((s & 0xFF) / 256.0f) * MathF.Tau;
            float r = useNativeWheatCluster && i == 0 && !offsetFromCenter
                ? 0.04f
                : (0.26f + (((s >> 8) & 0x3F) / 63.0f * 0.68f)) * maxRadius;
            float px = center.X + (MathF.Cos(a) * r);
            float pz = center.Z + (MathF.Sin(a) * r);
            float py = SampleHeight(px, pz, terrain, terrainField, fallbackHeightResolver) - (useNativeWheatCluster ? 0.01f : 0.0f);

            float yaw = ((s >> 14) & 0xFF) / 256.0f * MathF.Tau;
            float scale = useNativeWheatCluster
                ? (offsetFromCenter ? 0.78f : 0.92f) + (((s >> 22) & 0x1F) / 31.0f * 0.26f)
                : 0.88f + (((s >> 22) & 0x1F) / 31.0f * 0.34f);
            Basis basis = Basis.FromEuler(new Vector3(0.0f, yaw, 0.0f)).Scaled(new Vector3(scale, scale, scale));
            float phase = (s & 0x3F) / 64.0f * MathF.Tau;
            float tint = 0.94f + ((i & 1) * 0.12f);
            list.Add((new Transform3D(basis, new Vector3(px, py, pz)), new Color(phase, 2.25f, 0.048f, tint)));
        }
    }

    private static void AddIronOreSeams(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 center,
        bool offsetFromCenter,
        uint hash,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        float mainYaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        float mainScale = offsetFromCenter ? 0.80f : 1.05f;
        float mainY = SampleHeight(center.X, center.Z, terrain, terrainField, fallbackHeightResolver) - 0.018f;
        Basis mainBasis = Basis.FromEuler(new Vector3(0.0f, mainYaw, 0.0f)).Scaled(new Vector3(mainScale, mainScale, mainScale));
        list.Add((new Transform3D(mainBasis, new Vector3(center.X, mainY, center.Z)), new Color(0.95f, 0.0f, 0.0f, 1.0f)));

        if (!offsetFromCenter)
        {
            uint s = NextHash(hash ^ 0x49524F4Eu);
            float a = ((s & 0xFFu) / 255.0f) * MathF.Tau;
            float px = center.X + (MathF.Cos(a) * 0.28f);
            float pz = center.Z + (MathF.Sin(a) * 0.28f);
            float py = SampleHeight(px, pz, terrain, terrainField, fallbackHeightResolver) - 0.018f;
            float subScale = 0.62f + (((s >> 16) & 0x1Fu) / 31.0f * 0.16f);
            float subYaw = ((s >> 8) & 0xFFu) / 255.0f * MathF.Tau;
            Basis subBasis = Basis.FromEuler(new Vector3(0.0f, subYaw, 0.0f)).Scaled(new Vector3(subScale, subScale, subScale));
            list.Add((new Transform3D(subBasis, new Vector3(px, py, pz)), new Color(0.88f, 0.0f, 0.0f, 1.0f)));
        }
    }

    private static void AddLivestockHerd(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 center,
        bool offsetFromCenter,
        uint hash,
        int count,
        float spread,
        float minScale,
        float maxScale,
        float speed,
        float amp,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        for (int i = 0; i < count; i++)
        {
            uint s = NextHash(hash ^ ((uint)(i + 3) * 2246822519U));
            float a = ((s & 0xFF) / 256.0f) * MathF.Tau + (i * 0.7f);
            float r = spread * (0.35f + (((s >> 8) & 0x1F) / 31.0f * 0.65f));
            float px = center.X + (MathF.Cos(a) * r);
            float pz = center.Z + (MathF.Sin(a) * r);
            float py = SampleHeight(px, pz, terrain, terrainField, fallbackHeightResolver) + (offsetFromCenter ? 0.0f : 0.008f);

            float yaw = ((s >> 13) & 0xFF) / 256.0f * MathF.Tau;
            float scale = minScale + (((s >> 21) & 0x1F) / 31.0f * (maxScale - minScale));
            Basis basis = Basis.FromEuler(new Vector3(0.0f, yaw, 0.0f)).Scaled(new Vector3(scale, scale, scale));
            float phase = ((s & 0x7F) / 128.0f) * MathF.Tau;
            list.Add((new Transform3D(basis, new Vector3(px, py, pz)), new Color(phase, speed, amp, 1.0f)));
        }
    }

    private static void AddCoastalFishShoal(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 center,
        bool offsetFromCenter,
        uint hash,
        int count,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        float waterY = SampleHeight(center.X, center.Z, terrain, terrainField, fallbackHeightResolver);
        float baseOrbit = offsetFromCenter ? 0.16f : 0.25f;
        for (int i = 0; i < count; i++)
        {
            float phase = (((hash & 0x3F) / 64.0f) * MathF.Tau) + (i * (MathF.Tau / count));
            float orbitRadius = baseOrbit + ((i & 1) * 0.07f);
            float speed = 1.45f + ((i % 3) * 0.18f);
            float scale = 0.90f + ((i & 1) * 0.22f);
            var pos = new Vector3(center.X, waterY + 0.032f + ((i % 3) * 0.012f), center.Z);
            Basis basis = Basis.Identity.Scaled(new Vector3(scale, scale, scale));
            list.Add((new Transform3D(basis, pos), new Color(phase, speed, orbitRadius, 0.0f)));
        }
    }

    private static void AddCirclingShark(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 center,
        bool offsetFromCenter,
        uint hash,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        float waterY = SampleHeight(center.X, center.Z, terrain, terrainField, fallbackHeightResolver);
        float phase = (hash & 0x7F) / 128.0f * MathF.Tau;
        float orbitRadius = offsetFromCenter ? 0.16f : 0.26f;
        var pos = new Vector3(center.X, waterY + 0.018f, center.Z);
        list.Add((new Transform3D(Basis.Identity, pos), new Color(phase, 1.15f, orbitRadius, 0.0f)));
    }

    private static void AddBreachingWhale(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 center,
        uint hash,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        float waterY = SampleHeight(center.X, center.Z, terrain, terrainField, fallbackHeightResolver);
        float yaw = ((hash & 0xF) / 16.0f) * MathF.Tau;
        float phase = ((hash >> 4) & 0x7F) / 128.0f * MathF.Tau;
        Basis basis = Basis.FromEuler(new Vector3(0.0f, yaw, 0.0f));
        var pos = new Vector3(center.X, waterY + 0.025f, center.Z);
        list.Add((new Transform3D(basis, pos), new Color(phase, 1.05f, 0.15f, 1.0f)));
    }

    private static void AddDiscoveryMotes(
        List<(Transform3D Transform, Color Custom)> list,
        Vector3 center,
        uint hash,
        int count,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        float y = SampleHeight(center.X, center.Z, terrain, terrainField, fallbackHeightResolver);
        for (int i = 0; i < count; i++)
        {
            uint s = NextHash(hash ^ ((uint)(i + 11) * 747796405U));
            float phase = ((s & 0x7F) / 128.0f) * MathF.Tau + (i * (MathF.Tau / count));
            float speed = 0.85f + (((s >> 8) & 0xF) / 15.0f * 0.45f);
            float rise = 0.28f + (((s >> 12) & 0xF) / 15.0f * 0.18f);
            list.Add((new Transform3D(Basis.Identity, new Vector3(center.X, y + 0.08f, center.Z)), new Color(phase, speed, rise, 1.0f)));
        }
    }

    private static float SampleHeight(
        float x,
        float z,
        TerrainKind terrain,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver)
    {
        if (terrainField is not null)
        {
            return terrainField.SampleSurfaceHeight(x, z);
        }

        return fallbackHeightResolver(terrain);
    }

    private static ulong ComputePopulationSignature(
        PlanetTurnSession session,
        BorderGrid borderGrid,
        Func<int, int, VisibilityState> visibilityResolver,
        IReadOnlySet<HexCoord> occupiedCoords,
        PlanetBodyKind bodyKind,
        int wrapMarginCols)
    {
        HexMapDimensions dims = session.Dimensions;
        ulong hash = 14695981039346656037UL;
        hash = Mix(hash, (ulong)bodyKind);
        hash = Mix(hash, (ulong)wrapMarginCols);

        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                hash = Mix(hash, (ulong)(byte)visibilityResolver(col, row));
                hash = Mix(hash, (ulong)(byte)session.GetTerrain(col, row));
                hash = Mix(hash, borderGrid.GetTile(col, row).IsBorderTile ? 1UL : 0UL);
                hash = Mix(hash, (ulong)(byte)session.GetTileImprovement(col, row));
                TileResourceDeposit? dep = session.GetResourceDeposit(col, row);
                hash = Mix(hash, dep.HasValue ? (ulong)((int)dep.Value.Flavor + 1) : 0UL);
            }
        }

        ulong coordXor = 0UL;
        ulong coordSum = 0UL;
        foreach (HexCoord coord in occupiedCoords)
        {
            ulong itemHash = (unchecked((ulong)(uint)coord.Q) * 0x9E37_79B9_7F4A_7C15UL) ^
                             (unchecked((ulong)(uint)coord.R) * 0xBF58_476D_1CE4_E5B9UL);
            coordXor ^= itemHash;
            coordSum = unchecked(coordSum + itemHash);
        }

        hash = Mix(hash, coordXor ^ (coordSum * 0x94D0_49BB_1331_11EBUL));
        hash = Mix(hash, (ulong)occupiedCoords.Count);
        return hash;
    }

    private static ulong Mix(ulong hash, ulong value) => unchecked((hash ^ value) * 1099511628211UL);

    private static uint NextHash(uint x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return x;
    }

    private static void ClearChildren(Node3D root)
    {
        foreach (Node child in root.GetChildren())
        {
            root.RemoveChild(child);
            child.QueueFree();
        }
    }
}
