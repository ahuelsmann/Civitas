using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.City;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum CityBuildTool
{
    Inspect = 0,
    Road = 1,
    Residential = 2,
    Commercial = 3,
    Industrial = 4,
    Granary = 5,
    Marketplace = 6,
    Barracks = 7,
    University = 8,
    PowerPlant = 9,
    Spaceport = 10,
    Demolish = 11,
    Workshop = 12,
    Library = 13,
    CityWall = 14,
}

/// <summary>
/// Procedural SimCity 2000-inspired 3D and 90-degree 2D renderer and hex picker for <see cref="CityMap"/>.
/// </summary>
internal sealed partial class CityMapSceneRenderer : IDisposable
{
    public const float CityHexRadius = 1.0f;
    private const float GroundElevation3D = 0.22f;
    private const float GroundElevation2D = 0.04f;
    private const int ApronMargin = 1;

    private static readonly Color Meadow2DFill = Color.FromHtml("#23413B");
    private static readonly Color Apron2DFill = Color.FromHtml("#0E1A2A");

    private static readonly Color AsphaltTop = Color.FromHtml("#2A303C");
    private static readonly Color AsphaltSide = Color.FromHtml("#1A1E26");
    private static readonly Color RoadStripeColor = Color.FromHtml("#F4C542");

    private static readonly Color ResidentialTop = Color.FromHtml("#27AE60");
    private static readonly Color ResidentialSide = Color.FromHtml("#1B7D44");
    private static readonly Color Residential2D = Color.FromHtml("#2ECC71");

    private static readonly Color CommercialTop = Color.FromHtml("#2980B9");
    private static readonly Color CommercialSide = Color.FromHtml("#1C5A85");
    private static readonly Color Commercial2D = Color.FromHtml("#3498DB");

    private static readonly Color IndustrialTop = Color.FromHtml("#E0A810");
    private static readonly Color IndustrialSide = Color.FromHtml("#9E7408");
    private static readonly Color Industrial2D = Color.FromHtml("#F1C40F");

    private static readonly Color SelectionCyan = new(0.18f, 0.94f, 1.00f, 0.94f);
    private static readonly Color DisconnectedAmber = new(0.98f, 0.54f, 0.14f, 0.88f);

    private MeshInstance3D? _terrain3DMesh;
    private MeshInstance3D? _terrain2DMesh;
    private MeshInstance3D? _grid3DLines;
    private MeshInstance3D? _grid2DLines;
    private MeshInstance3D? _structures3DMesh;
    private MeshInstance3D? _dirtTrails3DMesh;
    private MeshInstance3D? _structures2DMesh;
    private MeshInstance3D? _emissive3DMesh;
    private StandardMaterial3D? _emissive3DMaterial;
    private MeshInstance3D? _highlightsMesh;
    private Node3D? _models3D;
    private Node3D? _natureMultiMeshes;
    private Node3D? _badges2D;
    private VisualSkin3DProfile _visualSkin = CivitasVisualSkinCatalog.OrganicAtlas;

    public void SetVisualSkin(VisualSkin3DProfile visualSkin)
    {
        ArgumentNullException.ThrowIfNull(visualSkin);
        _visualSkin = visualSkin;
    }

    public static Vector3 GetCityCenter(CityMap cityMap)
    {
        ArgumentNullException.ThrowIfNull(cityMap);
        return HexGridLayout.GetMapCenter(cityMap.Dimensions, CityHexRadius);
    }

    public Node3D BuildCityLayer(
        CityMap? cityMap,
        HexCoord? selectedCoord,
        bool isGridVisible,
        bool isSymbolic2DMode,
        CivitasModelLibrary models,
        Symbolic2DBadgeLibrary badges2D,
        bool isPreIndustrialEra = true,
        bool hasFireTech = false)
    {
        var layer = new Node3D { Name = "CityLayer" };

        _terrain3DMesh = CreateMeshNode("CityTerrain3D", new ArrayMesh(), TerrainDetailShaderFactory.CreateCityTerrainMaterial());
        _terrain2DMesh = CreateMeshNode("CityTerrain2D", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true));
        _grid3DLines = CreateMeshNode("CityGrid3DLines", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        _grid2DLines = CreateMeshNode("CityGrid2DLines", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        _structures3DMesh = CreateMeshNode(
            "CityStructures3D",
            new ArrayMesh(),
            UnitPbrMaterialLibrary.GetSurfaceMaterial(UnitMaterialClass.CarvedStone, uvScale: 1.8f));
        _dirtTrails3DMesh = CreateMeshNode(
            "CityDirtTrails3D",
            new ArrayMesh(),
            HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.95f));
        _structures2DMesh = CreateMeshNode("CityStructures2D", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true));
        _emissive3DMaterial = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, emissionEnergy: _visualSkin.CityWindowEmissionEnergy);
        _emissive3DMesh = CreateMeshNode(
            "CityEmissive3D",
            new ArrayMesh(),
            _emissive3DMaterial);
        _highlightsMesh = CreateMeshNode(
            "CityHighlights",
            new ArrayMesh(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.45f));
        _models3D = new Node3D { Name = "CityModels3D" };
        _natureMultiMeshes = new Node3D { Name = "CityNatureMultiMeshes" };
        _badges2D = new Node3D { Name = "CityBadges2D" };

        layer.AddChild(_terrain3DMesh);
        layer.AddChild(_terrain2DMesh);
        layer.AddChild(_grid3DLines);
        layer.AddChild(_grid2DLines);
        layer.AddChild(_structures3DMesh);
        layer.AddChild(_dirtTrails3DMesh);
        layer.AddChild(_structures2DMesh);
        layer.AddChild(_emissive3DMesh);
        layer.AddChild(_highlightsMesh);
        layer.AddChild(_models3D);
        layer.AddChild(_natureMultiMeshes);
        layer.AddChild(_badges2D);

        RefreshCityVisuals(cityMap, selectedCoord, isGridVisible, isSymbolic2DMode, models, badges2D, isPreIndustrialEra, hasFireTech);
        return layer;
    }

    public void RefreshCityVisuals(
        CityMap? cityMap,
        HexCoord? selectedCoord,
        bool isGridVisible,
        bool isSymbolic2DMode,
        CivitasModelLibrary models,
        Symbolic2DBadgeLibrary badges2D,
        bool isPreIndustrialEra = true,
        bool hasFireTech = false)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(badges2D);

        if (_terrain3DMesh is null ||
            _terrain2DMesh is null ||
            _grid3DLines is null ||
            _grid2DLines is null ||
            _structures3DMesh is null ||
            _dirtTrails3DMesh is null ||
            _structures2DMesh is null ||
            _emissive3DMesh is null ||
            _highlightsMesh is null ||
            _models3D is null ||
            _natureMultiMeshes is null ||
            _badges2D is null)
        {
            return;
        }

        ClearChildren(_models3D);
        ClearChildren(_natureMultiMeshes);
        ClearChildren(_badges2D);

        if (cityMap is null)
        {
            _terrain3DMesh.Mesh = new ArrayMesh();
            _terrain2DMesh.Mesh = new ArrayMesh();
            _grid3DLines.Mesh = new ArrayMesh();
            _grid2DLines.Mesh = new ArrayMesh();
            _structures3DMesh.Mesh = new ArrayMesh();
            _dirtTrails3DMesh.Mesh = new ArrayMesh();
            _structures2DMesh.Mesh = new ArrayMesh();
            _emissive3DMesh.Mesh = new ArrayMesh();
            _highlightsMesh.Mesh = new ArrayMesh();
            ApplyPresentationVisibility(isGridVisible, isSymbolic2DMode);
            return;
        }

        using var terrain3D = new SurfaceTool();
        terrain3D.Begin(Mesh.PrimitiveType.Triangles);

        using var terrain2D = new SurfaceTool();
        terrain2D.Begin(Mesh.PrimitiveType.Triangles);

        using var line3D = new SurfaceTool();
        line3D.Begin(Mesh.PrimitiveType.Lines);

        using var line2D = new SurfaceTool();
        line2D.Begin(Mesh.PrimitiveType.Lines);

        using var struct3D = new SurfaceTool();
        struct3D.Begin(Mesh.PrimitiveType.Triangles);

        using var dirtTrail3D = new SurfaceTool();
        dirtTrail3D.Begin(Mesh.PrimitiveType.Triangles);

        using var struct2D = new SurfaceTool();
        struct2D.Begin(Mesh.PrimitiveType.Triangles);

        using var emissive3D = new SurfaceTool();
        emissive3D.Begin(Mesh.PrimitiveType.Triangles);

        using var highlights = new SurfaceTool();
        highlights.Begin(Mesh.PrimitiveType.Triangles);

        bool hasNativeStyle4Spruces = PopulateStyle4NatureFraming(_natureMultiMeshes, cityMap);

        Span<float> neighborHeights = stackalloc float[6];
        int width = cityMap.Dimensions.Width;
        int height = cityMap.Dimensions.Height;
        Vector3 townCenter = HexGridLayout.GetHexCenter(cityMap.TownHallCoord, CityHexRadius);
        int terrainApronMargin = ApronMargin + 1;

        for (int row = -terrainApronMargin; row < height + terrainApronMargin; row++)
        {
            for (int col = -terrainApronMargin; col < width + terrainApronMargin; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, CityHexRadius);
                bool inBounds = cityMap.Dimensions.IsOffsetInBounds(col, row);
                int seed = (col * 83492791) ^ (row * unchecked((int)2971215073U)) ^ unchecked((int)cityMap.CitySeed.Value);

                if (!inBounds)
                {
                    neighborHeights.Fill(0.09f);
                    HexMeshBuilder.AddSeamlessHexTile(
                        terrain3D,
                        center,
                        CityHexRadius * 1.005f,
                        0.09f,
                        neighborHeights,
                        _visualSkin.CityApronTop,
                        _visualSkin.CityApronBevel,
                        _visualSkin.CityApronSkirt,
                        seed);
                    HexMeshBuilder.AddFlat2DHexTile(terrain2D, center, CityHexRadius, GroundElevation2D - 0.01f, Apron2DFill, seed);
                    continue;
                }

                CityTileState tile = cityMap.GetTile(col, row);
                for (int d = 0; d < 6; d++)
                {
                    neighborHeights[d] = cityMap.Dimensions.TryResolveNeighbor(coord, (HexDirection)d, out _)
                        ? GroundElevation3D
                        : 0.09f;
                }

                float distToTown = MathF.Sqrt(
                    ((center.X - townCenter.X) * (center.X - townCenter.X)) +
                    ((center.Z - townCenter.Z) * (center.Z - townCenter.Z)));
                float edgeBlend = Math.Clamp((distToTown - 2.4f) / 6.5f, 0.0f, 1.0f);
                Color meadowTop = _visualSkin.CityMeadowTop.Lerp(_visualSkin.CityApronTop, edgeBlend * 0.42f);
                Color meadowBevel = _visualSkin.CityMeadowBevel.Lerp(_visualSkin.CityApronBevel, edgeBlend * 0.42f);
                if (isPreIndustrialEra && (tile.HasRoad || tile.Landmark == CityLandmarkKind.TownHall))
                {
                    meadowTop = meadowTop.Lerp(Color.FromHtml("#4B4232"), 0.42f);
                    meadowBevel = meadowBevel.Lerp(Color.FromHtml("#3A3327"), 0.42f);
                }

                HexMeshBuilder.AddSeamlessHexTile(
                    terrain3D,
                    center,
                    CityHexRadius * 1.005f,
                    GroundElevation3D,
                    neighborHeights,
                    meadowTop,
                    meadowBevel,
                    _visualSkin.CityMeadowSkirt,
                    seed);

                Color ground2DColor = tile.Zone switch
                {
                    CityZoneKind.Residential => Residential2D,
                    CityZoneKind.Commercial => Commercial2D,
                    CityZoneKind.Industrial => Industrial2D,
                    _ => Meadow2DFill,
                };
                HexMeshBuilder.AddFlat2DHexTile(terrain2D, center, CityHexRadius, GroundElevation2D, ground2DColor, seed);

                HexMeshBuilder.AddHexOutline(
                    line3D,
                    center,
                    CityHexRadius * 0.996f,
                    GroundElevation3D + 0.014f,
                    new Color(0.12f, 0.25f, 0.14f, 0.34f));
                HexMeshBuilder.AddHexOutline(
                    line2D,
                    center,
                    CityHexRadius * 0.996f,
                    GroundElevation2D + 0.014f,
                    new Color(0.10f, 0.22f, 0.16f, 0.36f));

                Vector3 top3D = new(center.X, GroundElevation3D, center.Z);
                Vector3 top2D = new(center.X, GroundElevation2D, center.Z);

                if (tile.HasRoad)
                {
                    HexEdgeMask roadMask = cityMap.GetRoadConnectionMask(coord);
                    if (isPreIndustrialEra)
                    {
                        AddPreIndustrialDirtTrailGeometry(dirtTrail3D, top3D, roadMask, seed, elevationOffset: 0.008f, thickness: 0.014f, is2D: false);
                        AddPreIndustrialDirtTrailGeometry(struct2D, top2D, roadMask, seed, elevationOffset: 0.012f, thickness: 0.004f, is2D: true);
                    }
                    else
                    {
                        AddRoadGeometry(struct3D, top3D, roadMask, elevationOffset: 0.015f, thickness: 0.020f, withCurb: _visualSkin.UseRichCityDetails);
                        AddRoadGeometry(struct2D, top2D, roadMask, elevationOffset: 0.012f, thickness: 0.004f, withCurb: false);
                    }
                }

                if (!hasNativeStyle4Spruces &&
                    _visualSkin.UseRichCityDetails &&
                    !tile.HasRoad &&
                    tile.Zone == CityZoneKind.None &&
                    tile.Landmark == CityLandmarkKind.None &&
                    !cityMap.HasQueuedItemAt(coord) &&
                    ((seed & 3) != 0))
                {
                    AddCityParkTrees3D(struct3D, top3D, seed);
                }

                if (tile.Zone != CityZoneKind.None)
                {
                    AddZonePad3D(struct3D, top3D, tile.Zone);
                    AddZoneBuildings3D(struct3D, emissive3D, top3D, tile.Zone, tile.DevelopmentLevel, seed);
                    AddZoneBuildings2D(struct2D, top2D, tile.Zone, tile.DevelopmentLevel);

                    if (!cityMap.IsConnectedToTownHall(coord))
                    {
                        float ringY = isSymbolic2DMode ? GroundElevation2D + 0.025f : GroundElevation3D + 0.028f;
                        HexMeshBuilder.AddHexHighlightRing(
                            highlights,
                            new Vector3(center.X, ringY, center.Z),
                            CityHexRadius * 0.88f,
                            CityHexRadius * 0.78f,
                            ringY,
                            DisconnectedAmber);
                    }
                }

                if (tile.Landmark != CityLandmarkKind.None)
                {
                    AddLandmarkVisuals(
                        struct3D,
                        dirtTrail3D,
                        emissive3D,
                        struct2D,
                        top3D,
                        top2D,
                        col,
                        row,
                        tile.Landmark,
                        _visualSkin.UseRichCityDetails,
                        isPreIndustrialEra,
                        hasFireTech,
                        models,
                        _models3D,
                        badges2D,
                        _badges2D);
                }
            }
        }

        for (int qIdx = 0; qIdx < cityMap.BuildQueue.Count; qIdx++)
        {
            CityBuildQueueItem queued = cityMap.BuildQueue[qIdx];
            (int qCol, int qRow) = queued.TargetCoord.ToOffset();
            Vector3 qCenter = HexGridLayout.GetHexCenter(queued.TargetCoord, CityHexRadius);
            Vector3 qTop3D = new(qCenter.X, GroundElevation3D, qCenter.Z);
            Vector3 qTop2D = new(qCenter.X, GroundElevation2D, qCenter.Z);
            bool isActiveProject = qIdx == 0;
            AddQueuedConstructionSite(
                struct3D,
                emissive3D,
                struct2D,
                highlights,
                qTop3D,
                qTop2D,
                qCol,
                qRow,
                isActiveProject,
                isSymbolic2DMode,
                badges2D,
                _badges2D);
        }

        if (selectedCoord.HasValue && cityMap.TryGetTile(selectedCoord.Value, out _))
        {
            Vector3 selCenter = HexGridLayout.GetHexCenter(selectedCoord.Value, CityHexRadius);
            float selY = isSymbolic2DMode ? GroundElevation2D + 0.032f : GroundElevation3D + 0.034f;
            HexMeshBuilder.AddHexHighlightRing(
                highlights,
                new Vector3(selCenter.X, selY, selCenter.Z),
                CityHexRadius * 0.96f,
                CityHexRadius * 0.85f,
                selY,
                SelectionCyan);
        }

        _terrain3DMesh.Mesh = terrain3D.Commit();
        _terrain2DMesh.Mesh = terrain2D.Commit();
        _grid3DLines.Mesh = line3D.Commit();
        _grid2DLines.Mesh = line2D.Commit();
        _structures3DMesh.Mesh = struct3D.Commit();
        _dirtTrails3DMesh.Mesh = dirtTrail3D.Commit();
        _structures2DMesh.Mesh = struct2D.Commit();
        _emissive3DMesh.Mesh = emissive3D.Commit();
        _highlightsMesh.Mesh = highlights.Commit();

        ApplyPresentationVisibility(isGridVisible, isSymbolic2DMode);
    }

    public void UpdateNightLighting(float nightFactor)
    {
        if (_emissive3DMaterial is not null)
        {
            float clamped = Math.Clamp(nightFactor, 0.0f, 1.0f);
            _emissive3DMaterial.EmissionEnergyMultiplier = Mathf.Lerp(0.35f, _visualSkin.CityWindowEmissionEnergy + 0.95f, clamped);
        }
    }

    public void ApplyPresentationVisibility(bool isGridVisible, bool isSymbolic2DMode)
    {
        bool is3D = !isSymbolic2DMode;
        bool is2D = isSymbolic2DMode;

        if (_terrain3DMesh is not null) _terrain3DMesh.Visible = is3D;
        if (_structures3DMesh is not null) _structures3DMesh.Visible = is3D;
        if (_dirtTrails3DMesh is not null) _dirtTrails3DMesh.Visible = is3D;
        if (_emissive3DMesh is not null) _emissive3DMesh.Visible = is3D;
        if (_models3D is not null) _models3D.Visible = is3D;
        if (_natureMultiMeshes is not null) _natureMultiMeshes.Visible = is3D;
        if (_grid3DLines is not null) _grid3DLines.Visible = is3D && isGridVisible;

        if (_terrain2DMesh is not null) _terrain2DMesh.Visible = is2D;
        if (_structures2DMesh is not null) _structures2DMesh.Visible = is2D;
        if (_badges2D is not null) _badges2D.Visible = is2D;
        if (_grid2DLines is not null) _grid2DLines.Visible = is2D && isGridVisible;
    }

    public static bool TryPickCityHex(
        Camera3D camera,
        Vector2 mousePosition,
        CityMap? cityMap,
        bool isSymbolic2D,
        out HexCoord pickedCoord)
    {
        ArgumentNullException.ThrowIfNull(camera);
        pickedCoord = default;

        if (cityMap is null)
        {
            return false;
        }

        Vector3 rayOrigin = camera.ProjectRayOrigin(mousePosition);
        Vector3 rayDir = camera.ProjectRayNormal(mousePosition);
        if (MathF.Abs(rayDir.Y) < 0.0001f)
        {
            return false;
        }

        float planeY = isSymbolic2D ? GroundElevation2D : GroundElevation3D;
        float t = (planeY - rayOrigin.Y) / rayDir.Y;
        if (t < 0.0f)
        {
            return false;
        }

        Vector3 hit = rayOrigin + (rayDir * t);
        HexCoord candidate = HexGridLayout.WorldToHex(hit, CityHexRadius);
        (int col, int row) = candidate.ToOffset();
        if (!cityMap.Dimensions.IsOffsetInBounds(col, row))
        {
            return false;
        }

        pickedCoord = HexCoord.FromOffset(col, row);
        return true;
    }

    public void Dispose()
    {
        _terrain3DMesh = null;
        _terrain2DMesh = null;
        _grid3DLines = null;
        _grid2DLines = null;
        _structures3DMesh = null;
        _dirtTrails3DMesh = null;
        _structures2DMesh = null;
        _emissive3DMesh = null;
        _emissive3DMaterial = null;
        _highlightsMesh = null;
        _models3D = null;
        _natureMultiMeshes = null;
        _badges2D = null;
    }

    private static MeshInstance3D CreateMeshNode(string name, ArrayMesh mesh, Material material) =>
        new()
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
        };

    private static void ClearChildren(Node node)
    {
        for (int i = node.GetChildCount() - 1; i >= 0; i--)
        {
            Node child = node.GetChild(i);
            node.RemoveChild(child);
            child.QueueFree();
        }
    }
}
