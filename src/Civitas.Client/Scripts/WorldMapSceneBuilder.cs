using System.Globalization;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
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

internal readonly record struct LedgerEntry(string Category, string Item, string Location, string Status);

internal sealed class WorldMapSceneBuilder : IDisposable
{
    public const float PlanetHexRadius = 1.0f;
    public const float SpaceHexRadius = 1.15f;

    private static readonly Color CivilizationBorderColor = new(0.16f, 0.88f, 0.98f);
    private static readonly Color CivilizationBorderSideColor = new(0.06f, 0.44f, 0.56f);
    private static readonly Color PassageBeaconColor = new(0.24f, 0.98f, 0.82f);
    private static readonly TerrainKind[] AllTerrains = Enum.GetValues<TerrainKind>();

    private readonly CivitasModelLibrary _models = new();

    private MeshInstance3D? _planetGridLines;
    private MeshInstance3D? _starSystemGridLines;
    private MeshInstance3D? _galaxyGridLines;

    private MeshInstance3D? _planetFogMesh;
    private MeshInstance3D? _planetEntitiesMesh;
    private MeshInstance3D? _planetHighlightsMesh;
    private MeshInstance3D? _planetSelectionRingMesh;
    private ArrayMesh? _selectionRingMesh;
    private StandardMaterial3D? _selectionRingMaterial;
    private MeshInstance3D? _planetPathPreviewMesh;
    private ArrayMesh? _pathPreviewMesh;
    private StandardMaterial3D? _pathPreviewMaterial;
    private Node3D? _planetDynamicModels;

    public HexMapDimensions PlanetDimensions { get; } = new(22, 14, wrapsEastWest: true);
    public HexMapDimensions StarSystemDimensions { get; } = new(15, 11, wrapsEastWest: false);
    public HexMapDimensions GalaxyDimensions { get; } = new(15, 11, wrapsEastWest: false);

    public WorldSeed ActiveSeed { get; private set; }
    public PlanetMap PlanetMap { get; private set; } = null!;
    public StarSystemMap StarSystemMap { get; private set; } = null!;
    public GalaxyMap GalaxyMap { get; private set; } = null!;
    public BorderGrid PlanetBorderGrid { get; private set; } = null!;
    public PlanetTurnSession Session { get; private set; } = null!;

    public HexCoord SettlerStartCoord => PlanetMap.StartingSettlerCoord;
    public HexCoord? CrossingCoord => PlanetMap.SampleCrossingCoord;
    public HexCoord SunCoord => StarSystemMap.SunCoord;
    public HexCoord EarthCoord => StarSystemMap.EarthCoord;
    public HexCoord MoonCoord => StarSystemMap.MoonCoord;
    public HexCoord HomeSystemCoord => GalaxyMap.HomeSystemCoord;

    public WorldMapSceneBuilder(WorldSeed? initialSeed = null)
    {
        Regenerate(initialSeed ?? WorldSeed.Default);
    }

    public void Regenerate(WorldSeed seed)
    {
        ActiveSeed = seed;
        StarSystemMap = StarSystemGenerator.Generate(StarSystemDimensions, seed);
        PlanetDescriptor earthDescriptor = StarSystemMap.Planets[0];
        PlanetMap = earthDescriptor.GenerateMap(PlanetDimensions, includeSampleBorder: true);
        GalaxyMap = GalaxyGenerator.Generate(GalaxyDimensions, seed);
        PlanetBorderGrid = PlanetMap.Borders;
        var initialStockpile = new ResourceStockpile(food: 24, materials: 18, energy: 10, credits: 40);
        Session = new PlanetTurnSession(
            PlanetDimensions,
            PlanetMap.ToTerrainArray(),
            PlanetBorderGrid,
            PlanetMap.StartingSettlerCoord,
            resourceDeposits: PlanetMap.ToResourceDepositArray(),
            initialStockpile: initialStockpile);

        // Survey a generous starting continent slice (radius 4 Explored, inner radius 2 Visible around Settler).
        Session.Fog.RevealRadius(PlanetMap.StartingSettlerCoord, 4);
        Session.Fog.DimVisibleToExplored();
        Session.Fog.RevealRadius(PlanetMap.StartingSettlerCoord, PlanetTurnSession.SettlerVisionRadius);
    }

    public void AdvanceTurn()
    {
        Session.EndTurn();
    }

    public Node3D BuildPlanetLayer(HexCoord? selectedCoord = null, bool isSettlerSelected = false)
    {
        var layer = new Node3D { Name = "PlanetLayer" };

        using var terrainSurface = new SurfaceTool();
        terrainSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        using var borderLineSurface = new SurfaceTool();
        borderLineSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var beaconSurface = new SurfaceTool();
        beaconSurface.Begin(Mesh.PrimitiveType.Triangles);

        var propModels = new Node3D { Name = "PlanetPropModels" };

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, PlanetHexRadius);
                TerrainKind terrain = Session.GetTerrain(col, row);
                (float height, float bevel, Color topCol, Color bevelCol, Color skirtCol) = GetTerrainStyle(terrain);

                // Flush edge-to-edge hex tiles with zero gaps
                HexMeshBuilder.AddBeveledHexTile(
                    terrainSurface,
                    center,
                    PlanetHexRadius,
                    height,
                    bevel,
                    topCol,
                    bevelCol,
                    skirtCol);

                // Glowing shoreline foam rim where coast meets land
                if (terrain == TerrainKind.Coast)
                {
                    AddCoastShorelineRims(terrainSurface, coord, center, height);
                }

                // Whisper-thin hex grid outline (toggleable with G)
                Color gridColor = terrain is TerrainKind.Ocean or TerrainKind.Coast
                    ? new Color(0.32f, 0.72f, 0.90f, 0.30f)
                    : new Color(0.10f, 0.22f, 0.10f, 0.30f);
                HexMeshBuilder.AddHexOutline(lineSurface, center, PlanetHexRadius * 0.998f, height - bevel + 0.015f, gridColor);

                // High-craft PBR .glb terrain features with deterministic per-tile yaw & scale variation
                TileBorderState borderState = PlanetBorderGrid.GetTile(col, row);
                int seed = (col * 73856093) ^ (row * 19349663);
                Vector3 tileTop = new(center.X, height, center.Z);
                if (terrain == TerrainKind.Forest)
                {
                    HexEdgeMask borderMask = borderState.IsBorderTile
                        ? PlanetBorderGrid.GetConnectionMask(coord)
                        : HexEdgeMask.None;
                    AddForestFeature(terrainSurface, propModels, tileTop, col, row, seed, borderState.IsBorderTile, borderMask);
                }
                else if (terrain == TerrainKind.Hills)
                {
                    HexMeshBuilder.AddHillsMounds(terrainSurface, tileTop, seed);
                }
                else if (terrain == TerrainKind.Mountain)
                {
                    AddMountainFeature(terrainSurface, propModels, tileTop, col, row, seed);
                }

                // Tile-owned cyan civilization border line and Jump Gate crossing
                if (borderState.IsBorderTile)
                {
                    HexEdgeMask connections = PlanetBorderGrid.GetConnectionMask(coord);
                    if (borderState.IsCrossing)
                    {
                        AddBorderCrossingOverlay(
                            borderLineSurface,
                            terrainSurface,
                            beaconSurface,
                            propModels,
                            coord,
                            center,
                            height,
                            connections);
                    }
                    else
                    {
                        AddCivilizationBorderLine(
                            borderLineSurface,
                            coord,
                            center,
                            height,
                            borderState.Kind,
                            connections);
                    }
                }
            }
        }

        // Road corridor leading through the generated BorderCrossing / Jump Gate tile
        AddRoadCorridor(terrainSurface);

        layer.AddChild(CreateMeshNode("PlanetTerrain", terrainSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.80f)));
        layer.AddChild(propModels);

        _planetGridLines = CreateMeshNode(
            "PlanetGridLines",
            lineSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_planetGridLines);

        StandardMaterial3D borderMat = HexMeshBuilder.CreateVertexColorMaterial(
            unshaded: false,
            roughness: 0.30f,
            emissionEnergy: 1.55f);
        layer.AddChild(CreateMeshNode("PlanetBorderLines", borderLineSurface.Commit(), borderMat));

        var beaconMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = PassageBeaconColor,
            EmissionEnergyMultiplier = 1.80f,
        };
        layer.AddChild(CreateMeshNode("PlanetCrossingBeacons", beaconSurface.Commit(), beaconMat));

        _planetEntitiesMesh = CreateMeshNode(
            "PlanetUnitsAndSettlements",
            new ArrayMesh(),
            HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.72f));
        layer.AddChild(_planetEntitiesMesh);

        _planetDynamicModels = new Node3D { Name = "PlanetDynamicModels" };
        layer.AddChild(_planetDynamicModels);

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

        _planetFogMesh = CreateMeshNode("PlanetFog", new ArrayMesh(), CreateFogMaterial());
        layer.AddChild(_planetFogMesh);

        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected);

        return layer;
    }

    public void RefreshPlanetDynamicVisuals(HexCoord? selectedCoord, bool isSettlerSelected = false)
    {
        if (_planetFogMesh is null || _planetEntitiesMesh is null || _planetHighlightsMesh is null)
        {
            return;
        }

        using var fogSurface = new SurfaceTool();
        fogSurface.Begin(Mesh.PrimitiveType.Triangles);

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                VisibilityState vis = Session.Fog.GetVisibility(col, row);
                if (vis == VisibilityState.Visible)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, PlanetHexRadius);
                float height = GetTerrainStyle(Session.GetTerrain(col, row)).Height;
                int seed = (col * 486187739) ^ (row * 1610612741);

                bool isExploredOnly = vis == VisibilityState.Explored;
                float fogY = isExploredOnly ? height + 0.14f : 1.32f;
                HexMeshBuilder.AddCloudFogTile(fogSurface, center, PlanetHexRadius, fogY, seed, isExploredOnly);
            }
        }

        _planetFogMesh.Mesh = fogSurface.Commit();

        if (_planetDynamicModels is not null)
        {
            foreach (Node child in _planetDynamicModels.GetChildren())
            {
                _planetDynamicModels.RemoveChild(child);
                child.QueueFree();
            }
        }

        using var entityShaded = new SurfaceTool();
        entityShaded.Begin(Mesh.PrimitiveType.Triangles);

        using var entityEmissive = new SurfaceTool();
        entityEmissive.Begin(Mesh.PrimitiveType.Triangles);

        using var selectionSurface = new SurfaceTool();
        selectionSurface.Begin(Mesh.PrimitiveType.Triangles);

        if (Session.Settler.IsAlive)
        {
            Vector3 settlerCenter = GetTileTopPosition(Session.Settler.Position);
            if (!TryAddDynamicModel(CivitasModelKind.SettlerWagon, "SettlerWagon", settlerCenter, yawRadians: -0.22f))
            {
                HexMeshBuilder.AddSettlerWagon(entityShaded, entityEmissive, settlerCenter);
            }

            if (isSettlerSelected && Session.Settler.MovementPoints > 0)
            {
                // Subtle cyan rings highlighting adjacent passable step tiles while unit is selected
                var validMoveColor = new Color(0.18f, 0.90f, 1.00f, 0.56f);
                foreach (HexCoord moveTarget in Session.GetValidMoveTargets())
                {
                    Vector3 targetPos = GetTileTopPosition(moveTarget);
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
            Vector3 siteTop = GetTileTopPosition(HexCoord.FromOffset(col, row));

            if (stage == SettlementStage.PioneerCamp)
            {
                string nodeName = string.Create(CultureInfo.InvariantCulture, $"PioneerCamp_{col}_{row}");
                if (!TryAddDynamicModel(CivitasModelKind.PioneerCamp, nodeName, siteTop))
                {
                    HexMeshBuilder.AddPioneerCamp(entityShaded, entityEmissive, siteTop);
                }
            }
            else if (stage == SettlementStage.City)
            {
                string nodeName = string.Create(CultureInfo.InvariantCulture, $"AncientCity_{col}_{row}");
                if (!TryAddDynamicModel(CivitasModelKind.AncientCity, nodeName, siteTop))
                {
                    HexMeshBuilder.AddCity(entityShaded, entityEmissive, siteTop);
                }
            }
        }

        if (isSettlerSelected && Session.Settler.IsAlive)
        {
            Vector3 selPos = GetTileTopPosition(Session.Settler.Position);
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
        else if (selectedCoord.HasValue)
        {
            (int sCol, int sRow) = selectedCoord.Value.ToOffset();
            if (PlanetDimensions.IsOffsetInBounds(sCol, sRow))
            {
                Vector3 selPos = GetTileTopPosition(selectedCoord.Value);
                HexMeshBuilder.AddHexHighlightRing(
                    selectionSurface,
                    selPos,
                    PlanetHexRadius * 0.96f,
                    PlanetHexRadius * 0.89f,
                    selPos.Y + 0.030f,
                    new Color(0.68f, 0.98f, 1.00f, 0.72f));
            }
        }

        _planetEntitiesMesh.Mesh = entityShaded.Commit();
        _planetHighlightsMesh.Mesh = entityEmissive.Commit();
        if (_selectionRingMesh is not null)
        {
            _selectionRingMesh.ClearSurfaces();
            selectionSurface.Commit(_selectionRingMesh);
        }
    }

    public void UpdateSelectionVisualPulse(double elapsedSeconds, bool isSettlerSelected)
    {
        if (_selectionRingMaterial is null)
        {
            return;
        }

        if (isSettlerSelected)
        {
            float wave = 0.5f + (0.5f * MathF.Sin((float)elapsedSeconds * 4.5f));
            _selectionRingMaterial.Emission = new Color(0.24f, 0.98f, 0.92f);
            _selectionRingMaterial.EmissionEnergyMultiplier = 1.45f + (wave * 0.95f);
        }
        else
        {
            _selectionRingMaterial.Emission = new Color(0.16f, 0.88f, 0.98f);
            _selectionRingMaterial.EmissionEnergyMultiplier = 0.85f;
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
        previewResult = HexPathResult.Unreachable;
        if (_planetPathPreviewMesh is null || _pathPreviewMesh is null || _pathPreviewMaterial is null)
        {
            return;
        }

        if (!Session.Settler.IsAlive || !hoveredCoord.HasValue)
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

        if (hoveredCoord.Value == Session.Settler.Position)
        {
            previewResult = new HexPathResult(isReachable: true, steps: Array.AsReadOnly(Array.Empty<HexCoord>()), totalCost: 0);
            ClearPathPreview();
            return;
        }

        // Mask Unexplored terrain as passable Grassland so path preview never leaks hidden obstacles under Fog of War.
        ReadOnlySpan<TerrainKind> rawTerrain = Session.TerrainTiles;
        var fogMaskedTerrain = new TerrainKind[rawTerrain.Length];
        for (int i = 0; i < rawTerrain.Length; i++)
        {
            int col = i % PlanetDimensions.Width;
            int row = i / PlanetDimensions.Width;
            fogMaskedTerrain[i] = Session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored
                ? TerrainKind.Grassland
                : rawTerrain[i];
        }

        previewResult = HexPathfinder.FindLandPath(
            PlanetDimensions,
            fogMaskedTerrain,
            Session.Settler.Position,
            hoveredCoord.Value,
            Session.Settler.MovementPoints);

        using var pathSurface = new SurfaceTool();
        pathSurface.Begin(Mesh.PrimitiveType.Triangles);

        if (previewResult.IsReachable && previewResult.Steps.Count > 0)
        {
            BuildValidPathArrowGeometry(pathSurface, Session.Settler.Position, previewResult.Steps);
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
        if (Session.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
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

    public Node3D BuildStarSystemLayer()
    {
        var layer = new Node3D { Name = "StarSystemLayer" };

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        using var fogSurface = new SurfaceTool();
        fogSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var ringSurface = new SurfaceTool();
        ringSurface.Begin(Mesh.PrimitiveType.Triangles);

        Color nebulaBase = Color.FromHtml("#3A2270") with { A = 0.78f };
        Color nebulaPuff = Color.FromHtml("#5E35A8") with { A = 0.72f };

        for (int row = 0; row < StarSystemDimensions.Height; row++)
        {
            for (int col = 0; col < StarSystemDimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, SpaceHexRadius);
                HexMeshBuilder.AddHexOutline(lineSurface, center, SpaceHexRadius * 0.995f, 0.0f, new Color(0.36f, 0.34f, 0.62f, 0.32f));

                if (StarSystemMap.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    int seed = (col * 31) ^ (row * 73) ^ unchecked((int)ActiveSeed.Value);
                    HexMeshBuilder.AddCosmicNebulaFogTile(fogSurface, center, SpaceHexRadius, 0.14f, seed, nebulaBase, nebulaPuff);
                    continue;
                }

                switch (StarSystemMap.GetObject(col, row))
                {
                    case SpaceObjectKind.Sun:
                        {
                            Vector3 sunPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.48f);
                            layer.AddChild(CreateCelestialBody("Sun", sunPos, 0.68f, new Color(1.0f, 0.82f, 0.26f), emissiveStrength: 2.20f));
                            HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(sunPos.X, 0.05f, sunPos.Z), 0.76f, 0.92f, 0.05f, 24, new Color(1.0f, 0.76f, 0.25f));
                            break;
                        }
                    case SpaceObjectKind.Earth:
                        {
                            Vector3 earthPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.34f);
                            layer.AddChild(CreateCelestialBody("Earth", earthPos, 0.38f, new Color(0.18f, 0.64f, 0.94f), emissiveStrength: 0.38f));
                            HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(earthPos.X, 0.05f, earthPos.Z), 0.52f, 0.62f, 0.05f, 24, new Color(0.18f, 0.88f, 0.98f));

                            Node3D? probeModel = _models.Instantiate(
                                CivitasModelKind.SpaceProbe,
                                "EarthOrbitalProbe",
                                earthPos + new Vector3(0.46f, 0.22f, -0.32f),
                                yawRadians: 0.72f,
                                scale: 0.44f);
                            if (probeModel is not null)
                            {
                                layer.AddChild(probeModel);
                            }

                            break;
                        }
                    case SpaceObjectKind.Moon:
                        {
                            Vector3 moonPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.24f);
                            layer.AddChild(CreateCelestialBody("Moon", moonPos, 0.19f, new Color(0.82f, 0.85f, 0.90f), emissiveStrength: 0.15f));
                            break;
                        }
                    case SpaceObjectKind.Planet:
                        {
                            Vector3 planetPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.28f);
                            layer.AddChild(CreateCelestialBody(
                                string.Create(CultureInfo.InvariantCulture, $"OuterPlanet_{col}_{row}"),
                                planetPos,
                                0.30f,
                                new Color(0.68f, 0.50f, 0.38f),
                                emissiveStrength: 0.18f));
                            Node3D? orbitalPort = _models.Instantiate(
                                CivitasModelKind.Spaceport,
                                string.Create(CultureInfo.InvariantCulture, $"OrbitalSpaceport_{col}_{row}"),
                                planetPos + new Vector3(0.44f, 0.08f, 0.22f),
                                yawRadians: 0.40f,
                                scale: 0.36f);
                            if (orbitalPort is not null)
                            {
                                layer.AddChild(orbitalPort);
                            }

                            break;
                        }
                    case SpaceObjectKind.JumpGate:
                        {
                            Vector3 gatePos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.16f);
                            Node3D? gateModel = _models.Instantiate(
                                CivitasModelKind.BorderCrossing,
                                string.Create(CultureInfo.InvariantCulture, $"StarJumpGate_{col}_{row}"),
                                gatePos,
                                yawRadians: 0.0f,
                                scale: 0.65f);
                            if (gateModel is not null)
                            {
                                layer.AddChild(gateModel);
                            }
                            else
                            {
                                HexMeshBuilder.AddFlatRing(
                                    ringSurface,
                                    new Vector3(gatePos.X, 0.05f, gatePos.Z),
                                    0.38f,
                                    0.54f,
                                    0.05f,
                                    24,
                                    PassageBeaconColor);
                            }

                            break;
                        }
                }
            }
        }

        _starSystemGridLines = CreateMeshNode(
            "StarSystemGrid",
            lineSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_starSystemGridLines);

        layer.AddChild(CreateMeshNode("StarSystemMarkers", ringSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true)));
        layer.AddChild(CreateMeshNode("StarSystemFog", fogSurface.Commit(), CreateFogMaterial()));

        return layer;
    }

    public Node3D BuildGalaxyLayer()
    {
        var layer = new Node3D { Name = "GalaxyLayer" };

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        using var fogSurface = new SurfaceTool();
        fogSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var markerSurface = new SurfaceTool();
        markerSurface.Begin(Mesh.PrimitiveType.Triangles);

        Color deepNebulaBase = Color.FromHtml("#2B1858") with { A = 0.84f };
        Color deepNebulaPuff = Color.FromHtml("#4C2890") with { A = 0.76f };

        for (int row = 0; row < GalaxyDimensions.Height; row++)
        {
            for (int col = 0; col < GalaxyDimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, SpaceHexRadius);
                HexMeshBuilder.AddHexOutline(lineSurface, center, SpaceHexRadius * 0.995f, 0.0f, new Color(0.36f, 0.28f, 0.60f, 0.34f));

                if (GalaxyMap.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    int seed = (col * 47) ^ (row * 97) ^ unchecked((int)(ActiveSeed.Value >> 16));
                    HexMeshBuilder.AddCosmicNebulaFogTile(fogSurface, center, SpaceHexRadius, 0.14f, seed, deepNebulaBase, deepNebulaPuff);
                    continue;
                }

                if (GalaxyMap.GetObject(col, row) == SpaceObjectKind.StarSystem)
                {
                    Vector3 homePos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.38f);
                    layer.AddChild(CreateCelestialBody("HomeStarSystem", homePos, 0.42f, new Color(1.0f, 0.88f, 0.44f), emissiveStrength: 2.10f));
                    HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(homePos.X, 0.05f, homePos.Z), 0.56f, 0.68f, 0.05f, 24, new Color(0.20f, 0.90f, 1.00f));
                    HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(homePos.X, 0.04f, homePos.Z), 0.82f, 0.90f, 0.04f, 24, new Color(0.98f, 0.74f, 0.24f));

                    Node3D? colonyShip = _models.Instantiate(
                        CivitasModelKind.ColonyShip,
                        "HomeColonyShip",
                        homePos + new Vector3(0.54f, 0.20f, 0.30f),
                        yawRadians: 0.48f,
                        scale: 0.48f);
                    if (colonyShip is not null)
                    {
                        layer.AddChild(colonyShip);
                    }
                }
            }
        }

        _galaxyGridLines = CreateMeshNode(
            "GalaxyGrid",
            lineSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_galaxyGridLines);

        layer.AddChild(CreateMeshNode("GalaxyMarkers", markerSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true)));
        layer.AddChild(CreateMeshNode("GalaxyFog", fogSurface.Commit(), CreateFogMaterial()));

        return layer;
    }

    public void SetGridVisible(bool visible)
    {
        if (_planetGridLines is not null)
        {
            _planetGridLines.Visible = visible;
        }

        if (_starSystemGridLines is not null)
        {
            _starSystemGridLines.Visible = visible;
        }

        if (_galaxyGridLines is not null)
        {
            _galaxyGridLines.Visible = visible;
        }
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

        // Intersect the actual rendered plateau, bevel, and skirt triangles and choose the nearest hit.
        HexCoord bestCoord = baseCandidate;
        float bestRayT = float.MaxValue;
        bool matchedTile = false;

        Span<HexCoord> candidates =
        [
            baseCandidate,
            baseCandidate.Neighbor(HexDirection.NorthEast),
            baseCandidate.Neighbor(HexDirection.East),
            baseCandidate.Neighbor(HexDirection.SouthEast),
            baseCandidate.Neighbor(HexDirection.SouthWest),
            baseCandidate.Neighbor(HexDirection.West),
            baseCandidate.Neighbor(HexDirection.NorthWest),
        ];

        const float innerScale = 0.88f;
        foreach (HexCoord candidate in candidates)
        {
            (int cCol, int cRow) = candidate.ToOffset();
            if (!PlanetDimensions.IsOffsetInBounds(cCol, cRow))
            {
                continue;
            }

            (float topY, float bevel, _, _, _) = GetTerrainStyle(Session.GetTerrain(cCol, cRow));
            float rimY = MathF.Max(0.02f, topY - bevel);
            Vector3 center = HexGridLayout.GetHexCenter(candidate, PlanetHexRadius);
            var innerCenter = new Vector3(center.X, topY, center.Z);

            for (int i = 0; i < 6; i++)
            {
                Vector3 outer0 = HexGridLayout.GetCornerOffset(i, PlanetHexRadius);
                Vector3 outer1 = HexGridLayout.GetCornerOffset((i + 1) % 6, PlanetHexRadius);
                Vector3 inner0 = outer0 * innerScale;
                Vector3 inner1 = outer1 * innerScale;

                var i0 = new Vector3(center.X + inner0.X, topY, center.Z + inner0.Z);
                var i1 = new Vector3(center.X + inner1.X, topY, center.Z + inner1.Z);
                var o0 = new Vector3(center.X + outer0.X, rimY, center.Z + outer0.Z);
                var o1 = new Vector3(center.X + outer1.X, rimY, center.Z + outer1.Z);
                var b0 = new Vector3(center.X + outer0.X, 0.0f, center.Z + outer0.Z);
                var b1 = new Vector3(center.X + outer1.X, 0.0f, center.Z + outer1.Z);

                UpdateNearestHit(rayOrigin, rayDir, innerCenter, i0, i1, candidate, ref bestRayT, ref bestCoord, ref matchedTile);
                UpdateNearestHit(rayOrigin, rayDir, i1, i0, o0, candidate, ref bestRayT, ref bestCoord, ref matchedTile);
                UpdateNearestHit(rayOrigin, rayDir, i1, o0, o1, candidate, ref bestRayT, ref bestCoord, ref matchedTile);
                if (rimY > 0.005f)
                {
                    UpdateNearestHit(rayOrigin, rayDir, o1, o0, b0, candidate, ref bestRayT, ref bestCoord, ref matchedTile);
                    UpdateNearestHit(rayOrigin, rayDir, o1, b0, b1, candidate, ref bestRayT, ref bestCoord, ref matchedTile);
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
            return HexGridLayout.GetHexCenter(Session.Settler.Position, PlanetHexRadius);
        }

        foreach (int tileIndex in Session.Settlements.Keys)
        {
            int col = tileIndex % PlanetDimensions.Width;
            int row = tileIndex / PlanetDimensions.Width;
            return HexGridLayout.GetHexCenter(col, row, PlanetHexRadius);
        }

        return GetWorldCenter();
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
        new(Session.Stockpile.ToYield(), Session.CalculateTurnYield());

    public bool CanUpgradeAnyCamp(HexCoord? selectedCoord)
    {
        if (selectedCoord.HasValue &&
            Session.GetSettlementStage(selectedCoord.Value) == SettlementStage.PioneerCamp)
        {
            return true;
        }

        return Session.CountSettlements(SettlementStage.PioneerCamp) > 0;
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

        string scaleInfo = activeScale switch
        {
            MapScale.Planet => string.Create(CultureInfo.InvariantCulture, $"Earth ({PlanetDimensions.Width}x{PlanetDimensions.Height}, E-W Wrap) | Seed {ActiveSeed} | Turn {Session.TurnNumber}"),
            MapScale.StarSystem => string.Create(CultureInfo.InvariantCulture, $"Sol System ({StarSystemDimensions.Width}x{StarSystemDimensions.Height}, {StarSystemMap.Fog.CountStates(VisibilityState.Visible)} Visible / Cosmic Nebula)"),
            MapScale.Galaxy => string.Create(CultureInfo.InvariantCulture, $"Home Sector ({GalaxyDimensions.Width}x{GalaxyDimensions.Height}, {GalaxyMap.Fog.CountStates(VisibilityState.Visible)} Visible / Deep Nebula)"),
            _ => activeScale.ToString(),
        };
        entries.Add(new LedgerEntry("Map Scale", activeScale.ToString(), "Active Theater", scaleInfo));

        entries.Add(new LedgerEntry(
            "Cartography",
            "Hex Grid Overlay (G)",
            isGridVisible ? "ON" : "OFF",
            string.Create(
                CultureInfo.InvariantCulture,
                $"Fog: {Session.Fog.CountStates(VisibilityState.Visible)} Visible / {Session.Fog.CountStates(VisibilityState.Explored)} Explored / {Session.Fog.CountStates(VisibilityState.Unexplored)} Unexplored")));

        if (Session.Settler.IsAlive)
        {
            (int sCol, int sRow) = Session.Settler.Position.ToOffset();
            entries.Add(new LedgerEntry(
                "Unit",
                "Ancient Settler (Oxen Wagon)",
                FormatOffset(sCol, sRow),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"MP: {Session.Settler.MovementPoints}/{Session.Settler.MaxMovementPoints}  |  LMB Select / Hold RMB Drag Move / B Settle / Space End Turn")));
        }
        else
        {
            entries.Add(new LedgerEntry(
                "Unit",
                "Ancient Settler",
                "Consumed",
                "Founded Pioneer Camp (Settled)"));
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
                if (Session.Fog.GetVisibility(selCol, selRow) == VisibilityState.Unexplored)
                {
                    entries.Add(new LedgerEntry("Selected Hex", "Unexplored", FormatOffset(selCol, selRow), "Shrouded in Cloud Fog"));
                }
                else
                {
                    TerrainKind selTerrain = Session.GetTerrain(selCol, selRow);
                    string passInfo = selTerrain.IsPassableByLandUnit()
                        ? string.Create(CultureInfo.InvariantCulture, $"Passable (Cost {selTerrain.GetMovementCost()} MP)")
                        : "Impassable to Land Units";
                    entries.Add(new LedgerEntry("Selected Hex", selTerrain.ToString(), FormatOffset(selCol, selRow), passInfo));
                }
            }
        }

        if (activeScale == MapScale.StarSystem)
        {
            (int sunC, int sunR) = SunCoord.ToOffset();
            (int eC, int eR) = EarthCoord.ToOffset();
            (int mC, int mR) = MoonCoord.ToOffset();
            entries.Add(new LedgerEntry("Celestial", "Sol (Star)", FormatOffset(sunC, sunR), "Visible — Home Star"));
            entries.Add(new LedgerEntry("Celestial", "Earth (Planet)", FormatOffset(eC, eR), "Visible — Homeworld"));
            entries.Add(new LedgerEntry("Celestial", "Luna (Moon)", FormatOffset(mC, mR), "Visible — Orbiting Satellite"));
        }
        else if (activeScale == MapScale.Galaxy)
        {
            (int hC, int hR) = HomeSystemCoord.ToOffset();
            entries.Add(new LedgerEntry("Sector", "Sol System Beacon", FormatOffset(hC, hR), "Visible — Surrounding Hexes in Cosmic Nebula"));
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
                if (borderState.IsCrossing)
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

                if (Session.GetResourceDeposit(col, row) is { } deposit)
                {
                    TerrainKind terrain = Session.GetTerrain(col, row);
                    bool isWorked = IsWorkedByAnySettlement(HexCoord.FromOffset(col, row));
                    string statusLabel = isWorked ? "Worked" : "Unworked";
                    string spaceportNote = deposit.RequiresSpaceport || deposit.Kind.IsSpace() ? ", Requires Spaceport" : string.Empty;
                    entries.Add(new LedgerEntry(
                        "Planetary Deposit",
                        deposit.Kind.GetDisplayName(),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"+{deposit.YieldPerTurn} / Turn on {terrain} ({statusLabel}{spaceportNote})")));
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
                    entries.Add(new LedgerEntry(
                        "Space Deposit",
                        deposit.Kind.GetDisplayName(),
                        string.Create(CultureInfo.InvariantCulture, $"Sol {FormatOffset(col, row)}"),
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
            entries.Add(new LedgerEntry("Surveyed Biome", kind.ToString(), string.Create(CultureInfo.InvariantCulture, $"{count} Tiles"), note));
        }

        return entries;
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
            string detail = stage == SettlementStage.City
                ? "Ancient City — Vision Radius 3"
                : "Pioneer Camp — Vision Radius 2 (Ready for Upgrade [U])";
            entries.Add(new LedgerEntry("Settlement", stage.ToString(), FormatOffset(col, row), detail));
        }

        (int startCol, int startRow) = SettlerStartCoord.ToOffset();
        entries.Add(new LedgerEntry("Landing Site", "Origin Grassland", FormatOffset(startCol, startRow), "Guaranteed passable campaign starting hex"));

        if (CrossingCoord.HasValue)
        {
            (int cCol, int cRow) = CrossingCoord.Value.ToOffset();
            VisibilityState vis = Session.Fog.GetVisibility(cCol, cRow);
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

        return entries;
    }

    private List<LedgerEntry> BuildBordersLedgerEntries()
    {
        int totalBorderTiles = PlanetBorderGrid.CountBorderTiles();
        int crossingCount = PlanetBorderGrid.CountTiles(BorderTileKind.BorderCrossing);
        int visibleBorders = 0;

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

                if (borderState.IsCrossing)
                {
                    string regime = borderState.CrossingRegime?.ToString() ?? "Standard";
                    tileRows.Add(new LedgerEntry(
                        "Checkpoint",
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
                        string.Create(CultureInfo.InvariantCulture, $"Tile-Owned Cyan Ribbon  |  Visible Links: {visibleLinks}")));
                }
            }
        }

        var entries = new List<LedgerEntry>(tileRows.Count + 2)
        {
            new(
                "Summary",
                "Tile-Owned Border Network",
                string.Create(CultureInfo.InvariantCulture, $"{visibleBorders}/{totalBorderTiles} Revealed"),
                string.Create(CultureInfo.InvariantCulture, $"{crossingCount} Border Crossing(s)  |  E-W Cylindrical Wrap: {(PlanetDimensions.WrapsEastWest ? "Enabled" : "Disabled")}")),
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
        return
        [
            new("Sovereign", "Player Polity (Terran Pioneers)", "Active", string.Create(CultureInfo.InvariantCulture, $"Ancient Era  |  Turn {Session.TurnNumber}  |  Seed {ActiveSeed}")),
            new("Border Treaty", "Crossing Regime Matrix", "Frontier Gates", "Checkpoint transit rules & customs tolls queued for upcoming Diplomacy slice."),
            new("Envoys", "External Polities", "0 Contacted", "Scout beyond the frontier border to encounter neighboring civilizations (Upcoming Slice)."),
            new("Pacts", "Treaties & Trade Corridors", "Standby", "Persona-free bilateral state agreements unlock in upcoming slices."),
        ];
    }

    private List<LedgerEntry> BuildTreesLedgerEntries()
    {
        int cities = Session.CountSettlements(SettlementStage.City);
        return
        [
            new("Active Era", "Ancient Era", string.Create(CultureInfo.InvariantCulture, $"Turn {Session.TurnNumber}"), "Pioneer foundation, planetary cartography, and frontier settlements."),
            new("Tech Node", "Cartography & Fog Survey", "Active", "Settler Vision Radius 2  |  Toggleable Hex Grid [G]"),
            new("Tech Node", "Pioneer Urbanization", cities > 0 ? "Demonstrated" : "Available [U]", "Upgrade Pioneer Camp to Ancient City (Vision Radius 3)."),
            new("Tech Node", "Astro-Navigation", "Upcoming Slice", "Orbital probes, Spaceports, and Star System logistics."),
            new("Civic Node", "Frontier Governance", "Upcoming Slice", "Automated exploration mandates & crossing regime charters."),
        ];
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

        return
        [
            new("Territorial", "Planetary Footprint", string.Create(CultureInfo.InvariantCulture, $"{revealed}/{PlanetDimensions.TotalTiles} Hexes"), string.Create(CultureInfo.InvariantCulture, $"{visible} Active Vision  |  {PlanetBorderGrid.CountBorderTiles()} Border Tiles")),
            new("Civic", "Settlements Founded", string.Create(CultureInfo.InvariantCulture, $"{camps + cities} Total"), string.Create(CultureInfo.InvariantCulture, $"{camps} Pioneer Camp(s)  |  {cities} Ancient City(s)")),
            new("Economic", "Planetary Net Output", string.Create(CultureInfo.InvariantCulture, $"+{yield.TotalPlanetary} / Turn"), string.Create(CultureInfo.InvariantCulture, $"Food +{yield.Food}  |  Mat +{yield.Materials}  |  Eng +{yield.Energy}  |  Cr +{yield.Credits}")),
            new("Exploration", "Multi-Scale Reach", "3 Scales", string.Create(CultureInfo.InvariantCulture, $"Earth {revealed}  |  Star System {starVisible}  |  Galaxy {galaxyVisible}")),
            new("Scientific", "Research Discipline", "Rank #1 (Solo)", "Multi-state discipline comparison populates as AI polities enter."),
            new("Intelligence", "Signals & Dossiers", "Standby", "Secret Service & logbook comparison queued for upcoming slices."),
        ];
    }

    private Vector3 GetTileTopPosition(HexCoord coord)
    {
        (int col, int row) = coord.ToOffset();
        float height = GetTerrainStyle(Session.GetTerrain(col, row)).Height;
        return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, height);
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
            if (neighborTerrain is not (TerrainKind.Ocean or TerrainKind.Coast))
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
            BorderTileKind.Fence => 0.048f,
            BorderTileKind.Wall => 0.065f,
            _ => 0.080f,
        };

        float y = elevation + 0.025f;
        Vector3 hub = new(center.X, y, center.Z);
        HexMeshBuilder.AddHexCap(
            borderSurface,
            hub,
            halfWidth * 1.45f,
            y,
            y + 0.030f,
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
                0.030f,
                CivilizationBorderColor,
                CivilizationBorderSideColor);
        }
    }

    public void Dispose()
    {
        _models.Dispose();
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

        Node3D? cluster = _models.Instantiate(
            CivitasModelKind.PineCluster,
            string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}"),
            tileTop,
            baseYaw,
            baseScale);
        if (cluster is not null)
        {
            propModels.AddChild(cluster);
            return;
        }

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
        uint hash = unchecked((uint)seed);
        float yaw = (hash & 0xFF) / 256.0f * MathF.Tau;
        float scale = 0.86f + (((hash >> 8) & 0x3F) / 63.0f * 0.16f);

        Node3D? mountain = _models.Instantiate(
            CivitasModelKind.MountainPeak,
            string.Create(CultureInfo.InvariantCulture, $"MountainPeak_{col}_{row}"),
            tileTop,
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
        HexEdgeMask connections)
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
                0.068f,
                0.030f,
                CivilizationBorderColor,
                CivilizationBorderSideColor);
        }

        Node3D? crossingModel = _models.Instantiate(
            CivitasModelKind.BorderCrossing,
            string.Create(CultureInfo.InvariantCulture, $"BorderCrossing_{coord.Q}_{coord.R}"),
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

        for (int i = 0; i < roadTiles.Count - 1; i++)
        {
            (int c0, int r0) = roadTiles[i].ToOffset();
            (int c1, int r1) = roadTiles[i + 1].ToOffset();

            float h0 = GetTerrainStyle(Session.GetTerrain(c0, r0)).Height + 0.016f;
            float h1 = GetTerrainStyle(Session.GetTerrain(c1, r1)).Height + 0.016f;

            Vector3 p0 = HexGridLayout.GetHexCenter(c0, r0, PlanetHexRadius, h0);
            Vector3 p1 = HexGridLayout.GetHexCenter(c1, r1, PlanetHexRadius, h1);

            HexMeshBuilder.AddRibbonSegment(surface, p0, p1, 0.095f, 0.016f, roadTop, roadSide);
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

    private static (float Height, float Bevel, Color Top, Color BevelColor, Color Skirt) GetTerrainStyle(TerrainKind kind) =>
        kind switch
        {
            TerrainKind.Ocean => (
                0.06f,
                0.02f,
                Color.FromHtml("#0E4D82"),
                Color.FromHtml("#0B3E6A"),
                Color.FromHtml("#082E50")),
            TerrainKind.Coast => (
                0.13f,
                0.02f,
                Color.FromHtml("#189AB4"),
                Color.FromHtml("#137F95"),
                Color.FromHtml("#0D5D6E")),
            TerrainKind.Forest => (
                0.28f,
                0.05f,
                Color.FromHtml("#2E7D28"),
                Color.FromHtml("#256620"),
                Color.FromHtml("#593920")),
            TerrainKind.Hills => (
                0.32f,
                0.05f,
                Color.FromHtml("#7A8A45"),
                Color.FromHtml("#647237"),
                Color.FromHtml("#5C4A38")),
            TerrainKind.Mountain => (
                0.38f,
                0.06f,
                Color.FromHtml("#525B66"),
                Color.FromHtml("#434B54"),
                Color.FromHtml("#343B42")),
            _ => (
                0.24f,
                0.04f,
                Color.FromHtml("#47A82E"),
                Color.FromHtml("#3B8E26"),
                Color.FromHtml("#6E4728")),
        };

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

    private bool IsWorkedByAnySettlement(HexCoord coord)
    {
        if (Session.GetSettlementStage(coord) != SettlementStage.None)
        {
            return true;
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (PlanetDimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                Session.GetSettlementStage(neighbor) != SettlementStage.None)
            {
                return true;
            }
        }

        return false;
    }

    private static string FormatOffset(int col, int row) =>
        string.Create(CultureInfo.InvariantCulture, $"({col}, {row})");
}
