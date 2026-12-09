using System.Globalization;
using System.Text;
using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum LedgerTab
{
    Overview = 0,
    Economy = 1,
    Sites = 2,
    Borders = 3,
    Diplomacy = 4,
    Trees = 5,
    Rankings = 6,
}

internal readonly record struct EconomySnapshot(
    ResourceYield Stockpile,
    ResourceYield YieldPerTurn);

internal readonly record struct LedgerEntry(
    string Category,
    string Item,
    string Location,
    string Status,
    string? ProgressionNodeId = null,
    ProgressionNodeStatus? NodeStatus = null);

internal sealed class WorldMapSceneBuilder : IDisposable
{
    public const float PlanetHexRadius = 1.0f;
    public const float SpaceHexRadius = 1.15f;
    private const int PlanetWrapMarginCols = 12;
    private const int PlanetPolarApronRows = 4;
    private const int SpaceNebulaApronMargin = 5;

    private static readonly Color CivilizationBorderColor = Color.FromHtml("#06D6F2");
    private static readonly Color CivilizationBorderSideColor = Color.FromHtml("#0891B2");
    private static readonly Color CivilizationBorder2DGlowColor = new(0.10f, 0.68f, 0.84f, 0.48f);
    private static readonly Color CivilizationBorder2DCoreColor = new(0.45f, 0.97f, 1.00f, 0.98f);
    private static readonly Color PassageBeaconColor = new(0.24f, 0.98f, 0.82f);
    private static readonly TerrainKind[] AllTerrains = Enum.GetValues<TerrainKind>();

    private readonly CivitasModelLibrary _models = new();
    private readonly Symbolic2DBadgeLibrary _badges2D = new();
    private readonly CityMapSceneRenderer _cityRenderer = new();
    private readonly DayNightWeatherController _dayNightWeather = new();
    private readonly SpaceVisualsAnimator _spaceAnimator = new();
    private HexCoord? _activeCityPlanetCoord;

    private bool _isGridVisible;
    private bool _isFogEnabled = true;
    private bool _isSymbolic2DMode;
    private VisualSkin3DProfile _visualSkin = CivitasVisualSkinCatalog.OrganicAtlas;

    private MeshInstance3D? _planetTerrain3DMesh;
    private MeshInstance3D? _planetWater3DMesh;
    private MeshInstance3D? _planetCoastGlowMesh;
    private MeshInstance3D? _planetBiomeEmissiveMesh;
    private Node3D? _planetPropModels;
    private MeshInstance3D? _planetBorder3DMesh;
    private MeshInstance3D? _planetCrossingBeaconsMesh;
    private MeshInstance3D? _planetGrid3DLines;
    private MeshInstance3D? _planetFog3DCloudsMesh;
    private MeshInstance3D? _planetFog3DMistMesh;
    private MeshInstance3D? _planetEntitiesMesh;
    private MeshInstance3D? _planetResourceEmissiveMesh;
    private Node3D? _planetDynamicModels;

    private MeshInstance3D? _planetTerrain2DMesh;
    private Node3D? _planet2DTerrainDecals;
    private MeshInstance3D? _planetBorder2DMesh;
    private MeshInstance3D? _planetGrid2DLines;
    private MeshInstance3D? _planetFog2DCloudsMesh;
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
    private MeshInstance3D? _galaxyHyperlanesMesh;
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
    private MeshInstance3D? _planetPathPreviewMesh;
    private ArrayMesh? _pathPreviewMesh;
    private StandardMaterial3D? _pathPreviewMaterial;
    private StandardMaterial3D? _spacePathPreviewMaterial;

    public VisualSkin3DId ActiveVisualSkin => _visualSkin.Id;

    public DayNightWeatherController DayNightWeather => _dayNightWeather;

    public void CycleTimeOfDay()
    {
        _dayNightWeather.CycleMode();
    }

    public void UpdateDayNightAndWeather(
        double deltaSeconds,
        MapScale activeScale,
        DirectionalLight3D? sunLight,
        DirectionalLight3D? fillLight,
        Godot.Environment? worldEnvironment)
    {
        _dayNightWeather.Update(deltaSeconds, activeScale, _visualSkin, sunLight, fillLight, worldEnvironment, _cityRenderer);
    }

    public void UpdateSpaceVisuals(double deltaSeconds, double elapsedSeconds, MapScale activeScale)
    {
        _spaceAnimator.Update(deltaSeconds, elapsedSeconds, activeScale);
    }

    public void SetVisualSkin(VisualSkin3DId skinId)
    {
        _visualSkin = CivitasVisualSkinCatalog.GetProfile(skinId);
        _cityRenderer.SetVisualSkin(_visualSkin);
    }

    public HexMapDimensions PlanetDimensions { get; } = new(40, 28, wrapsEastWest: true);
    public HexMapDimensions StarSystemDimensions { get; } = new(24, 24, wrapsEastWest: false);
    public HexMapDimensions GalaxyDimensions { get; } = new(32, 24, wrapsEastWest: false);
    public bool IsFogEnabled => _isFogEnabled;
    public float PlanetWrapPeriodX =>
        PlanetDimensions.WrapsEastWest ? PlanetDimensions.Width * MathF.Sqrt(3.0f) * PlanetHexRadius : 0.0f;

    public WorldSeed ActiveSeed { get; private set; }
    public VisualSkin2DId Active2DSkin => _badges2D.ActiveSkin;
    public MultiScaleCampaignSession Campaign { get; private set; } = null!;
    public PlanetMap PlanetMap => Campaign.ActivePlanetMap;
    public StarSystemMap StarSystemMap => Campaign.ActiveStarSystemSession.Map;
    public GalaxyMap GalaxyMap => Campaign.GalaxySession.Map;
    public BorderGrid PlanetBorderGrid => Campaign.ActivePlanetSession.BorderGrid;
    public PlanetTurnSession Session => Campaign.ActivePlanetSession;
    public StarSystemTurnSession StarSystemSession => Campaign.ActiveStarSystemSession;
    public GalaxyTurnSession GalaxySession => Campaign.GalaxySession;

    public HexCoord SettlerStartCoord => PlanetMap.StartingSettlerCoord;
    public HexCoord? CrossingCoord => PlanetMap.SampleCrossingCoord;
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

    public WorldMapSceneBuilder(WorldSeed? initialSeed = null)
    {
        Regenerate(initialSeed ?? WorldSeed.Default);
    }

    public void Regenerate(WorldSeed seed)
    {
        ActiveSeed = seed;
        _activeCityPlanetCoord = null;
        var initialStockpile = new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40);
        Campaign = new MultiScaleCampaignSession(
            seed,
            PlanetDimensions,
            StarSystemDimensions,
            GalaxyDimensions,
            initialStockpile,
            rivalCount: 2);

        // Survey a generous starting continent slice (radius 4 Explored, inner radius 2 Visible around Settler).
        Campaign.HomePlanetSession.Fog.RevealRadius(Campaign.HomePlanetMap.StartingSettlerCoord, 4);
        Campaign.HomePlanetSession.Fog.DimVisibleToExplored();
        Campaign.HomePlanetSession.Fog.RevealRadius(Campaign.HomePlanetMap.StartingSettlerCoord, PlanetTurnSession.SettlerVisionRadius);
    }

    public void AdvanceTurn()
    {
        Campaign.EndTurn();
    }

    public Node3D BuildPlanetLayer(HexCoord? selectedCoord = null, bool isSettlerSelected = false, int? selectedUnitId = null)
    {
        var layer = new Node3D { Name = "PlanetLayer" };

        using var terrain3DSurface = new SurfaceTool();
        terrain3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var water3DSurface = new SurfaceTool();
        water3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var biomeEmissiveSurface = new SurfaceTool();
        biomeEmissiveSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var coastGlowSurface = new SurfaceTool();
        coastGlowSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var terrain2DSurface = new SurfaceTool();
        terrain2DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var line3DSurface = new SurfaceTool();
        line3DSurface.Begin(Mesh.PrimitiveType.Lines);

        using var line2DSurface = new SurfaceTool();
        line2DSurface.Begin(Mesh.PrimitiveType.Lines);

        using var border3DSurface = new SurfaceTool();
        border3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var border2DSurface = new SurfaceTool();
        border2DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var beaconSurface = new SurfaceTool();
        beaconSurface.Begin(Mesh.PrimitiveType.Triangles);

        var propModels = new Node3D { Name = "PlanetPropModels" };
        var terrain2DDecals = new Node3D { Name = "Planet2DTerrainDecals" };

        const float seamlessRadius = PlanetHexRadius * 1.006f;
        float wrapPeriodX = PlanetDimensions.Width * MathF.Sqrt(3.0f) * PlanetHexRadius;
        Span<float> neighborHeights = stackalloc float[6];
        Span<TerrainKind> neighborTerrains = stackalloc TerrainKind[6];

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -PlanetWrapMarginCols; col < PlanetDimensions.Width + PlanetWrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapOffsetColumn(col);
                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                TerrainKind terrain = Session.GetTerrain(canonicalCol, row);
                (float height, _, Color topCol, Color bevelCol, Color skirtCol) = GetTerrainStyle(terrain);
                Color map2DColor = GetTerrain2DColor(terrain);

                for (int d = 0; d < 6; d++)
                {
                    HexDirection dir = (HexDirection)d;
                    if (PlanetDimensions.TryResolveNeighbor(canonicalCoord, dir, out HexCoord neighborCanonical))
                    {
                        (int nCol, int nRow) = neighborCanonical.ToOffset();
                        TerrainKind nTerrain = Session.GetTerrain(nCol, nRow);
                        neighborTerrains[d] = nTerrain;
                        neighborHeights[d] = GetTerrainStyle(nTerrain).Height;
                    }
                    else
                    {
                        neighborTerrains[d] = terrain;
                        neighborHeights[d] = height;
                    }
                }

                int seed = (canonicalCol * 73856093) ^ (row * 19349663);

                if (_visualSkin.UseOrganicPlanetTerrain)
                {
                    HexMeshBuilder.AddOrganicPlanetHexTile(
                        terrain3DSurface,
                        water3DSurface,
                        coastGlowSurface,
                        center,
                        seamlessRadius,
                        terrain,
                        neighborTerrains,
                        neighborHeights,
                        height,
                        topCol,
                        bevelCol,
                        skirtCol,
                        _visualSkin,
                        wrapPeriodX,
                        seed);
                }
                else
                {
                    // Tactile Diorama seamless 3D terrain & coastal rim
                    if (terrain.IsWaterTerrain())
                    {
                        float shallowAlpha = terrain == TerrainKind.CoralReef
                            ? 0.82f
                            : terrain == TerrainKind.Coast
                                ? 0.56f
                                : 0.08f;
                        HexMeshBuilder.AddSeamlessHexTile(
                            water3DSurface,
                            center,
                            seamlessRadius,
                            height,
                            neighborHeights,
                            topCol with { A = shallowAlpha },
                            bevelCol with { A = shallowAlpha },
                            skirtCol with { A = shallowAlpha },
                            seed);
                    }
                    else
                    {
                        HexMeshBuilder.AddSeamlessHexTile(
                            terrain3DSurface,
                            center,
                            seamlessRadius,
                            height,
                            neighborHeights,
                            topCol,
                            bevelCol,
                            skirtCol,
                            seed);
                    }

                    if (terrain is TerrainKind.Coast or TerrainKind.CoralReef)
                    {
                        AddCoastShorelineRims(coastGlowSurface, canonicalCoord, center, height);
                    }
                }

                HexMeshBuilder.AddFlat2DHexTile(
                    terrain2DSurface,
                    center,
                    PlanetHexRadius,
                    y: 0.04f,
                    map2DColor,
                    seed);

                // Whisper-thin hex grid outlines (toggleable with G) for both 3D and 2D
                Color gridColor3D = terrain.IsWaterTerrain()
                    ? (_visualSkin.UseOrganicPlanetTerrain ? new Color(0.24f, 0.66f, 0.94f, 0.36f) : new Color(0.32f, 0.72f, 0.90f, 0.32f))
                    : (_visualSkin.UseOrganicPlanetTerrain ? new Color(0.06f, 0.16f, 0.08f, 0.36f) : new Color(0.10f, 0.22f, 0.10f, 0.30f));
                HexMeshBuilder.AddHexOutline(line3DSurface, center, PlanetHexRadius * 0.998f, height + 0.020f, gridColor3D);

                Color gridColor2D = terrain.IsWaterTerrain()
                    ? new Color(0.08f, 0.28f, 0.40f, 0.34f)
                    : new Color(0.12f, 0.22f, 0.16f, 0.32f);
                HexMeshBuilder.AddHexOutline(line2DSurface, center, PlanetHexRadius * 0.998f, 0.062f, gridColor2D);

                // High-craft PBR .glb terrain features, playful 3D biome props, and subtle flat 2D terrain decals
                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);
                Vector3 tileTop = new(center.X, height, center.Z);
                if (terrain == TerrainKind.Forest)
                {
                    HexEdgeMask borderMask = borderState.IsBorderTile
                        ? PlanetBorderGrid.GetConnectionMask(canonicalCoord)
                        : HexEdgeMask.None;
                    AddForestFeature(terrain3DSurface, propModels, tileTop, col, row, seed, borderState.IsBorderTile, borderMask);
                }
                else if (terrain == TerrainKind.Hills)
                {
                    HexMeshBuilder.AddHillsMounds(terrain3DSurface, tileTop, seed);
                }
                else if (terrain == TerrainKind.Mountain)
                {
                    AddMountainFeature(terrain3DSurface, propModels, tileTop, col, row, seed);
                }
                else
                {
                    BiomePropMeshBuilder.AddBiomeProps(
                        terrain3DSurface,
                        biomeEmissiveSurface,
                        terrain,
                        tileTop,
                        seed,
                        leaveCenterClear: borderState.IsBorderTile);
                }

                if (Symbolic2DBadgeLibrary.ToTerrainDecalBadgeKind(terrain) is { } decalKind)
                {
                    TryAdd2DTerrainDecal(terrain2DDecals, decalKind, $"Decal_{terrain}_{col}_{row}", center);
                }

                // Tile-owned cyan civilization border line running THROUGH THE CENTER of BorderTileKind tiles
                if (borderState.IsBorderTile)
                {
                    HexEdgeMask connections = PlanetBorderGrid.GetConnectionMask(canonicalCoord);
                    if (borderState.IsCrossing)
                    {
                        AddBorderCrossingOverlay(
                            border3DSurface,
                            terrain3DSurface,
                            beaconSurface,
                            propModels,
                            canonicalCoord,
                            center,
                            height,
                            connections,
                            col);

                        Add2DCivilizationBorderCrossingStubs(border2DSurface, center, connections);
                    }
                    else
                    {
                        AddCivilizationBorderLine(
                            border3DSurface,
                            canonicalCoord,
                            center,
                            height,
                            borderState.Kind,
                            connections);

                        Add2DCivilizationBorderLine(border2DSurface, center, connections);
                    }
                }
            }
        }

        // Road corridor leading through the generated BorderCrossing / Jump Gate tile (3D mode)
        AddRoadCorridor(terrain3DSurface);

        _planetTerrain3DMesh = CreateMeshNode("PlanetTerrain", terrain3DSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(roughness: _visualSkin.UseOrganicPlanetTerrain ? 0.76f : 0.80f));
        layer.AddChild(_planetTerrain3DMesh);

        _planetWater3DMesh = CreateMeshNode(
            "PlanetWater",
            water3DSurface.Commit(),
            WaterShaderFactory.CreatePlanetWaterMaterial(_visualSkin, wrapPeriodX));
        layer.AddChild(_planetWater3DMesh);

        _planetCoastGlowMesh = CreateMeshNode(
            "PlanetCoastGlow",
            coastGlowSurface.Commit(),
            WaterShaderFactory.CreatePlanetSurfFoamMaterial(_visualSkin, wrapPeriodX));
        layer.AddChild(_planetCoastGlowMesh);

        _planetBiomeEmissiveMesh = CreateMeshNode(
            "PlanetBiomeEmissiveProps",
            biomeEmissiveSurface.Commit(),
            WaterShaderFactory.CreateVertexEmissiveMaterial(1.55f));
        layer.AddChild(_planetBiomeEmissiveMesh);

        _planetPropModels = propModels;
        layer.AddChild(_planetPropModels);

        _planetGrid3DLines = CreateMeshNode(
            "PlanetGridLines",
            line3DSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_planetGrid3DLines);

        StandardMaterial3D borderMat = HexMeshBuilder.CreateVertexColorMaterial(
            unshaded: true,
            roughness: 0.24f,
            emissionEnergy: _visualSkin.BorderGlowEnergy * 0.50f);
        borderMat.Emission = CivilizationBorderColor;
        _planetBorder3DMesh = CreateMeshNode("PlanetBorderLines", border3DSurface.Commit(), borderMat);
        layer.AddChild(_planetBorder3DMesh);

        var beaconMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = PassageBeaconColor,
            EmissionEnergyMultiplier = 1.80f,
        };
        _planetCrossingBeaconsMesh = CreateMeshNode("PlanetCrossingBeacons", beaconSurface.Commit(), beaconMat);
        layer.AddChild(_planetCrossingBeaconsMesh);

        // 2D Strategic Cartography layer (Art-Bible 3b)
        _planetTerrain2DMesh = CreateMeshNode(
            "PlanetTerrain2D",
            terrain2DSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true));
        layer.AddChild(_planetTerrain2DMesh);

        _planet2DTerrainDecals = terrain2DDecals;
        layer.AddChild(_planet2DTerrainDecals);

        _planetGrid2DLines = CreateMeshNode(
            "PlanetGrid2DLines",
            line2DSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_planetGrid2DLines);

        _planetBorder2DMesh = CreateMeshNode(
            "PlanetBorder2DLines",
            border2DSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.35f));
        layer.AddChild(_planetBorder2DMesh);

        _planetEntitiesMesh = CreateMeshNode(
            "PlanetUnitsAndSettlements",
            new ArrayMesh(),
            HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.72f));
        layer.AddChild(_planetEntitiesMesh);

        _planetResourceEmissiveMesh = CreateMeshNode(
            "PlanetResourceEmissives",
            new ArrayMesh(),
            WaterShaderFactory.CreateVertexEmissiveMaterial(1.38f));
        layer.AddChild(_planetResourceEmissiveMesh);

        _planetDynamicModels = new Node3D { Name = "PlanetDynamicModels" };
        layer.AddChild(_planetDynamicModels);

        _planet2DDynamicBadges = new Node3D { Name = "Planet2DDynamicBadges" };
        layer.AddChild(_planet2DDynamicBadges);

        _planetHighlightsMesh = CreateMeshNode(
            "PlanetUnitHighlights",
            new ArrayMesh(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.50f));
        layer.AddChild(_planetHighlightsMesh);

        _selectionRingMaterial = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.85f);
        _selectionRingMesh = new ArrayMesh();
        _planetSelectionRingMesh = CreateMeshNode(
            "PlanetSelectionRing",
            _selectionRingMesh,
            _selectionRingMaterial);
        layer.AddChild(_planetSelectionRingMesh);

        _pathPreviewMaterial = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.65f);
        _pathPreviewMesh = new ArrayMesh();
        _planetPathPreviewMesh = CreateMeshNode(
            "PlanetPathPreview",
            _pathPreviewMesh,
            _pathPreviewMaterial);
        _planetPathPreviewMesh.Visible = false;
        layer.AddChild(_planetPathPreviewMesh);

        _planetFog3DCloudsMesh = CreateMeshNode("PlanetFogClouds", new ArrayMesh(), CreateSolidCloudMaterial());
        layer.AddChild(_planetFog3DCloudsMesh);

        _planetFog3DMistMesh = CreateMeshNode("PlanetFogMist", new ArrayMesh(), CreateFogMaterial());
        layer.AddChild(_planetFog3DMistMesh);

        _planetFog2DCloudsMesh = CreateMeshNode("PlanetFog2DClouds", new ArrayMesh(), Create2DCloudMaterial());
        layer.AddChild(_planetFog2DCloudsMesh);

        _planetFog2DMistMesh = CreateMeshNode("PlanetFog2DMist", new ArrayMesh(), CreateFogMaterial());
        layer.AddChild(_planetFog2DMistMesh);

        _dayNightWeather.AttachPlanetRoots(layer);

        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedUnitId);
        ApplyPresentationVisibility();

        return layer;
    }

    public void RefreshPlanetBorders()
    {
        if (_planetBorder3DMesh is null || _planetBorder2DMesh is null)
        {
            return;
        }

        using var border3DSurface = new SurfaceTool();
        border3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var border2DSurface = new SurfaceTool();
        border2DSurface.Begin(Mesh.PrimitiveType.Triangles);

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -PlanetWrapMarginCols; col < PlanetDimensions.Width + PlanetWrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapOffsetColumn(col);
                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                float height = GetTerrainStyle(Session.GetTerrain(canonicalCol, row)).Height;
                HexEdgeMask connections = PlanetBorderGrid.GetConnectionMask(canonicalCoord);

                if (borderState.IsCrossing)
                {
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (!connections.HasEdge(dir))
                        {
                            continue;
                        }

                        float edgeY = GetSharedBorderEdgeHeight(canonicalCoord, dir, height);
                        Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
                        Vector3 stubStart = center.Lerp(edgeMid, 0.56f);
                        float stubY = Mathf.Lerp(height + 0.025f, edgeY, 0.56f);
                        HexMeshBuilder.AddRibbonSegment(
                            border3DSurface,
                            new Vector3(stubStart.X, stubY, stubStart.Z),
                            new Vector3(edgeMid.X, edgeY, edgeMid.Z),
                            0.068f,
                            0.030f,
                            CivilizationBorderColor,
                            CivilizationBorderSideColor);
                    }

                    Add2DCivilizationBorderCrossingStubs(border2DSurface, center, connections);
                }
                else
                {
                    AddCivilizationBorderLine(border3DSurface, canonicalCoord, center, height, borderState.Kind, connections);
                    Add2DCivilizationBorderLine(border2DSurface, center, connections);
                }
            }
        }

        _planetBorder3DMesh.Mesh = border3DSurface.Commit();
        _planetBorder2DMesh.Mesh = border2DSurface.Commit();
    }

    public void RefreshPlanetDynamicVisuals(HexCoord? selectedCoord, bool isSettlerSelected = false, int? selectedUnitId = null)
    {
        if (_planetFog3DCloudsMesh is null ||
            _planetFog3DMistMesh is null ||
            _planetFog2DCloudsMesh is null ||
            _planetFog2DMistMesh is null ||
            _planetEntitiesMesh is null ||
            _planetHighlightsMesh is null)
        {
            return;
        }

        using var cloud3DSurface = new SurfaceTool();
        cloud3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var mist3DSurface = new SurfaceTool();
        mist3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var cloud2DSurface = new SurfaceTool();
        cloud2DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var mist2DSurface = new SurfaceTool();
        mist2DSurface.Begin(Mesh.PrimitiveType.Triangles);

        Span<bool> edgeTouchesRevealed = stackalloc bool[6];
        Span<float> edgeRevealedHeights = stackalloc float[6];

        for (int row = -PlanetPolarApronRows; row < PlanetDimensions.Height + PlanetPolarApronRows; row++)
        {
            for (int col = -PlanetWrapMarginCols; col < PlanetDimensions.Width + PlanetWrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapOffsetColumn(col);
                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                int seed = (canonicalCol * 486187739) ^ (row * 1610612741);

                bool isInPolarBounds = row >= 0 && row < PlanetDimensions.Height;
                if (isInPolarBounds)
                {
                    VisibilityState vis = GetVisualVisibility(Session.Fog, canonicalCol, row);
                    if (vis == VisibilityState.Visible)
                    {
                        continue;
                    }

                    float terrainHeight = GetTerrainStyle(Session.GetTerrain(canonicalCol, row)).Height;
                    if (vis == VisibilityState.Explored)
                    {
                        HexMeshBuilder.AddExploredMistTile(mist3DSurface, center, PlanetHexRadius, terrainHeight);
                        HexMeshBuilder.AddExploredMistTile(mist2DSurface, center, PlanetHexRadius, 0.04f);
                        continue;
                    }
                }

                // Unexplored tile or Polar Cloud Apron: compute neighbor reveal boundary for soft feathering
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                for (int d = 0; d < 6; d++)
                {
                    HexDirection dir = (HexDirection)d;
                    HexCoord nVisual = visualCoord.Neighbor(dir);
                    (int nVisCol, int nVisRow) = nVisual.ToOffset();
                    if (nVisRow >= 0 && nVisRow < PlanetDimensions.Height)
                    {
                        int nCanonCol = PlanetDimensions.WrapOffsetColumn(nVisCol);
                        VisibilityState nVis = GetVisualVisibility(Session.Fog, nCanonCol, nVisRow);
                        if (nVis != VisibilityState.Unexplored)
                        {
                            edgeTouchesRevealed[d] = true;
                            edgeRevealedHeights[d] = GetTerrainStyle(Session.GetTerrain(nCanonCol, nVisRow)).Height;
                            continue;
                        }
                    }

                    edgeTouchesRevealed[d] = false;
                    edgeRevealedHeights[d] = 0.0f;
                }

                _ = canonicalCoord;
                HexMeshBuilder.AddSeamlessCloudFogTile(
                    cloud3DSurface,
                    mist3DSurface,
                    center,
                    PlanetHexRadius,
                    edgeTouchesRevealed,
                    edgeRevealedHeights,
                    seed,
                    _visualSkin);

                HexMeshBuilder.AddFlat2DCloudFogTile(
                    cloud2DSurface,
                    center,
                    PlanetHexRadius,
                    y: 0.85f,
                    edgeTouchesRevealed,
                    seed);
            }
        }

        _planetFog3DCloudsMesh.Mesh = cloud3DSurface.Commit();
        _planetFog3DMistMesh.Mesh = mist3DSurface.Commit();
        _planetFog2DCloudsMesh.Mesh = cloud2DSurface.Commit();
        _planetFog2DMistMesh.Mesh = mist2DSurface.Commit();

        ClearNodeChildren(_planetDynamicModels);
        ClearNodeChildren(_planet2DDynamicBadges);

        using var entityShaded = new SurfaceTool();
        entityShaded.Begin(Mesh.PrimitiveType.Triangles);

        using var entityEmissive = new SurfaceTool();
        entityEmissive.Begin(Mesh.PrimitiveType.Triangles);

        using var resourceEmissive = new SurfaceTool();
        resourceEmissive.Begin(Mesh.PrimitiveType.Triangles);

        using var selectionSurface = new SurfaceTool();
        selectionSurface.Begin(Mesh.PrimitiveType.Triangles);

        var occupiedCenterCoords = new HashSet<HexCoord>();

        RenderConstructedPlanetRoads(entityShaded);

        var unitCountAtCoord = new Dictionary<HexCoord, int>();
        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            bool isPlayerUnit = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
            if (!isPlayerUnit &&
                _isFogEnabled &&
                (!Session.Fog.TryGetVisibility(unit.Position, out VisibilityState unitVis) ||
                 unitVis != VisibilityState.Visible ||
                 unit.IsStealthed))
            {
                continue;
            }

            unitCountAtCoord[unit.Position] = unitCountAtCoord.GetValueOrDefault(unit.Position) + 1;
        }

        var unitStackCursor = new Dictionary<HexCoord, int>();
        PlanetaryUnitState? activeSelectedUnit = null;

        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            bool isPlayerUnit = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
            if (!isPlayerUnit &&
                _isFogEnabled &&
                (!Session.Fog.TryGetVisibility(unit.Position, out VisibilityState unitVis) ||
                 unitVis != VisibilityState.Visible ||
                 unit.IsStealthed))
            {
                continue;
            }

            int totalAtCoord = unitCountAtCoord.GetValueOrDefault(unit.Position, 1);
            int stackIdx = unitStackCursor.GetValueOrDefault(unit.Position);
            unitStackCursor[unit.Position] = stackIdx + 1;

            Vector3 stackOffset = Vector3.Zero;
            if (totalAtCoord > 1)
            {
                float angle = 0.40f + (stackIdx * (MathF.Tau / totalAtCoord));
                stackOffset = new Vector3(MathF.Cos(angle) * 0.34f, 0.0f, MathF.Sin(angle) * 0.34f);
            }

            occupiedCenterCoords.Add(unit.Position);

            foreach (HexCoord visualPos in EnumerateWrappedPlanetCoords(unit.Position))
            {
                Vector3 unit3DPos = GetTileTopPosition3D(visualPos) + stackOffset;
                if (isPlayerUnit && unit.Kind == UnitKind.Settler)
                {
                    if (!TryAddDynamicModel(CivitasModelKind.SettlerWagon, $"SettlerWagon_{unit.Id}_{visualPos.Q}_{visualPos.R}", unit3DPos, yawRadians: -0.22f))
                    {
                        HexMeshBuilder.AddSettlerWagon(entityShaded, entityEmissive, unit3DPos);
                    }
                }
                else
                {
                    AddSpecializedUnitMarker3D(entityShaded, entityEmissive, unit, unit3DPos, isPlayerUnit);
                }

                if (unit.IsFortified)
                {
                    HexMeshBuilder.AddFlatRing(
                        entityEmissive,
                        new Vector3(unit3DPos.X, unit3DPos.Y + 0.022f, unit3DPos.Z),
                        0.28f,
                        0.36f,
                        unit3DPos.Y + 0.022f,
                        6,
                        new Color(0.96f, 0.78f, 0.30f, 0.85f));
                }

                if (unit.IsStealthed)
                {
                    HexMeshBuilder.AddFlatRing(
                        entityEmissive,
                        new Vector3(unit3DPos.X, unit3DPos.Y + 0.024f, unit3DPos.Z),
                        0.22f,
                        0.30f,
                        unit3DPos.Y + 0.024f,
                        16,
                        new Color(0.68f, 0.44f, 0.98f, 0.78f));
                }

                Vector3 badgePos = HexGridLayout.GetHexCenter(visualPos, PlanetHexRadius, 0.64f) + stackOffset;
                float badgeSize = totalAtCoord > 1 ? 0.0048f : 0.0064f;
                Color? rivalColor = !isPlayerUnit ? new Color(0.96f, 0.34f, 0.28f) : null;
                AddPlanet2DBadge(
                    Symbolic2DBadgeLibrary.ToUnitBadgeKind(unit.Kind),
                    $"BadgeUnit_{unit.Id}_{visualPos.Q}_{visualPos.R}",
                    badgePos,
                    pixelSize: badgeSize,
                    renderPriority: 9,
                    factionColor: rivalColor,
                    isStealthed: unit.IsStealthed);
            }

            if (isPlayerUnit &&
                ((selectedUnitId.HasValue && unit.Id == selectedUnitId.Value) ||
                 (!selectedUnitId.HasValue && isSettlerSelected && unit.Kind == UnitKind.Settler && unit.Position == Session.Settler.Position)))
            {
                activeSelectedUnit = unit;
            }
        }

        if (activeSelectedUnit is not null && activeSelectedUnit.MovementPoints > 0)
        {
            var validMoveColor = new Color(0.18f, 0.90f, 1.00f, 0.56f);
            foreach (HexCoord moveTarget in Session.GetValidMoveTargets(activeSelectedUnit.Id))
            {
                foreach (HexCoord visualTarget in EnumerateWrappedPlanetCoords(moveTarget))
                {
                    Vector3 targetPos = GetActiveTileTopPosition(visualTarget);
                    HexMeshBuilder.AddHexHighlightRing(
                        entityEmissive,
                        targetPos,
                        PlanetHexRadius * 0.90f,
                        PlanetHexRadius * 0.83f,
                        targetPos.Y + 0.022f,
                        validMoveColor);
                }
            }
        }

        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            int col = tileIndex % PlanetDimensions.Width;
            int row = tileIndex / PlanetDimensions.Width;
            HexCoord canonCoord = HexCoord.FromOffset(col, row);
            occupiedCenterCoords.Add(canonCoord);

            foreach (HexCoord visualCoord in EnumerateWrappedPlanetCoords(canonCoord))
            {
                Vector3 siteTop = GetTileTopPosition3D(visualCoord);
                Vector3 badgePos = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius, 0.64f);

                if (stage == SettlementStage.PioneerCamp)
                {
                    string nodeName = string.Create(CultureInfo.InvariantCulture, $"PioneerCamp_{visualCoord.Q}_{visualCoord.R}");
                    if (!TryAddDynamicModel(CivitasModelKind.PioneerCamp, nodeName, siteTop))
                    {
                        HexMeshBuilder.AddPioneerCamp(entityShaded, entityEmissive, siteTop);
                    }

                    AddPlanet2DBadge(SymbolicBadgeKind.PioneerCamp, $"BadgeCamp_{visualCoord.Q}_{visualCoord.R}", badgePos, pixelSize: 0.0066f, renderPriority: 8);
                }
                else if (stage == SettlementStage.City)
                {
                    string nodeName = string.Create(CultureInfo.InvariantCulture, $"AncientCity_{visualCoord.Q}_{visualCoord.R}");
                    if (!TryAddDynamicModel(CivitasModelKind.AncientCity, nodeName, siteTop))
                    {
                        HexMeshBuilder.AddCity(entityShaded, entityEmissive, siteTop);
                    }

                    AddPlanet2DBadge(SymbolicBadgeKind.AncientCity, $"BadgeCity_{visualCoord.Q}_{visualCoord.R}", badgePos, pixelSize: 0.0070f, renderPriority: 8);
                }
            }
        }

        IReadOnlyList<SpecializedSiteState> visibleSites = _isFogEnabled
            ? Session.Sites.GetSitesVisibleTo(
                PlanetTurnSession.PlayerCivilizationId,
                Session.Fog,
                Session.HasPlayerCounterIntelligence)
            : Session.Sites.AllSites;
        foreach (SpecializedSiteState site in visibleSites)
        {
            occupiedCenterCoords.Add(site.Position);
            SymbolicBadgeKind badgeKind = Symbolic2DBadgeLibrary.ToSpecializedSiteBadgeKind(site.Kind);
            float badgeSize = site.Kind == SpecializedSiteKind.LargeCity ? 0.0072f : 0.0066f;

            foreach (HexCoord visualCoord in EnumerateWrappedPlanetCoords(site.Position))
            {
                Vector3 siteTop = GetTileTopPosition3D(visualCoord);
                Vector3 badgePos = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius, 0.64f);
                HexMeshBuilder.AddSpecializedSite(entityShaded, entityEmissive, siteTop, site.Kind);
                AddPlanet2DBadge(
                    badgeKind,
                    string.Create(CultureInfo.InvariantCulture, $"BadgeSite_{site.Id}_{visualCoord.Q}_{visualCoord.R}"),
                    badgePos,
                    pixelSize: badgeSize,
                    renderPriority: 8);
            }
        }

        RenderRevealedRivalEntities(entityShaded, entityEmissive, occupiedCenterCoords);

        // Border Crossing 2D medallions and revealed Resource Deposit 2D sub-badges
        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -PlanetWrapMarginCols; col < PlanetDimensions.Width + PlanetWrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapOffsetColumn(col);
                if (GetVisualVisibility(Session.Fog, canonicalCol, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);

                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);
                if (borderState.IsCrossing)
                {
                    occupiedCenterCoords.Add(canonicalCoord);
                    AddPlanet2DBadge(
                        SymbolicBadgeKind.BorderCrossing,
                        string.Create(CultureInfo.InvariantCulture, $"BadgeCrossing_{col}_{row}"),
                        new Vector3(center.X, 0.64f, center.Z),
                        pixelSize: 0.0064f,
                        renderPriority: 8);
                }

                TileImprovementKind improvement = Session.GetTileImprovement(canonicalCol, row);
                TileResourceDeposit? deposit = Session.GetResourceDeposit(canonicalCol, row);
                TerrainKind terrain = Session.GetTerrain(canonicalCol, row);
                bool hasCenterOccupant = occupiedCenterCoords.Contains(canonicalCoord);
                bool hasTerrainIcon = Symbolic2DBadgeLibrary.ToTerrainDecalBadgeKind(terrain).HasValue;

                if (improvement != TileImprovementKind.None)
                {
                    int impSeed = (canonicalCol * 73856093) ^ (row * 19349663) ^ ((int)improvement * 49979687);
                    Vector3 tileTop3D = GetTileTopPosition3D(visualCoord);
                    BiomePropMeshBuilder.AddTileImprovementProps(
                        entityShaded,
                        resourceEmissive,
                        improvement,
                        deposit?.Flavor,
                        tileTop3D,
                        impSeed,
                        offsetFromCenter: hasCenterOccupant || borderState.IsBorderTile || terrain is TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Oasis);

                    if (Symbolic2DBadgeLibrary.ToImprovementBadgeKind(improvement) is { } impBadgeKind)
                    {
                        Vector3 impBadgeOffset = hasCenterOccupant
                            ? new Vector3(-0.48f, 0.56f, 0.40f)
                            : new Vector3(0.0f, 0.56f, 0.0f);
                        float impBadgeSize = hasCenterOccupant ? 0.0036f : 0.0054f;
                        AddPlanet2DBadge(
                            impBadgeKind,
                            string.Create(CultureInfo.InvariantCulture, $"BadgeImp_{col}_{row}"),
                            new Vector3(center.X, 0.0f, center.Z) + impBadgeOffset,
                            pixelSize: impBadgeSize,
                            renderPriority: hasCenterOccupant ? 10 : 7);
                    }
                }

                if (deposit is { } activeDeposit)
                {
                    bool skipRawDepositProp =
                        (improvement == TileImprovementKind.OilWell && activeDeposit.Flavor == ResourceDepositFlavor.Oil) ||
                        (improvement == TileImprovementKind.Plantation && activeDeposit.Flavor == ResourceDepositFlavor.Grapes);

                    if (!skipRawDepositProp)
                    {
                        int depositSeed = (canonicalCol * 73856093) ^ (row * 19349663) ^ ((int)activeDeposit.Flavor * 83492791);
                        Vector3 tileTop3D = GetTileTopPosition3D(visualCoord);
                        BiomePropMeshBuilder.AddResourceDepositProps(
                            entityShaded,
                            resourceEmissive,
                            activeDeposit,
                            tileTop3D,
                            depositSeed,
                            offsetFromCenter: hasCenterOccupant || improvement != TileImprovementKind.None || borderState.IsBorderTile || terrain is TerrainKind.Mountain or TerrainKind.Volcano or TerrainKind.Glacier or TerrainKind.Oasis or TerrainKind.Forest or TerrainKind.Jungle);
                    }

                    Vector3 offset = hasCenterOccupant || improvement != TileImprovementKind.None
                        ? new Vector3(0.54f, 0.50f, 0.44f)
                        : hasTerrainIcon
                            ? new Vector3(0.42f, 0.50f, 0.34f)
                            : new Vector3(0.0f, 0.50f, 0.0f);
                    float size = hasCenterOccupant || improvement != TileImprovementKind.None ? 0.0028f : 0.0036f;

                    AddPlanet2DBadge(
                        Symbolic2DBadgeLibrary.ToDepositBadgeKind(activeDeposit),
                        string.Create(CultureInfo.InvariantCulture, $"BadgeRes_{col}_{row}"),
                        new Vector3(center.X, 0.0f, center.Z) + offset,
                        pixelSize: size,
                        renderPriority: hasCenterOccupant || improvement != TileImprovementKind.None ? 10 : 6);
                }
            }
        }

        if (activeSelectedUnit is not null)
        {
            foreach (HexCoord visualSel in EnumerateWrappedPlanetCoords(activeSelectedUnit.Position))
            {
                Vector3 selPos = GetActiveTileTopPosition(visualSel);
                var brightUnitRing = new Color(0.28f, 1.00f, 0.94f, 0.98f);
                var innerUnitRing = new Color(0.64f, 1.00f, 0.98f, 0.95f);
                HexMeshBuilder.AddHexHighlightRing(
                    selectionSurface,
                    selPos,
                    PlanetHexRadius * 0.98f,
                    PlanetHexRadius * 0.87f,
                    selPos.Y + 0.036f,
                    brightUnitRing);
                HexMeshBuilder.AddFlatRing(
                    selectionSurface,
                    selPos,
                    innerRadius: 0.45f,
                    outerRadius: 0.56f,
                    selPos.Y + 0.034f,
                    segments: 24,
                    innerUnitRing);
            }
        }
        else if (selectedCoord.HasValue)
        {
            (int sCol, int sRow) = selectedCoord.Value.ToOffset();
            if (PlanetDimensions.IsOffsetInBounds(sCol, sRow))
            {
                foreach (HexCoord visualSel in EnumerateWrappedPlanetCoords(selectedCoord.Value))
                {
                    Vector3 selPos = GetActiveTileTopPosition(visualSel);
                    HexMeshBuilder.AddHexHighlightRing(
                        selectionSurface,
                        selPos,
                        PlanetHexRadius * 0.96f,
                        PlanetHexRadius * 0.89f,
                        selPos.Y + 0.030f,
                        new Color(0.68f, 0.98f, 1.00f, 0.72f));
                }
            }
        }

        _planetEntitiesMesh.Mesh = entityShaded.Commit();
        _planetHighlightsMesh.Mesh = entityEmissive.Commit();
        if (_planetResourceEmissiveMesh is not null)
        {
            _planetResourceEmissiveMesh.Mesh = resourceEmissive.Commit();
        }
        if (_selectionRingMesh is not null)
        {
            _selectionRingMesh.ClearSurfaces();
            selectionSurface.Commit(_selectionRingMesh);
        }

        _dayNightWeather.RefreshPlanetAtmosphere(
            Session,
            EnumerateWrappedPlanetCoords,
            GetTileTopPosition3D,
            coord =>
            {
                (int col, int row) = coord.ToOffset();
                return PlanetDimensions.IsOffsetInBounds(col, row)
                    ? GetVisualVisibility(Session.Fog, col, row)
                    : VisibilityState.Unexplored;
            },
            CrossingCoord,
            _isSymbolic2DMode);
    }

    public void UpdateSelectionVisualPulse(double elapsedSeconds, bool isUnitSelected)
    {
        float wave = 0.5f + (0.5f * MathF.Sin((float)elapsedSeconds * 4.5f));
        Color emission = isUnitSelected ? new Color(0.24f, 0.98f, 0.92f) : new Color(0.16f, 0.88f, 0.98f);
        float energy = isUnitSelected ? 1.45f + (wave * 0.95f) : 0.85f;

        if (_selectionRingMaterial is not null)
        {
            _selectionRingMaterial.Emission = emission;
            _selectionRingMaterial.EmissionEnergyMultiplier = energy;
        }

        if (_spaceSelectionRingMaterial is not null)
        {
            _spaceSelectionRingMaterial.Emission = emission;
            _spaceSelectionRingMaterial.EmissionEnergyMultiplier = energy;
        }
    }

    public void ClearPathPreview()
    {
        if (_planetPathPreviewMesh is not null)
        {
            _planetPathPreviewMesh.Visible = false;
        }
    }

    public void UpdatePathPreview(HexCoord? hoveredCoord, out HexPathResult previewResult)
    {
        if (Session.Settler.IsAlive)
        {
            foreach (PlanetaryUnitState unit in Session.Units)
            {
                if (unit.IsAlive && unit.Kind == UnitKind.Settler && unit.Position == Session.Settler.Position)
                {
                    UpdateUnitPathPreview(unit.Id, hoveredCoord, out previewResult);
                    return;
                }
            }
        }

        previewResult = HexPathResult.Unreachable;
        ClearPathPreview();
    }

    public bool TryPickPlanetUnitAt(HexCoord coord, int? currentSelectedUnitId, out PlanetaryUnitState? pickedUnit)
    {
        var matches = new List<PlanetaryUnitState>();
        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (unit.IsAlive &&
                unit.Position == coord &&
                string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                matches.Add(unit);
            }
        }

        if (matches.Count == 0)
        {
            pickedUnit = null;
            return false;
        }

        if (currentSelectedUnitId.HasValue)
        {
            for (int i = 0; i < matches.Count; i++)
            {
                if (matches[i].Id == currentSelectedUnitId.Value)
                {
                    pickedUnit = matches[(i + 1) % matches.Count];
                    return true;
                }
            }
        }

        pickedUnit = matches[0];
        return true;
    }

    public bool ResolveBuildImprovementTarget(
        PlanetaryUnitState unit,
        out HexCoord targetCoord,
        out TileImprovementKind improvementKind) =>
        ResolveBuildImprovementTarget(Session, unit, out targetCoord, out improvementKind);

    internal static bool ResolveBuildImprovementTarget(
        PlanetTurnSession session,
        PlanetaryUnitState unit,
        out HexCoord targetCoord,
        out TileImprovementKind improvementKind)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(unit);

        TileImprovementKind onTile = session.ResolveAvailableTileImprovement(unit.Position);
        if (onTile != TileImprovementKind.None)
        {
            targetCoord = unit.Position;
            improvementKind = onTile;
            return true;
        }

        HexCoord? fallbackCoord = null;
        TileImprovementKind fallbackKind = TileImprovementKind.None;

        int maxRange = Math.Max(1, unit.VisionRadius);
        for (int distance = 1; distance <= maxRange; distance++)
        {
            for (int dr = -distance; dr <= distance; dr++)
            {
                int dqMin = Math.Max(-distance, -dr - distance);
                int dqMax = Math.Min(distance, -dr + distance);
                for (int dq = dqMin; dq <= dqMax; dq++)
                {
                    var candidate = new HexCoord(unit.Position.Q + dq, unit.Position.R + dr);
                    (int rawCol, int row) = candidate.ToOffset();
                    if (!session.Dimensions.IsRowInBounds(row))
                    {
                        continue;
                    }

                    int col = session.Dimensions.WrapsEastWest
                        ? session.Dimensions.WrapOffsetColumn(rawCol)
                        : rawCol;
                    if (!session.Dimensions.IsOffsetInBounds(col, row))
                    {
                        continue;
                    }

                    HexCoord canonicalCandidate = HexCoord.FromOffset(col, row);

                    if (PlanetaryUnitActionResolver.GetWrappedDistance(session.Dimensions, unit.Position, canonicalCandidate) != distance)
                    {
                        continue;
                    }

                    if (!session.GetTerrain(canonicalCandidate).IsWaterTerrain())
                    {
                        continue;
                    }

                    TileImprovementKind marineKind = session.ResolveAvailableTileImprovement(canonicalCandidate);
                    if (marineKind != TileImprovementKind.None &&
                        TileImprovementCatalog.GetSpec(marineKind).AllowsWaterDeposit)
                    {
                        if (session.CanBuildTileImprovement(canonicalCandidate, marineKind, checkCost: true))
                        {
                            targetCoord = canonicalCandidate;
                            improvementKind = marineKind;
                            return true;
                        }

                        if (!fallbackCoord.HasValue)
                        {
                            fallbackCoord = canonicalCandidate;
                            fallbackKind = marineKind;
                        }
                    }
                }
            }
        }

        if (fallbackCoord.HasValue)
        {
            targetCoord = fallbackCoord.Value;
            improvementKind = fallbackKind;
            return true;
        }

        targetCoord = unit.Position;
        improvementKind = TileImprovementKind.None;
        return false;
    }

    public void UpdateUnitPathPreview(int unitId, HexCoord? hoveredCoord, out HexPathResult previewResult)
    {
        previewResult = HexPathResult.Unreachable;
        if (_planetPathPreviewMesh is null || _pathPreviewMesh is null || _pathPreviewMaterial is null)
        {
            return;
        }

        if (!hoveredCoord.HasValue ||
            !Session.TryGetUnit(unitId, out PlanetaryUnitState? unit) ||
            !unit.IsAlive)
        {
            ClearPathPreview();
            return;
        }

        (int hCol, int hRow) = hoveredCoord.Value.ToOffset();
        if (!PlanetDimensions.IsOffsetInBounds(hCol, hRow))
        {
            ClearPathPreview();
            return;
        }

        if (hoveredCoord.Value == unit.Position)
        {
            previewResult = new HexPathResult(isReachable: true, steps: Array.AsReadOnly(Array.Empty<HexCoord>()), totalCost: 0);
            ClearPathPreview();
            return;
        }

        previewResult = Session.FindUnitPath(unitId, hoveredCoord.Value, maskUnexplored: true);

        using var pathSurface = new SurfaceTool();
        pathSurface.Begin(Mesh.PrimitiveType.Triangles);

        if (previewResult.IsReachable && previewResult.Steps.Count > 0)
        {
            BuildValidPathArrowGeometry(pathSurface, unit.Position, previewResult.Steps);
            _pathPreviewMaterial.Emission = new Color(0.14f, 0.96f, 0.82f);
            _pathPreviewMaterial.EmissionEnergyMultiplier = 1.70f;
        }
        else
        {
            BuildInvalidTargetRingGeometry(pathSurface, hoveredCoord.Value);
            _pathPreviewMaterial.Emission = new Color(0.98f, 0.34f, 0.20f);
            _pathPreviewMaterial.EmissionEnergyMultiplier = 1.50f;
        }

        _pathPreviewMesh.ClearSurfaces();
        pathSurface.Commit(_pathPreviewMesh);
        _planetPathPreviewMesh.Visible = true;
    }

    private Vector3 GetFogAwarePathPoint(HexCoord coord, float revealedOffset)
    {
        (int col, int row) = coord.ToOffset();
        if (GetVisualVisibility(Session.Fog, col, row) == VisibilityState.Unexplored)
        {
            // Float cleanly above Unexplored cloud puffs (1.32 + 0.14) without leaking underlying terrain elevation.
            return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, 1.50f);
        }

        return GetTileTopPosition(coord) + new Vector3(0.0f, revealedOffset, 0.0f);
    }

    private void BuildValidPathArrowGeometry(
        SurfaceTool surface,
        HexCoord startCoord,
        IReadOnlyList<HexCoord> steps)
    {
        const float pathElevationOffset = 0.16f;
        const float ribbonHalfWidth = 0.088f;
        const float ribbonThickness = 0.036f;

        var ribbonTop = new Color(0.20f, 0.98f, 0.85f, 0.96f);
        var ribbonSide = new Color(0.06f, 0.54f, 0.48f, 0.94f);
        var waypointColor = new Color(0.36f, 1.00f, 0.90f, 0.92f);
        var targetRingColor = new Color(0.22f, 0.98f, 0.86f, 0.92f);

        for (int i = 0; i < steps.Count; i++)
        {
            HexCoord fromCoord = i == 0 ? startCoord : steps[i - 1];
            HexCoord toCoord = steps[i];

            Vector3 pFrom = GetFogAwarePathPoint(fromCoord, pathElevationOffset);
            Vector3 pTo = GetFogAwarePathPoint(toCoord, pathElevationOffset);
            bool isFirst = i == 0;
            bool isLast = i == steps.Count - 1;

            Vector3 deltaXZ = new(pTo.X - pFrom.X, 0.0f, pTo.Z - pFrom.Z);
            if (deltaXZ.LengthSquared() > PlanetHexRadius * PlanetHexRadius * 9.0f &&
                TryFindNeighborDirection(fromCoord, toCoord, out HexDirection wrapDir))
            {
                Vector3 exitDir = HexGridLayout.GetEdgeMidpointOffset(wrapDir, PlanetHexRadius).Normalized();
                Vector3 entryDir = HexGridLayout.GetEdgeMidpointOffset(wrapDir.Opposite(), PlanetHexRadius).Normalized();

                Vector3 exitStart = isFirst ? pFrom + (exitDir * 0.28f) : pFrom;
                Vector3 exitEnd = pFrom + (exitDir * (PlanetHexRadius * 0.84f));
                HexMeshBuilder.AddRibbonSegment(surface, exitStart, exitEnd, ribbonHalfWidth, ribbonThickness, ribbonTop, ribbonSide);

                Vector3 entryStart = pTo + (entryDir * (PlanetHexRadius * 0.84f));
                if (isLast)
                {
                    Vector3 arrowBase = pTo + (entryDir * 0.28f);
                    Vector3 arrowTip = pTo - (entryDir * 0.20f);
                    HexMeshBuilder.AddRibbonSegment(surface, entryStart, arrowBase, ribbonHalfWidth, ribbonThickness, ribbonTop, ribbonSide);
                    HexMeshBuilder.AddPathArrowhead(surface, arrowBase, arrowTip, 0.26f, ribbonThickness + 0.012f, ribbonTop, ribbonSide);
                }
                else
                {
                    HexMeshBuilder.AddRibbonSegment(surface, entryStart, pTo, ribbonHalfWidth, ribbonThickness, ribbonTop, ribbonSide);
                }
            }
            else if (deltaXZ.LengthSquared() > 0.0001f)
            {
                Vector3 dir = deltaXZ.Normalized();
                Vector3 segStart = isFirst ? pFrom + (dir * 0.28f) : pFrom;

                if (isLast)
                {
                    Vector3 arrowBase = pTo - (dir * 0.28f);
                    Vector3 arrowTip = pTo + (dir * 0.20f);
                    if ((arrowBase - segStart).Dot(dir) > 0.04f)
                    {
                        HexMeshBuilder.AddRibbonSegment(surface, segStart, arrowBase, ribbonHalfWidth, ribbonThickness, ribbonTop, ribbonSide);
                    }

                    HexMeshBuilder.AddPathArrowhead(surface, arrowBase, arrowTip, 0.26f, ribbonThickness + 0.012f, ribbonTop, ribbonSide);
                }
                else
                {
                    HexMeshBuilder.AddRibbonSegment(surface, segStart, pTo, ribbonHalfWidth, ribbonThickness, ribbonTop, ribbonSide);
                }
            }

            if (!isLast)
            {
                HexMeshBuilder.AddFlatRing(
                    surface,
                    pTo,
                    innerRadius: 0.11f,
                    outerRadius: 0.19f,
                    pTo.Y + ribbonThickness + 0.004f,
                    segments: 16,
                    waypointColor);
                HexMeshBuilder.AddHexCap(
                    surface,
                    pTo,
                    radius: 0.10f,
                    pTo.Y,
                    pTo.Y + ribbonThickness + 0.002f,
                    ribbonTop,
                    ribbonSide);
            }
        }

        Vector3 destRingPos = GetFogAwarePathPoint(steps[^1], 0.046f);
        HexMeshBuilder.AddHexHighlightRing(
            surface,
            destRingPos,
            PlanetHexRadius * 0.94f,
            PlanetHexRadius * 0.84f,
            destRingPos.Y,
            targetRingColor);
    }

    private void BuildInvalidTargetRingGeometry(SurfaceTool surface, HexCoord hoveredCoord)
    {
        Vector3 hoverRingPos = GetFogAwarePathPoint(hoveredCoord, 0.055f);
        var redOuter = new Color(0.98f, 0.30f, 0.20f, 0.92f);
        var amberInner = new Color(1.00f, 0.62f, 0.20f, 0.86f);

        HexMeshBuilder.AddHexHighlightRing(
            surface,
            hoverRingPos,
            PlanetHexRadius * 0.94f,
            PlanetHexRadius * 0.83f,
            hoverRingPos.Y,
            redOuter);
        HexMeshBuilder.AddFlatRing(
            surface,
            hoverRingPos,
            innerRadius: 0.30f,
            outerRadius: 0.42f,
            hoverRingPos.Y + 0.005f,
            segments: 20,
            amberInner);
    }

    private bool TryFindNeighborDirection(HexCoord from, HexCoord to, out HexDirection direction)
    {
        foreach (HexDirection candidate in HexDirectionExtensions.All)
        {
            if (PlanetDimensions.TryResolveNeighbor(from, candidate, out HexCoord neighbor) &&
                neighbor == to)
            {
                direction = candidate;
                return true;
            }
        }

        direction = default;
        return false;
    }

    public Node3D BuildStarSystemLayer(HexCoord? selectedCoord = null, int? selectedUnitId = null)
    {
        var layer = new Node3D { Name = "StarSystemLayer" };

        using var starfieldSurface = new SurfaceTool();
        starfieldSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        Vector3 minCorner = HexGridLayout.GetHexCenter(-SpaceNebulaApronMargin, -SpaceNebulaApronMargin, SpaceHexRadius);
        Vector3 maxCorner = HexGridLayout.GetHexCenter(StarSystemDimensions.Width + SpaceNebulaApronMargin, StarSystemDimensions.Height + SpaceNebulaApronMargin, SpaceHexRadius);
        HexMeshBuilder.AddStarfield(starfieldSurface, minCorner, maxCorner, y: -0.22f, starCount: _visualSkin.StarSystemStarCount, seed: unchecked((int)ActiveSeed.Value) ^ 0x53544152);

        for (int row = 0; row < StarSystemDimensions.Height; row++)
        {
            for (int col = 0; col < StarSystemDimensions.Width; col++)
            {
                Vector3 center = HexGridLayout.GetHexCenter(col, row, SpaceHexRadius);
                HexMeshBuilder.AddHexOutline(lineSurface, center, SpaceHexRadius * 0.995f, 0.02f, new Color(0.36f, 0.34f, 0.62f, 0.32f));
            }
        }

        layer.AddChild(CreateMeshNode("StarSystemStarfield", starfieldSurface.Commit(), SpaceNebulaShaderFactory.CreateStarfieldMaterial()));

        _starSystemGridLines = CreateMeshNode(
            "StarSystemGrid",
            lineSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_starSystemGridLines);

        _starSystemCelestialBodies = new Node3D { Name = "StarSystemCelestialBodies" };
        layer.AddChild(_starSystemCelestialBodies);

        _starSystem3DModels = new Node3D { Name = "StarSystem3DModels" };
        layer.AddChild(_starSystem3DModels);

        _starSystem2DBadges = new Node3D { Name = "StarSystem2DBadges" };
        layer.AddChild(_starSystem2DBadges);

        _starSystemOrbitRingsMesh = CreateMeshNode("StarSystemOrbitRings", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_starSystemOrbitRingsMesh);

        _starSystemMarkersMesh = CreateMeshNode("StarSystemMarkers", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_starSystemMarkersMesh);

        _starSystemExploredMistMesh = CreateMeshNode("StarSystemExploredMist", new ArrayMesh(), CreateFogMaterial());
        layer.AddChild(_starSystemExploredMistMesh);

        _starSystemNebulaMesh = CreateMeshNode(
            "StarSystemNebula",
            new ArrayMesh(),
            SpaceNebulaShaderFactory.CreateNebulaMaterial(
                _visualSkin.SpaceNebulaVoid,
                _visualSkin.StarSystemNebulaDeep,
                _visualSkin.StarSystemNebulaMid,
                _visualSkin.StarSystemNebulaHigh,
                _visualSkin.StarSystemNebulaWisp,
                noiseScale: 0.085f));
        layer.AddChild(_starSystemNebulaMesh);

        _spaceSelectionRingMaterial ??= HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.85f);
        _starSystemSelectionMesh = new ArrayMesh();
        _starSystemSelectionRingMesh = CreateMeshNode("StarSystemSelectionRing", _starSystemSelectionMesh, _spaceSelectionRingMaterial);
        layer.AddChild(_starSystemSelectionRingMesh);

        _spacePathPreviewMaterial ??= HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.65f);
        _starSystemPathMesh = new ArrayMesh();
        _starSystemPathPreviewMesh = CreateMeshNode("StarSystemPathPreview", _starSystemPathMesh, _spacePathPreviewMaterial);
        _starSystemPathPreviewMesh.Visible = false;
        layer.AddChild(_starSystemPathPreviewMesh);

        RefreshStarSystemDynamicVisuals(selectedCoord, selectedUnitId);
        ApplyPresentationVisibility();
        return layer;
    }

    public void RefreshStarSystemDynamicVisuals(HexCoord? selectedCoord = null, int? selectedUnitId = null)
    {
        if (_starSystemCelestialBodies is null ||
            _starSystem3DModels is null ||
            _starSystem2DBadges is null ||
            _starSystemOrbitRingsMesh is null ||
            _starSystemMarkersMesh is null ||
            _starSystemNebulaMesh is null ||
            _starSystemExploredMistMesh is null ||
            _starSystemSelectionMesh is null)
        {
            return;
        }

        _spaceAnimator.ClearStarSystem();
        ClearNodeChildren(_starSystemCelestialBodies);
        ClearNodeChildren(_starSystem3DModels);
        ClearNodeChildren(_starSystem2DBadges);

        using var nebulaSurface = new SurfaceTool();
        nebulaSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var exploredMistSurface = new SurfaceTool();
        exploredMistSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var orbitRingSurface = new SurfaceTool();
        orbitRingSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var ringSurface = new SurfaceTool();
        ringSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var selectionSurface = new SurfaceTool();
        selectionSurface.Begin(Mesh.PrimitiveType.Triangles);

        Vector3? revealedSunPos = null;
        Vector3? revealedEarthPos = null;
        Vector3? revealedMoonPos = null;
        var discoveredPlanetOrbits = new List<(Vector3 Pos, int Variant)>();
        int outerPlanetIndex = 0;

        StarSystemMap sysMap = StarSystemMap;
        for (int row = 0; row < StarSystemDimensions.Height; row++)
        {
            for (int col = 0; col < StarSystemDimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, SpaceHexRadius);
                VisibilityState vis = GetVisualVisibility(sysMap.Fog, col, row);

                if (vis == VisibilityState.Unexplored)
                {
                    continue;
                }

                if (vis == VisibilityState.Explored)
                {
                    HexMeshBuilder.AddExploredMistTile(exploredMistSurface, center, SpaceHexRadius, 0.02f);
                }

                switch (sysMap.GetObject(col, row))
                {
                    case SpaceObjectKind.Sun:
                        {
                            Vector3 sunPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.48f);
                            revealedSunPos = sunPos;
                            if (_visualSkin.UseDetailedCelestialBodies)
                            {
                                Node3D sunNode = HexMeshBuilder.CreateDetailedSunNode(sunPos, 0.72f, unchecked((int)ActiveSeed.Value));
                                _starSystemCelestialBodies.AddChild(sunNode);
                                _spaceAnimator.RegisterSun(sunNode, MapScale.StarSystem);
                            }
                            else
                            {
                                _starSystemCelestialBodies.AddChild(CreateCelestialBody("Sun", sunPos, 0.68f, new Color(1.0f, 0.82f, 0.26f), emissiveStrength: 2.20f));
                                HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(sunPos.X, 0.05f, sunPos.Z), 0.78f, 0.90f, 0.05f, 24, new Color(1.0f, 0.78f, 0.25f));
                            }

                            break;
                        }
                    case SpaceObjectKind.Earth:
                        {
                            Vector3 earthPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.36f);
                            revealedEarthPos = earthPos;
                            bool isHomeSystem = ReferenceEquals(StarSystemSession, Campaign.HomeStarSystemSession);
                            string bodyName = isHomeSystem ? "Earth" : "InnerWorld";
                            if (_visualSkin.UseDetailedCelestialBodies)
                            {
                                Node3D earthNode = HexMeshBuilder.CreateDetailedEarthNode(bodyName, earthPos, 0.48f, unchecked((int)ActiveSeed.Value) ^ (col * 31 + row));
                                _starSystemCelestialBodies.AddChild(earthNode);
                                _spaceAnimator.RegisterEarth(earthNode);
                            }
                            else
                            {
                                _starSystemCelestialBodies.AddChild(CreateCelestialBody(bodyName, earthPos, 0.42f, new Color(0.18f, 0.64f, 0.94f), emissiveStrength: 0.38f));
                            }

                            if (isHomeSystem)
                            {
                                HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(earthPos.X, 0.05f, earthPos.Z), 0.58f, 0.68f, 0.05f, 24, new Color(0.18f, 0.88f, 0.98f));
                                if (Campaign.HomePlanetSession.HasSpaceport)
                                {
                                    AddSpaceOrbitalSpaceport(earthPos, col, row, _starSystem3DModels, _starSystem2DBadges);
                                }
                            }

                            break;
                        }
                    case SpaceObjectKind.Moon:
                        {
                            Vector3 moonPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.26f);
                            revealedMoonPos = moonPos;
                            if (_visualSkin.UseDetailedCelestialBodies)
                            {
                                Node3D moonNode = HexMeshBuilder.CreateDetailedMoonNode("Moon", moonPos, 0.26f, unchecked((int)ActiveSeed.Value));
                                _starSystemCelestialBodies.AddChild(moonNode);
                                _spaceAnimator.RegisterMoon(moonNode);
                            }
                            else
                            {
                                _starSystemCelestialBodies.AddChild(CreateCelestialBody("Moon", moonPos, 0.22f, new Color(0.82f, 0.85f, 0.90f), emissiveStrength: 0.15f));
                            }

                            if (StarSystemSession.TryGetColonizedPlanet(coord, out ColonizedBody? moonColony) && moonColony is not null)
                            {
                                HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(moonPos.X, 0.05f, moonPos.Z), 0.36f, 0.46f, 0.05f, 20, new Color(0.18f, 0.88f, 0.98f));
                                if (moonColony.Session.HasSpaceport)
                                {
                                    AddSpaceOrbitalSpaceport(moonPos, col, row, _starSystem3DModels, _starSystem2DBadges);
                                }
                            }

                            break;
                        }
                    case SpaceObjectKind.Planet:
                        {
                            Vector3 planetPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.30f);
                            int variant = outerPlanetIndex++;
                            discoveredPlanetOrbits.Add((planetPos, variant));
                            string outerName = string.Create(CultureInfo.InvariantCulture, $"OuterPlanet_{col}_{row}");
                            if (_visualSkin.UseDetailedCelestialBodies)
                            {
                                Node3D outerNode = HexMeshBuilder.CreateDetailedOuterPlanetNode(outerName, planetPos, 0.34f, variant);
                                _starSystemCelestialBodies.AddChild(outerNode);
                                _spaceAnimator.RegisterOuterPlanet(outerNode, variant);
                            }
                            else
                            {
                                _starSystemCelestialBodies.AddChild(CreateCelestialBody(outerName, planetPos, 0.30f, new Color(0.68f, 0.50f, 0.38f), emissiveStrength: 0.18f));
                            }

                            if (StarSystemSession.TryGetColonizedPlanet(coord, out ColonizedBody? planetColony) && planetColony is not null)
                            {
                                HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(planetPos.X, 0.05f, planetPos.Z), 0.46f, 0.56f, 0.05f, 24, new Color(0.18f, 0.88f, 0.98f));
                                if (planetColony.Session.HasSpaceport)
                                {
                                    AddSpaceOrbitalSpaceport(planetPos, col, row, _starSystem3DModels, _starSystem2DBadges);
                                }
                            }

                            break;
                        }
                    case SpaceObjectKind.AsteroidBelt:
                        {
                            Vector3 beltPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.14f);
                            int beltSeed = (col * 97) ^ (row * 31) ^ unchecked((int)sysMap.Seed.Value);
                            if (_visualSkin.UseDetailedCelestialBodies)
                            {
                                Node3D outpostNode = HexMeshBuilder.CreateAsteroidOutpostNode(
                                    string.Create(CultureInfo.InvariantCulture, $"AsteroidOutpost_{col}_{row}"),
                                    beltPos,
                                    beltSeed);
                                _starSystemCelestialBodies.AddChild(outpostNode);
                                _spaceAnimator.RegisterAsteroidOutpost(outpostNode, beltSeed);
                            }

                            HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(beltPos.X, 0.05f, beltPos.Z), 0.38f, 0.48f, 0.05f, 12, new Color(0.66f, 0.72f, 0.82f, 0.75f));
                            break;
                        }
                    case SpaceObjectKind.Nebula:
                        {
                            Vector3 nebPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.06f);
                            HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(nebPos.X, 0.05f, nebPos.Z), 0.36f, 0.50f, 0.05f, 20, new Color(0.48f, 0.30f, 0.82f, 0.20f));
                            HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(nebPos.X, 0.05f, nebPos.Z), 0.16f, 0.32f, 0.05f, 18, new Color(0.32f, 0.18f, 0.62f, 0.12f));
                            break;
                        }
                    case SpaceObjectKind.JumpGate:
                        {
                            Vector3 gatePos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.18f);
                            if (_visualSkin.UseDetailedCelestialBodies)
                            {
                                Node3D gateNode = HexMeshBuilder.CreateSpaceJumpGateNode(
                                    string.Create(CultureInfo.InvariantCulture, $"StarJumpGate_{col}_{row}"),
                                    gatePos + new Vector3(0.0f, 0.16f, 0.0f),
                                    0.46f);
                                _starSystem3DModels.AddChild(gateNode);
                                _spaceAnimator.RegisterJumpGate(gateNode, MapScale.StarSystem);
                            }
                            else
                            {
                                Node3D? gateModel = _models.Instantiate(
                                    CivitasModelKind.BorderCrossing,
                                    string.Create(CultureInfo.InvariantCulture, $"StarJumpGate_{col}_{row}"),
                                    gatePos,
                                    yawRadians: 0.0f,
                                    scale: 0.65f);
                                if (gateModel is not null)
                                {
                                    _starSystem3DModels.AddChild(gateModel);
                                }
                                else
                                {
                                    HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(gatePos.X, 0.05f, gatePos.Z), 0.38f, 0.54f, 0.05f, 24, PassageBeaconColor);
                                }
                            }

                            Sprite3D? gateBadge = _badges2D.CreateMedallionSprite(
                                SymbolicBadgeKind.JumpGate,
                                string.Create(CultureInfo.InvariantCulture, $"StarJumpGate2D_{col}_{row}"),
                                new Vector3(gatePos.X, 0.34f, gatePos.Z),
                                pixelSize: 0.0062f,
                                renderPriority: 8);
                            if (gateBadge is not null)
                            {
                                _starSystem2DBadges.AddChild(gateBadge);
                            }

                            break;
                        }
                }
            }
        }

        // Ultra-fine, subtle concentric orrery orbit rings centered on the Sun at y = 0.028 (below Nebula fog)
        if (revealedSunPos is { } sunCenter)
        {
            var sunFlat = new Vector3(sunCenter.X, 0.028f, sunCenter.Z);
            if (revealedEarthPos is { } earthCenter)
            {
                float earthRadius = MathF.Sqrt(
                    MathF.Pow(earthCenter.X - sunCenter.X, 2.0f) +
                    MathF.Pow(earthCenter.Z - sunCenter.Z, 2.0f));
                if (earthRadius > 1.2f)
                {
                    HexMeshBuilder.AddFlatRing(
                        orbitRingSurface,
                        sunFlat,
                        earthRadius - 0.020f,
                        earthRadius + 0.020f,
                        0.028f,
                        96,
                        new Color(0.54f, 0.84f, 1.00f, 0.17f));
                }

                if (revealedMoonPos is { } moonCenter)
                {
                    float moonOrbitR = MathF.Sqrt(
                        MathF.Pow(moonCenter.X - earthCenter.X, 2.0f) +
                        MathF.Pow(moonCenter.Z - earthCenter.Z, 2.0f));
                    if (moonOrbitR > 0.7f)
                    {
                        HexMeshBuilder.AddFlatRing(
                            orbitRingSurface,
                            new Vector3(earthCenter.X, 0.028f, earthCenter.Z),
                            moonOrbitR - 0.014f,
                            moonOrbitR + 0.014f,
                            0.028f,
                            48,
                            new Color(0.76f, 0.86f, 0.98f, 0.13f));
                    }
                }
            }

            foreach ((Vector3 planetCenter, int variant) in discoveredPlanetOrbits)
            {
                float pRadius = MathF.Sqrt(
                    MathF.Pow(planetCenter.X - sunCenter.X, 2.0f) +
                    MathF.Pow(planetCenter.Z - sunCenter.Z, 2.0f));
                if (pRadius > 1.2f)
                {
                    Color orbitTint = (variant % 3) switch
                    {
                        0 => new Color(0.95f, 0.80f, 0.48f, 0.15f),
                        1 => new Color(0.92f, 0.62f, 0.48f, 0.14f),
                        _ => new Color(0.58f, 0.86f, 0.98f, 0.15f),
                    };
                    HexMeshBuilder.AddFlatRing(
                        orbitRingSurface,
                        sunFlat,
                        pRadius - 0.018f,
                        pRadius + 0.018f,
                        0.028f,
                        112,
                        orbitTint);
                }
            }
        }

        RenderSpaceUnitsAndSelection(
            StarSystemSession.Units,
            StarSystemDimensions,
            selectedCoord,
            selectedUnitId,
            uId => StarSystemSession.GetValidMoveTargets(uId),
            _starSystem3DModels,
            _starSystem2DBadges,
            ringSurface,
            selectionSurface);

        if (_isFogEnabled)
        {
            HexMeshBuilder.AddSpaceNebulaFogSurface(
                nebulaSurface,
                StarSystemDimensions,
                SpaceHexRadius,
                SpaceNebulaApronMargin,
                y: 0.035f,
                (col, row) => GetVisualVisibility(sysMap.Fog, col, row));
            _starSystemNebulaMesh.Mesh = nebulaSurface.Commit();
            _starSystemNebulaMesh.Visible = true;
            _starSystemExploredMistMesh.Mesh = exploredMistSurface.Commit();
            _starSystemExploredMistMesh.Visible = true;
        }
        else
        {
            _starSystemNebulaMesh.Mesh = new ArrayMesh();
            _starSystemNebulaMesh.Visible = false;
            _starSystemExploredMistMesh.Mesh = new ArrayMesh();
            _starSystemExploredMistMesh.Visible = false;
        }

        _starSystemOrbitRingsMesh.Mesh = orbitRingSurface.Commit();
        _starSystemMarkersMesh.Mesh = ringSurface.Commit();
        _starSystemSelectionMesh.ClearSurfaces();
        selectionSurface.Commit(_starSystemSelectionMesh);
    }

    public Node3D BuildGalaxyLayer(HexCoord? selectedCoord = null, int? selectedUnitId = null)
    {
        var layer = new Node3D { Name = "GalaxyLayer" };

        using var starfieldSurface = new SurfaceTool();
        starfieldSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        Vector3 minCorner = HexGridLayout.GetHexCenter(-SpaceNebulaApronMargin, -SpaceNebulaApronMargin, SpaceHexRadius);
        Vector3 maxCorner = HexGridLayout.GetHexCenter(GalaxyDimensions.Width + SpaceNebulaApronMargin, GalaxyDimensions.Height + SpaceNebulaApronMargin, SpaceHexRadius);
        Vector3 homeCenter = HexGridLayout.GetHexCenter(GalaxyMap.HomeSystemCoord, SpaceHexRadius);
        HexMeshBuilder.AddStarfield(starfieldSurface, minCorner, maxCorner, y: -0.22f, starCount: _visualSkin.GalaxyStarCount, seed: unchecked((int)(ActiveSeed.Value >> 16)) ^ 0x47414C58, galacticDustBand: _visualSkin.UseDetailedCelestialBodies);

        for (int row = 0; row < GalaxyDimensions.Height; row++)
        {
            for (int col = 0; col < GalaxyDimensions.Width; col++)
            {
                Vector3 center = HexGridLayout.GetHexCenter(col, row, SpaceHexRadius);
                HexMeshBuilder.AddHexOutline(lineSurface, center, SpaceHexRadius * 0.995f, 0.02f, new Color(0.36f, 0.28f, 0.60f, 0.34f));
            }
        }

        _galaxySpiralBackdropMesh = CreateMeshNode(
            "GalaxySpiralBackdrop",
            HexMeshBuilder.CreateCenteredUvQuadMesh(minCorner, maxCorner, y: -0.24f, homeCenter, uvRadius: 34.0f),
            SpaceNebulaShaderFactory.CreateSpiralGalaxyBackdropMaterial());
        layer.AddChild(_galaxySpiralBackdropMesh);

        layer.AddChild(CreateMeshNode("GalaxyStarfield", starfieldSurface.Commit(), SpaceNebulaShaderFactory.CreateStarfieldMaterial()));

        _galaxyGridLines = CreateMeshNode(
            "GalaxyGrid",
            lineSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_galaxyGridLines);

        _galaxyCelestialBodies = new Node3D { Name = "GalaxyCelestialBodies" };
        layer.AddChild(_galaxyCelestialBodies);

        _galaxy3DModels = new Node3D { Name = "Galaxy3DModels" };
        layer.AddChild(_galaxy3DModels);

        _galaxy2DBadges = new Node3D { Name = "Galaxy2DBadges" };
        layer.AddChild(_galaxy2DBadges);

        _galaxyStarHalosMesh = CreateMeshNode("GalaxyStarHalos", new ArrayMesh(), SpaceNebulaShaderFactory.CreateStarGlowHaloMaterial());
        layer.AddChild(_galaxyStarHalosMesh);

        _galaxyHyperlanesMesh = CreateMeshNode("GalaxyHyperlanes", new ArrayMesh(), SpaceNebulaShaderFactory.CreateHyperlaneMaterial());
        layer.AddChild(_galaxyHyperlanesMesh);

        _galaxyMarkersMesh = CreateMeshNode("GalaxyMarkers", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_galaxyMarkersMesh);

        _galaxyExploredMistMesh = CreateMeshNode("GalaxyExploredMist", new ArrayMesh(), CreateFogMaterial());
        layer.AddChild(_galaxyExploredMistMesh);

        _galaxyNebulaMesh = CreateMeshNode(
            "GalaxyNebula",
            new ArrayMesh(),
            SpaceNebulaShaderFactory.CreateNebulaMaterial(
                _visualSkin.SpaceNebulaVoid,
                _visualSkin.GalaxyNebulaDeep,
                _visualSkin.GalaxyNebulaMid,
                _visualSkin.GalaxyNebulaHigh,
                _visualSkin.GalaxyNebulaWisp,
                noiseScale: 0.038f));
        layer.AddChild(_galaxyNebulaMesh);

        _spaceSelectionRingMaterial ??= HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.85f);
        _galaxySelectionMesh = new ArrayMesh();
        _galaxySelectionRingMesh = CreateMeshNode("GalaxySelectionRing", _galaxySelectionMesh, _spaceSelectionRingMaterial);
        layer.AddChild(_galaxySelectionRingMesh);

        _spacePathPreviewMaterial ??= HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.65f);
        _galaxyPathMesh = new ArrayMesh();
        _galaxyPathPreviewMesh = CreateMeshNode("GalaxyPathPreview", _galaxyPathMesh, _spacePathPreviewMaterial);
        _galaxyPathPreviewMesh.Visible = false;
        layer.AddChild(_galaxyPathPreviewMesh);

        RefreshGalaxyDynamicVisuals(selectedCoord, selectedUnitId);
        ApplyPresentationVisibility();
        return layer;
    }

    public void RefreshGalaxyDynamicVisuals(HexCoord? selectedCoord = null, int? selectedUnitId = null)
    {
        if (_galaxyCelestialBodies is null ||
            _galaxy3DModels is null ||
            _galaxy2DBadges is null ||
            _galaxyStarHalosMesh is null ||
            _galaxyHyperlanesMesh is null ||
            _galaxyMarkersMesh is null ||
            _galaxyNebulaMesh is null ||
            _galaxyExploredMistMesh is null ||
            _galaxySelectionMesh is null)
        {
            return;
        }

        _spaceAnimator.ClearGalaxy();
        ClearNodeChildren(_galaxyCelestialBodies);
        ClearNodeChildren(_galaxy3DModels);
        ClearNodeChildren(_galaxy2DBadges);

        using var nebulaSurface = new SurfaceTool();
        nebulaSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var exploredMistSurface = new SurfaceTool();
        exploredMistSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var starHaloSurface = new SurfaceTool();
        starHaloSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var hyperlaneSurface = new SurfaceTool();
        hyperlaneSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var markerSurface = new SurfaceTool();
        markerSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var selectionSurface = new SurfaceTool();
        selectionSurface.Begin(Mesh.PrimitiveType.Triangles);

        var revealedGalacticNodes = new List<Vector3>();

        for (int row = 0; row < GalaxyDimensions.Height; row++)
        {
            for (int col = 0; col < GalaxyDimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, SpaceHexRadius);
                VisibilityState vis = GetVisualVisibility(GalaxyMap.Fog, col, row);

                if (vis == VisibilityState.Unexplored)
                {
                    continue;
                }

                if (vis == VisibilityState.Explored)
                {
                    HexMeshBuilder.AddExploredMistTile(exploredMistSurface, center, SpaceHexRadius, 0.02f);
                }

                SpaceObjectKind obj = GalaxyMap.GetObject(col, row);
                if (obj == SpaceObjectKind.StarSystem)
                {
                    bool isHome = coord == GalaxyMap.HomeSystemCoord;
                    bool isVisited = GalaxySession.VisitedStarSystems.ContainsKey(coord);
                    Vector3 sysPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.38f);
                    revealedGalacticNodes.Add(new Vector3(sysPos.X, 0.08f, sysPos.Z));
                    int sysSeed = unchecked((int)ActiveSeed.Value) ^ (col * 131 + row * 977);
                    float twinklePhase = (Math.Abs(col * 37 + row * 73) % 100) / 100.0f;

                    if (_visualSkin.UseDetailedCelestialBodies)
                    {
                        if (isHome)
                        {
                            Node3D homeSun = HexMeshBuilder.CreateDetailedSunNode(sysPos, 0.38f, unchecked((int)ActiveSeed.Value));
                            _galaxyCelestialBodies.AddChild(homeSun);
                            _spaceAnimator.RegisterSun(homeSun, MapScale.Galaxy, twinklePhase);

                            // Orbiting mini-planets around Sol so Home System feels immediately alive
                            Node3D homeOrbiter = HexMeshBuilder.CreateGalaxyStarSystemNode(
                                "SolMiniOrbits",
                                sysPos,
                                Color.FromHtml("#FDE047"),
                                starEmissive: 0.0f,
                                radius: 0.01f,
                                seed: sysSeed);
                            if (homeOrbiter.GetNodeOrNull<Node3D>("StarCore") is { } dummyCore)
                            {
                                dummyCore.Visible = false;
                            }

                            _galaxyCelestialBodies.AddChild(homeOrbiter);
                            RegisterGalaxyNodeOrbits(homeOrbiter);

                            HexMeshBuilder.AddStarGlowQuad(
                                starHaloSurface,
                                new Vector3(sysPos.X, 0.055f, sysPos.Z),
                                0.92f,
                                new Color(1.0f, 0.84f, 0.34f, twinklePhase));
                        }
                        else
                        {
                            (Color starAlbedo, float starEmissive) = ((Math.Abs(col * 17 + row * 31)) % 5) switch
                            {
                                0 => (new Color(0.55f, 0.82f, 1.00f), 0.78f), // O-Bluewhite
                                1 => (new Color(1.00f, 0.84f, 0.24f), 0.75f), // G-Gold
                                2 => (new Color(1.00f, 0.50f, 0.14f), 0.78f), // K-Amber
                                3 => (new Color(0.96f, 0.24f, 0.28f), 0.82f), // M-Crimson
                                _ => (new Color(0.12f, 0.92f, 1.00f), 0.95f), // Cyan-Pulsar
                            };
                            Node3D starNode = HexMeshBuilder.CreateGalaxyStarSystemNode(
                                string.Create(CultureInfo.InvariantCulture, $"StarSystem_{col}_{row}"),
                                sysPos,
                                starAlbedo,
                                starEmissive,
                                radius: 0.28f,
                                seed: sysSeed);
                            _galaxyCelestialBodies.AddChild(starNode);
                            RegisterGalaxyNodeOrbits(starNode);

                            HexMeshBuilder.AddStarGlowQuad(
                                starHaloSurface,
                                new Vector3(sysPos.X, 0.055f, sysPos.Z),
                                0.78f,
                                starAlbedo with { A = twinklePhase });
                            HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(sysPos.X, 0.052f, sysPos.Z), 0.36f, 0.45f, 0.052f, 20, starAlbedo with { A = 0.28f });
                        }
                    }
                    else
                    {
                        _galaxyCelestialBodies.AddChild(CreateCelestialBody(
                            isHome ? "HomeStarSystem" : string.Create(CultureInfo.InvariantCulture, $"StarSystem_{col}_{row}"),
                            sysPos,
                            isHome ? 0.42f : 0.32f,
                            isHome ? new Color(1.0f, 0.88f, 0.44f) : new Color(0.96f, 0.78f, 0.42f),
                            emissiveStrength: isHome ? 2.10f : 1.45f));
                    }

                    if (isHome || isVisited)
                    {
                        HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(sysPos.X, 0.05f, sysPos.Z), 0.56f, 0.66f, 0.05f, 28, new Color(0.20f, 0.90f, 1.00f));
                    }

                    if (isHome)
                    {
                        // Golden-cyan compass reticle ring so Sol is unmistakably spotted at a glance
                        Color reticleGold = new(0.98f, 0.78f, 0.26f, 0.94f);
                        HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(sysPos.X, 0.048f, sysPos.Z), 0.80f, 0.88f, 0.048f, 32, reticleGold);
                        for (int dirIdx = 0; dirIdx < 4; dirIdx++)
                        {
                            float a = dirIdx * (MathF.PI * 0.5f);
                            var pIn = new Vector3(sysPos.X + (MathF.Cos(a) * 0.72f), 0.052f, sysPos.Z + (MathF.Sin(a) * 0.72f));
                            var pOut = new Vector3(sysPos.X + (MathF.Cos(a) * 1.04f), 0.052f, sysPos.Z + (MathF.Sin(a) * 1.04f));
                            HexMeshBuilder.AddRibbonSegment(markerSurface, pIn, pOut, 0.028f, 0.0f, reticleGold, reticleGold);
                        }
                    }
                }
                else if (obj == SpaceObjectKind.JumpGate)
                {
                    Vector3 gatePos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.16f);
                    revealedGalacticNodes.Add(new Vector3(gatePos.X, 0.08f, gatePos.Z));

                    if (_visualSkin.UseDetailedCelestialBodies)
                    {
                        Node3D gateNode = HexMeshBuilder.CreateSpaceJumpGateNode(
                            string.Create(CultureInfo.InvariantCulture, $"GalJumpGate_{col}_{row}"),
                            gatePos + new Vector3(0.0f, 0.14f, 0.0f),
                            0.42f);
                        _galaxy3DModels.AddChild(gateNode);
                        _spaceAnimator.RegisterJumpGate(gateNode, MapScale.Galaxy);
                    }
                    else
                    {
                        Node3D? gateModel = _models.Instantiate(
                            CivitasModelKind.BorderCrossing,
                            string.Create(CultureInfo.InvariantCulture, $"GalJumpGate_{col}_{row}"),
                            gatePos,
                            yawRadians: 0.0f,
                            scale: 0.58f);
                        if (gateModel is not null)
                        {
                            _galaxy3DModels.AddChild(gateModel);
                        }
                    }

                    Sprite3D? gateBadge = _badges2D.CreateMedallionSprite(
                        SymbolicBadgeKind.JumpGate,
                        string.Create(CultureInfo.InvariantCulture, $"GalJumpGate2D_{col}_{row}"),
                        new Vector3(gatePos.X, 0.34f, gatePos.Z),
                        pixelSize: 0.0058f,
                        renderPriority: 8);
                    if (gateBadge is not null)
                    {
                        _galaxy2DBadges.AddChild(gateBadge);
                    }
                }
                else if (obj == SpaceObjectKind.Nebula)
                {
                    Vector3 nebPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.06f);
                    HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(nebPos.X, 0.05f, nebPos.Z), 0.36f, 0.50f, 0.05f, 20, new Color(0.48f, 0.30f, 0.82f, 0.18f));
                    HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(nebPos.X, 0.05f, nebPos.Z), 0.16f, 0.32f, 0.05f, 18, new Color(0.32f, 0.18f, 0.62f, 0.10f));
                }
            }
        }

        if (_visualSkin.UseGalacticHyperlanes && revealedGalacticNodes.Count > 1)
        {
            var connectedNodes = new bool[revealedGalacticNodes.Count];
            int laneIndex = 0;
            for (int i = 0; i < revealedGalacticNodes.Count; i++)
            {
                Vector3 a = revealedGalacticNodes[i];
                for (int j = i + 1; j < revealedGalacticNodes.Count; j++)
                {
                    Vector3 b = revealedGalacticNodes[j];
                    if (a.DistanceSquaredTo(b) <= 58.0f)
                    {
                        connectedNodes[i] = true;
                        connectedNodes[j] = true;
                        float phase = ((laneIndex * 37) % 100) / 100.0f;
                        HexMeshBuilder.AddHyperlaneRibbonSegment(
                            hyperlaneSurface,
                            a,
                            b,
                            halfWidth: 0.11f,
                            new Color(0.36f, 0.94f, 1.00f, phase),
                            laneIndex);
                        laneIndex++;
                    }
                }
            }

            // Ensure any isolated discovered star/gate connects cleanly to its nearest neighbor
            for (int i = 0; i < revealedGalacticNodes.Count; i++)
            {
                if (connectedNodes[i])
                {
                    continue;
                }

                Vector3 a = revealedGalacticNodes[i];
                int bestJ = -1;
                float bestDistSq = float.MaxValue;
                for (int j = 0; j < revealedGalacticNodes.Count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }

                    float dSq = a.DistanceSquaredTo(revealedGalacticNodes[j]);
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestJ = j;
                    }
                }

                if (bestJ >= 0)
                {
                    float phase = ((laneIndex * 37) % 100) / 100.0f;
                    HexMeshBuilder.AddHyperlaneRibbonSegment(
                        hyperlaneSurface,
                        a,
                        revealedGalacticNodes[bestJ],
                        halfWidth: 0.11f,
                        new Color(0.36f, 0.94f, 1.00f, phase),
                        laneIndex);
                    laneIndex++;
                }
            }
        }

        RenderSpaceUnitsAndSelection(
            GalaxySession.Units,
            GalaxyDimensions,
            selectedCoord,
            selectedUnitId,
            uId => GalaxySession.GetValidMoveTargets(uId),
            _galaxy3DModels,
            _galaxy2DBadges,
            markerSurface,
            selectionSurface);

        if (_isFogEnabled)
        {
            HexMeshBuilder.AddSpaceNebulaFogSurface(
                nebulaSurface,
                GalaxyDimensions,
                SpaceHexRadius,
                SpaceNebulaApronMargin,
                y: 0.035f,
                (col, row) => GetVisualVisibility(GalaxyMap.Fog, col, row));
            _galaxyNebulaMesh.Mesh = nebulaSurface.Commit();
            _galaxyNebulaMesh.Visible = true;
            _galaxyExploredMistMesh.Mesh = exploredMistSurface.Commit();
            _galaxyExploredMistMesh.Visible = true;
        }
        else
        {
            _galaxyNebulaMesh.Mesh = new ArrayMesh();
            _galaxyNebulaMesh.Visible = false;
            _galaxyExploredMistMesh.Mesh = new ArrayMesh();
            _galaxyExploredMistMesh.Visible = false;
        }

        _galaxyStarHalosMesh.Mesh = starHaloSurface.Commit();
        _galaxyHyperlanesMesh.Mesh = hyperlaneSurface.Commit();
        _galaxyMarkersMesh.Mesh = markerSurface.Commit();
        _galaxySelectionMesh.ClearSurfaces();
        selectionSurface.Commit(_galaxySelectionMesh);
    }

    private void RegisterGalaxyNodeOrbits(Node3D starNode)
    {
        if (starNode.GetNodeOrNull<Node3D>("OrbitPivot_0") is { } p0)
        {
            _spaceAnimator.RegisterGalaxyOrbitPivot(p0, 0.68f);
        }

        if (starNode.GetNodeOrNull<Node3D>("OrbitPivot_1") is { } p1)
        {
            _spaceAnimator.RegisterGalaxyOrbitPivot(p1, -0.44f);
        }
    }

    public void SetGridVisible(bool visible)
    {
        _isGridVisible = visible;
        ApplyPresentationVisibility();
    }

    public void SetFogEnabled(
        bool enabled,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedSpaceUnitId = null,
        int? selectedPlanetUnitId = null)
    {
        if (_isFogEnabled == enabled)
        {
            return;
        }

        _isFogEnabled = enabled;
        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedPlanetUnitId);
        RefreshStarSystemDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshGalaxyDynamicVisuals(selectedCoord, selectedSpaceUnitId);
    }

    private VisibilityState GetVisualVisibility(FogGrid fog, int col, int row) =>
        _isFogEnabled ? fog.GetVisibility(col, row) : VisibilityState.Visible;

    private bool TryGetVisualVisibility(FogGrid fog, HexCoord coord, out VisibilityState vis)
    {
        if (!fog.TryGetVisibility(coord, out VisibilityState actual))
        {
            vis = VisibilityState.Unexplored;
            return false;
        }

        vis = _isFogEnabled ? actual : VisibilityState.Visible;
        return true;
    }

    public void SetSymbolic2DMode(
        bool isSymbolic2D,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedSpaceUnitId = null,
        HexCoord? citySelectedCoord = null,
        int? selectedPlanetUnitId = null)
    {
        if (_isSymbolic2DMode == isSymbolic2D)
        {
            return;
        }

        _isSymbolic2DMode = isSymbolic2D;
        ApplyPresentationVisibility();
        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedPlanetUnitId);
        RefreshStarSystemDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshGalaxyDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshCityVisuals(citySelectedCoord);
    }

    public void Set2DSkin(
        VisualSkin2DId skin,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedSpaceUnitId = null,
        HexCoord? citySelectedCoord = null,
        int? selectedPlanetUnitId = null)
    {
        if (_badges2D.ActiveSkin == skin)
        {
            return;
        }

        _badges2D.ActiveSkin = skin;
        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedPlanetUnitId);
        RefreshStarSystemDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshGalaxyDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshCityVisuals(citySelectedCoord);
    }

    public void ClearActiveCitySelection()
    {
        _activeCityPlanetCoord = null;
    }

    public bool TryPickSpaceUnitAt(
        MapScale scale,
        HexCoord coord,
        int? currentSelectedUnitId,
        out SpaceUnitState? pickedUnit)
    {
        IReadOnlyList<SpaceUnitState> units = scale switch
        {
            MapScale.StarSystem => StarSystemSession.Units,
            MapScale.Galaxy => GalaxySession.Units,
            _ => [],
        };

        var matches = new List<SpaceUnitState>();
        foreach (SpaceUnitState unit in units)
        {
            if (unit.Position == coord)
            {
                matches.Add(unit);
            }
        }

        if (matches.Count == 0)
        {
            pickedUnit = null;
            return false;
        }

        if (currentSelectedUnitId.HasValue)
        {
            for (int i = 0; i < matches.Count; i++)
            {
                if (matches[i].Id == currentSelectedUnitId.Value)
                {
                    pickedUnit = matches[(i + 1) % matches.Count];
                    return true;
                }
            }
        }

        pickedUnit = matches[0];
        return true;
    }

    public bool TryPickSpaceHex(MapScale scale, Camera3D camera, Vector2 mousePosition, out HexCoord pickedCoord)
    {
        ArgumentNullException.ThrowIfNull(camera);
        pickedCoord = default;
        if (scale is not (MapScale.StarSystem or MapScale.Galaxy))
        {
            return false;
        }

        Vector3 rayOrigin = camera.ProjectRayOrigin(mousePosition);
        Vector3 rayDir = camera.ProjectRayNormal(mousePosition);
        if (MathF.Abs(rayDir.Y) < 0.0001f)
        {
            return false;
        }

        Vector3 layerOffset = GetLayerOffset(scale);
        float layerScale = GetLayerScaleFactor(scale);
        Vector3 localOrigin = (rayOrigin - layerOffset) / layerScale;
        float t = -localOrigin.Y / rayDir.Y;
        if (t < 0.0f)
        {
            return false;
        }

        Vector3 localHit = localOrigin + (rayDir * t);
        HexCoord candidate = HexGridLayout.WorldToHex(localHit, SpaceHexRadius);
        HexMapDimensions dims = scale == MapScale.StarSystem ? StarSystemDimensions : GalaxyDimensions;
        (int col, int row) = candidate.ToOffset();
        if (!dims.IsOffsetInBounds(col, row))
        {
            return false;
        }

        pickedCoord = candidate;
        return true;
    }

    public void ClearSpacePathPreview()
    {
        if (_starSystemPathPreviewMesh is not null)
        {
            _starSystemPathPreviewMesh.Visible = false;
        }

        if (_galaxyPathPreviewMesh is not null)
        {
            _galaxyPathPreviewMesh.Visible = false;
        }
    }

    public void UpdateSpacePathPreview(
        MapScale scale,
        int unitId,
        HexCoord? hoveredCoord,
        out HexPathResult previewResult)
    {
        previewResult = HexPathResult.Unreachable;
        MeshInstance3D? meshNode = scale == MapScale.StarSystem ? _starSystemPathPreviewMesh : _galaxyPathPreviewMesh;
        ArrayMesh? arrayMesh = scale == MapScale.StarSystem ? _starSystemPathMesh : _galaxyPathMesh;
        if (meshNode is null || arrayMesh is null || _spacePathPreviewMaterial is null || !hoveredCoord.HasValue)
        {
            ClearSpacePathPreview();
            return;
        }

        HexMapDimensions dims = scale == MapScale.StarSystem ? StarSystemDimensions : GalaxyDimensions;
        (int hCol, int hRow) = hoveredCoord.Value.ToOffset();
        if (!dims.IsOffsetInBounds(hCol, hRow))
        {
            ClearSpacePathPreview();
            return;
        }

        SpaceUnitState? unit = scale == MapScale.StarSystem
            ? (StarSystemSession.TryGetUnit(unitId, out SpaceUnitState? su) ? su : null)
            : (GalaxySession.TryGetUnit(unitId, out SpaceUnitState? gu) ? gu : null);
        if (unit is null)
        {
            ClearSpacePathPreview();
            return;
        }

        if (hoveredCoord.Value == unit.Position)
        {
            previewResult = new HexPathResult(isReachable: true, steps: Array.AsReadOnly(Array.Empty<HexCoord>()), totalCost: 0);
            ClearSpacePathPreview();
            return;
        }

        previewResult = scale == MapScale.StarSystem
            ? StarSystemSession.FindPathTo(unitId, hoveredCoord.Value)
            : GalaxySession.FindPathTo(unitId, hoveredCoord.Value);

        using var pathSurface = new SurfaceTool();
        pathSurface.Begin(Mesh.PrimitiveType.Triangles);

        if (previewResult.IsReachable && previewResult.Steps.Count > 0)
        {
            BuildSpacePathArrowGeometry(pathSurface, unit.Position, previewResult.Steps);
            _spacePathPreviewMaterial.Emission = new Color(0.14f, 0.96f, 0.82f);
            _spacePathPreviewMaterial.EmissionEnergyMultiplier = 1.70f;
        }
        else
        {
            Vector3 hoverPos = HexGridLayout.GetHexCenter(hoveredCoord.Value, SpaceHexRadius, 0.14f);
            HexMeshBuilder.AddHexHighlightRing(pathSurface, hoverPos, SpaceHexRadius * 0.94f, SpaceHexRadius * 0.83f, hoverPos.Y, new Color(0.98f, 0.30f, 0.20f, 0.92f));
            HexMeshBuilder.AddFlatRing(pathSurface, hoverPos, 0.30f, 0.42f, hoverPos.Y + 0.005f, 20, new Color(1.00f, 0.62f, 0.20f, 0.86f));
            _spacePathPreviewMaterial.Emission = new Color(0.98f, 0.34f, 0.20f);
            _spacePathPreviewMaterial.EmissionEnergyMultiplier = 1.50f;
        }

        arrayMesh.ClearSurfaces();
        pathSurface.Commit(arrayMesh);
        meshNode.Visible = true;
    }

    public Node3D BuildCityLayer(HexCoord? citySelectedCoord = null)
    {
        Node3D layer = _cityRenderer.BuildCityLayer(ActiveCityMap, citySelectedCoord, _isGridVisible, _isSymbolic2DMode, _models, _badges2D);
        _dayNightWeather.AttachCityRoot(layer);
        _dayNightWeather.RefreshCityNightLights(Session, ActiveCityMap, _isSymbolic2DMode);
        return layer;
    }

    public void RefreshCityVisuals(HexCoord? citySelectedCoord = null)
    {
        _cityRenderer.RefreshCityVisuals(ActiveCityMap, citySelectedCoord, _isGridVisible, _isSymbolic2DMode, _models, _badges2D);
        _dayNightWeather.RefreshCityNightLights(Session, ActiveCityMap, _isSymbolic2DMode);
    }

    public bool TryPickCityHex(Camera3D camera, Vector2 mousePosition, out HexCoord pickedCoord) =>
        CityMapSceneRenderer.TryPickCityHex(camera, mousePosition, ActiveCityMap, _isSymbolic2DMode, out pickedCoord);

    public Vector3 GetCityFocusCenter() =>
        ActiveCityMap is not null
            ? CityMapSceneRenderer.GetCityCenter(ActiveCityMap)
            : HexGridLayout.GetMapCenter(new HexMapDimensions(CityMap.DefaultWidth, CityMap.DefaultHeight, wrapsEastWest: false), CityMapSceneRenderer.CityHexRadius);

    public bool TrySelectActiveCity(HexCoord? preferredCoord = null)
    {
        if (preferredCoord.HasValue && IsUrbanSettlementTile(preferredCoord.Value))
        {
            _activeCityPlanetCoord = preferredCoord.Value;
            Session.GetOrCreateCityMap(preferredCoord.Value);
            return true;
        }

        if (_activeCityPlanetCoord.HasValue && IsUrbanSettlementTile(_activeCityPlanetCoord.Value))
        {
            Session.GetOrCreateCityMap(_activeCityPlanetCoord.Value);
            return true;
        }

        foreach (int tileIndex in Session.Settlements.Keys)
        {
            HexCoord coord = HexCoord.FromOffset(tileIndex % PlanetDimensions.Width, tileIndex / PlanetDimensions.Width);
            _activeCityPlanetCoord = coord;
            Session.GetOrCreateCityMap(coord);
            return true;
        }

        foreach (SpecializedSiteState site in Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            if (site.Kind is SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity)
            {
                _activeCityPlanetCoord = site.Position;
                Session.GetOrCreateCityMap(site.Position);
                return true;
            }
        }

        _activeCityPlanetCoord = null;
        return false;
    }

    private bool IsUrbanSettlementTile(HexCoord coord)
    {
        if (Session.GetSettlementStage(coord) != SettlementStage.None)
        {
            return true;
        }

        return Session.Sites.TryGetSiteAt(coord, out SpecializedSiteState? site) &&
               string.Equals(site.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal) &&
               site.Kind is SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity;
    }

    public bool TryApplyCityTool(CityBuildTool tool, HexCoord coord, out string statusMessage)
    {
        if (!TrySelectActiveCity() || ActiveCityMap is not { } cityMap)
        {
            statusMessage = "Found a settlement first to build inside the City Map.";
            return false;
        }

        if (!cityMap.TryGetTile(coord, out CityTileState existing))
        {
            statusMessage = "Target hex is outside city boundaries.";
            return false;
        }

        switch (tool)
        {
            case CityBuildTool.Inspect:
                statusMessage = FormatCityTileDescription(cityMap, existing);
                return true;

            case CityBuildTool.Road:
                if (cityMap.TryBuildRoad(coord, Session.Stockpile))
                {
                    statusMessage = "Paved Road (-1 Mat, -2 Cr).";
                    return true;
                }

                statusMessage = existing.IsEmpty
                    ? "Insufficient resources for Road (need 1 Mat, 2 Cr)."
                    : "Tile is already occupied.";
                return false;

            case CityBuildTool.Residential:
            case CityBuildTool.Commercial:
            case CityBuildTool.Industrial:
                {
                    CityZoneKind zone = tool switch
                    {
                        CityBuildTool.Residential => CityZoneKind.Residential,
                        CityBuildTool.Commercial => CityZoneKind.Commercial,
                        _ => CityZoneKind.Industrial,
                    };
                    if (cityMap.TryAssignZone(coord, zone, Session.Stockpile))
                    {
                        statusMessage = string.Create(CultureInfo.InvariantCulture, $"Zoned {zone.GetDisplayName()} (-4 Cr).");
                        return true;
                    }

                    statusMessage = existing.IsEmpty
                        ? string.Create(CultureInfo.InvariantCulture, $"Insufficient Credits for {zone.GetDisplayName()} zone (need 4 Cr).")
                        : "Clear road/landmark/zone before zoning.";
                    return false;
                }

            case CityBuildTool.Granary:
            case CityBuildTool.Marketplace:
            case CityBuildTool.Barracks:
            case CityBuildTool.University:
            case CityBuildTool.PowerPlant:
            case CityBuildTool.Spaceport:
                {
                    CityLandmarkKind landmark = tool switch
                    {
                        CityBuildTool.Granary => CityLandmarkKind.Granary,
                        CityBuildTool.Marketplace => CityLandmarkKind.Marketplace,
                        CityBuildTool.Barracks => CityLandmarkKind.Barracks,
                        CityBuildTool.University => CityLandmarkKind.University,
                        CityBuildTool.PowerPlant => CityLandmarkKind.PowerPlant,
                        _ => CityLandmarkKind.Spaceport,
                    };
                    if (cityMap.TryBuildLandmark(coord, landmark, Session.Stockpile))
                    {
                        statusMessage = landmark == CityLandmarkKind.Spaceport
                            ? "Built Spaceport! Orbital & space extraction unlocked."
                            : string.Create(CultureInfo.InvariantCulture, $"Constructed {landmark.GetDisplayName()}.");
                        return true;
                    }

                    if (cityMap.HasLandmark(landmark))
                    {
                        statusMessage = string.Create(CultureInfo.InvariantCulture, $"{landmark.GetDisplayName()} already built in this city.");
                    }
                    else if (!existing.IsEmpty)
                    {
                        statusMessage = "Landmark requires an open empty hex.";
                    }
                    else
                    {
                        ResourceYield cost = CityMap.GetLandmarkCost(landmark);
                        statusMessage = string.Create(
                            CultureInfo.InvariantCulture,
                            $"Need {cost.Materials} Mat, {cost.Energy} Eng, {cost.Credits} Cr for {landmark.GetDisplayName()}.");
                    }

                    return false;
                }

            case CityBuildTool.Demolish:
                if (cityMap.TryClearTile(coord))
                {
                    statusMessage = "Cleared city tile.";
                    return true;
                }

                statusMessage = existing.Landmark == CityLandmarkKind.TownHall
                    ? "Town Hall is immutable."
                    : "Nothing to clear on this tile.";
                return false;

            default:
                statusMessage = "Unknown build tool.";
                return false;
        }
    }

    public static string FormatCityTileDescription(CityMap cityMap, CityTileState tile)
    {
        ArgumentNullException.ThrowIfNull(cityMap);
        bool connected = cityMap.IsConnectedToTownHall(tile.Coord);
        string connLabel = connected ? "Connected" : "No Road Link";

        if (tile.Landmark != CityLandmarkKind.None)
        {
            ResourceYield bonus = CityMap.GetLandmarkBonusYield(tile.Landmark);
            string bonusText = tile.Landmark == CityLandmarkKind.TownHall
                ? "Central Hub"
                : string.Create(CultureInfo.InvariantCulture, $"+{bonus.Food}F +{bonus.Materials}M +{bonus.Energy}E +{bonus.Credits}C");
            return string.Create(CultureInfo.InvariantCulture, $"{tile.Landmark.GetDisplayName()} · {bonusText} · {connLabel}");
        }

        if (tile.HasRoad)
        {
            return string.Create(CultureInfo.InvariantCulture, $"Asphalt Road · {connLabel} to Town Hall");
        }

        if (tile.Zone != CityZoneKind.None)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{tile.Zone.GetDisplayName()} Zone (Lv {tile.DevelopmentLevel}/{CityTileState.MaxDevelopmentLevel}) · {connLabel}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"Open Urban Lot · {connLabel}");
    }

    public bool TryPickPlanetHex(Camera3D camera, Vector2 mousePosition, out HexCoord pickedCoord)
    {
        ArgumentNullException.ThrowIfNull(camera);
        pickedCoord = default;

        Vector3 rayOrigin = camera.ProjectRayOrigin(mousePosition);
        Vector3 rayDir = camera.ProjectRayNormal(mousePosition);
        if (MathF.Abs(rayDir.Y) < 0.0001f)
        {
            return false;
        }

        // Intersect y = 0 hex plane using HexGridLayout
        float tZero = -rayOrigin.Y / rayDir.Y;
        if (tZero < 0.0f)
        {
            return false;
        }

        Vector3 hitZero = rayOrigin + (rayDir * tZero);
        HexCoord baseCandidate = HexGridLayout.WorldToHex(hitZero, PlanetHexRadius);

        // Intersect revealed terrain surfaces and (when 3D) the Unexplored cloud plane at y = 1.26.
        HexCoord bestCoord = baseCandidate;
        float bestRayT = float.MaxValue;
        bool matchedTile = false;

        var candidateSet = new List<HexCoord>(14);
        AddCandidateNeighborhood(candidateSet, baseCandidate);

        float cloudPlaneY = _isSymbolic2DMode ? 0.85f : 1.26f;
        float tCloud = (cloudPlaneY - rayOrigin.Y) / rayDir.Y;
        if (tCloud >= 0.0f)
        {
            Vector3 hitCloud = rayOrigin + (rayDir * tCloud);
            HexCoord cloudCandidate = HexGridLayout.WorldToHex(hitCloud, PlanetHexRadius);
            AddCandidateNeighborhood(candidateSet, cloudCandidate);
        }

        foreach (HexCoord candidate in candidateSet)
        {
            if (!TryResolveCanonicalCoord(candidate, out HexCoord canonical, out int cCol, out int cRow, enforceVisualWrapBounds: true))
            {
                continue;
            }

            VisibilityState vis = GetVisualVisibility(Session.Fog, cCol, cRow);
            float topY;
            if (vis == VisibilityState.Unexplored)
            {
                topY = cloudPlaneY;
            }
            else
            {
                topY = _isSymbolic2DMode
                    ? 0.04f
                    : GetTerrainStyle(Session.GetTerrain(cCol, cRow)).Height;
            }

            Vector3 center = HexGridLayout.GetHexCenter(candidate, PlanetHexRadius);
            var innerCenter = new Vector3(center.X, topY, center.Z);

            for (int i = 0; i < 6; i++)
            {
                Vector3 outer0 = HexGridLayout.GetCornerOffset(i, PlanetHexRadius);
                Vector3 outer1 = HexGridLayout.GetCornerOffset((i + 1) % 6, PlanetHexRadius);

                var o0 = new Vector3(center.X + outer0.X, topY, center.Z + outer0.Z);
                var o1 = new Vector3(center.X + outer1.X, topY, center.Z + outer1.Z);

                UpdateNearestHit(rayOrigin, rayDir, innerCenter, o0, o1, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                if (!_isSymbolic2DMode && vis != VisibilityState.Unexplored && topY > 0.02f)
                {
                    var b0 = new Vector3(center.X + outer0.X, 0.0f, center.Z + outer0.Z);
                    var b1 = new Vector3(center.X + outer1.X, 0.0f, center.Z + outer1.Z);
                    UpdateNearestHit(rayOrigin, rayDir, o1, o0, b0, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                    UpdateNearestHit(rayOrigin, rayDir, o1, b0, b1, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                }
            }
        }

        if (!matchedTile)
        {
            return false;
        }

        pickedCoord = bestCoord;
        return true;
    }

    public bool TryUpgradeSelectedOrActiveCamp(HexCoord? selectedCoord, out HexCoord upgradedCoord)
    {
        if (selectedCoord.HasValue && Session.TryUpgradeSpecializedSite(selectedCoord.Value))
        {
            upgradedCoord = selectedCoord.Value;
            return true;
        }

        if (selectedCoord.HasValue &&
            Session.GetSettlementStage(selectedCoord.Value) == SettlementStage.PioneerCamp &&
            Session.TryUpgradeCampToCity(selectedCoord.Value))
        {
            upgradedCoord = selectedCoord.Value;
            return true;
        }

        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            if (stage != SettlementStage.PioneerCamp)
            {
                continue;
            }

            HexCoord campCoord = HexCoord.FromOffset(
                tileIndex % PlanetDimensions.Width,
                tileIndex / PlanetDimensions.Width);
            if (Session.TryUpgradeCampToCity(campCoord))
            {
                upgradedCoord = campCoord;
                return true;
            }
        }

        foreach (SpecializedSiteState site in Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            if (Session.TryUpgradeSpecializedSite(site.Position))
            {
                upgradedCoord = site.Position;
                return true;
            }
        }

        upgradedCoord = default;
        return false;
    }

    private const float StarSystemScaleFactor = 2.2f;
    private const float GalaxyScaleFactor = 4.8f;

    public Vector3 GetWorldCenter() =>
        HexGridLayout.GetMapCenter(PlanetDimensions, PlanetHexRadius);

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
        Vector3 sunWorld = offset + (HexGridLayout.GetHexCenter(SunCoord, SpaceHexRadius) * StarSystemScaleFactor);
        Vector3 earthWorld = offset + (HexGridLayout.GetHexCenter(EarthCoord, SpaceHexRadius) * StarSystemScaleFactor);
        Vector3 moonWorld = offset + (HexGridLayout.GetHexCenter(MoonCoord, SpaceHexRadius) * StarSystemScaleFactor);
        Vector3 earthMoonCenter = (earthWorld + moonWorld) * 0.5f;
        return (sunWorld + earthMoonCenter) * 0.5f;
    }

    public Vector3 GetLayerOffset(MapScale scale)
    {
        Vector3 planetCenter = HexGridLayout.GetMapCenter(PlanetDimensions, PlanetHexRadius);
        return scale switch
        {
            MapScale.StarSystem => planetCenter - (HexGridLayout.GetMapCenter(StarSystemDimensions, SpaceHexRadius) * StarSystemScaleFactor),
            MapScale.Galaxy => planetCenter - (HexGridLayout.GetMapCenter(GalaxyDimensions, SpaceHexRadius) * GalaxyScaleFactor),
            _ => Vector3.Zero,
        };
    }

    public static float GetLayerScaleFactor(MapScale scale) => scale switch
    {
        MapScale.StarSystem => StarSystemScaleFactor,
        MapScale.Galaxy => GalaxyScaleFactor,
        _ => 1.0f,
    };

    public EconomySnapshot ComputeEconomy() =>
        new(Campaign.EmpireStockpile.ToYield(), Campaign.CalculateCombinedTurnYield());

    public bool CanUpgradeAnyCamp(HexCoord? selectedCoord)
    {
        if (selectedCoord.HasValue)
        {
            if (Session.GetSettlementStage(selectedCoord.Value) == SettlementStage.PioneerCamp)
            {
                return true;
            }

            if (CanUpgradeSpecializedSiteAt(selectedCoord.Value))
            {
                return true;
            }
        }

        if (Session.CountSettlements(SettlementStage.PioneerCamp) > 0)
        {
            return true;
        }

        foreach (SpecializedSiteState site in Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            if (CanUpgradeSpecializedSiteAt(site.Position))
            {
                return true;
            }
        }

        return false;
    }

    public bool CanUpgradeSpecializedSiteAt(HexCoord coord)
    {
        if (!Session.Sites.TryGetSiteAt(coord, out SpecializedSiteState? site) ||
            !string.Equals(site.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal))
        {
            return false;
        }

        if (!SpecializedSiteCatalog.TryGetUpgradeCost(site.Kind, out ResourceYield upgradeCost))
        {
            return false;
        }

        foreach (ResourceKind resourceKind in ResourceKindExtensions.All)
        {
            if (Session.Stockpile.Get(resourceKind) < upgradeCost.Get(resourceKind))
            {
                return false;
            }
        }

        return true;
    }

    public IReadOnlyList<LedgerEntry> BuildLedgerEntries(MapScale activeScale, bool isGridVisible, HexCoord? selectedCoord) =>
        BuildLedgerEntries(LedgerTab.Overview, activeScale, isGridVisible, selectedCoord);

    public IReadOnlyList<LedgerEntry> BuildLedgerEntries(
        LedgerTab tab,
        MapScale activeScale,
        bool isGridVisible,
        HexCoord? selectedCoord) =>
        tab switch
        {
            LedgerTab.Economy => BuildEconomyLedgerEntries(),
            LedgerTab.Sites => BuildSitesLedgerEntries(),
            LedgerTab.Borders => BuildBordersLedgerEntries(),
            LedgerTab.Diplomacy => BuildDiplomacyLedgerEntries(),
            LedgerTab.Trees => BuildTreesLedgerEntries(),
            LedgerTab.Rankings => BuildRankingsLedgerEntries(),
            _ => BuildOverviewLedgerEntries(activeScale, isGridVisible, selectedCoord),
        };

    private List<LedgerEntry> BuildOverviewLedgerEntries(MapScale activeScale, bool isGridVisible, HexCoord? selectedCoord)
    {
        var entries = new List<LedgerEntry>();

        bool isHomeSystem = ReferenceEquals(StarSystemSession, Campaign.HomeStarSystemSession);
        string systemLabel = isHomeSystem ? "Sol System" : "Outer Star System";
        string scaleInfo = activeScale switch
        {
            MapScale.City => ActiveCityMap is { } city
                ? string.Create(CultureInfo.InvariantCulture, $"City Map ({city.Dimensions.Width}x{city.Dimensions.Height}) | Pop {city.Population} | Turn {Session.TurnNumber}")
                : "City Map (No active settlement)",
            MapScale.Planet => string.Create(CultureInfo.InvariantCulture, $"{Campaign.ActivePlanetDescriptor.Name} ({PlanetDimensions.Width}x{PlanetDimensions.Height}, E-W Wrap) | Seed {ActiveSeed} | Turn {Session.TurnNumber}"),
            MapScale.StarSystem => string.Create(CultureInfo.InvariantCulture, $"{systemLabel} ({StarSystemDimensions.Width}x{StarSystemDimensions.Height}, {StarSystemMap.Fog.CountStates(VisibilityState.Visible)} Visible, {StarSystemSession.Units.Count} Ship(s))"),
            MapScale.Galaxy => string.Create(CultureInfo.InvariantCulture, $"Home Sector ({GalaxyDimensions.Width}x{GalaxyDimensions.Height}, {GalaxyMap.Fog.CountStates(VisibilityState.Visible)} Visible, {GalaxySession.Units.Count} Ship(s))"),
            _ => activeScale.ToString(),
        };
        entries.Add(new LedgerEntry("Map Scale", activeScale.ToString(), "Active Theater", scaleInfo));

        entries.Add(new LedgerEntry(
            "Cartography",
            "Grid (G) / Fog (O)",
            string.Create(CultureInfo.InvariantCulture, $"Grid {(isGridVisible ? "ON" : "OFF")} · Fog {(_isFogEnabled ? "ON" : "OFF")}"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Actual Fog: {Session.Fog.CountStates(VisibilityState.Visible)} Visible / {Session.Fog.CountStates(VisibilityState.Explored)} Explored / {Session.Fog.CountStates(VisibilityState.Unexplored)} Unexplored")));

        bool hasActivePlayerUnit = false;
        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (!unit.IsAlive || !string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                continue;
            }

            hasActivePlayerUnit = true;
            (int uCol, int uRow) = unit.Position.ToOffset();
            var tags = new List<string>(3);
            if (unit.IsFortified)
            {
                tags.Add("Fortified");
            }

            if (unit.IsStealthed)
            {
                tags.Add("Stealthed");
            }

            if (unit.BorderDefenseBonus > 0)
            {
                tags.Add(string.Create(CultureInfo.InvariantCulture, $"Border +{unit.BorderDefenseBonus} DEF"));
            }

            string tagSuffix = tags.Count > 0 ? string.Create(CultureInfo.InvariantCulture, $" [{string.Join(", ", tags)}]") : string.Empty;
            entries.Add(new LedgerEntry(
                "Unit",
                string.Create(CultureInfo.InvariantCulture, $"#{unit.Id} {unit.Spec.DisplayName}{tagSuffix}"),
                FormatOffset(uCol, uRow),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"MP {unit.MovementPoints}/{unit.MaxMovementPoints}  |  AP {unit.ActionPoints}/{unit.MaxActionPoints}  |  HP {unit.Health}/100  |  Action: {unit.Spec.PrimaryActionKind.GetDisplayName()}")));
        }

        if (!hasActivePlayerUnit)
        {
            entries.Add(new LedgerEntry(
                "Unit",
                "Ancient Settler",
                "Consumed",
                "No active units — recruit specialized units from the Planetary HUD."));
        }

        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            int col = tileIndex % PlanetDimensions.Width;
            int row = tileIndex / PlanetDimensions.Width;
            string detail = stage == SettlementStage.City
                ? "Upgraded City — Vision Radius 3"
                : "Pioneer Camp — Vision Radius 2 (Press U to Upgrade)";
            entries.Add(new LedgerEntry("Settlement", stage.ToString(), FormatOffset(col, row), detail));
        }

        if (selectedCoord.HasValue)
        {
            (int selCol, int selRow) = selectedCoord.Value.ToOffset();
            if (PlanetDimensions.IsOffsetInBounds(selCol, selRow))
            {
                if (GetVisualVisibility(Session.Fog, selCol, selRow) == VisibilityState.Unexplored)
                {
                    entries.Add(new LedgerEntry("Selected Hex", "Unexplored", FormatOffset(selCol, selRow), "Shrouded in Cloud Fog"));
                }
                else
                {
                    TerrainKind selTerrain = Session.GetTerrain(selCol, selRow);
                    string passInfo = selTerrain.IsPassableByLandUnit()
                        ? string.Create(CultureInfo.InvariantCulture, $"Passable (Cost {selTerrain.GetMovementCost()} MP)")
                        : "Impassable to Land Units";
                    entries.Add(new LedgerEntry("Selected Hex", selTerrain.GetDisplayName(), FormatOffset(selCol, selRow), passInfo));
                }
            }
        }

        if (activeScale == MapScale.StarSystem)
        {
            (int sunC, int sunR) = SunCoord.ToOffset();
            (int eC, int eR) = EarthCoord.ToOffset();
            (int mC, int mR) = MoonCoord.ToOffset();
            entries.Add(new LedgerEntry("Celestial", isHomeSystem ? "Sol (Star)" : "Central Star", FormatOffset(sunC, sunR), isHomeSystem ? "Visible — Home Star" : "Visible — System Star"));
            entries.Add(new LedgerEntry("Celestial", isHomeSystem ? "Earth (Planet)" : "Inner World", FormatOffset(eC, eR), isHomeSystem ? "Visible — Homeworld" : "Visible — Surveyed World"));
            entries.Add(new LedgerEntry("Celestial", isHomeSystem ? "Luna (Moon)" : "Satellite Moon", FormatOffset(mC, mR), "Visible — Orbiting Satellite"));
            foreach (SpaceUnitState unit in StarSystemSession.Units)
            {
                (int uC, int uR) = unit.Position.ToOffset();
                entries.Add(new LedgerEntry("Spacecraft", unit.Kind.GetDisplayName(), FormatOffset(uC, uR), string.Create(CultureInfo.InvariantCulture, $"MP {unit.MovementPoints}/{unit.MaxMovementPoints}  |  AutoExplore: {(unit.AutoExplore ? "ON" : "OFF")}")));
            }
        }
        else if (activeScale == MapScale.Galaxy)
        {
            (int hC, int hR) = HomeSystemCoord.ToOffset();
            entries.Add(new LedgerEntry("Sector", "Sol System Beacon", FormatOffset(hC, hR), string.Create(CultureInfo.InvariantCulture, $"Visited Systems: {GalaxySession.VisitedStarSystems.Count}")));
            foreach (SpaceUnitState unit in GalaxySession.Units)
            {
                (int uC, int uR) = unit.Position.ToOffset();
                entries.Add(new LedgerEntry("Starship", unit.Kind.GetDisplayName(), FormatOffset(uC, uR), string.Create(CultureInfo.InvariantCulture, $"MP {unit.MovementPoints}/{unit.MaxMovementPoints}  |  AutoExplore: {(unit.AutoExplore ? "ON" : "OFF")}")));
            }
        }

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                if (Session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                TileBorderState borderState = PlanetBorderGrid.GetTile(col, row);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                HexEdgeMask mask = PlanetBorderGrid.GetConnectionMask(col, row);
                int visibleLinks = CountVisibleBorderLinks(coord, mask);
                if (borderState.IsCrossing)
                {
                    string regime = borderState.CrossingRegime?.ToString() ?? "Unknown";
                    entries.Add(new LedgerEntry(
                        "Checkpoint",
                        "Jump Gate / Border Crossing",
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"Regime: {regime} | Visible Links: {visibleLinks}")));
                }
                else
                {
                    entries.Add(new LedgerEntry(
                        "Border Line",
                        borderState.Kind.ToString(),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"Cyan Frontier | Visible Links: {visibleLinks}")));
                }
            }
        }

        return entries;
    }

    private List<LedgerEntry> BuildEconomyLedgerEntries()
    {
        EconomySnapshot eco = ComputeEconomy();
        ResourceYield stock = eco.Stockpile;
        ResourceYield yield = eco.YieldPerTurn;
        ResourceYield tariffYield = Session.CalculateBorderTariffYield();

        var entries = new List<LedgerEntry>
        {
            new("Planetary Resource", "Food", string.Create(CultureInfo.InvariantCulture, $"{stock.Food} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Food} / Turn  |  Granary & settlement sustenance")),
            new("Planetary Resource", "Materials", string.Create(CultureInfo.InvariantCulture, $"{stock.Materials} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Materials} / Turn  |  Construction, borders & spaceports")),
            new("Planetary Resource", "Energy", string.Create(CultureInfo.InvariantCulture, $"{stock.Energy} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Energy} / Turn  |  Infrastructure, fleets & early spaceflight")),
            new("Planetary Resource", "Credits", string.Create(CultureInfo.InvariantCulture, $"{stock.Credits} Treasury"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Credits} / Turn  |  Settlement tax & crossing customs (+{tariffYield.Credits})")),
            new("Space Resource", "Space Metals", string.Create(CultureInfo.InvariantCulture, $"{stock.SpaceMetals} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.SpaceMetals} / Turn  |  Asteroid belts & outer worlds (Spaceport)")),
            new("Space Resource", "Fusion Fuel", string.Create(CultureInfo.InvariantCulture, $"{stock.FusionFuel} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.FusionFuel} / Turn  |  Lunar Helium-3 extraction (Spaceport)")),
            new("Space Resource", "Exotics", string.Create(CultureInfo.InvariantCulture, $"{stock.Exotics} Stockpile"), string.Create(CultureInfo.InvariantCulture, $"+{yield.Exotics} / Turn  |  Deep-space nebulae & jump gates (Spaceport)")),
        };

        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            int col = tileIndex % PlanetDimensions.Width;
            int row = tileIndex / PlanetDimensions.Width;
            HexCoord coord = HexCoord.FromOffset(col, row);
            ResourceYield siteYield = Session.CalculateSettlementYield(coord);
            string yieldText = string.Create(
                CultureInfo.InvariantCulture,
                $"+{siteYield.Food} Food  |  +{siteYield.Materials} Materials  |  +{siteYield.Energy} Energy  |  +{siteYield.Credits} Credits");
            entries.Add(new LedgerEntry("Settlement Yield", stage.ToString(), FormatOffset(col, row), yieldText));
        }

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                if (Session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                TileBorderState borderState = PlanetBorderGrid.GetTile(col, row);
                if (borderState.IsCrossing && !Session.IsRivalBorderTile(HexCoord.FromOffset(col, row)))
                {
                    int crossingCredits = borderState.CrossingRegime switch
                    {
                        BorderCrossingRegime.Customs => 3,
                        BorderCrossingRegime.Open => 1,
                        _ => 0,
                    };
                    string regime = borderState.CrossingRegime?.ToString() ?? "Standard";
                    entries.Add(new LedgerEntry(
                        "Border Tariff",
                        string.Create(CultureInfo.InvariantCulture, $"Crossing ({regime})"),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"+{crossingCredits} Credits / Turn")));
                }

                TileImprovementKind tileImprovement = Session.GetTileImprovement(col, row);
                if (tileImprovement != TileImprovementKind.None)
                {
                    TerrainKind impTerrain = Session.GetTerrain(col, row);
                    TileResourceDeposit? impDeposit = Session.GetResourceDeposit(col, row);
                    ResourceYield bonus = TileImprovementCatalog.GetYieldBonus(tileImprovement, impTerrain, impDeposit);
                    bool isWorked = IsWorkedByAnySettlement(HexCoord.FromOffset(col, row));
                    string statusLabel = isWorked ? "Worked" : "Unworked";
                    entries.Add(new LedgerEntry(
                        "Tile Improvement",
                        tileImprovement.GetDisplayName(),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"{FormatBonusYieldSummary(bonus)} / Turn on {impTerrain.GetDisplayName()} ({statusLabel})")));
                }

                if (Session.GetResourceDeposit(col, row) is { } deposit)
                {
                    TerrainKind terrain = Session.GetTerrain(col, row);
                    bool isWorked = IsWorkedByAnySettlement(HexCoord.FromOffset(col, row));
                    string statusLabel = isWorked ? "Worked" : "Unworked";
                    string improvementNote = tileImprovement != TileImprovementKind.None
                        ? string.Create(CultureInfo.InvariantCulture, $" [{tileImprovement.GetDisplayName()}]")
                        : string.Empty;
                    string spaceportNote = deposit.RequiresSpaceport || deposit.Kind.IsSpace() ? ", Requires Spaceport" : string.Empty;
                    string secondaryNote = deposit.SecondaryKind is { } secKind && deposit.SecondaryYieldPerTurn > 0
                        ? string.Create(CultureInfo.InvariantCulture, $" +{deposit.SecondaryYieldPerTurn} {secKind.GetDisplayName()}")
                        : string.Empty;
                    entries.Add(new LedgerEntry(
                        "Planetary Deposit",
                        string.Create(CultureInfo.InvariantCulture, $"{deposit.Flavor.GetDisplayName()} ({deposit.Kind.GetDisplayName()})"),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"+{deposit.YieldPerTurn} {deposit.Kind.GetDisplayName()}{secondaryNote} / Turn on {terrain.GetDisplayName()} ({statusLabel}{improvementNote}{spaceportNote})")));
                }
            }
        }

        for (int row = 0; row < StarSystemDimensions.Height; row++)
        {
            for (int col = 0; col < StarSystemDimensions.Width; col++)
            {
                if (StarSystemMap.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                if (StarSystemMap.GetResourceDeposit(col, row) is { } deposit)
                {
                    SpaceObjectKind spaceObject = StarSystemMap.GetObject(col, row);
                    string sysPrefix = ReferenceEquals(StarSystemSession, Campaign.HomeStarSystemSession) ? "Sol" : "Outer";
                    entries.Add(new LedgerEntry(
                        "Space Deposit",
                        string.Create(CultureInfo.InvariantCulture, $"{deposit.Flavor.GetDisplayName()} ({deposit.Kind.GetDisplayName()})"),
                        string.Create(CultureInfo.InvariantCulture, $"{sysPrefix} {FormatOffset(col, row)}"),
                        string.Create(CultureInfo.InvariantCulture, $"+{deposit.YieldPerTurn} / Turn on {spaceObject} (Spaceport Required)")));
                }
            }
        }

        Span<int> terrainCounts = stackalloc int[AllTerrains.Length];
        terrainCounts.Clear();
        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                if (Session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                int kindIndex = (int)Session.GetTerrain(col, row);
                if ((uint)kindIndex < (uint)terrainCounts.Length)
                {
                    terrainCounts[kindIndex]++;
                }
            }
        }

        foreach (TerrainKind kind in AllTerrains)
        {
            int kindIndex = (int)kind;
            int count = (uint)kindIndex < (uint)terrainCounts.Length ? terrainCounts[kindIndex] : 0;
            if (count == 0)
            {
                continue;
            }

            string note = kind.IsPassableByLandUnit()
                ? string.Create(CultureInfo.InvariantCulture, $"Passable ({kind.GetMovementCost()} MP)")
                : "Impassable to standard land units";
            entries.Add(new LedgerEntry("Surveyed Biome", kind.GetDisplayName(), string.Create(CultureInfo.InvariantCulture, $"{count} Tiles"), note));
        }

        AppendVisibleWeatherLedgerEntries(entries);
        return entries;
    }

    private void AppendVisibleWeatherLedgerEntries(List<LedgerEntry> entries)
    {
        bool hasSpaceBonus = Session.HasSpaceEraUnlocked();
        int visibleRainCount = 0;
        int visibleStormCount = 0;
        int visibleTornadoCount = 0;
        var weatherRows = new List<LedgerEntry>();

        foreach (WeatherCell cell in Session.Weather.GetActiveCells())
        {
            (int wCol, int wRow) = cell.Coord.ToOffset();
            if (GetVisualVisibility(Session.Fog, wCol, wRow) != VisibilityState.Visible)
            {
                continue;
            }

            switch (cell.Kind)
            {
                case WeatherKind.RainCloud:
                    visibleRainCount++;
                    break;
                case WeatherKind.StormCloud:
                    visibleStormCount++;
                    break;
                case WeatherKind.Tornado:
                    visibleTornadoCount++;
                    break;
            }

            TerrainKind wTerrain = Session.GetTerrain(wCol, wRow);
            string effectText = cell.Kind == WeatherKind.RainCloud && !wTerrain.IsPassableByLandUnit()
                ? (wTerrain.IsWaterTerrain() ? "No irrigation on water" : "No irrigation on impassable terrain")
                : cell.Kind.GetEffectSummary(hasSpaceBonus);
            string workedTag = IsWorkedByAnySettlement(cell.Coord) ? "Worked" : "Unworked";
            weatherRows.Add(new LedgerEntry(
                "Weather",
                cell.Kind.GetDisplayName(),
                FormatOffset(wCol, wRow),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{effectText}  |  {cell.RemainingTurns} Turn(s) left  |  {wTerrain.GetDisplayName()} ({workedTag})")));
        }

        string stormEraStatus = hasSpaceBonus
            ? "Space Era Active: Storms grant +1 Energy"
            : "Ancient Era: Rain +1 Food · Storms -1 Mat/-1 Cr · Tornado -2 Food/-2 Mat";
        entries.Add(new LedgerEntry(
            "Weather Summary",
            "Dynamic Tile Weather",
            string.Create(CultureInfo.InvariantCulture, $"{weatherRows.Count} Visible"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Rain {visibleRainCount}  |  Storm {visibleStormCount}  |  Tornado {visibleTornadoCount}  |  {stormEraStatus}")));
        entries.AddRange(weatherRows);
    }

    private List<LedgerEntry> BuildSitesLedgerEntries()
    {
        var entries = new List<LedgerEntry>();

        if (Session.Settler.IsAlive)
        {
            (int sCol, int sRow) = Session.Settler.Position.ToOffset();
            int validTargets = Session.GetValidMoveTargets().Count;
            entries.Add(new LedgerEntry(
                "Mobile Unit",
                "Settler Wagon",
                FormatOffset(sCol, sRow),
                string.Create(CultureInfo.InvariantCulture, $"MP {Session.Settler.MovementPoints}/{Session.Settler.MaxMovementPoints}  |  {validTargets} Adjacent Move Targets")));
        }

        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            int col = tileIndex % PlanetDimensions.Width;
            int row = tileIndex / PlanetDimensions.Width;
            HexCoord coord = HexCoord.FromOffset(col, row);
            ResourceYield siteYield = Session.CalculateSettlementYield(coord);
            string detail = stage == SettlementStage.City
                ? string.Create(CultureInfo.InvariantCulture, $"Ancient City  |  +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C  |  Def +4  |  Vision 3  |  Max Tier")
                : string.Create(CultureInfo.InvariantCulture, $"Pioneer Camp  |  +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C  |  Def +2  |  Vision 2  |  Upgrade Ready [U]");
            entries.Add(new LedgerEntry("Settlement", stage.ToString(), FormatOffset(col, row), detail));
        }

        foreach (SpecializedSiteState site in Session.Sites.GetSitesVisibleTo(
                     PlanetTurnSession.PlayerCivilizationId,
                     Session.Fog,
                     Session.HasPlayerCounterIntelligence))
        {
            (int sCol, int sRow) = site.Position.ToOffset();
            SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(site.Kind);
            ResourceYield siteYield = Session.CalculateSpecializedSiteYield(site.Position);
            bool isPlayerOwned = string.Equals(site.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal);

            string category = !isPlayerOwned
                ? "Rival Site"
                : site.IsConcealed
                    ? "Classified Site"
                    : "Specialized Site";
            string concealBadge = site.IsConcealed
                ? " [Classified / Area 51]"
                : spec.IsRestrictedAccess
                    ? " [Restricted]"
                    : string.Empty;
            string itemLabel = string.Create(CultureInfo.InvariantCulture, $"{site.Name} ({spec.DisplayName}){concealBadge}");

            var status = new StringBuilder();
            status.Append(string.Create(
                CultureInfo.InvariantCulture,
                $"Yield +{siteYield.Food}F +{siteYield.Materials}M +{siteYield.Energy}E +{siteYield.Credits}C"));
            if (siteYield.Exotics > 0)
            {
                status.Append(string.Create(CultureInfo.InvariantCulture, $" +{siteYield.Exotics} Exotics"));
            }

            status.Append(string.Create(CultureInfo.InvariantCulture, $"  |  Def +{spec.DefenseBonus}  |  Vis {spec.VisionRadius}"));
            if (spec.BorderTariffBonus > 0)
            {
                status.Append(string.Create(CultureInfo.InvariantCulture, $"  |  Tariff +{spec.BorderTariffBonus}C"));
            }

            if (spec.GarrisonUpkeepCredits > 0)
            {
                status.Append(string.Create(CultureInfo.InvariantCulture, $"  |  Upkeep -{spec.GarrisonUpkeepCredits}C"));
            }

            if (site.IsConcealed)
            {
                status.Append(site.IsRevealedToRivals ? "  |  Classified / Area 51 (Exposed)" : "  |  Classified / Area 51 (Hidden)");
            }

            if (isPlayerOwned &&
                spec.UpgradeTarget is { } nextKind &&
                SpecializedSiteCatalog.TryGetUpgradeCost(site.Kind, out ResourceYield upgCost))
            {
                SpecializedSiteSpec nextSpec = SpecializedSiteCatalog.GetSpec(nextKind);
                status.Append(string.Create(
                    CultureInfo.InvariantCulture,
                    $"  |  Upgrade -> {nextSpec.DisplayName} ({upgCost.Food}F {upgCost.Materials}M {upgCost.Energy}E {upgCost.Credits}C) [U]"));
            }
            else if (spec.UpgradeTarget is null)
            {
                status.Append("  |  Specialized / Max Tier");
            }

            entries.Add(new LedgerEntry(category, itemLabel, FormatOffset(sCol, sRow), status.ToString()));
        }

        (int startCol, int startRow) = SettlerStartCoord.ToOffset();
        entries.Add(new LedgerEntry("Landing Site", "Origin Grassland", FormatOffset(startCol, startRow), "Guaranteed passable campaign starting hex"));

        if (CrossingCoord.HasValue)
        {
            (int cCol, int cRow) = CrossingCoord.Value.ToOffset();
            VisibilityState vis = GetVisualVisibility(Session.Fog, cCol, cRow);
            if (vis == VisibilityState.Unexplored)
            {
                entries.Add(new LedgerEntry("Transit Node", "Border Crossing", "Unexplored", "Shrouded in Cloud Fog — Scout toward frontier border"));
            }
            else
            {
                entries.Add(new LedgerEntry("Transit Node", "Border Crossing", FormatOffset(cCol, cRow), "Active Jump Gate / Border Crossing"));
            }
        }

        (int sunC, int sunR) = SunCoord.ToOffset();
        (int eC, int eR) = EarthCoord.ToOffset();
        (int mC, int mR) = MoonCoord.ToOffset();
        (int gC, int gR) = HomeSystemCoord.ToOffset();
        entries.Add(new LedgerEntry("Star System", "Sol (Home Star)", FormatOffset(sunC, sunR), "Star System Scale — Central Star"));
        entries.Add(new LedgerEntry("Star System", "Earth (Homeworld)", FormatOffset(eC, eR), string.Create(CultureInfo.InvariantCulture, $"Star System Scale — {StarSystemMap.Planets.Count} Mapped Planetary Bodies")));
        entries.Add(new LedgerEntry("Star System", "Luna (Moon)", FormatOffset(mC, mR), "Star System Scale — Natural Satellite"));
        entries.Add(new LedgerEntry("Galaxy", "Sol Sector Beacon", FormatOffset(gC, gR), "Galaxy Scale — Home System Origin"));

        foreach (ColonizedBody colony in StarSystemSession.ColonizedPlanets.Values)
        {
            (int colC, int colR) = colony.Descriptor.SystemCoord.ToOffset();
            entries.Add(new LedgerEntry(
                "Colony",
                colony.Descriptor.Name,
                FormatOffset(colC, colR),
                string.Create(CultureInfo.InvariantCulture, $"{colony.Descriptor.Kind}  |  Turn {colony.Session.TurnNumber}  |  Settlements: {colony.Session.Settlements.Count}")));
        }

        foreach (SpaceUnitState unit in StarSystemSession.Units)
        {
            (int uC, int uR) = unit.Position.ToOffset();
            entries.Add(new LedgerEntry(
                "Space Unit",
                unit.Kind.GetDisplayName(),
                FormatOffset(uC, uR),
                string.Create(CultureInfo.InvariantCulture, $"Star System  |  MP {unit.MovementPoints}/{unit.MaxMovementPoints}")));
        }

        foreach (SpaceUnitState unit in GalaxySession.Units)
        {
            (int uC, int uR) = unit.Position.ToOffset();
            entries.Add(new LedgerEntry(
                "Galactic Unit",
                unit.Kind.GetDisplayName(),
                FormatOffset(uC, uR),
                string.Create(CultureInfo.InvariantCulture, $"Galaxy  |  MP {unit.MovementPoints}/{unit.MaxMovementPoints}")));
        }

        foreach (RivalNationLedgerSnapshot rival in Session.GetRivalLedgerSnapshots())
        {
            if (!rival.IsContacted)
            {
                continue;
            }

            if (rival.VisibleSettlerCoord is { } rSettler)
            {
                (int rsCol, int rsRow) = rSettler.ToOffset();
                entries.Add(new LedgerEntry(
                    "Rival Unit",
                    string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Settler"),
                    FormatOffset(rsCol, rsRow),
                    string.Create(CultureInfo.InvariantCulture, $"{rival.Strategy.GetDisplayName()}  |  Stance: {rival.RelationWithPlayer.Stance.GetDisplayName()}")));
            }

            foreach (HexCoord campCoord in rival.RevealedCampCoords)
            {
                (int rcCol, int rcRow) = campCoord.ToOffset();
                entries.Add(new LedgerEntry(
                    "Rival Settlement",
                    string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Pioneer Camp"),
                    FormatOffset(rcCol, rcRow),
                    string.Create(CultureInfo.InvariantCulture, $"Revealed Frontier Site  |  {rival.RelationWithPlayer.Stance.GetDisplayName()}")));
            }

            foreach (HexCoord cityCoord in rival.RevealedCityCoords)
            {
                (int rciCol, int rciRow) = cityCoord.ToOffset();
                entries.Add(new LedgerEntry(
                    "Rival Settlement",
                    string.Create(CultureInfo.InvariantCulture, $"{rival.Name} Ancient City"),
                    FormatOffset(rciCol, rciRow),
                    string.Create(CultureInfo.InvariantCulture, $"Revealed Urban Center  |  {rival.RelationWithPlayer.Stance.GetDisplayName()}")));
            }
        }

        return entries;
    }

    private List<LedgerEntry> BuildBordersLedgerEntries()
    {
        int visibleBorders = 0;
        int visibleCrossings = 0;

        var tileRows = new List<LedgerEntry>();
        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                TileBorderState borderState = PlanetBorderGrid.GetTile(col, row);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                if (Session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                visibleBorders++;
                HexCoord coord = HexCoord.FromOffset(col, row);
                HexEdgeMask mask = PlanetBorderGrid.GetConnectionMask(col, row);
                int visibleLinks = CountVisibleBorderLinks(coord, mask);
                bool isRivalBorder = Session.IsRivalBorderTile(coord);
                string ownerLabel = isRivalBorder ? "Rival Frontier" : "Player Cyan Ribbon";

                if (borderState.IsCrossing)
                {
                    visibleCrossings++;
                    string regime = borderState.CrossingRegime?.ToString() ?? "Standard";
                    tileRows.Add(new LedgerEntry(
                        isRivalBorder ? "Rival Checkpoint" : "Checkpoint",
                        "Border Crossing",
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"Regime: {regime}  |  Visible Links: {visibleLinks}")));
                }
                else
                {
                    tileRows.Add(new LedgerEntry(
                        "Frontier Tile",
                        borderState.Kind.ToString(),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"{ownerLabel}  |  Visible Links: {visibleLinks}")));
                }
            }
        }

        var entries = new List<LedgerEntry>(tileRows.Count + 2)
        {
            new(
                "Summary",
                "Tile-Owned Border Network",
                string.Create(CultureInfo.InvariantCulture, $"{visibleBorders} Revealed"),
                string.Create(CultureInfo.InvariantCulture, $"{visibleCrossings} Revealed Crossing(s)  |  E-W Cylindrical Wrap: {(PlanetDimensions.WrapsEastWest ? "Enabled" : "Disabled")}")),
        };

        if (tileRows.Count == 0)
        {
            entries.Add(new LedgerEntry(
                "Reconnaissance",
                "Frontier Shrouded",
                "Unexplored",
                "Move the Settler or expand settlements to reveal tile-owned civilization borders."));
        }
        else
        {
            entries.AddRange(tileRows);
        }

        return entries;
    }

    private List<LedgerEntry> BuildDiplomacyLedgerEntries()
    {
        IReadOnlyList<RivalNationLedgerSnapshot> rivals = Session.GetRivalLedgerSnapshots();
        int contactedCount = 0;
        foreach (RivalNationLedgerSnapshot rival in rivals)
        {
            if (rival.IsContacted)
            {
                contactedCount++;
            }
        }

        var entries = new List<LedgerEntry>(rivals.Count + 2)
        {
            new(
                "Sovereign",
                "Player Polity (Terran Pioneers)",
                "Active",
                string.Create(CultureInfo.InvariantCulture, $"Ancient Era  |  Turn {Session.TurnNumber}  |  Seed {ActiveSeed}")),
            new(
                "Envoys",
                "Simulated Rival Polities",
                string.Create(CultureInfo.InvariantCulture, $"{contactedCount}/{rivals.Count} Contacted"),
                "Impersonal state diplomacy driven by border proximity, crossing tariffs, and strategy weights."),
        };

        foreach (RivalNationLedgerSnapshot rival in rivals)
        {
            if (!rival.IsContacted)
            {
                entries.Add(new LedgerEntry(
                    "Uncharted Polity",
                    "Unknown Civilization",
                    "Unexplored Fog",
                    "Beyond explored frontier — dispatch Settler to establish diplomatic contact."));
                continue;
            }

            string stanceText = rival.RelationWithPlayer.Stance.GetDisplayName();
            string scoreText = rival.RelationWithPlayer.RelationScore >= 0
                ? string.Create(CultureInfo.InvariantCulture, $"+{rival.RelationWithPlayer.RelationScore}")
                : rival.RelationWithPlayer.RelationScore.ToString(CultureInfo.InvariantCulture);
            string location = rival.RevealedCityCoords.Count > 0
                ? FormatOffset(rival.RevealedCityCoords[0].ToOffset().Column, rival.RevealedCityCoords[0].ToOffset().Row)
                : rival.RevealedCampCoords.Count > 0
                    ? FormatOffset(rival.RevealedCampCoords[0].ToOffset().Column, rival.RevealedCampCoords[0].ToOffset().Row)
                    : rival.VisibleSettlerCoord is { } unitCoord
                        ? FormatOffset(unitCoord.ToOffset().Column, unitCoord.ToOffset().Row)
                        : "Contacted";

            string crossingText = rival.CrossingRegime?.ToString() ?? "Unknown";
            entries.Add(new LedgerEntry(
                string.Create(CultureInfo.InvariantCulture, $"State ({rival.Strategy.GetDisplayName()})"),
                rival.Name,
                location,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Stance: {stanceText} ({scoreText})  |  Crossing: {crossingText}  |  Sites: {rival.RevealedSettlementCount}  |  {rival.LastActionSummary}")));
        }

        return entries;
    }

    private List<LedgerEntry> BuildTreesLedgerEntries()
    {
        ProgressionState progression = Session.Progression;
        var entries = new List<LedgerEntry>(progression.Graph.Nodes.Count);

        foreach (ProgressionTreeKind tree in ProgressionTreeKindExtensions.All)
        {
            foreach (ProgressionEra era in ProgressionEraExtensions.All)
            {
                IReadOnlyList<ProgressionNode> nodes = progression.Graph.GetNodesInTree(tree, era);
                foreach (ProgressionNode node in nodes)
                {
                    ProgressionDecisionPreview preview = progression.PreviewUnlock(node.Id);
                    string category = string.Create(
                        CultureInfo.InvariantCulture,
                        $"{tree.GetDisplayName()} · {era.GetDisplayName()}");
                    string forkTag = node.ExclusiveBranchGroupId is null ? string.Empty : " [Fork]";
                    string item = string.Create(
                        CultureInfo.InvariantCulture,
                        $"{node.Name}{forkTag} ({node.CreditCost} Cr)");
                    string badge = string.Create(
                        CultureInfo.InvariantCulture,
                        $"[{preview.Status.GetBadgeLabel()}]");

                    string details = FormatProgressionDetails(progression, node, preview);
                    entries.Add(new LedgerEntry(
                        category,
                        item,
                        badge,
                        details,
                        ProgressionNodeId: node.Id,
                        NodeStatus: preview.Status));
                }
            }
        }

        return entries;
    }

    private static string FormatProgressionDetails(
        ProgressionState progression,
        ProgressionNode node,
        ProgressionDecisionPreview preview)
    {
        var sb = new StringBuilder();

        if (preview.DirectBranchLocks.Count > 0)
        {
            sb.Append("Locks Branch: ");
            AppendNodeNames(sb, preview.DirectBranchLocks);
            sb.Append("  |  ");
        }

        if (preview.CrossTreeForbiddenNodes.Count > 0)
        {
            sb.Append("Cross-Tree Forbids: ");
            AppendNodeNames(sb, preview.CrossTreeForbiddenNodes);
            sb.Append("  |  ");
        }

        if (preview.CrossTreeUnlockedNodes.Count > 0)
        {
            AppendSplitCrossTreeUnlocks(sb, preview.CrossTreeUnlockedNodes, preview.CreditsAfterUnlock, "  |  ");
        }

        if (preview.CrossTreeConditionalNodes.Count > 0)
        {
            sb.Append("Cross-Tree Path: ");
            AppendConditionalCrossTreeNodes(sb, progression, node.Id, preview.CrossTreeConditionalNodes);
            sb.Append("  |  ");
        }

        if (preview.BlockingUnlockedNodes.Count > 0)
        {
            sb.Append("Blocked By: ");
            AppendNodeNames(sb, preview.BlockingUnlockedNodes);
            sb.Append("  |  ");
        }
        else if (preview.MissingPrerequisites.Count > 0)
        {
            sb.Append("Needs: ");
            AppendNodeNames(sb, preview.MissingPrerequisites);
            sb.Append("  |  ");
        }

        sb.Append(node.Summary);
        return sb.ToString();
    }

    private static void AppendSplitCrossTreeUnlocks(
        StringBuilder sb,
        IReadOnlyList<ProgressionNode> nodes,
        int creditsAfterUnlock,
        string separator)
    {
        var affordable = new List<ProgressionNode>();
        var creditGated = new List<ProgressionNode>();
        for (int i = 0; i < nodes.Count; i++)
        {
            ProgressionNode candidate = nodes[i];
            if (creditsAfterUnlock >= candidate.CreditCost)
            {
                affordable.Add(candidate);
            }
            else
            {
                creditGated.Add(candidate);
            }
        }

        if (affordable.Count > 0)
        {
            sb.Append("Cross-Tree Unlocks Now: ");
            AppendNodeNames(sb, affordable);
            sb.Append(separator);
        }

        if (creditGated.Count > 0)
        {
            sb.Append("Cross-Tree Credit-Locked: ");
            for (int i = 0; i < creditGated.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                ProgressionNode candidate = creditGated[i];
                sb.Append(string.Create(CultureInfo.InvariantCulture, $"{candidate.Name} (needs {candidate.CreditCost} Cr)"));
            }

            sb.Append(separator);
        }
    }

    private static void AppendConditionalCrossTreeNodes(
        StringBuilder sb,
        ProgressionState progression,
        string sourceNodeId,
        IReadOnlyList<ProgressionNode> nodes)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append("; ");
            }

            ProgressionNode candidate = nodes[i];
            sb.Append(candidate.Name);
            sb.Append(" (also needs ");
            bool firstReq = true;
            foreach (string reqId in candidate.RequiresNodeIds)
            {
                if (string.Equals(reqId, sourceNodeId, StringComparison.Ordinal) || progression.IsUnlocked(reqId))
                {
                    continue;
                }

                if (!firstReq)
                {
                    sb.Append(", ");
                }

                sb.Append(progression.Graph.GetNode(reqId).Name);
                firstReq = false;
            }

            sb.Append(')');
        }
    }

    private static void AppendNodeNames(StringBuilder sb, IReadOnlyList<ProgressionNode> nodes)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.Append(nodes[i].Name);
        }
    }

    private List<LedgerEntry> BuildRankingsLedgerEntries()
    {
        int visible = Session.Fog.CountStates(VisibilityState.Visible);
        int explored = Session.Fog.CountStates(VisibilityState.Explored);
        int revealed = visible + explored;
        int camps = Session.CountSettlements(SettlementStage.PioneerCamp);
        int cities = Session.CountSettlements(SettlementStage.City);
        EconomySnapshot eco = ComputeEconomy();
        ResourceYield yield = eco.YieldPerTurn;
        int starVisible = StarSystemMap.Fog.CountStates(VisibilityState.Visible);
        int galaxyVisible = GalaxyMap.Fog.CountStates(VisibilityState.Visible);

        int visibleBorders = CountRevealedBorderTiles();
        var entries = new List<LedgerEntry>
        {
            new("Territorial", "Planetary Footprint", string.Create(CultureInfo.InvariantCulture, $"{revealed}/{PlanetDimensions.TotalTiles} Hexes"), string.Create(CultureInfo.InvariantCulture, $"{visible} Active Vision  |  {visibleBorders} Revealed Border Tiles")),
            new("Civic", "Settlements Founded", string.Create(CultureInfo.InvariantCulture, $"{camps + cities} Total"), string.Create(CultureInfo.InvariantCulture, $"{camps} Pioneer Camp(s)  |  {cities} Ancient City(s)")),
            new("Economic", "Planetary Net Output", string.Create(CultureInfo.InvariantCulture, $"+{yield.TotalPlanetary} / Turn"), string.Create(CultureInfo.InvariantCulture, $"Food +{yield.Food}  |  Mat +{yield.Materials}  |  Eng +{yield.Energy}  |  Cr +{yield.Credits}")),
            new("Exploration", "Multi-Scale Reach", "3 Scales", string.Create(CultureInfo.InvariantCulture, $"{Campaign.ActivePlanetDescriptor.Name} {revealed}  |  Star System {starVisible}  |  Galaxy {galaxyVisible}  |  Colonies {StarSystemSession.ColonizedPlanets.Count}")),
            new("Scientific", "Research Discipline", "Active", string.Create(CultureInfo.InvariantCulture, $"Spaceport: {(Session.HasSpaceport ? "Operational" : "Not Built")}  |  Turn {Session.TurnNumber}")),
            new("Intelligence", "Signals & Dossiers", "Active", "Fog-of-War isolation enforced across all simulated polities."),
        };

        foreach (RivalNationLedgerSnapshot rival in Session.GetRivalLedgerSnapshots())
        {
            if (!rival.IsContacted)
            {
                entries.Add(new LedgerEntry("Rival Polity", "Uncharted State", "Unexplored", "Shrouded in Fog — unknown standings."));
                continue;
            }

            entries.Add(new LedgerEntry(
                "Rival Polity",
                rival.Name,
                string.Create(CultureInfo.InvariantCulture, $"{rival.RevealedSettlementCount} Site(s)"),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{rival.Strategy.GetDisplayName()}  |  {rival.RelationWithPlayer.Stance.GetDisplayName()} ({rival.RelationWithPlayer.RelationScore})  |  Borders: {rival.RevealedBorderCount}")));
        }

        return entries;
    }

    private Vector3 GetTileTopPosition(HexCoord coord) =>
        GetActiveTileTopPosition(coord);

    private Vector3 GetTileTopPosition3D(HexCoord coord)
    {
        if (!TryResolveCanonicalCoord(coord, out _, out int col, out int row))
        {
            return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, 0.24f);
        }

        float height = GetTerrainStyle(Session.GetTerrain(col, row)).Height;
        return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, height);
    }

    private static void AddCandidateNeighborhood(List<HexCoord> target, HexCoord center)
    {
        if (!target.Contains(center))
        {
            target.Add(center);
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            HexCoord n = center.Neighbor(dir);
            if (!target.Contains(n))
            {
                target.Add(n);
            }
        }
    }

    private bool TryResolveCanonicalCoord(
        HexCoord coord,
        out HexCoord canonical,
        out int col,
        out int row,
        bool enforceVisualWrapBounds = false)
    {
        (int rawCol, int rawRow) = coord.ToOffset();
        if (!PlanetDimensions.IsRowInBounds(rawRow))
        {
            canonical = default;
            col = 0;
            row = 0;
            return false;
        }

        if (PlanetDimensions.WrapsEastWest)
        {
            if (enforceVisualWrapBounds &&
                (rawCol < -PlanetWrapMarginCols || rawCol >= PlanetDimensions.Width + PlanetWrapMarginCols))
            {
                canonical = default;
                col = 0;
                row = 0;
                return false;
            }

            col = PlanetDimensions.WrapOffsetColumn(rawCol);
            row = rawRow;
            canonical = HexCoord.FromOffset(col, row);
            return true;
        }

        if (!PlanetDimensions.IsOffsetInBounds(rawCol, rawRow))
        {
            canonical = default;
            col = 0;
            row = 0;
            return false;
        }

        col = rawCol;
        row = rawRow;
        canonical = coord;
        return true;
    }

    private Vector3 GetActiveTileTopPosition(HexCoord coord)
    {
        if (_isSymbolic2DMode)
        {
            return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, 0.04f);
        }

        return GetTileTopPosition3D(coord);
    }

    private void AddCoastShorelineRims(SurfaceTool surface, HexCoord coord, Vector3 center, float coastHeight)
    {
        Color rimColor = Color.FromHtml("#96E6F2");
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!PlanetDimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
            {
                continue;
            }

            (int nCol, int nRow) = neighbor.ToOffset();
            TerrainKind neighborTerrain = Session.GetTerrain(nCol, nRow);
            if (!neighborTerrain.IsWaterTerrain())
            {
                HexMeshBuilder.AddShorelineRim(surface, center, PlanetHexRadius, coastHeight, dir, rimColor);
            }
        }
    }

    private void AddCivilizationBorderLine(
        SurfaceTool borderSurface,
        HexCoord coord,
        Vector3 center,
        float elevation,
        BorderTileKind kind,
        HexEdgeMask connections)
    {
        float halfWidth = kind switch
        {
            BorderTileKind.Fence => 0.025f,
            BorderTileKind.Wall => 0.029f,
            _ => 0.032f,
        };

        float y = elevation + 0.022f;
        Vector3 hub = new(center.X, y, center.Z);
        HexMeshBuilder.AddHexCap(
            borderSurface,
            hub,
            halfWidth * 1.15f,
            y,
            y + 0.018f,
            CivilizationBorderColor,
            CivilizationBorderSideColor);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            float edgeY = GetSharedBorderEdgeHeight(coord, dir, elevation);
            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            var end = new Vector3(edgeMid.X, edgeY, edgeMid.Z);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                hub,
                end,
                halfWidth,
                0.018f,
                CivilizationBorderColor,
                CivilizationBorderSideColor);
        }
    }

    public void Dispose()
    {
        _dayNightWeather.Dispose();
        _cityRenderer.Dispose();
        _models.Dispose();
        _badges2D.Dispose();
    }

    private void ApplyPresentationVisibility()
    {
        bool is3D = !_isSymbolic2DMode;
        bool is2D = _isSymbolic2DMode;

        if (_planetTerrain3DMesh is not null) _planetTerrain3DMesh.Visible = is3D;
        if (_planetWater3DMesh is not null) _planetWater3DMesh.Visible = is3D;
        if (_planetCoastGlowMesh is not null) _planetCoastGlowMesh.Visible = is3D && !_visualSkin.UseOrganicPlanetTerrain;
        if (_planetBiomeEmissiveMesh is not null) _planetBiomeEmissiveMesh.Visible = is3D;
        if (_planetPropModels is not null) _planetPropModels.Visible = is3D;
        if (_planetBorder3DMesh is not null) _planetBorder3DMesh.Visible = is3D;
        if (_planetCrossingBeaconsMesh is not null) _planetCrossingBeaconsMesh.Visible = is3D;
        if (_planetFog3DCloudsMesh is not null) _planetFog3DCloudsMesh.Visible = is3D;
        if (_planetFog3DMistMesh is not null) _planetFog3DMistMesh.Visible = is3D;
        if (_planetEntitiesMesh is not null) _planetEntitiesMesh.Visible = is3D;
        if (_planetResourceEmissiveMesh is not null) _planetResourceEmissiveMesh.Visible = is3D;
        if (_planetDynamicModels is not null) _planetDynamicModels.Visible = is3D;
        if (_planetGrid3DLines is not null) _planetGrid3DLines.Visible = is3D && _isGridVisible;

        if (_planetTerrain2DMesh is not null) _planetTerrain2DMesh.Visible = is2D;
        if (_planet2DTerrainDecals is not null) _planet2DTerrainDecals.Visible = is2D;
        if (_planetBorder2DMesh is not null) _planetBorder2DMesh.Visible = is2D;
        if (_planetFog2DCloudsMesh is not null) _planetFog2DCloudsMesh.Visible = is2D;
        if (_planetFog2DMistMesh is not null) _planetFog2DMistMesh.Visible = is2D;
        if (_planet2DDynamicBadges is not null) _planet2DDynamicBadges.Visible = is2D;
        if (_planetGrid2DLines is not null) _planetGrid2DLines.Visible = is2D && _isGridVisible;

        if (_starSystemGridLines is not null) _starSystemGridLines.Visible = _isGridVisible;
        if (_starSystem3DModels is not null) _starSystem3DModels.Visible = is3D;
        if (_starSystem2DBadges is not null) _starSystem2DBadges.Visible = is2D;

        if (_galaxyGridLines is not null) _galaxyGridLines.Visible = _isGridVisible;
        if (_galaxy3DModels is not null) _galaxy3DModels.Visible = is3D;
        if (_galaxy2DBadges is not null) _galaxy2DBadges.Visible = is2D;

        _cityRenderer.ApplyPresentationVisibility(_isGridVisible, _isSymbolic2DMode);
        _dayNightWeather.ApplyPresentationVisibility(_isSymbolic2DMode);
    }

    private IEnumerable<HexCoord> EnumerateWrappedPlanetCoords(HexCoord canonicalCoord)
    {
        yield return canonicalCoord;

        if (!PlanetDimensions.WrapsEastWest)
        {
            yield break;
        }

        (int col, int row) = canonicalCoord.ToOffset();
        if (col < PlanetWrapMarginCols)
        {
            yield return HexCoord.FromOffset(col + PlanetDimensions.Width, row);
        }

        if (col >= PlanetDimensions.Width - PlanetWrapMarginCols)
        {
            yield return HexCoord.FromOffset(col - PlanetDimensions.Width, row);
        }
    }

    private void RenderRevealedRivalEntities(
        SurfaceTool entityShaded,
        SurfaceTool entityEmissive,
        HashSet<HexCoord> occupiedCenterCoords)
    {
        foreach (RivalNationState rival in Session.RivalNations)
        {
            Color factionColor = Color.FromHtml(rival.PrimaryColorHex);
            string safeTag = rival.CivilizationId.Replace('-', '_');

            if (rival.SettlerPosition is { } settlerCoord &&
                TryGetVisualVisibility(Session.Fog, settlerCoord, out VisibilityState unitVis) &&
                unitVis == VisibilityState.Visible)
            {
                occupiedCenterCoords.Add(settlerCoord);
                foreach (HexCoord visualPos in EnumerateWrappedPlanetCoords(settlerCoord))
                {
                    Vector3 pos3D = GetTileTopPosition3D(visualPos);
                    if (!TryAddDynamicModel(CivitasModelKind.SettlerWagon, $"RivalSettler_{safeTag}_{visualPos.Q}_{visualPos.R}", pos3D, yawRadians: 0.35f))
                    {
                        HexMeshBuilder.AddSettlerWagon(entityShaded, entityEmissive, pos3D);
                    }

                    Vector3 ringPos = GetActiveTileTopPosition(visualPos);
                    HexMeshBuilder.AddHexHighlightRing(
                        entityEmissive,
                        ringPos,
                        PlanetHexRadius * 0.90f,
                        PlanetHexRadius * 0.78f,
                        ringPos.Y + 0.024f,
                        factionColor);

                    Vector3 badgePos = HexGridLayout.GetHexCenter(visualPos, PlanetHexRadius, 0.64f);
                    AddPlanet2DBadge(SymbolicBadgeKind.SettlerWagon, $"BadgeRivalSettler_{safeTag}_{visualPos.Q}_{visualPos.R}", badgePos, pixelSize: 0.0062f, renderPriority: 9, factionColor: factionColor);
                }
            }

            RenderRivalSiteGroup(
                rival.CampPositions,
                CivitasModelKind.PioneerCamp,
                SymbolicBadgeKind.PioneerCamp,
                $"RivalCamp_{safeTag}",
                $"BadgeRivalCamp_{safeTag}",
                badgePixelSize: 0.0064f,
                factionColor,
                entityShaded,
                entityEmissive,
                occupiedCenterCoords,
                isCity: false);

            RenderRivalSiteGroup(
                rival.CityPositions,
                CivitasModelKind.AncientCity,
                SymbolicBadgeKind.AncientCity,
                $"RivalCity_{safeTag}",
                $"BadgeRivalCity_{safeTag}",
                badgePixelSize: 0.0068f,
                factionColor,
                entityShaded,
                entityEmissive,
                occupiedCenterCoords,
                isCity: true);

            foreach (HexCoord borderCoord in rival.OwnedBorderCoords)
            {
                if (!TryGetVisualVisibility(Session.Fog, borderCoord, out VisibilityState vis) || vis == VisibilityState.Unexplored)
                {
                    continue;
                }

                TileBorderState borderState = PlanetBorderGrid.GetTile(borderCoord);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                HexEdgeMask connections = PlanetBorderGrid.GetConnectionMask(borderCoord);
                foreach (HexCoord visualPos in EnumerateWrappedPlanetCoords(borderCoord))
                {
                    Vector3 center = HexGridLayout.GetHexCenter(visualPos, PlanetHexRadius);
                    float y = GetActiveTileTopPosition(visualPos).Y + 0.028f;
                    HexMeshBuilder.AddHexCap(entityEmissive, new Vector3(center.X, y, center.Z), 0.09f, y, y + 0.025f, factionColor, factionColor);
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (!connections.HasEdge(dir))
                        {
                            continue;
                        }

                        Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
                        HexMeshBuilder.AddRibbonSegment(
                            entityEmissive,
                            new Vector3(center.X, y, center.Z),
                            new Vector3(edgeMid.X, y, edgeMid.Z),
                            0.06f,
                            0.024f,
                            factionColor,
                            factionColor);
                    }
                }
            }
        }
    }

    private void RenderRivalSiteGroup(
        IReadOnlyList<HexCoord> coords,
        CivitasModelKind modelKind,
        SymbolicBadgeKind badgeKind,
        string modelPrefix,
        string badgePrefix,
        float badgePixelSize,
        Color factionColor,
        SurfaceTool entityShaded,
        SurfaceTool entityEmissive,
        HashSet<HexCoord> occupiedCenterCoords,
        bool isCity)
    {
        float outerRadius = PlanetHexRadius * (isCity ? 0.92f : 0.90f);
        float innerRadius = PlanetHexRadius * (isCity ? 0.80f : 0.78f);

        foreach (HexCoord siteCoord in coords)
        {
            if (!TryGetVisualVisibility(Session.Fog, siteCoord, out VisibilityState vis) || vis == VisibilityState.Unexplored)
            {
                continue;
            }

            occupiedCenterCoords.Add(siteCoord);
            foreach (HexCoord visualPos in EnumerateWrappedPlanetCoords(siteCoord))
            {
                Vector3 siteTop = GetTileTopPosition3D(visualPos);
                if (!TryAddDynamicModel(modelKind, $"{modelPrefix}_{visualPos.Q}_{visualPos.R}", siteTop))
                {
                    if (isCity)
                    {
                        HexMeshBuilder.AddCity(entityShaded, entityEmissive, siteTop);
                    }
                    else
                    {
                        HexMeshBuilder.AddPioneerCamp(entityShaded, entityEmissive, siteTop);
                    }
                }

                Vector3 ringPos = GetActiveTileTopPosition(visualPos);
                HexMeshBuilder.AddHexHighlightRing(
                    entityEmissive,
                    ringPos,
                    outerRadius,
                    innerRadius,
                    ringPos.Y + 0.024f,
                    factionColor);

                Vector3 badgePos = HexGridLayout.GetHexCenter(visualPos, PlanetHexRadius, 0.64f);
                AddPlanet2DBadge(badgeKind, $"{badgePrefix}_{visualPos.Q}_{visualPos.R}", badgePos, pixelSize: badgePixelSize, renderPriority: 8, factionColor: factionColor);
            }
        }
    }

    private void AddPlanet2DBadge(
        SymbolicBadgeKind kind,
        string name,
        Vector3 position,
        float pixelSize,
        int renderPriority,
        Color? factionColor = null,
        bool isStealthed = false)
    {
        if (_planet2DDynamicBadges is null)
        {
            return;
        }

        Sprite3D? sprite = _badges2D.CreateMedallionSprite(kind, name, position, pixelSize, renderPriority, factionColor, isStealthed);
        if (sprite is not null)
        {
            _planet2DDynamicBadges.AddChild(sprite);
        }
    }

    private void TryAdd2DTerrainDecal(Node3D decalsRoot, SymbolicBadgeKind kind, string name, Vector3 center)
    {
        Sprite3D? decal = _badges2D.CreateFlatTerrainDecal(
            kind,
            name,
            new Vector3(center.X, 0.052f, center.Z),
            pixelSize: kind == SymbolicBadgeKind.TerrainHills ? 0.0080f : 0.0086f,
            renderPriority: 1);
        if (decal is not null)
        {
            decalsRoot.AddChild(decal);
        }
    }

    private static void Add2DCivilizationBorderLine(SurfaceTool borderSurface, Vector3 center, HexEdgeMask connections)
    {
        const float glowY = 0.068f;
        const float coreY = 0.072f;
        var hubGlow = new Vector3(center.X, glowY, center.Z);
        var hubCore = new Vector3(center.X, coreY, center.Z);

        HexMeshBuilder.AddFlatRing(borderSurface, hubGlow, 0.0f, 0.125f, glowY, 16, CivilizationBorder2DGlowColor);
        HexMeshBuilder.AddFlatRing(borderSurface, hubCore, 0.0f, 0.070f, coreY, 16, CivilizationBorder2DCoreColor);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            var endGlow = new Vector3(edgeMid.X, glowY, edgeMid.Z);
            var endCore = new Vector3(edgeMid.X, coreY, edgeMid.Z);
            HexMeshBuilder.AddRibbonSegment(borderSurface, hubGlow, endGlow, 0.125f, 0.0f, CivilizationBorder2DGlowColor, CivilizationBorder2DGlowColor);
            HexMeshBuilder.AddRibbonSegment(borderSurface, hubCore, endCore, 0.066f, 0.0f, CivilizationBorder2DCoreColor, CivilizationBorder2DCoreColor);
        }
    }

    private static void Add2DCivilizationBorderCrossingStubs(SurfaceTool borderSurface, Vector3 center, HexEdgeMask connections)
    {
        const float glowY = 0.068f;
        const float coreY = 0.072f;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            Vector3 stubStart = center.Lerp(edgeMid, 0.58f);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                new Vector3(stubStart.X, glowY, stubStart.Z),
                new Vector3(edgeMid.X, glowY, edgeMid.Z),
                0.125f,
                0.0f,
                CivilizationBorder2DGlowColor,
                CivilizationBorder2DGlowColor);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                new Vector3(stubStart.X, coreY, stubStart.Z),
                new Vector3(edgeMid.X, coreY, edgeMid.Z),
                0.066f,
                0.0f,
                CivilizationBorder2DCoreColor,
                CivilizationBorder2DCoreColor);
        }
    }

    private static void ClearNodeChildren(Node3D? parent)
    {
        if (parent is null)
        {
            return;
        }

        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    private bool TryAddDynamicModel(
        CivitasModelKind kind,
        string nodeName,
        Vector3 position,
        float yawRadians = 0.0f,
        float scale = 1.0f)
    {
        if (_planetDynamicModels is null)
        {
            return false;
        }

        Node3D? model = _models.Instantiate(kind, nodeName, position, yawRadians, scale);
        if (model is null)
        {
            return false;
        }

        _planetDynamicModels.AddChild(model);
        return true;
    }

    private void AddForestFeature(
        SurfaceTool fallbackSurface,
        Node3D propModels,
        Vector3 tileTop,
        int col,
        int row,
        int seed,
        bool leaveCenterCorridorClear,
        HexEdgeMask borderMask)
    {
        uint hash = unchecked((uint)seed);
        float baseYaw = (hash & 0xFF) / 256.0f * MathF.Tau;
        float baseScale = 0.92f + (((hash >> 8) & 0x3F) / 63.0f * 0.20f);

        if (leaveCenterCorridorClear)
        {
            // Place two compact clusters (max rotated radius ~0.16) at radius ~0.48 along directions clear of active border links.
            (Vector3 offsetA, Vector3 offsetB) = ResolveClearForestOffsets(borderMask);
            const float corridorScale = 0.38f;
            Node3D? westCluster = _models.Instantiate(
                CivitasModelKind.PineCluster,
                string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}_A"),
                tileTop + offsetA,
                baseYaw,
                corridorScale);
            Node3D? eastCluster = westCluster is not null
                ? _models.Instantiate(
                    CivitasModelKind.PineCluster,
                    string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}_B"),
                    tileTop + offsetB,
                    baseYaw + 1.85f,
                    corridorScale)
                : null;

            if (westCluster is not null && eastCluster is not null)
            {
                propModels.AddChild(westCluster);
                propModels.AddChild(eastCluster);
                return;
            }

            westCluster?.Free();
            eastCluster?.Free();
            HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: true);
            return;
        }

        Node3D? clusterA = _models.Instantiate(
            CivitasModelKind.PineCluster,
            string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}_A"),
            tileTop + new Vector3(-0.22f, 0.0f, -0.14f),
            baseYaw,
            baseScale * 0.88f);
        Node3D? clusterB = _models.Instantiate(
            CivitasModelKind.PineCluster,
            string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}_B"),
            tileTop + new Vector3(0.24f, 0.0f, 0.18f),
            baseYaw + 2.15f,
            baseScale * 0.78f);
        if (clusterA is not null && clusterB is not null)
        {
            propModels.AddChild(clusterA);
            propModels.AddChild(clusterB);
            HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: false);
            return;
        }

        clusterA?.Free();
        clusterB?.Free();
        HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: false);
    }

    private static (Vector3 OffsetA, Vector3 OffsetB) ResolveClearForestOffsets(HexEdgeMask borderMask)
    {
        // Prefer opposite hex directions that do not carry border/road links so rotated pine clusters stay well outside the center corridor.
        ReadOnlySpan<(HexDirection A, HexDirection B)> oppositePairs =
        [
            (HexDirection.NorthEast, HexDirection.SouthWest),
            (HexDirection.NorthWest, HexDirection.SouthEast),
            (HexDirection.East, HexDirection.West),
        ];

        foreach ((HexDirection a, HexDirection b) in oppositePairs)
        {
            if (!borderMask.HasEdge(a) && !borderMask.HasEdge(b))
            {
                Vector3 dirA = HexGridLayout.GetEdgeMidpointOffset(a, PlanetHexRadius).Normalized() * 0.48f;
                Vector3 dirB = HexGridLayout.GetEdgeMidpointOffset(b, PlanetHexRadius).Normalized() * 0.48f;
                return (dirA, dirB);
            }
        }

        return (new Vector3(0.0f, 0.0f, -0.48f), new Vector3(0.0f, 0.0f, 0.48f));
    }

    private void AddMountainFeature(
        SurfaceTool fallbackSurface,
        Node3D propModels,
        Vector3 tileTop,
        int col,
        int row,
        int seed)
    {
        BiomePropMeshBuilder.AddMountainFoothills(fallbackSurface, tileTop, seed);

        uint hash = unchecked((uint)seed);
        float yaw = (hash & 0xFF) / 256.0f * MathF.Tau;
        float scale = 0.88f + (((hash >> 8) & 0x3F) / 63.0f * 0.18f);

        Node3D? mountain = _models.Instantiate(
            CivitasModelKind.MountainPeak,
            string.Create(CultureInfo.InvariantCulture, $"MountainPeak_{col}_{row}"),
            tileTop + new Vector3(0.0f, 0.04f, 0.0f),
            yaw,
            scale);
        if (mountain is not null)
        {
            propModels.AddChild(mountain);
            return;
        }

        HexMeshBuilder.AddMountainPeaks(fallbackSurface, tileTop, seed);
    }

    private void AddBorderCrossingOverlay(
        SurfaceTool borderSurface,
        SurfaceTool propSurface,
        SurfaceTool beaconSurface,
        Node3D propModels,
        HexCoord coord,
        Vector3 center,
        float elevation,
        HexEdgeMask connections,
        int visualCol)
    {
        float y = elevation + 0.025f;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            float edgeY = GetSharedBorderEdgeHeight(coord, dir, elevation);
            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            Vector3 stubStart = center.Lerp(edgeMid, 0.56f);
            float stubY = Mathf.Lerp(y, edgeY, 0.56f);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                new Vector3(stubStart.X, stubY, stubStart.Z),
                new Vector3(edgeMid.X, edgeY, edgeMid.Z),
                0.029f,
                0.018f,
                CivilizationBorderColor,
                CivilizationBorderSideColor);
        }

        Node3D? crossingModel = _models.Instantiate(
            CivitasModelKind.BorderCrossing,
            string.Create(CultureInfo.InvariantCulture, $"BorderCrossing_{visualCol}_{coord.R}"),
            new Vector3(center.X, elevation, center.Z));
        if (crossingModel is not null)
        {
            propModels.AddChild(crossingModel);
            return;
        }

        // Stylized Jump Gate / Checkpoint pylons and glowing overhead arch spanning the East-West road (fallback)
        var pylonBody = new Color(0.20f, 0.30f, 0.42f);
        var pylonCap = new Color(0.22f, 0.88f, 0.96f);
        Vector3 northPylon = new(center.X, elevation + 0.22f, center.Z - 0.34f);
        Vector3 southPylon = new(center.X, elevation + 0.22f, center.Z + 0.34f);

        HexMeshBuilder.AddBox(propSurface, northPylon, new Vector3(0.15f, 0.44f, 0.15f), pylonCap, pylonBody);
        HexMeshBuilder.AddBox(propSurface, southPylon, new Vector3(0.15f, 0.44f, 0.15f), pylonCap, pylonBody);
        HexMeshBuilder.AddBox(propSurface, new Vector3(center.X, elevation + 0.47f, center.Z), new Vector3(0.12f, 0.09f, 0.84f), pylonCap, pylonBody);

        // Glowing passage beacons + portal crown + ground transit strip
        HexMeshBuilder.AddBox(beaconSurface, northPylon + new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.11f, 0.08f, 0.11f), PassageBeaconColor, PassageBeaconColor);
        HexMeshBuilder.AddBox(beaconSurface, southPylon + new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.11f, 0.08f, 0.11f), PassageBeaconColor, PassageBeaconColor);
        HexMeshBuilder.AddBox(beaconSurface, new Vector3(center.X, elevation + 0.525f, center.Z), new Vector3(0.07f, 0.04f, 0.68f), PassageBeaconColor, PassageBeaconColor);
        HexMeshBuilder.AddRibbonSegment(
            beaconSurface,
            new Vector3(center.X - 0.26f, elevation + 0.032f, center.Z),
            new Vector3(center.X + 0.26f, elevation + 0.032f, center.Z),
            0.055f,
            0.015f,
            PassageBeaconColor,
            PassageBeaconColor);
    }

    private void AddRoadCorridor(SurfaceTool surface)
    {
        if (!CrossingCoord.HasValue)
        {
            return;
        }

        HexCoord crossing = CrossingCoord.Value;
        var roadTiles = new List<HexCoord>();

        HexCoord current = crossing;
        for (int step = 0; step < 2; step++)
        {
            if (!TryStepAcrossCorridor(current, HexDirection.West, HexDirection.SouthWest, out HexCoord westStep))
            {
                break;
            }

            roadTiles.Insert(0, westStep);
            current = westStep;
        }

        roadTiles.Add(crossing);

        current = crossing;
        for (int step = 0; step < 2; step++)
        {
            if (!TryStepAcrossCorridor(current, HexDirection.East, HexDirection.SouthEast, out HexCoord eastStep))
            {
                break;
            }

            roadTiles.Add(eastStep);
            current = eastStep;
        }

        var roadTop = new Color(0.86f, 0.76f, 0.56f);
        var roadSide = new Color(0.64f, 0.54f, 0.37f);

        Span<int> wrapShifts = PlanetDimensions.WrapsEastWest
            ? [-PlanetDimensions.Width, 0, PlanetDimensions.Width]
            : [0];

        int halfWidth = PlanetDimensions.Width / 2;
        for (int i = 0; i < roadTiles.Count - 1; i++)
        {
            (int c0, int r0) = roadTiles[i].ToOffset();
            (int c1, int r1) = roadTiles[i + 1].ToOffset();

            float h0 = GetTerrainStyle(Session.GetTerrain(c0, r0)).Height + 0.016f;
            float h1 = GetTerrainStyle(Session.GetTerrain(c1, r1)).Height + 0.016f;

            // Unwrap neighbor column step across the E-W cylindrical seam if needed.
            int unwrappedC1 = c1;
            if (PlanetDimensions.WrapsEastWest)
            {
                if (unwrappedC1 - c0 > halfWidth)
                {
                    unwrappedC1 -= PlanetDimensions.Width;
                }
                else if (c0 - unwrappedC1 > halfWidth)
                {
                    unwrappedC1 += PlanetDimensions.Width;
                }
            }

            foreach (int shift in wrapShifts)
            {
                int vc0 = c0 + shift;
                int vc1 = unwrappedC1 + shift;
                if ((vc0 < -PlanetWrapMarginCols && vc1 < -PlanetWrapMarginCols) ||
                    (vc0 >= PlanetDimensions.Width + PlanetWrapMarginCols && vc1 >= PlanetDimensions.Width + PlanetWrapMarginCols))
                {
                    continue;
                }

                Vector3 p0 = HexGridLayout.GetHexCenter(vc0, r0, PlanetHexRadius, h0);
                Vector3 p1 = HexGridLayout.GetHexCenter(vc1, r1, PlanetHexRadius, h1);
                HexMeshBuilder.AddRibbonSegment(surface, p0, p1, 0.095f, 0.016f, roadTop, roadSide);
            }
        }
    }

    private bool TryStepAcrossCorridor(
        HexCoord origin,
        HexDirection primary,
        HexDirection fallback,
        out HexCoord next)
    {
        (int origCol, _) = origin.ToOffset();
        foreach (HexDirection dir in new[] { primary, fallback })
        {
            if (PlanetDimensions.TryResolveNeighbor(origin, dir, out HexCoord candidate))
            {
                (int nCol, int nRow) = candidate.ToOffset();
                if (Math.Abs(nCol - origCol) <= 2 &&
                    Session.GetTerrain(nCol, nRow).IsPassableByLandUnit())
                {
                    next = candidate;
                    return true;
                }
            }
        }

        next = default;
        return false;
    }

    private (float Height, float Bevel, Color Top, Color BevelColor, Color Skirt) GetTerrainStyle(TerrainKind kind) =>
        _visualSkin.GetTerrainStyle(kind);

    private static MeshInstance3D CreateMeshNode(string name, ArrayMesh mesh, Material material)
    {
        return new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
        };
    }

    private static MeshInstance3D CreateCelestialBody(string name, Vector3 position, float radius, Color albedo, float emissiveStrength)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Roughness = 0.55f,
            EmissionEnabled = emissiveStrength > 0.0f,
            Emission = albedo,
            EmissionEnergyMultiplier = emissiveStrength,
        };

        return new MeshInstance3D
        {
            Name = name,
            Position = position,
            Mesh = new SphereMesh
            {
                Radius = radius,
                Height = radius * 2.0f,
                Rings = 16,
                RadialSegments = 24,
            },
            MaterialOverride = material,
        };
    }

    private static Color GetTerrain2DColor(TerrainKind kind) =>
        kind switch
        {
            TerrainKind.Ocean => Color.FromHtml("#2E6D91"),
            TerrainKind.Coast => Color.FromHtml("#28B8C4"),
            TerrainKind.CoralReef => Color.FromHtml("#2CE0D2"),
            TerrainKind.Plains => Color.FromHtml("#98CB5A"),
            TerrainKind.Desert => Color.FromHtml("#E3C776"),
            TerrainKind.DesertDunes => Color.FromHtml("#EBD07C"),
            TerrainKind.Oasis => Color.FromHtml("#D8C272"),
            TerrainKind.Forest => Color.FromHtml("#5E9468"),
            TerrainKind.Jungle => Color.FromHtml("#2D8A4E"),
            TerrainKind.Marsh => Color.FromHtml("#588164"),
            TerrainKind.Hills => Color.FromHtml("#98996B"),
            TerrainKind.Mountain => Color.FromHtml("#A6987E"),
            TerrainKind.Volcano => Color.FromHtml("#7B5B53"),
            TerrainKind.Tundra => Color.FromHtml("#9EB0A6"),
            TerrainKind.Snow => Color.FromHtml("#DFEBF4"),
            TerrainKind.Glacier => Color.FromHtml("#A2DCF2"),
            _ => Color.FromHtml("#6EA879"),
        };

    private static StandardMaterial3D CreateSolidCloudMaterial()
    {
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.94f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
        };
    }

    private static StandardMaterial3D Create2DCloudMaterial()
    {
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
    }

    private static StandardMaterial3D CreateFogMaterial()
    {
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    private float GetSharedBorderEdgeHeight(HexCoord coord, HexDirection direction, float centerElevation)
    {
        if (!PlanetDimensions.TryResolveNeighbor(coord, direction, out HexCoord neighbor))
        {
            return centerElevation + 0.025f;
        }

        (int nCol, int nRow) = neighbor.ToOffset();
        float neighborElevation = GetTerrainStyle(Session.GetTerrain(nCol, nRow)).Height;
        return ((centerElevation + neighborElevation) * 0.5f) + 0.025f;
    }

    private int CountVisibleBorderLinks(HexCoord coord, HexEdgeMask mask)
    {
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (mask.HasEdge(dir) &&
                PlanetDimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                Session.Fog.TryGetVisibility(neighbor, out VisibilityState vis) &&
                vis != VisibilityState.Unexplored)
            {
                count++;
            }
        }

        return count;
    }

    private int CountRevealedBorderTiles()
    {
        int count = 0;
        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                if (Session.Fog.GetVisibility(col, row) != VisibilityState.Unexplored &&
                    PlanetBorderGrid.GetTile(col, row).IsBorderTile)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static void UpdateNearestHit(
        Vector3 rayOrigin,
        Vector3 rayDir,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        HexCoord candidate,
        ref float bestRayT,
        ref HexCoord bestCoord,
        ref bool matchedTile)
    {
        Variant hit = Geometry3D.RayIntersectsTriangle(rayOrigin, rayDir, v0, v1, v2);
        if (hit.VariantType != Variant.Type.Vector3)
        {
            return;
        }

        Vector3 hitPoint = hit.AsVector3();
        float t = (hitPoint - rayOrigin).Dot(rayDir);
        if (t >= 0.0f && t < bestRayT)
        {
            bestRayT = t;
            bestCoord = candidate;
            matchedTile = true;
        }
    }

    private bool IsWorkedByAnySettlement(HexCoord coord) =>
        Session.IsTileWorked(coord);

    private void AddSpaceOrbitalSpaceport(
        Vector3 bodyPos,
        int col,
        int row,
        Node3D models3D,
        Node3D badges2D)
    {
        Node3D? orbitalPort = _models.Instantiate(
            CivitasModelKind.Spaceport,
            string.Create(CultureInfo.InvariantCulture, $"OrbitalSpaceport_{col}_{row}"),
            bodyPos + new Vector3(0.44f, 0.08f, 0.22f),
            yawRadians: 0.40f,
            scale: 0.36f);
        if (orbitalPort is not null)
        {
            models3D.AddChild(orbitalPort);
        }

        Sprite3D? portBadge = _badges2D.CreateMedallionSprite(
            SymbolicBadgeKind.Spaceport,
            string.Create(CultureInfo.InvariantCulture, $"OrbitalSpaceport2D_{col}_{row}"),
            bodyPos + new Vector3(0.62f, 0.32f, 0.34f),
            pixelSize: 0.0046f,
            renderPriority: 8);
        if (portBadge is not null)
        {
            badges2D.AddChild(portBadge);
        }
    }

    private void RenderSpaceUnitsAndSelection(
        IReadOnlyList<SpaceUnitState> units,
        HexMapDimensions dimensions,
        HexCoord? selectedCoord,
        int? selectedUnitId,
        Func<int, IReadOnlyList<HexCoord>> validTargetsResolver,
        Node3D models3D,
        Node3D badges2D,
        SurfaceTool markerSurface,
        SurfaceTool selectionSurface)
    {
        var countAtCoord = new Dictionary<HexCoord, int>();
        SpaceUnitState? selectedUnit = null;

        foreach (SpaceUnitState unit in units)
        {
            int stackIndex = countAtCoord.GetValueOrDefault(unit.Position);
            countAtCoord[unit.Position] = stackIndex + 1;

            Vector3 hexCenter = HexGridLayout.GetHexCenter(unit.Position, SpaceHexRadius, 0.28f);
            float angle = 0.65f + (stackIndex * 1.45f);
            Vector3 unitOffset = new(MathF.Cos(angle) * 0.44f, 0.14f, MathF.Sin(angle) * 0.44f);
            Vector3 unitPos3D = hexCenter + unitOffset;
            Vector3 badgePos2D = hexCenter + new Vector3(MathF.Cos(angle) * 0.56f, 0.30f, MathF.Sin(angle) * 0.56f);

            CivitasModelKind modelKind = unit.Kind == SpaceUnitKind.SpaceProbe
                ? CivitasModelKind.SpaceProbe
                : CivitasModelKind.ColonyShip;
            SymbolicBadgeKind badgeKind = unit.Kind == SpaceUnitKind.SpaceProbe
                ? SymbolicBadgeKind.SpaceProbe
                : SymbolicBadgeKind.ColonyShip;
            float modelScale = unit.Kind == SpaceUnitKind.Freighter ? 0.36f : 0.46f;

            Node3D? model = _models.Instantiate(
                modelKind,
                string.Create(CultureInfo.InvariantCulture, $"SpaceUnit_{unit.Id}_{unit.Kind}"),
                unitPos3D,
                yawRadians: 0.65f,
                scale: modelScale);
            if (model is not null)
            {
                models3D.AddChild(model);
            }
            else
            {
                HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(unitPos3D.X, 0.08f, unitPos3D.Z), 0.14f, 0.26f, 0.08f, 16, new Color(0.24f, 0.96f, 0.90f));
            }

            Sprite3D? badge = _badges2D.CreateMedallionSprite(
                badgeKind,
                string.Create(CultureInfo.InvariantCulture, $"SpaceUnit2D_{unit.Id}_{unit.Kind}"),
                badgePos2D,
                pixelSize: 0.0054f,
                renderPriority: 9);
            if (badge is not null)
            {
                badges2D.AddChild(badge);
            }

            if (selectedUnitId == unit.Id)
            {
                selectedUnit = unit;
            }
        }

        if (selectedUnit is not null)
        {
            Vector3 selCenter = HexGridLayout.GetHexCenter(selectedUnit.Position, SpaceHexRadius, 0.08f);
            HexMeshBuilder.AddHexHighlightRing(selectionSurface, selCenter, SpaceHexRadius * 0.98f, SpaceHexRadius * 0.87f, selCenter.Y, new Color(0.28f, 1.00f, 0.94f, 0.98f));
            HexMeshBuilder.AddFlatRing(selectionSurface, selCenter, 0.46f, 0.56f, selCenter.Y, 24, new Color(0.64f, 1.00f, 0.98f, 0.95f));

            if (selectedUnit.MovementPoints > 0)
            {
                var validMoveColor = new Color(0.18f, 0.90f, 1.00f, 0.56f);
                foreach (HexCoord target in validTargetsResolver(selectedUnit.Id))
                {
                    Vector3 targetPos = HexGridLayout.GetHexCenter(target, SpaceHexRadius, 0.06f);
                    HexMeshBuilder.AddHexHighlightRing(markerSurface, targetPos, SpaceHexRadius * 0.90f, SpaceHexRadius * 0.83f, targetPos.Y, validMoveColor);
                }
            }
        }
        else if (selectedCoord.HasValue)
        {
            (int sCol, int sRow) = selectedCoord.Value.ToOffset();
            if (dimensions.IsOffsetInBounds(sCol, sRow))
            {
                Vector3 selCenter = HexGridLayout.GetHexCenter(selectedCoord.Value, SpaceHexRadius, 0.07f);
                HexMeshBuilder.AddHexHighlightRing(selectionSurface, selCenter, SpaceHexRadius * 0.96f, SpaceHexRadius * 0.89f, selCenter.Y, new Color(0.68f, 0.98f, 1.00f, 0.72f));
            }
        }
    }

    private static void BuildSpacePathArrowGeometry(
        SurfaceTool surface,
        HexCoord startCoord,
        IReadOnlyList<HexCoord> steps)
    {
        const float yElev = 0.22f;
        const float ribbonHalfWidth = 0.095f;
        const float ribbonThickness = 0.036f;

        var ribbonTop = new Color(0.20f, 0.98f, 0.85f, 0.96f);
        var ribbonSide = new Color(0.06f, 0.54f, 0.48f, 0.94f);
        var waypointColor = new Color(0.36f, 1.00f, 0.90f, 0.92f);
        var targetRingColor = new Color(0.22f, 0.98f, 0.86f, 0.92f);

        for (int i = 0; i < steps.Count; i++)
        {
            HexCoord fromCoord = i == 0 ? startCoord : steps[i - 1];
            HexCoord toCoord = steps[i];

            Vector3 pFrom = HexGridLayout.GetHexCenter(fromCoord, SpaceHexRadius, yElev);
            Vector3 pTo = HexGridLayout.GetHexCenter(toCoord, SpaceHexRadius, yElev);
            Vector3 deltaXZ = new(pTo.X - pFrom.X, 0.0f, pTo.Z - pFrom.Z);
            if (deltaXZ.LengthSquared() > 0.0001f)
            {
                Vector3 dir = deltaXZ.Normalized();
                Vector3 segStart = i == 0 ? pFrom + (dir * 0.30f) : pFrom;
                if (i == steps.Count - 1)
                {
                    Vector3 arrowBase = pTo - (dir * 0.30f);
                    Vector3 arrowTip = pTo + (dir * 0.22f);
                    if ((arrowBase - segStart).Dot(dir) > 0.04f)
                    {
                        HexMeshBuilder.AddRibbonSegment(surface, segStart, arrowBase, ribbonHalfWidth, ribbonThickness, ribbonTop, ribbonSide);
                    }

                    HexMeshBuilder.AddPathArrowhead(surface, arrowBase, arrowTip, 0.28f, ribbonThickness + 0.012f, ribbonTop, ribbonSide);
                }
                else
                {
                    HexMeshBuilder.AddRibbonSegment(surface, segStart, pTo, ribbonHalfWidth, ribbonThickness, ribbonTop, ribbonSide);
                }
            }

            if (i < steps.Count - 1)
            {
                HexMeshBuilder.AddFlatRing(surface, pTo, 0.12f, 0.20f, pTo.Y + ribbonThickness + 0.004f, 16, waypointColor);
            }
        }

        Vector3 destPos = HexGridLayout.GetHexCenter(steps[^1], SpaceHexRadius, 0.08f);
        HexMeshBuilder.AddHexHighlightRing(surface, destPos, SpaceHexRadius * 0.94f, SpaceHexRadius * 0.84f, destPos.Y, targetRingColor);
    }

    private void RenderConstructedPlanetRoads(SurfaceTool surface)
    {
        if (Session.RoadTiles.Count == 0)
        {
            return;
        }

        var roadTop = new Color(0.88f, 0.78f, 0.56f);
        var roadSide = new Color(0.64f, 0.54f, 0.37f);

        foreach (HexCoord roadCoord in Session.RoadTiles)
        {
            (int col, int row) = roadCoord.ToOffset();
            if (!TryGetVisualVisibility(Session.Fog, roadCoord, out VisibilityState vis) || vis == VisibilityState.Unexplored)
            {
                continue;
            }

            float baseH = GetTerrainStyle(Session.GetTerrain(col, row)).Height + 0.015f;
            foreach (HexCoord visualCoord in EnumerateWrappedPlanetCoords(roadCoord))
            {
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius, baseH);
                HexMeshBuilder.AddHexCap(surface, center, 0.14f, baseH, baseH + 0.016f, roadTop, roadSide);

                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (!PlanetDimensions.TryResolveNeighbor(roadCoord, dir, out HexCoord neighbor))
                    {
                        continue;
                    }

                    bool connects = Session.RoadTiles.Contains(neighbor) || Session.GetSettlementStage(neighbor) != SettlementStage.None;
                    if (!connects)
                    {
                        continue;
                    }

                    Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
                    (int nCol, int nRow) = neighbor.ToOffset();
                    float nHeight = GetTerrainStyle(Session.GetTerrain(nCol, nRow)).Height + 0.015f;
                    float edgeY = (baseH + nHeight) * 0.5f;
                    HexMeshBuilder.AddRibbonSegment(
                        surface,
                        center,
                        new Vector3(edgeMid.X, edgeY, edgeMid.Z),
                        0.095f,
                        0.016f,
                        roadTop,
                        roadSide);
                }
            }
        }
    }

    private static void AddSpecializedUnitMarker3D(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        PlanetaryUnitState unit,
        Vector3 basePos,
        bool isPlayerUnit)
    {
        Color ringColor = isPlayerUnit
            ? new Color(0.16f, 0.90f, 1.00f)
            : new Color(0.96f, 0.30f, 0.24f);
        Color ringDark = isPlayerUnit
            ? new Color(0.06f, 0.38f, 0.48f)
            : new Color(0.45f, 0.12f, 0.10f);

        HexMeshBuilder.AddFlatRing(emissiveSurface, basePos, 0.28f, 0.38f, basePos.Y + 0.022f, 18, ringColor);
        HexMeshBuilder.AddFlatRing(shadedSurface, basePos, 0.24f, 0.28f, basePos.Y + 0.022f, 18, ringDark);

        switch (unit.Kind)
        {
            case UnitKind.Warrior:
                {
                    var steelTop = new Color(0.84f, 0.88f, 0.94f);
                    var crimsonSide = new Color(0.78f, 0.22f, 0.20f);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.24f, 0.28f, 0.24f), steelTop, crimsonSide);
                    HexMeshBuilder.AddCone(shadedSurface, basePos + new Vector3(0.0f, 0.28f, 0.0f), 0.16f, 0.28f, sides: 4, steelTop);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(0.0f, 0.58f, 0.0f), new Vector3(0.06f, 0.10f, 0.06f), ringColor, ringColor);
                    break;
                }
            case UnitKind.SecretAgent:
                {
                    var cloakTop = new Color(0.22f, 0.18f, 0.36f);
                    var cloakDark = new Color(0.12f, 0.10f, 0.22f);
                    var visor = new Color(0.66f, 0.44f, 0.98f);
                    HexMeshBuilder.AddCone(shadedSurface, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.20f, 0.46f, sides: 6, cloakTop);
                    HexMeshBuilder.AddPrism(shadedSurface, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.14f, 0.14f, sides: 6, cloakTop, cloakDark);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.14f, 0.05f, 0.14f), visor, visor);
                    break;
                }
            case UnitKind.SecretPolice:
                {
                    var coatTop = new Color(0.18f, 0.24f, 0.32f);
                    var brass = new Color(0.92f, 0.72f, 0.24f);
                    HexMeshBuilder.AddPrism(shadedSurface, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.20f, 0.30f, sides: 6, coatTop, coatTop);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.36f, 0.0f), new Vector3(0.24f, 0.08f, 0.24f), brass, coatTop);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(0.0f, 0.45f, 0.0f), new Vector3(0.10f, 0.08f, 0.10f), brass, brass);
                    break;
                }
            case UnitKind.BorderGuard:
                {
                    var stoneTop = new Color(0.76f, 0.80f, 0.84f);
                    var stoneSide = new Color(0.46f, 0.52f, 0.58f);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.20f, 0.0f), new Vector3(0.28f, 0.40f, 0.28f), stoneTop, stoneSide);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.43f, 0.0f), new Vector3(0.32f, 0.06f, 0.32f), stoneTop, stoneSide);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(0.0f, 0.50f, 0.0f), new Vector3(0.14f, 0.08f, 0.14f), ringColor, ringColor);
                    break;
                }
            case UnitKind.RoadBuilder:
                {
                    var brass = new Color(0.92f, 0.66f, 0.20f);
                    var darkIron = new Color(0.30f, 0.26f, 0.22f);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.12f, 0.0f), new Vector3(0.32f, 0.16f, 0.20f), brass, darkIron);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.14f, 0.10f, 0.0f), new Vector3(0.12f, 0.14f, 0.26f), darkIron, darkIron);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(-0.08f, 0.26f, 0.0f), new Vector3(0.14f, 0.14f, 0.16f), brass, darkIron);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(-0.08f, 0.36f, 0.0f), new Vector3(0.08f, 0.06f, 0.08f), new Color(1.0f, 0.82f, 0.28f), brass);
                    break;
                }
            default:
                HexMeshBuilder.AddSettlerWagon(shadedSurface, emissiveSurface, basePos);
                break;
        }
    }

    private static string FormatOffset(int col, int row) =>
        string.Create(CultureInfo.InvariantCulture, $"({col}, {row})");

    private static string FormatBonusYieldSummary(ResourceYield bonus)
    {
        var parts = new List<string>(4);
        if (bonus.Food > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Food} Food"));
        if (bonus.Materials > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Materials} Materials"));
        if (bonus.Energy > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Energy} Energy"));
        if (bonus.Credits > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{bonus.Credits} Credits"));
        return parts.Count > 0 ? string.Join(", ", parts) : "+0";
    }
}
