using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Per-planet scene cache (#58/#94): keeps the expensive static planet layer (continuous terrain chunks, props,
/// 2D map, borders) parked as disabled/hidden nodes per <see cref="PlanetTurnSession"/> and only rebuilds when dirty.
/// </summary>
internal sealed partial class WorldMapSceneBuilder
{
    private const int MaxCachedPlanetLayers = PlanetTransitionCachePolicy.DefaultMaxCachedPlanetLayers;

    private readonly Dictionary<PlanetTurnSession, PlanetLayerCacheEntry> _planetLayerCache = new(ReferenceEqualityComparer.Instance);
    private PlanetLayerCacheEntry? _activePlanetLayerEntry;
    private long _planetLayerUseStamp;
    private bool _planetGridLinesBuilt;
    private bool _planet2DTerrainBuilt;
    private ulong? _planetMist3DSignature;
    private ulong? _planetMist2DSignature;
    private ulong? _planetRiversSignature;
    private bool _isActivePlanetStaticDirty;

    /// <summary>
    /// Returns the planet layer for the active planet session, reusing the cached scene when its static content is
    /// unchanged and building (and caching) a fresh one otherwise. The caller owns tree attachment only; cached
    /// layers are freed by this builder.
    /// </summary>
    public Node3D AcquirePlanetLayer(
        HexCoord? selectedCoord = null,
        bool isSettlerSelected = false,
        int? selectedUnitId = null,
        PreparedPlanetSceneData? prepared = null,
        bool trustCachedStaticEntry = false)
    {
        var profiler = new ScaleTransitionProfiler("AcquirePlanetLayer " + PlanetMap.Kind.ToString());
        StashActivePlanetLayerState();
        PlanetLayerCacheEntry? previousActiveEntry = _activePlanetLayerEntry;

        PlanetTurnSession session = Session;
        PlanetMap map = PlanetMap;
        if (trustCachedStaticEntry &&
            !_isActivePlanetStaticDirty &&
            _planetLayerCache.TryGetValue(session, out PlanetLayerCacheEntry? trustedCached) &&
            trustedCached.SkinId == _visualSkin.Id &&
            ReferenceEquals(trustedCached.Map, map) &&
            GodotObject.IsInstanceValid(trustedCached.Layer))
        {
            profiler.Mark("dirtySignature");
            Node3D trustedLayer = ActivateCachedPlanetLayer(
                trustedCached,
                previousActiveEntry,
                selectedCoord,
                isSettlerSelected,
                selectedUnitId);
            profiler.Mark("reuseCachedLayer");
            profiler.Report();
            return trustedLayer;
        }

        ulong signature = ComputePlanetStaticSignature(session, map, _visualSkin.Id);
        profiler.Mark("dirtySignature");
        if (_planetLayerCache.TryGetValue(session, out PlanetLayerCacheEntry? cached))
        {
            if (cached.StaticSignature == signature &&
                cached.SkinId == _visualSkin.Id &&
                ReferenceEquals(cached.Map, map) &&
                GodotObject.IsInstanceValid(cached.Layer))
            {
                _isActivePlanetStaticDirty = false;
                Node3D cachedLayer = ActivateCachedPlanetLayer(
                    cached,
                    previousActiveEntry,
                    selectedCoord,
                    isSettlerSelected,
                    selectedUnitId);
                profiler.Mark("reuseCachedLayer");
                profiler.Report();
                return cachedLayer;
            }

            _planetLayerCache.Remove(session);
            InvalidateEntryControllers(cached);
            FreePlanetLayer(cached.Layer);
        }

        if (previousActiveEntry is not null &&
            !ReferenceEquals(previousActiveEntry, cached) &&
            GodotObject.IsInstanceValid(previousActiveEntry.Layer))
        {
            previousActiveEntry.Layer.Visible = false;
            previousActiveEntry.Layer.ProcessMode = Node.ProcessModeEnum.Disabled;
        }

        _planetDynamicVisualsSignature = null;
        _unitIdleAnimator.ClearPlanet();
        Node3D layer = BuildPlanetLayer(selectedCoord, isSettlerSelected, selectedUnitId, prepared);
        var entry = new PlanetLayerCacheEntry(layer, map, _visualSkin.Id, signature)
        {
            LastUsedStamp = ++_planetLayerUseStamp,
            State = CapturePlanetLayerState(),
        };
        _planetLayerCache[session] = entry;
        _activePlanetLayerEntry = entry;
        _isActivePlanetStaticDirty = false;
        EvictStalePlanetLayers();
        profiler.Mark("buildFreshLayer");
        profiler.Report();
        return layer;
    }

    public bool TryAcquireCachedPlanetLayer(
        out Node3D? cachedLayer,
        HexCoord? selectedCoord = null,
        bool isSettlerSelected = false,
        int? selectedUnitId = null)
    {
        if (!_planetLayerCache.TryGetValue(Session, out PlanetLayerCacheEntry? entry) ||
            entry.SkinId != _visualSkin.Id ||
            !ReferenceEquals(entry.Map, PlanetMap) ||
            !GodotObject.IsInstanceValid(entry.Layer))
        {
            cachedLayer = null;
            return false;
        }

        ulong signature = ComputePlanetStaticSignature(Session, PlanetMap, _visualSkin.Id);
        if (entry.StaticSignature != signature)
        {
            cachedLayer = null;
            return false;
        }

        StashActivePlanetLayerState();
        cachedLayer = ActivateCachedPlanetLayer(
            entry,
            _activePlanetLayerEntry,
            selectedCoord,
            isSettlerSelected,
            selectedUnitId);
        return true;
    }

    private Node3D ActivateCachedPlanetLayer(
        PlanetLayerCacheEntry cached,
        PlanetLayerCacheEntry? previousActiveEntry,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedUnitId)
    {
        if (previousActiveEntry is not null &&
            !ReferenceEquals(previousActiveEntry, cached) &&
            GodotObject.IsInstanceValid(previousActiveEntry.Layer))
        {
            previousActiveEntry.Layer.Visible = false;
            previousActiveEntry.Layer.ProcessMode = Node.ProcessModeEnum.Disabled;
        }

        _activePlanetLayerEntry = cached;
        cached.LastUsedStamp = ++_planetLayerUseStamp;
        RestorePlanetLayerState(cached.State);
        _dayNightWeather.RestorePlanetRoots(cached.State.AtmosphereRoots, PlanetWrapPeriodX);
        _alienWonderAnimator.RestoreFromRoot(_planetWondersRoot);
        _alienAtmosphere.RestoreAtmosphereRoot(_planetAlienAtmosphereRoot, _activePlanetVisualTheme);
        _wildlifeController.SetActiveRoot(_planetWildlifeRoot);
        _unitIdleAnimator.RestorePlanetUnits(cached.State.PlanetUnitSnapshot);
        if (_isSymbolic2DMode)
        {
            EnsurePlanet2DLayerBuilt();
        }

        if (_isGridVisible)
        {
            EnsurePlanetGridLinesBuilt();
        }

        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedUnitId);
        ApplyPresentationVisibility();
        return cached.Layer;
    }

    public bool IsActivePlanetLayerReadyForFastReentry() =>
        !_isActivePlanetStaticDirty &&
        _activePlanetLayerEntry is not null &&
        _activePlanetLayerEntry.SkinId == _visualSkin.Id &&
        ReferenceEquals(_activePlanetLayerEntry.Map, PlanetMap) &&
        GodotObject.IsInstanceValid(_activePlanetLayerEntry.Layer) &&
        _planetDynamicVisualsSignature.HasValue;

    public bool HasValidCachedPlanetLayerForActiveSession() =>
        _planetLayerCache.TryGetValue(Session, out PlanetLayerCacheEntry? entry) &&
        entry.SkinId == _visualSkin.Id &&
        ReferenceEquals(entry.Map, PlanetMap) &&
        GodotObject.IsInstanceValid(entry.Layer) &&
        entry.StaticSignature == ComputePlanetStaticSignature(Session, PlanetMap, _visualSkin.Id);

    public bool HasValidCachedPlanetLayer(PlanetSurfacePreparationSpec spec, PlanetMap? existingMap)
    {
        if (!spec.IsAlreadyMaterialized || existingMap is null)
        {
            return false;
        }

        foreach ((PlanetTurnSession cachedSession, PlanetLayerCacheEntry entry) in _planetLayerCache)
        {
            if (ReferenceEquals(entry.Map, existingMap) &&
                entry.SkinId == _visualSkin.Id &&
                GodotObject.IsInstanceValid(entry.Layer) &&
                entry.StaticSignature == ComputePlanetStaticSignature(cachedSession, entry.Map, _visualSkin.Id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether the active planet static layer needs a rebuild, performing a static signature check only
    /// when a prior mutation (such as End Turn or border patrol) marked the active static state potentially dirty.
    /// </summary>
    public bool NeedsStaticLayerRebuildForActivePlanet()
    {
        if (!_isActivePlanetStaticDirty)
        {
            return false;
        }

        bool dirty = IsActivePlanetStaticLayerDirty();
        if (!dirty)
        {
            _isActivePlanetStaticDirty = false;
        }

        return dirty;
    }

    /// <summary>Returns whether the active cached planet layer is stale relative to terrain/border state.</summary>
    public bool IsActivePlanetStaticLayerDirty() =>
        _activePlanetLayerEntry is null ||
        _activePlanetLayerEntry.SkinId != _visualSkin.Id ||
        !ReferenceEquals(_activePlanetLayerEntry.Map, PlanetMap) ||
        _activePlanetLayerEntry.StaticSignature != ComputePlanetStaticSignature(Session, PlanetMap, _visualSkin.Id);

    /// <summary>Frees every cached planet layer (new campaign, load, or shutdown).</summary>
    public void ClearPlanetLayerCache()
    {
        ClearWarmPreparedCache();
        _alienWonderAnimator.Clear();
        _alienAtmosphere.RestoreAtmosphereRoot(null, null);
        foreach (PlanetLayerCacheEntry entry in _planetLayerCache.Values)
        {
            InvalidateEntryControllers(entry);
            FreePlanetLayer(entry.Layer);
        }

        _planetLayerCache.Clear();
        _activePlanetLayerEntry = null;
        _planetDynamicVisualsSignature = null;
        _isActivePlanetStaticDirty = false;
        _unitIdleAnimator.ClearPlanet();
        _dayNightWeather.ClearPlanetSessionHistory();
    }

    private void DisposePlanetLayerCache()
    {
        foreach (PlanetLayerCacheEntry entry in _planetLayerCache.Values)
        {
            InvalidateEntryControllers(entry);
            if (GodotObject.IsInstanceValid(entry.Layer))
            {
                entry.Layer.Visible = false;
                entry.Layer.ProcessMode = Node.ProcessModeEnum.Disabled;
                entry.Layer.GetParent()?.RemoveChild(entry.Layer);
                if (!entry.Layer.IsQueuedForDeletion())
                {
                    entry.Layer.Free();
                }
            }
        }

        _planetLayerCache.Clear();
        _activePlanetLayerEntry = null;
        _planetDynamicVisualsSignature = null;
        _isActivePlanetStaticDirty = false;
        _unitIdleAnimator.ClearPlanet();
        _dayNightWeather.ClearPlanetSessionHistory();
    }

    private void InvalidateEntryControllers(PlanetLayerCacheEntry entry)
    {
        _propLodController.InvalidateRoot(entry.State.PropModels);
        _wildlifeController.InvalidateRoot(entry.State.WildlifeRoot);
        _resourceLandmarkController.InvalidateRoot(entry.State.LivingResourcesRoot);
        _dayNightWeather.InvalidatePlanetRoots(entry.State.AtmosphereRoots);
        if (ReferenceEquals(entry, _activePlanetLayerEntry))
        {
            _unitIdleAnimator.ClearPlanet();
        }
    }

    private static void FreePlanetLayer(Node3D layer)
    {
        if (GodotObject.IsInstanceValid(layer))
        {
            layer.Visible = false;
            layer.ProcessMode = Node.ProcessModeEnum.Disabled;
            layer.GetParent()?.RemoveChild(layer);
            if (!layer.IsQueuedForDeletion())
            {
                layer.QueueFree();
            }
        }
    }

    private void EvictStalePlanetLayers()
    {
        while (PlanetTransitionCachePolicy.TrySelectEvictionCandidate(
                   _planetLayerCache.Select(pair => (
                       Key: pair.Key,
                       pair.Value.LastUsedStamp,
                       IsActive: ReferenceEquals(pair.Value, _activePlanetLayerEntry))),
                   _planetLayerCache.Count,
                   MaxCachedPlanetLayers,
                   out PlanetTurnSession? oldestKey) &&
               oldestKey is not null)
        {
            PlanetLayerCacheEntry evicted = _planetLayerCache[oldestKey];
            InvalidateEntryControllers(evicted);
            FreePlanetLayer(evicted.Layer);
            _planetLayerCache.Remove(oldestKey);
        }
    }

    private void StashActivePlanetLayerState()
    {
        if (_activePlanetLayerEntry is not null)
        {
            _activePlanetLayerEntry.State = CapturePlanetLayerState();
        }
    }

    private void EnsurePlanetGridLinesBuilt()
    {
        if (_planetGridLinesBuilt || _planetGrid3DLines is null || _planetGrid2DLines is null)
        {
            return;
        }

        using var line3DSurface = new SurfaceTool();
        line3DSurface.Begin(Mesh.PrimitiveType.Lines);
        using var line2DSurface = new SurfaceTool();
        line2DSurface.Begin(Mesh.PrimitiveType.Lines);

        int wrapMarginCols = GetEffectiveWrapMarginCols();
        Civitas.Core.Universe.PlanetBodyKind bodyKind = GetActivePlanetBodyKind();
        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -wrapMarginCols; col < PlanetDimensions.Width + wrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapsEastWest ? PlanetDimensions.WrapOffsetColumn(col) : col;
                Vector3 center = HexGridLayout.GetHexCenter(HexCoord.FromOffset(col, row), PlanetHexRadius);
                TerrainKind terrain = Session.GetTerrain(canonicalCol, row);
                bool isWater = terrain.IsWaterTerrain();
                Color gridColor3D = isWater
                    ? new Color(0.20f, 0.56f, 0.76f, 0.36f)
                    : bodyKind switch
                    {
                        Civitas.Core.Universe.PlanetBodyKind.Moon => new Color(0.16f, 0.20f, 0.26f, 0.34f),
                        Civitas.Core.Universe.PlanetBodyKind.Volcanic => new Color(0.28f, 0.14f, 0.06f, 0.36f),
                        _ => new Color(0.06f, 0.16f, 0.08f, 0.36f),
                    };
                if (_planetTerrainField is not null)
                {
                    ContinuousTerrainMeshBuilder.AddConformingHexOutline(
                        line3DSurface,
                        center,
                        PlanetHexRadius * 0.998f,
                        gridColor3D,
                        _planetTerrainField.SampleSurfaceHeight);
                }
                else
                {
                    float height = GetTerrainStyle(terrain).Height;
                    HexMeshBuilder.AddHexOutline(line3DSurface, center, PlanetHexRadius * 0.998f, height + 0.020f, gridColor3D);
                }

                Color gridColor2D = isWater
                    ? new Color(0.03f, 0.08f, 0.15f, 0.56f)
                    : bodyKind switch
                    {
                        Civitas.Core.Universe.PlanetBodyKind.DesertWorld => new Color(0.14f, 0.06f, 0.04f, 0.52f),
                        Civitas.Core.Universe.PlanetBodyKind.Volcanic => new Color(0.22f, 0.10f, 0.04f, 0.54f),
                        Civitas.Core.Universe.PlanetBodyKind.Moon => new Color(0.10f, 0.13f, 0.18f, 0.54f),
                        _ => new Color(0.04f, 0.08f, 0.14f, 0.58f),
                    };
                HexMeshBuilder.AddHexOutline(line2DSurface, center, PlanetHexRadius * 0.998f, 0.062f, gridColor2D);
            }
        }

        _planetGrid3DLines.Mesh = line3DSurface.Commit();
        _planetGrid2DLines.Mesh = line2DSurface.Commit();
        _planetGridLinesBuilt = true;
    }

    private void EnsurePlanet2DLayerBuilt()
    {
        if (_planet2DTerrainBuilt ||
            _planetTerrain2DMesh is null ||
            _planetTerrain2DOverlayMesh is null ||
            _planet2DTerrainDecals is null)
        {
            return;
        }

        using var terrain2DSurface = new SurfaceTool();
        terrain2DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var terrain2DOverlaySurface = new SurfaceTool();
        terrain2DOverlaySurface.Begin(Mesh.PrimitiveType.Triangles);

        int wrapMarginCols = GetEffectiveWrapMarginCols();
        Civitas.Core.Universe.PlanetBodyKind activeBodyKind = GetActivePlanetBodyKind();
        Span<TerrainKind> neighborTerrains = stackalloc TerrainKind[6];

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -wrapMarginCols; col < PlanetDimensions.Width + wrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapsEastWest ? PlanetDimensions.WrapOffsetColumn(col) : col;
                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                TerrainKind terrain = Session.GetTerrain(canonicalCol, row);
                int seed = (canonicalCol * 73856093) ^ (row * 19349663);

                HexMeshBuilder.AddFlat2DHexTile(
                    terrain2DSurface,
                    center,
                    PlanetHexRadius,
                    y: 0.04f,
                    GetTerrain2DColor(terrain, activeBodyKind, PlanetMap.PlanetArchetypeId),
                    seed);

                if (terrain.IsWaterTerrain())
                {
                    for (int d = 0; d < 6; d++)
                    {
                        HexDirection dir = (HexDirection)d;
                        if (PlanetDimensions.TryResolveNeighbor(canonicalCoord, dir, out HexCoord neighborCanonical))
                        {
                            (int nCol, int nRow) = neighborCanonical.ToOffset();
                            neighborTerrains[d] = Session.GetTerrain(nCol, nRow);
                        }
                        else
                        {
                            neighborTerrains[d] = terrain;
                        }
                    }

                    HexMeshBuilder.Add2DWaterBathymetryContours(
                        terrain2DOverlaySurface,
                        center,
                        PlanetHexRadius,
                        y: 0.045f,
                        terrain,
                        neighborTerrains,
                        PlanetMap.PlanetArchetypeId);
                }

                if (Symbolic2DBadgeLibrary.ToTerrainDecalBadgeKind(terrain) is { } decalKind)
                {
                    TryAdd2DTerrainDecal(_planet2DTerrainDecals, decalKind, $"Decal_{terrain}_{col}_{row}", center, activeBodyKind);
                }
            }
        }

        TurkeyEasterEggBuilder.AttachPlanet2DEasterEggs(
            _planet2DTerrainDecals,
            Session,
            PlanetMap,
            Campaign.ActivePlanetDescriptor,
            activeBodyKind,
            wrapMarginCols,
            PlanetHexRadius,
            _planetMarsFlagCoord);

        _planetTerrain2DMesh.Mesh = terrain2DSurface.Commit();
        _planetTerrain2DOverlayMesh.Mesh = terrain2DOverlaySurface.Commit();
        _planet2DTerrainBuilt = true;
    }

    private PlanetLayerState CapturePlanetLayerState() => new()
    {
        TerrainField = _planetTerrainField,
        TerrainMaterial = _planetTerrainMaterial,
        ActiveBodyKind = _activePlanetBodyKind,
        ActiveVisualTheme = _activePlanetVisualTheme,
        Terrain3DRoot = _planetTerrain3DRoot,
        Water3DRoot = _planetWater3DRoot,
        River3DMesh = _planetRiver3DMesh,
        CoastGlowMesh = _planetCoastGlowMesh,
        BiomeEmissiveMesh = _planetBiomeEmissiveMesh,
        PropModels = _planetPropModels,
        WildlifeRoot = _planetWildlifeRoot,
        LivingResourcesRoot = _planetLivingResourcesRoot,
        WondersRoot = _planetWondersRoot,
        AlienAtmosphereRoot = _planetAlienAtmosphereRoot,
        Border3DMesh = _planetBorder3DMesh,
        CrossingBeaconsMesh = _planetCrossingBeaconsMesh,
        Grid3DLines = _planetGrid3DLines,
        Fog3DMistMesh = _planetFog3DMistMesh,
        EntitiesMesh = _planetEntitiesMesh,
        ResourcePropsMesh = _planetResourcePropsMesh,
        ResourceEmissiveMesh = _planetResourceEmissiveMesh,
        DynamicModels = _planetDynamicModels,
        Terrain2DMesh = _planetTerrain2DMesh,
        Terrain2DOverlayMesh = _planetTerrain2DOverlayMesh,
        River2DMesh = _planetRiver2DMesh,
        TerrainDecals2D = _planet2DTerrainDecals,
        Border2DMesh = _planetBorder2DMesh,
        Grid2DLines = _planetGrid2DLines,
        Fog2DMistMesh = _planetFog2DMistMesh,
        DynamicBadges2D = _planet2DDynamicBadges,
        HighlightsMesh = _planetHighlightsMesh,
        SelectionRingNode = _planetSelectionRingMesh,
        SelectionRingMesh = _selectionRingMesh,
        SelectionRingMaterial = _selectionRingMaterial,
        PathPreviewNode = _planetPathPreviewMesh,
        PathPreviewMesh = _pathPreviewMesh,
        PathPreviewMaterial = _pathPreviewMaterial,
        ToolboxDropHighlightNode = _planetToolboxDropHighlightMesh,
        ToolboxDropHighlightMesh = _toolboxDropHighlightMesh,
        ToolboxDropHighlightMaterial = _toolboxDropHighlightMaterial,
        AtmosphereRoots = _dayNightWeather.CapturePlanetRoots(),
        PlanetUnitSnapshot = _unitIdleAnimator.CapturePlanetUnits(),
        GridLinesBuilt = _planetGridLinesBuilt,
        Terrain2DBuilt = _planet2DTerrainBuilt,
        Mist3DSignature = _planetMist3DSignature,
        Mist2DSignature = _planetMist2DSignature,
        RiversSignature = _planetRiversSignature,
        DynamicVisualsSignature = _planetDynamicVisualsSignature,
        MarsFlagCoord = _planetMarsFlagCoord,
    };

    private void RestorePlanetLayerState(PlanetLayerState state)
    {
        _planetTerrainField = state.TerrainField;
        _planetTerrainMaterial = state.TerrainMaterial;
        _activePlanetBodyKind = state.ActiveBodyKind;
        _activePlanetVisualTheme = state.ActiveVisualTheme;
        if (_planetTerrainMaterial is not null && GodotObject.IsInstanceValid(_planetTerrainMaterial))
        {
            TerrainDetailShaderFactory.ApplyTerrainSurfaceStyle(
                _planetTerrainMaterial,
                _terrainSurfaceStyle,
                _activePlanetBodyKind,
                _activePlanetVisualTheme);
        }

        _planetTerrain3DRoot = state.Terrain3DRoot;
        _planetWater3DRoot = state.Water3DRoot;
        _planetRiver3DMesh = state.River3DMesh;
        _planetCoastGlowMesh = state.CoastGlowMesh;
        _planetBiomeEmissiveMesh = state.BiomeEmissiveMesh;
        _planetPropModels = state.PropModels;
        _propLodController.InvalidateRoot(_planetPropModels);
        _planetWildlifeRoot = state.WildlifeRoot;
        _planetLivingResourcesRoot = state.LivingResourcesRoot;
        _planetWondersRoot = state.WondersRoot;
        _planetAlienAtmosphereRoot = state.AlienAtmosphereRoot;
        _planetBorder3DMesh = state.Border3DMesh;
        _planetCrossingBeaconsMesh = state.CrossingBeaconsMesh;
        _planetGrid3DLines = state.Grid3DLines;
        _planetFog3DMistMesh = state.Fog3DMistMesh;
        _planetEntitiesMesh = state.EntitiesMesh;
        _planetResourcePropsMesh = state.ResourcePropsMesh;
        _planetResourceEmissiveMesh = state.ResourceEmissiveMesh;
        _planetDynamicModels = state.DynamicModels;
        _planetTerrain2DMesh = state.Terrain2DMesh;
        _planetTerrain2DOverlayMesh = state.Terrain2DOverlayMesh;
        _planetRiver2DMesh = state.River2DMesh;
        _planet2DTerrainDecals = state.TerrainDecals2D;
        _planetBorder2DMesh = state.Border2DMesh;
        _planetGrid2DLines = state.Grid2DLines;
        _planetFog2DMistMesh = state.Fog2DMistMesh;
        _planet2DDynamicBadges = state.DynamicBadges2D;
        _planetHighlightsMesh = state.HighlightsMesh;
        _planetSelectionRingMesh = state.SelectionRingNode;
        _selectionRingMesh = state.SelectionRingMesh;
        _selectionRingMaterial = state.SelectionRingMaterial;
        _planetPathPreviewMesh = state.PathPreviewNode;
        _pathPreviewMesh = state.PathPreviewMesh;
        _pathPreviewMaterial = state.PathPreviewMaterial;
        _planetToolboxDropHighlightMesh = state.ToolboxDropHighlightNode;
        _toolboxDropHighlightMesh = state.ToolboxDropHighlightMesh;
        _toolboxDropHighlightMaterial = state.ToolboxDropHighlightMaterial;
        _planetGridLinesBuilt = state.GridLinesBuilt;
        _planet2DTerrainBuilt = state.Terrain2DBuilt;
        _planetMist3DSignature = state.Mist3DSignature;
        _planetMist2DSignature = state.Mist2DSignature;
        _planetRiversSignature = state.RiversSignature;
        _planetDynamicVisualsSignature = state.DynamicVisualsSignature;
        _planetMarsFlagCoord = state.MarsFlagCoord;
    }

    private sealed class PlanetLayerCacheEntry(Node3D layer, PlanetMap map, VisualSkin3DId skinId, ulong staticSignature)
    {
        public Node3D Layer { get; } = layer;

        public PlanetMap Map { get; } = map;

        public VisualSkin3DId SkinId { get; } = skinId;

        public ulong StaticSignature { get; } = staticSignature;

        public long LastUsedStamp { get; set; }

        public PlanetLayerState State { get; set; } = new();
    }

    private sealed class PlanetLayerState
    {
        public ContinuousTerrainField? TerrainField { get; init; }
        public ShaderMaterial? TerrainMaterial { get; init; }
        public PlanetBodyKind ActiveBodyKind { get; init; }
        public PlanetVisualTheme? ActiveVisualTheme { get; init; }
        public Node3D? Terrain3DRoot { get; init; }
        public Node3D? Water3DRoot { get; init; }
        public MeshInstance3D? River3DMesh { get; init; }
        public MeshInstance3D? CoastGlowMesh { get; init; }
        public MeshInstance3D? BiomeEmissiveMesh { get; init; }
        public Node3D? PropModels { get; init; }
        public Node3D? WildlifeRoot { get; init; }
        public Node3D? LivingResourcesRoot { get; init; }
        public Node3D? WondersRoot { get; init; }
        public Node3D? AlienAtmosphereRoot { get; init; }
        public MeshInstance3D? Border3DMesh { get; init; }
        public MeshInstance3D? CrossingBeaconsMesh { get; init; }
        public MeshInstance3D? Grid3DLines { get; init; }
        public MeshInstance3D? Fog3DMistMesh { get; init; }
        public MeshInstance3D? EntitiesMesh { get; init; }
        public MeshInstance3D? ResourcePropsMesh { get; init; }
        public MeshInstance3D? ResourceEmissiveMesh { get; init; }
        public Node3D? DynamicModels { get; init; }
        public MeshInstance3D? Terrain2DMesh { get; init; }
        public MeshInstance3D? Terrain2DOverlayMesh { get; init; }
        public MeshInstance3D? River2DMesh { get; init; }
        public Node3D? TerrainDecals2D { get; init; }
        public MeshInstance3D? Border2DMesh { get; init; }
        public MeshInstance3D? Grid2DLines { get; init; }
        public MeshInstance3D? Fog2DMistMesh { get; init; }
        public Node3D? DynamicBadges2D { get; init; }
        public MeshInstance3D? HighlightsMesh { get; init; }
        public MeshInstance3D? SelectionRingNode { get; init; }
        public ArrayMesh? SelectionRingMesh { get; init; }
        public StandardMaterial3D? SelectionRingMaterial { get; init; }
        public MeshInstance3D? PathPreviewNode { get; init; }
        public ArrayMesh? PathPreviewMesh { get; init; }
        public StandardMaterial3D? PathPreviewMaterial { get; init; }
        public MeshInstance3D? ToolboxDropHighlightNode { get; init; }
        public ArrayMesh? ToolboxDropHighlightMesh { get; init; }
        public StandardMaterial3D? ToolboxDropHighlightMaterial { get; init; }
        public DayNightWeatherController.PlanetAtmosphereRoots AtmosphereRoots { get; init; }
        public UnitIdleAnimator.PlanetUnitSnapshot? PlanetUnitSnapshot { get; init; }
        public bool GridLinesBuilt { get; init; }
        public bool Terrain2DBuilt { get; init; }
        public ulong? Mist3DSignature { get; init; }
        public ulong? Mist2DSignature { get; init; }
        public ulong? RiversSignature { get; init; }
        public long? DynamicVisualsSignature { get; init; }
        public HexCoord? MarsFlagCoord { get; init; }
    }
}
