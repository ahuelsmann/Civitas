using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Application.Settings;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal readonly record struct CameraPanBounds(
    bool ClampX,
    float MinX,
    float MaxX,
    bool ClampZ,
    float MinZ,
    float MaxZ);

internal sealed partial class WorldMapSceneBuilder : IDisposable
{
    public const float PlanetHexRadius = 1.0f;
    public const float SpaceHexRadius = 1.15f;
    private const int PlanetPolarApronRows = 8;
    private const int SpaceNebulaApronMargin = 5;
    private const float StarSystemScaleFactor = 2.2f;
    private const float GalaxyScaleFactor = 4.8f;

    private static readonly Color CivilizationBorderColor = Color.FromHtml("#3D9CA9");
    private static readonly Color CivilizationBorderSideColor = Color.FromHtml("#266772");
    private static readonly Color CivilizationBorder2DGlowColor = new(0.14f, 0.58f, 0.68f, 0.45f);
    private static readonly Color CivilizationBorder2DCoreColor = new(0.42f, 0.85f, 0.90f, 0.96f);
    private static readonly Color PassageBeaconColor = Color.FromHtml("#4DA888");

    private readonly ICampaignLedgerPresenter _ledgerPresenter;
    private readonly ICampaignGeneratorService _campaignGenerator;
    private readonly ILocalizationService _localization;
    private readonly IGameContentCatalog _contentCatalog;
    private readonly CivitasModelLibrary _models = new();
    private readonly Symbolic2DBadgeLibrary _badges2D = new();
    private readonly CityMapSceneRenderer _cityRenderer = new();
    private readonly DayNightWeatherController _dayNightWeather = new();
    private readonly SpaceVisualsAnimator _spaceAnimator = new();
    private readonly UnitIdleAnimator _unitIdleAnimator = new();
    private readonly WildlifeController _wildlifeController = new();
    private readonly ResourceLandmarkController _resourceLandmarkController = new();
    private readonly PropLodController _propLodController = new();
    private readonly AlienPlanetAtmosphereController _alienAtmosphere = new();
    private readonly AlienWonderAnimator _alienWonderAnimator = new();
    private HexCoord? _activeCityPlanetCoord;

    private bool _isGridVisible;
    private bool _isFogEnabled = true;
    private bool _isOrbitsVisible = true;
    private bool _isSymbolic2DMode;
    private VisualSkin3DProfile _visualSkin = CivitasVisualSkinCatalog.OrganicAtlas;
    private string _terrainSurfaceStyle = UserSettings.TerrainSurfaceStylized;
    private ShaderMaterial? _planetTerrainMaterial;
    private PlanetBodyKind _activePlanetBodyKind = PlanetBodyKind.Terrestrial;
    private PlanetVisualTheme? _activePlanetVisualTheme;
    private ContinuousTerrainField? _planetTerrainField;
    private HexCoord? _planetMarsFlagCoord;

    private Node3D? _planetTerrain3DRoot;
    private Node3D? _planetWater3DRoot;
    private MeshInstance3D? _planetRiver3DMesh;
    private MeshInstance3D? _planetCoastGlowMesh;
    private MeshInstance3D? _planetBiomeEmissiveMesh;
    private Node3D? _planetPropModels;
    private Node3D? _planetWildlifeRoot;
    private Node3D? _planetLivingResourcesRoot;
    private Node3D? _planetWondersRoot;
    private Node3D? _planetAlienAtmosphereRoot;
    private MeshInstance3D? _planetBorder3DMesh;
    private MeshInstance3D? _planetCrossingBeaconsMesh;
    private MeshInstance3D? _planetGrid3DLines;
    private MeshInstance3D? _planetFog3DMistMesh;
    private MeshInstance3D? _planetEntitiesMesh;
    private MeshInstance3D? _planetResourcePropsMesh;
    private MeshInstance3D? _planetResourceEmissiveMesh;
    private Node3D? _planetDynamicModels;

    private MeshInstance3D? _planetTerrain2DMesh;
    private MeshInstance3D? _planetTerrain2DOverlayMesh;
    private MeshInstance3D? _planetRiver2DMesh;
    private Node3D? _planet2DTerrainDecals;
    private MeshInstance3D? _planetBorder2DMesh;
    private MeshInstance3D? _planetGrid2DLines;
    private MeshInstance3D? _planetFog2DMistMesh;
    private Node3D? _planet2DDynamicBadges;

    private MeshInstance3D? _starSystemGridLines;
    private Node3D? _starSystemCelestialBodies;
    private Node3D? _starSystem3DModels;
    private Node3D? _starSystem2DBadges;
    private MeshInstance3D? _starSystemOrbitRingsMesh;
    private MeshInstance3D? _starSystemMarkersMesh;
    private MeshInstance3D? _starSystemNebulaMesh;
    private MeshInstance3D? _starSystemExploredMistMesh;
    private MeshInstance3D? _starSystemSelectionRingMesh;
    private ArrayMesh? _starSystemSelectionMesh;
    private MeshInstance3D? _starSystemPathPreviewMesh;
    private ArrayMesh? _starSystemPathMesh;

    private MeshInstance3D? _galaxySpiralBackdropMesh;
    private MeshInstance3D? _galaxyGridLines;
    private Node3D? _galaxyCelestialBodies;
    private Node3D? _galaxy3DModels;
    private Node3D? _galaxy2DBadges;
    private MeshInstance3D? _galaxyStarHalosMesh;
    private MeshInstance3D? _galaxyMarkersMesh;
    private MeshInstance3D? _galaxyNebulaMesh;
    private MeshInstance3D? _galaxyExploredMistMesh;
    private MeshInstance3D? _galaxySelectionRingMesh;
    private ArrayMesh? _galaxySelectionMesh;
    private MeshInstance3D? _galaxyPathPreviewMesh;
    private ArrayMesh? _galaxyPathMesh;

    private MeshInstance3D? _planetHighlightsMesh;
    private MeshInstance3D? _planetSelectionRingMesh;
    private ArrayMesh? _selectionRingMesh;
    private StandardMaterial3D? _selectionRingMaterial;
    private StandardMaterial3D? _spaceSelectionRingMaterial;
    private StandardMaterial3D? _spaceAnchorRingMaterial;
    private MeshInstance3D? _planetPathPreviewMesh;
    private ArrayMesh? _pathPreviewMesh;
    private StandardMaterial3D? _pathPreviewMaterial;
    private MeshInstance3D? _planetToolboxDropHighlightMesh;
    private ArrayMesh? _toolboxDropHighlightMesh;
    private StandardMaterial3D? _toolboxDropHighlightMaterial;
    private StandardMaterial3D? _spacePathPreviewMaterial;

    public WorldMapSceneBuilder(
        WorldSeed? initialSeed = null,
        ICampaignLedgerPresenter? ledgerPresenter = null,
        ICampaignGeneratorService? campaignGenerator = null,
        ILocalizationService? localization = null,
        IGameContentCatalog? contentCatalog = null)
    {
        _ledgerPresenter = ledgerPresenter ?? new CampaignLedgerPresenter();
        _campaignGenerator = campaignGenerator ?? new AsyncCampaignGeneratorService();
        _localization = localization ?? new EmbeddedJsonLocalizationService(CivitasLanguage.English);
        _contentCatalog = contentCatalog ?? GameContentCatalog.Default;
        Regenerate(initialSeed ?? WorldSeed.Default);
    }

    public static HexMapDimensions DefaultPlanetDimensions { get; } = HexMapDimensions.Earth;

    public static HexMapDimensions DefaultStarSystemDimensions { get; } = new(48, 48, wrapsEastWest: false);

    public static HexMapDimensions DefaultGalaxyDimensions { get; } = new(64, 48, wrapsEastWest: false);

    public VisualSkin3DId ActiveVisualSkin => _visualSkin.Id;

    public DayNightWeatherController DayNightWeather => _dayNightWeather;

    public HexMapDimensions HomePlanetDimensions => Campaign?.HomePlanetMap.Dimensions ?? Campaign?.PlanetDimensions ?? DefaultPlanetDimensions;

    public HexMapDimensions PlanetDimensions => Campaign?.ActivePlanetMap?.Dimensions ?? Campaign?.ActivePlanetSession.Dimensions ?? DefaultPlanetDimensions;

    public HexMapDimensions StarSystemDimensions => Campaign?.StarSystemDimensions ?? DefaultStarSystemDimensions;

    public HexMapDimensions GalaxyDimensions => Campaign?.GalaxyDimensions ?? DefaultGalaxyDimensions;

    public bool IsFogEnabled => _isFogEnabled;

    public bool IsOrbitsVisible => _isOrbitsVisible;

    public void SetOrbitsVisible(bool visible)
    {
        _isOrbitsVisible = visible;
        if (_starSystemOrbitRingsMesh is not null)
        {
            _starSystemOrbitRingsMesh.Visible = visible;
        }
    }

    public float PlanetWrapPeriodX =>
        PlanetDimensions.WrapsEastWest ? PlanetDimensions.Width * MathF.Sqrt(3.0f) * PlanetHexRadius : 0.0f;

    public WorldSeed ActiveSeed { get; private set; }

    public MultiScaleCampaignSession Campaign { get; private set; } = null!;

    public PlanetMap PlanetMap => Campaign.ActivePlanetMap;

    public StarSystemMap StarSystemMap => Campaign.ActiveStarSystemSession.Map;

    public GalaxyMap GalaxyMap => Campaign.GalaxySession.Map;

    public BorderGrid PlanetBorderGrid => Campaign.ActivePlanetSession.BorderGrid;

    public PlanetTurnSession Session => Campaign.ActivePlanetSession;

    public StarSystemTurnSession StarSystemSession => Campaign.ActiveStarSystemSession;

    public GalaxyTurnSession GalaxySession => Campaign.GalaxySession;

    public HexCoord SettlerStartCoord => PlanetMap.StartingSettlerCoord;

    public HexCoord? CrossingCoord =>
        PlanetMap.SampleCrossingCoord is { } crossing &&
        PlanetBorderGrid.TryGetTile(crossing, out TileBorderState state) &&
        state.IsCrossing
            ? crossing
            : null;

    public HexCoord SunCoord => StarSystemMap.SunCoord;

    public HexCoord EarthCoord => StarSystemMap.EarthCoord;

    public HexCoord MoonCoord => StarSystemMap.MoonCoord;

    public HexCoord HomeSystemCoord => GalaxyMap.HomeSystemCoord;

    public bool HasAnySettlement
    {
        get
        {
            if (Session.Settlements.Count > 0)
            {
                return true;
            }

            foreach (SpecializedSiteState site in Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
            {
                if (site.Kind is SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public HexCoord? ActiveCityPlanetCoord => _activeCityPlanetCoord;

    public CityMap? ActiveCityMap =>
        _activeCityPlanetCoord.HasValue && Session.TryGetCityMap(_activeCityPlanetCoord.Value, out CityMap? map)
            ? map
            : null;

    public void CycleTimeOfDay()
    {
        _dayNightWeather.CycleMode();
    }

    public void SetDayNightDurations(DayNightCycleDurations durations)
    {
        _dayNightWeather.SetDurations(durations);
    }

    public void SetDayNightMode(TimeOfDayMode mode, bool immediate = false)
    {
        _dayNightWeather.SetMode(mode, immediate);
    }

    public void UpdateDayNightAndWeather(
        double deltaSeconds,
        MapScale activeScale,
        DirectionalLight3D? sunLight,
        DirectionalLight3D? fillLight,
        Godot.Environment? worldEnvironment,
        float orthoSize = AlienPlanetFogCalculator.DefaultPlanetOrthoSize)
    {
        _dayNightWeather.Update(deltaSeconds, activeScale, _visualSkin, sunLight, fillLight, worldEnvironment, _cityRenderer, _isSymbolic2DMode, orthoSize);
    }

    public void UpdateSpaceVisuals(
        double deltaSeconds,
        double elapsedSeconds,
        MapScale activeScale,
        float orthoSize = 13.0f,
        Vector3? cameraTargetPos = null)
    {
        _spaceAnimator.Update(deltaSeconds, elapsedSeconds, activeScale);
        _unitIdleAnimator.Update(elapsedSeconds, activeScale);
        _wildlifeController.UpdateZoomLod(activeScale, orthoSize, _isSymbolic2DMode);
        _propLodController.UpdateZoomLod(_planetPropModels, activeScale, orthoSize, _isSymbolic2DMode);
        _alienWonderAnimator.Update(elapsedSeconds, activeScale, _isSymbolic2DMode);
        _alienAtmosphere.Update(
            activeScale,
            _isSymbolic2DMode,
            cameraTargetPos,
            orthoSize,
            GetWorldCenter().X,
            PlanetWrapPeriodX);
    }

    public void SetVisualSkin(VisualSkin3DId skinId)
    {
        _visualSkin = CivitasVisualSkinCatalog.GetProfile(skinId);
        _cityRenderer.SetVisualSkin(_visualSkin);
        InvalidateAllDynamicVisualSignatures();
    }

    public void SetTerrainSurfaceStyle(string terrainSurfaceStyle)
    {
        _terrainSurfaceStyle = UserSettings.NormalizeTerrainSurfaceStyle(terrainSurfaceStyle);
        _propLodController.SetTerrainSurfaceStyle(_terrainSurfaceStyle);
        if (_planetTerrainMaterial is not null && GodotObject.IsInstanceValid(_planetTerrainMaterial))
        {
            TerrainDetailShaderFactory.ApplyTerrainSurfaceStyle(
                _planetTerrainMaterial,
                _terrainSurfaceStyle,
                _activePlanetBodyKind,
                _activePlanetVisualTheme);
        }
    }

    public CampaignGenerationRequest CreateGenerationRequest(WorldSeed seed) =>
        new(
            seed,
            GameContentCatalog.ResolveEarthPlanetDimensions(_contentCatalog, DefaultPlanetDimensions),
            DefaultStarSystemDimensions,
            DefaultGalaxyDimensions,
            new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40),
            RivalCount: 2,
            RevealStartingSlice: true,
            ContentCatalog: _contentCatalog);

    public Task<MultiScaleCampaignSession> GenerateCampaignAsync(
        WorldSeed seed,
        CancellationToken cancellationToken = default) =>
        _campaignGenerator.GenerateCampaignAsync(CreateGenerationRequest(seed), cancellationToken);

    public void Regenerate(WorldSeed seed)
    {
        MultiScaleCampaignSession generated = AsyncCampaignGeneratorService.GenerateSynchronously(CreateGenerationRequest(seed));
        ApplyCampaign(seed, generated);
    }

    public void ApplyCampaign(WorldSeed seed, MultiScaleCampaignSession campaign)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        Interlocked.Increment(ref _campaignGeneration);
        ClearWarmPreparedCache();
        ClearPlanetLayerCache();
        InvalidateAllDynamicVisualSignatures();
        _showcaseFiguresBySession.Clear();
        ActiveSeed = seed;
        _activeCityPlanetCoord = null;
        Campaign = campaign;
        ClearInitialDemoBorders(campaign);
    }

    private static void ClearInitialDemoBorders(MultiScaleCampaignSession campaign)
    {
        // Demo border lines & border-crossing gates from initial map generation are cleared
        // on starter/sample worlds by walking only the contiguous chain seeded at SampleCrossingCoord.
        if (campaign.TurnNumber > 3 ||
            campaign.HomePlanetSession.Sites.AllSites.Count > 0 ||
            campaign.HomePlanetMap.SampleCrossingCoord is not { } crossing)
        {
            return;
        }

        BorderGrid borders = campaign.HomePlanetSession.BorderGrid;
        if (!borders.TryGetTile(crossing, out TileBorderState crossingState) || !crossingState.IsCrossing)
        {
            return;
        }

        var queue = new Queue<HexCoord>();
        var visited = new HashSet<HexCoord>();
        queue.Enqueue(crossing);
        visited.Add(crossing);

        while (queue.Count > 0)
        {
            HexCoord current = queue.Dequeue();
            HexEdgeMask mask = borders.GetConnectionMask(current);
            borders.SetTile(current, TileBorderState.None);

            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (mask.HasEdge(dir) &&
                    borders.Dimensions.TryResolveNeighbor(current, dir, out HexCoord neighbor) &&
                    visited.Add(neighbor))
                {
                    queue.Enqueue(neighbor);
                }
            }
        }
    }

    public void AdvanceTurn()
    {
        Campaign.EndTurn();
        _isActivePlanetStaticDirty = true;
        foreach (PlanetTurnSession cachedSession in _planetLayerCache.Keys)
        {
            _dayNightWeather.RecordPlanetTurnWeatherHistory(cachedSession);
        }
    }

    public Vector3 GetWorldCenter() =>
        HexGridLayout.GetMapCenter(PlanetDimensions, PlanetHexRadius);

    internal int PlanetWrapMarginColumns => GetEffectiveWrapMarginCols();

    internal Vector3 GetPlanetTileSurfacePosition(HexCoord visualCoord) =>
        GetActiveTileTopPosition(visualCoord);

    internal VisibilityState GetPlanetTileVisualVisibility(int col, int row) =>
        GetVisualVisibility(Session.Fog, col, row);

    public Vector3 GetPlanetFocusCenter()
    {
        if (Session.Settler.IsAlive)
        {
            return GetTileTopPosition3D(Session.Settler.Position);
        }

        foreach (int tileIndex in Session.Settlements.Keys)
        {
            int col = tileIndex % PlanetDimensions.Width;
            int row = tileIndex / PlanetDimensions.Width;
            return GetTileTopPosition3D(HexCoord.FromOffset(col, row));
        }

        return GetWorldCenter();
    }

    public Vector3 GetStarSystemFocusCenter()
    {
        Vector3 offset = GetLayerOffset(MapScale.StarSystem);
        Vector3 sunWorld = offset + (HexGridLayout.GetHexCenter(SunCoord, SpaceHexRadius, 0.48f) * StarSystemScaleFactor);
        Vector3 earthWorld = offset + (HexGridLayout.GetHexCenter(EarthCoord, SpaceHexRadius, 0.36f) * StarSystemScaleFactor);
        Vector3 moonWorld = offset + (HexGridLayout.GetHexCenter(MoonCoord, SpaceHexRadius, 0.26f) * StarSystemScaleFactor);
        Vector3 earthMoonCenter = (earthWorld + moonWorld) * 0.5f;
        return (sunWorld + earthMoonCenter) * 0.5f;
    }

    public Vector3 GetStarSystemInnerTrioFocusCenter()
    {
        Vector3 offset = GetLayerOffset(MapScale.StarSystem);
        Vector3 earthWorld = offset + (HexGridLayout.GetHexCenter(EarthCoord, SpaceHexRadius, 0.36f) * StarSystemScaleFactor);
        Vector3 moonWorld = offset + (HexGridLayout.GetHexCenter(MoonCoord, SpaceHexRadius, 0.26f) * StarSystemScaleFactor);
        if (StarSystemMap.MarsCoord is { } marsCoord)
        {
            Vector3 marsWorld = offset + (HexGridLayout.GetHexCenter(marsCoord, SpaceHexRadius, 0.30f) * StarSystemScaleFactor);
            return (earthWorld + moonWorld + marsWorld) / 3.0f;
        }

        return (earthWorld + moonWorld) * 0.5f;
    }

    public Vector3 GetGalaxyFocusCenter()
    {
        Vector3 offset = GetLayerOffset(MapScale.Galaxy);
        return offset + (HexGridLayout.GetHexCenter(HomeSystemCoord, SpaceHexRadius, 0.38f) * GalaxyScaleFactor);
    }

    public Vector3 GetParentScaleFocusCenter(MapScale fromScale)
    {
        switch (fromScale)
        {
            case MapScale.City:
                return _activeCityPlanetCoord.HasValue
                    ? GetTileTopPosition3D(_activeCityPlanetCoord.Value)
                    : GetPlanetFocusCenter();

            case MapScale.Planet:
                {
                    (float x, float z) = ScaleFocusCalculator.GetWorldSpaceCoordCenterXZ(
                        HomePlanetDimensions,
                        PlanetHexRadius,
                        StarSystemDimensions,
                        SpaceHexRadius,
                        StarSystemScaleFactor,
                        Campaign.ActivePlanetCoord);
                    float localY = StarSystemMap.GetObject(Campaign.ActivePlanetCoord) switch
                    {
                        SpaceObjectKind.Earth => 0.36f,
                        SpaceObjectKind.Moon => 0.26f,
                        SpaceObjectKind.Planet => 0.30f,
                        SpaceObjectKind.Sun => 0.48f,
                        _ => 0.0f,
                    };
                    return new Vector3(x, localY * StarSystemScaleFactor, z);
                }

            case MapScale.StarSystem:
                {
                    HexCoord systemCoord = Campaign.ActiveStarSystemCoord;
                    (float x, float z) = ScaleFocusCalculator.GetWorldSpaceFootprintCenterXZ(
                        HomePlanetDimensions,
                        PlanetHexRadius,
                        GalaxyDimensions,
                        SpaceHexRadius,
                        GalaxyScaleFactor,
                        GalaxyMap.GetStarSystemFootprint(systemCoord));
                    float localY = GalaxyMap.IsMultiTileStarSystem(systemCoord) ? 0.56f : 0.38f;
                    return new Vector3(x, localY * GalaxyScaleFactor, z);
                }

            default:
                return GetWorldCenter();
        }
    }

    public CameraPanBounds GetPanBounds(MapScale scale)
    {
        (HexMapDimensions dims, float hexRadius, Vector3 offset, float scaleFactor) = scale switch
        {
            MapScale.City => (
                ActiveCityMap?.Dimensions ?? new HexMapDimensions(CityMap.DefaultWidth, CityMap.DefaultHeight, wrapsEastWest: false),
                CityMapSceneRenderer.CityHexRadius,
                Vector3.Zero,
                1.0f),
            MapScale.StarSystem => (StarSystemDimensions, SpaceHexRadius, GetLayerOffset(MapScale.StarSystem), StarSystemScaleFactor),
            MapScale.Galaxy => (GalaxyDimensions, SpaceHexRadius, GetLayerOffset(MapScale.Galaxy), GalaxyScaleFactor),
            _ => (PlanetDimensions, PlanetHexRadius, Vector3.Zero, 1.0f),
        };

        const float hudMarginHexes = 1.5f;
        float marginWorld = hudMarginHexes * hexRadius * scaleFactor;
        float maxLocalX = MathF.Sqrt(3.0f) * ((dims.Width - 1) + (dims.Height > 1 ? 0.5f : 0.0f)) * hexRadius;
        float maxLocalZ = 1.5f * (dims.Height - 1) * hexRadius;

        return new CameraPanBounds(
            ClampX: scale != MapScale.Planet || !dims.WrapsEastWest,
            MinX: offset.X - marginWorld,
            MaxX: offset.X + (maxLocalX * scaleFactor) + marginWorld,
            ClampZ: true,
            MinZ: offset.Z - marginWorld,
            MaxZ: offset.Z + (maxLocalZ * scaleFactor) + marginWorld);
    }

    public Vector3 GetLayerOffset(MapScale scale)
    {
        switch (scale)
        {
            case MapScale.StarSystem:
                {
                    (float x, float z) = ScaleFocusCalculator.GetLayerOffsetXZ(
                        HomePlanetDimensions,
                        PlanetHexRadius,
                        StarSystemDimensions,
                        SpaceHexRadius,
                        StarSystemScaleFactor);
                    return new Vector3(x, 0.0f, z);
                }

            case MapScale.Galaxy:
                {
                    (float x, float z) = ScaleFocusCalculator.GetLayerOffsetXZ(
                        HomePlanetDimensions,
                        PlanetHexRadius,
                        GalaxyDimensions,
                        SpaceHexRadius,
                        GalaxyScaleFactor);
                    return new Vector3(x, 0.0f, z);
                }

            default:
                return Vector3.Zero;
        }
    }

    public static float GetLayerScaleFactor(MapScale scale) => scale switch
    {
        MapScale.StarSystem => StarSystemScaleFactor,
        MapScale.Galaxy => GalaxyScaleFactor,
        _ => 1.0f,
    };

    public void Dispose()
    {
        DisposePlanetLayerCache();
        DisposeShowcaseRenderResources();
        _unitIdleAnimator.ClearAll();
        UnitFigureMeshBuilder.DisposeAll();
        _spaceAnchorRingMaterial?.Dispose();
        _spaceAnchorRingMaterial = null;
        _wildlifeController.Dispose();
        _resourceLandmarkController.Dispose();
        _propLodController.Dispose();
        _alienAtmosphere.Dispose();
        _alienWonderAnimator.Dispose();
        _dayNightWeather.Dispose();
        _cityRenderer.Dispose();
        _models.Dispose();
        _badges2D.Dispose();
    }

    private void ApplyPresentationVisibility()
    {
        bool is3D = !_isSymbolic2DMode;
        bool is2D = _isSymbolic2DMode;

        if (_planetTerrain3DRoot is not null) _planetTerrain3DRoot.Visible = is3D;
        if (_planetWater3DRoot is not null) _planetWater3DRoot.Visible = is3D;
        if (_planetRiver3DMesh is not null) _planetRiver3DMesh.Visible = is3D;
        if (_planetCoastGlowMesh is not null) _planetCoastGlowMesh.Visible = is3D && !_visualSkin.UseOrganicPlanetTerrain;
        if (_planetBiomeEmissiveMesh is not null) _planetBiomeEmissiveMesh.Visible = is3D;
        if (_planetPropModels is not null) _planetPropModels.Visible = is3D;
        if (_planetWildlifeRoot is not null) _planetWildlifeRoot.Visible = is3D;
        if (_planetLivingResourcesRoot is not null) _planetLivingResourcesRoot.Visible = is3D;
        if (_planetWondersRoot is not null) _planetWondersRoot.Visible = is3D;
        if (_planetAlienAtmosphereRoot is not null) _planetAlienAtmosphereRoot.Visible = is3D;
        if (_planetBorder3DMesh is not null) _planetBorder3DMesh.Visible = is3D;
        if (_planetCrossingBeaconsMesh is not null) _planetCrossingBeaconsMesh.Visible = is3D;
        if (_planetFog3DMistMesh is not null) _planetFog3DMistMesh.Visible = is3D && _isFogEnabled;
        if (_planetEntitiesMesh is not null) _planetEntitiesMesh.Visible = is3D;
        if (_planetResourcePropsMesh is not null) _planetResourcePropsMesh.Visible = is3D;
        if (_planetResourceEmissiveMesh is not null) _planetResourceEmissiveMesh.Visible = is3D;
        if (_planetDynamicModels is not null) _planetDynamicModels.Visible = is3D;
        if (_planetGrid3DLines is not null) _planetGrid3DLines.Visible = is3D && _isGridVisible;

        if (_planetTerrain2DMesh is not null) _planetTerrain2DMesh.Visible = is2D;
        if (_planetTerrain2DOverlayMesh is not null) _planetTerrain2DOverlayMesh.Visible = is2D;
        if (_planetRiver2DMesh is not null) _planetRiver2DMesh.Visible = is2D;
        if (_planet2DTerrainDecals is not null) _planet2DTerrainDecals.Visible = is2D;
        if (_planetBorder2DMesh is not null) _planetBorder2DMesh.Visible = is2D;
        if (_planetFog2DMistMesh is not null) _planetFog2DMistMesh.Visible = is2D && _isFogEnabled;
        if (_planet2DDynamicBadges is not null) _planet2DDynamicBadges.Visible = is2D;
        if (_planetGrid2DLines is not null) _planetGrid2DLines.Visible = is2D && _isGridVisible;

        if (_starSystemGridLines is not null) _starSystemGridLines.Visible = _isGridVisible;
        if (_starSystemOrbitRingsMesh is not null) _starSystemOrbitRingsMesh.Visible = _isOrbitsVisible;
        if (_starSystem3DModels is not null) _starSystem3DModels.Visible = is3D;
        if (_starSystem2DBadges is not null) _starSystem2DBadges.Visible = is2D;

        if (_galaxyGridLines is not null) _galaxyGridLines.Visible = _isGridVisible;
        if (_galaxy3DModels is not null) _galaxy3DModels.Visible = is3D;
        if (_galaxy2DBadges is not null) _galaxy2DBadges.Visible = is2D;

        _cityRenderer.ApplyPresentationVisibility(_isGridVisible, _isSymbolic2DMode);
        _dayNightWeather.ApplyPresentationVisibility(_isSymbolic2DMode);
    }
}
