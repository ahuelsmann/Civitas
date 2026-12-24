using Civitas.Application.Presentation;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    private const int MaxWarmPreparedPlanetEntries = 4;

    private readonly object _preparedBufferLock = new();
    private readonly Dictionary<(long CampaignGeneration, HexCoord SystemCoord, HexCoord PlanetCoord, VisualSkin3DId SkinId), WarmPreparedEntry> _preparedBufferCache = [];
    private long _preparedUseStamp;
    private long _campaignGeneration;

    internal long CampaignGeneration => Interlocked.Read(ref _campaignGeneration);

    internal sealed record PreparedPlanetSceneData(
        long CampaignGeneration,
        PlanetSurfacePreparationSpec Spec,
        PlanetMap Map,
        ContinuousTerrainField? TerrainField,
        ContinuousTerrainMeshBuilder.PlanetTerrainChunkBuffers? ChunkBuffers,
        BiomePropMeshBuilder.WoodlandPlacementBatch? WoodlandPlacements,
        VisualSkin3DId SkinId,
        TerrainKind[]? TerrainSnapshot = null,
        bool[]? BorderSnapshot = null,
        BiomePropMeshBuilder.ExoticClusterPlacementBatch? ExoticClusterPlacements = null,
        IReadOnlyList<AlienWonderPlacement>? AlienWonders = null);

    private sealed class WarmPreparedEntry(PreparedPlanetSceneData data, long stamp)
    {
        public PreparedPlanetSceneData Data { get; } = data;
        public long LastUsedStamp { get; set; } = stamp;
    }

    /// <summary>
    /// Prepares a target planet's <see cref="PlanetMap"/>, <see cref="ContinuousTerrainField"/>,
    /// chunked terrain/water vertex buffers, woodland placements, and PBR texture buffers completely off-thread.
    /// Zero Godot <see cref="Godot.Node"/> or GPU resources are touched here.
    /// </summary>
    public Task<PreparedPlanetSceneData?> PreparePlanetSceneDataAsync(
        PlanetSurfacePreparationSpec spec,
        PlanetMap? existingMap,
        TerrainKind[]? terrainSnapshot,
        bool[]? borderTileSnapshot,
        CancellationToken cancellationToken)
    {
        long campaignGen = CampaignGeneration;
        if (TryTakeWarmPreparedData(campaignGen, spec.StarSystemCoord, spec.PlanetCoord, _visualSkin.Id, out PreparedPlanetSceneData? warm) &&
            warm is not null &&
            IsWarmSnapshotStillValid(warm, existingMap, terrainSnapshot, borderTileSnapshot))
        {
            return Task.FromResult<PreparedPlanetSceneData?>(warm);
        }

        VisualSkin3DProfile skin = _visualSkin;
        int wrapMarginCols = GetEffectiveWrapMarginCols(spec.Dimensions);
        IGameContentCatalog contentCatalog = Campaign.ContentCatalog;
        return PreparePlanetSceneDataCoreAsync(
            campaignGen,
            spec,
            existingMap,
            terrainSnapshot,
            borderTileSnapshot,
            skin,
            wrapMarginCols,
            contentCatalog,
            cancellationToken);
    }

    /// <summary>
    /// Pre-warms up to <paramref name="maxNeighbors"/> neighboring planets in the active star system
    /// in the background into a bounded warm cache so subsequent switches feel instantaneous.
    /// </summary>
    public async Task PrewarmNeighboringPlanetsAsync(
        HexCoord centerPlanetCoord,
        bool allowUnexplored,
        int maxNeighbors = 3,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<HexCoord> neighbors = Campaign.GetNeighboringPlanetCoords(
            centerPlanetCoord,
            maxNeighbors,
            allowUnexplored);

        if (neighbors.Count == 0)
        {
            return;
        }

        // Snapshot all campaign/session state synchronously on the caller (main) thread before awaiting.
        long campaignGen = CampaignGeneration;
        VisualSkin3DProfile skin = _visualSkin;
        IGameContentCatalog contentCatalog = Campaign.ContentCatalog;
        var pendingJobs = new List<(PlanetSurfacePreparationSpec Spec, PlanetMap? ExistingMap, TerrainKind[]? TerrainSnapshot, bool[]? BorderSnapshot)>(neighbors.Count);
        foreach (HexCoord neighborCoord in neighbors)
        {
            if (!Campaign.TryCreatePlanetPreparationSpec(neighborCoord, allowUnexplored, out PlanetSurfacePreparationSpec spec))
            {
                continue;
            }

            if (HasWarmPreparedData(campaignGen, spec.StarSystemCoord, spec.PlanetCoord, skin.Id))
            {
                continue;
            }

            PlanetMap? existingMap = null;
            TerrainKind[]? terrainSnapshot = null;
            bool[]? borderSnapshot = null;
            if (spec.IsAlreadyMaterialized)
            {
                if (spec.StarSystemCoord == Campaign.GalaxySession.Map.HomeSystemCoord &&
                    spec.PlanetCoord == Campaign.HomeStarSystemSession.Map.EarthCoord)
                {
                    existingMap = Campaign.HomePlanetMap;
                    if (HasValidCachedPlanetLayer(spec, existingMap))
                    {
                        continue;
                    }

                    terrainSnapshot = ContinuousTerrainField.SnapshotTerrain(Campaign.HomePlanetSession);
                    borderSnapshot = BiomePropMeshBuilder.SnapshotBorderTiles(Campaign.HomePlanetSession.BorderGrid);
                }
                else if (Campaign.ActiveStarSystemSession.TryGetOrCreatePlanetSurface(neighborCoord, out ColonizedBody? existingBody, allowUnexplored) &&
                         existingBody is not null)
                {
                    existingMap = existingBody.Map;
                    if (HasValidCachedPlanetLayer(spec, existingMap))
                    {
                        continue;
                    }

                    terrainSnapshot = ContinuousTerrainField.SnapshotTerrain(existingBody.Session);
                    borderSnapshot = BiomePropMeshBuilder.SnapshotBorderTiles(existingBody.Session.BorderGrid);
                }
            }

            pendingJobs.Add((spec, existingMap, terrainSnapshot, borderSnapshot));
        }

        if (pendingJobs.Count == 0)
        {
            return;
        }

        await Task.WhenAll(
            PbrTerrainTextureFactory.PrewarmTextureBuffersAsync(cancellationToken),
            UnitPbrMaterialLibrary.PrewarmTextureBuffersAsync(cancellationToken)).ConfigureAwait(false);

        for (int i = 0; i < pendingJobs.Count; i++)
        {
            (PlanetSurfacePreparationSpec spec, PlanetMap? existingMap, TerrainKind[]? terrainSnapshot, bool[]? borderSnapshot) = pendingJobs[i];
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (campaignGen != CampaignGeneration ||
                HasWarmPreparedData(campaignGen, spec.StarSystemCoord, spec.PlanetCoord, skin.Id))
            {
                continue;
            }

            if (i > 0)
            {
                try
                {
                    await Task.Delay(PlanetTransitionCachePolicy.DefaultInterNeighborYieldMs, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }

            int wrapMarginCols = GetEffectiveWrapMarginCols(spec.Dimensions);
            PreparedPlanetSceneData? prepared = await PreparePlanetSceneDataCoreAsync(
                campaignGen,
                spec,
                existingMap,
                terrainSnapshot,
                borderSnapshot,
                skin,
                wrapMarginCols,
                contentCatalog,
                cancellationToken,
                prewarmTextures: false).ConfigureAwait(false);

            if (prepared is null || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            StoreWarmPreparedData(prepared);
        }
    }

    public void ClearWarmPreparedCache()
    {
        lock (_preparedBufferLock)
        {
            _preparedBufferCache.Clear();
        }
    }

    internal static bool IsWarmSnapshotStillValid(
        PreparedPlanetSceneData warm,
        PlanetMap? existingMap,
        TerrainKind[]? terrainSnapshot,
        bool[]? borderTileSnapshot)
    {
        if (existingMap is not null && !ReferenceEquals(warm.Map, existingMap))
        {
            return false;
        }

        if (terrainSnapshot is not null &&
            (warm.TerrainSnapshot is null || !terrainSnapshot.SequenceEqual(warm.TerrainSnapshot)))
        {
            return false;
        }

        if (borderTileSnapshot is not null &&
            (warm.BorderSnapshot is null || !borderTileSnapshot.SequenceEqual(warm.BorderSnapshot)))
        {
            return false;
        }

        return true;
    }

    private static async Task<PreparedPlanetSceneData?> PreparePlanetSceneDataCoreAsync(
        long campaignGeneration,
        PlanetSurfacePreparationSpec spec,
        PlanetMap? existingMap,
        TerrainKind[]? terrainSnapshot,
        bool[]? borderTileSnapshot,
        VisualSkin3DProfile skin,
        int wrapMarginCols,
        IGameContentCatalog? contentCatalog,
        CancellationToken cancellationToken,
        bool prewarmTextures = true)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        Task textureWarmTask = prewarmTextures
            ? Task.WhenAll(
                PbrTerrainTextureFactory.PrewarmTextureBuffersAsync(cancellationToken),
                UnitPbrMaterialLibrary.PrewarmTextureBuffersAsync(cancellationToken))
            : Task.CompletedTask;

        PreparedPlanetSceneData? cpuResult = await Task.Run<PreparedPlanetSceneData?>(() =>
        {
            try
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                PlanetMap map = existingMap ?? MultiScaleCampaignSession.GeneratePreparedPlanetMap(
                    in spec,
                    contentCatalog,
                    cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                TerrainKind[] resolvedTerrain = terrainSnapshot ?? map.ToTerrainArray();
                bool[] resolvedBorders = borderTileSnapshot ?? BiomePropMeshBuilder.SnapshotBorderTiles(map.Borders);
                if (!skin.UseOrganicPlanetTerrain)
                {
                    return new PreparedPlanetSceneData(
                        campaignGeneration,
                        spec,
                        map,
                        null,
                        null,
                        null,
                        skin.Id,
                        resolvedTerrain,
                        resolvedBorders);
                }

                PlanetVisualTheme resolvedTheme = PlanetVisualArchetypeCatalog.Resolve(
                    map.PlanetArchetypeId,
                    map.Kind,
                    spec.BodyKind,
                    spec.Descriptor.Name,
                    spec.IsHomeSystem);
                var field = new ContinuousTerrainField(
                    resolvedTerrain,
                    map,
                    spec.BodyKind,
                    skin,
                    PlanetHexRadius,
                    resolvedTheme,
                    cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                ContinuousTerrainMeshBuilder.PlanetTerrainChunkBuffers chunkBuffers =
                    ContinuousTerrainMeshBuilder.BuildChunkedBuffers(
                        field,
                        skin,
                        wrapMarginCols,
                        cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                BiomePropMeshBuilder.WoodlandPlacementBatch? woodland =
                    BiomePropMeshBuilder.CollectContinuousWoodlandPlacements(
                        resolvedTerrain,
                        map,
                        field,
                        resolvedBorders,
                        spec.BodyKind,
                        wrapMarginCols,
                        cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                BiomePropMeshBuilder.ExoticClusterPlacementBatch? exoticClusters =
                    BiomePropMeshBuilder.CollectContinuousExoticAndTerrainClusterPlacements(
                        resolvedTerrain,
                        map,
                        field,
                        resolvedBorders,
                        spec.BodyKind,
                        wrapMarginCols,
                        cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    return null;
                }

                IReadOnlyList<AlienWonderPlacement> alienWonders =
                    AlienWonderPlacementPlanner.PlanWonders(map, spec.BodyKind, terrainSnapshot: resolvedTerrain);

                return new PreparedPlanetSceneData(
                    campaignGeneration,
                    spec,
                    map,
                    field,
                    chunkBuffers,
                    woodland,
                    skin.Id,
                    resolvedTerrain,
                    resolvedBorders,
                    exoticClusters,
                    alienWonders);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }).ConfigureAwait(false);

        try
        {
            await textureWarmTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        return cancellationToken.IsCancellationRequested ? null : cpuResult;
    }

    private bool TryTakeWarmPreparedData(
        long campaignGeneration,
        HexCoord systemCoord,
        HexCoord planetCoord,
        VisualSkin3DId skinId,
        out PreparedPlanetSceneData? prepared)
    {
        lock (_preparedBufferLock)
        {
            var key = (campaignGeneration, systemCoord, planetCoord, skinId);
            if (_preparedBufferCache.TryGetValue(key, out WarmPreparedEntry? entry))
            {
                _preparedBufferCache.Remove(key);
                prepared = entry.Data;
                return true;
            }
        }

        prepared = null;
        return false;
    }

    private bool HasWarmPreparedData(long campaignGeneration, HexCoord systemCoord, HexCoord planetCoord, VisualSkin3DId skinId)
    {
        lock (_preparedBufferLock)
        {
            return _preparedBufferCache.ContainsKey((campaignGeneration, systemCoord, planetCoord, skinId));
        }
    }

    private void StoreWarmPreparedData(PreparedPlanetSceneData data)
    {
        lock (_preparedBufferLock)
        {
            if (data.CampaignGeneration != CampaignGeneration)
            {
                return;
            }

            var key = (data.CampaignGeneration, data.Spec.StarSystemCoord, data.Spec.PlanetCoord, data.SkinId);
            _preparedBufferCache[key] = new WarmPreparedEntry(data, ++_preparedUseStamp);

            while (_preparedBufferCache.Count > MaxWarmPreparedPlanetEntries)
            {
                (long, HexCoord, HexCoord, VisualSkin3DId) oldestKey = default;
                long oldestStamp = long.MaxValue;
                foreach (KeyValuePair<(long, HexCoord, HexCoord, VisualSkin3DId), WarmPreparedEntry> pair in _preparedBufferCache)
                {
                    if (pair.Value.LastUsedStamp < oldestStamp)
                    {
                        oldestStamp = pair.Value.LastUsedStamp;
                        oldestKey = pair.Key;
                    }
                }

                _preparedBufferCache.Remove(oldestKey);
            }
        }
    }
}
