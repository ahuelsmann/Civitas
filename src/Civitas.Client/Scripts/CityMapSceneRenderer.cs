using System.Globalization;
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
}

/// <summary>
/// Procedural SimCity 2000-inspired 3D and 90-degree 2D renderer and hex picker for <see cref="CityMap"/>.
/// </summary>
internal sealed class CityMapSceneRenderer : IDisposable
{
    public const float CityHexRadius = 1.0f;
    private const float GroundElevation3D = 0.22f;
    private const float GroundElevation2D = 0.04f;
    private const int ApronMargin = 1;

    private static readonly Color Meadow2DFill = Color.FromHtml("#5B9462");
    private static readonly Color Apron2DFill = Color.FromHtml("#15202C");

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
    private MeshInstance3D? _structures2DMesh;
    private MeshInstance3D? _emissive3DMesh;
    private StandardMaterial3D? _emissive3DMaterial;
    private MeshInstance3D? _highlightsMesh;
    private Node3D? _models3D;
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
        Symbolic2DBadgeLibrary badges2D)
    {
        var layer = new Node3D { Name = "CityLayer" };

        _terrain3DMesh = CreateMeshNode("CityTerrain3D", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.82f));
        _terrain2DMesh = CreateMeshNode("CityTerrain2D", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true));
        _grid3DLines = CreateMeshNode("CityGrid3DLines", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        _grid2DLines = CreateMeshNode("CityGrid2DLines", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        _structures3DMesh = CreateMeshNode("CityStructures3D", new ArrayMesh(), HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.70f));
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
        _badges2D = new Node3D { Name = "CityBadges2D" };

        layer.AddChild(_terrain3DMesh);
        layer.AddChild(_terrain2DMesh);
        layer.AddChild(_grid3DLines);
        layer.AddChild(_grid2DLines);
        layer.AddChild(_structures3DMesh);
        layer.AddChild(_structures2DMesh);
        layer.AddChild(_emissive3DMesh);
        layer.AddChild(_highlightsMesh);
        layer.AddChild(_models3D);
        layer.AddChild(_badges2D);

        RefreshCityVisuals(cityMap, selectedCoord, isGridVisible, isSymbolic2DMode, models, badges2D);
        return layer;
    }

    public void RefreshCityVisuals(
        CityMap? cityMap,
        HexCoord? selectedCoord,
        bool isGridVisible,
        bool isSymbolic2DMode,
        CivitasModelLibrary models,
        Symbolic2DBadgeLibrary badges2D)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(badges2D);

        if (_terrain3DMesh is null ||
            _terrain2DMesh is null ||
            _grid3DLines is null ||
            _grid2DLines is null ||
            _structures3DMesh is null ||
            _structures2DMesh is null ||
            _emissive3DMesh is null ||
            _highlightsMesh is null ||
            _models3D is null ||
            _badges2D is null)
        {
            return;
        }

        ClearChildren(_models3D);
        ClearChildren(_badges2D);

        if (cityMap is null)
        {
            _terrain3DMesh.Mesh = new ArrayMesh();
            _terrain2DMesh.Mesh = new ArrayMesh();
            _grid3DLines.Mesh = new ArrayMesh();
            _grid2DLines.Mesh = new ArrayMesh();
            _structures3DMesh.Mesh = new ArrayMesh();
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

        using var struct2D = new SurfaceTool();
        struct2D.Begin(Mesh.PrimitiveType.Triangles);

        using var emissive3D = new SurfaceTool();
        emissive3D.Begin(Mesh.PrimitiveType.Triangles);

        using var highlights = new SurfaceTool();
        highlights.Begin(Mesh.PrimitiveType.Triangles);

        Span<float> neighborHeights = stackalloc float[6];
        int width = cityMap.Dimensions.Width;
        int height = cityMap.Dimensions.Height;

        for (int row = -ApronMargin; row < height + ApronMargin; row++)
        {
            for (int col = -ApronMargin; col < width + ApronMargin; col++)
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

                HexMeshBuilder.AddSeamlessHexTile(
                    terrain3D,
                    center,
                    CityHexRadius * 1.005f,
                    GroundElevation3D,
                    neighborHeights,
                    _visualSkin.CityMeadowTop,
                    _visualSkin.CityMeadowBevel,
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
                    AddRoadGeometry(struct3D, top3D, roadMask, elevationOffset: 0.015f, thickness: 0.020f, withCurb: _visualSkin.UseRichCityDetails);
                    AddRoadGeometry(struct2D, top2D, roadMask, elevationOffset: 0.012f, thickness: 0.004f, withCurb: false);
                }

                if (_visualSkin.UseRichCityDetails &&
                    !tile.HasRoad &&
                    tile.Zone == CityZoneKind.None &&
                    tile.Landmark == CityLandmarkKind.None &&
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
                        emissive3D,
                        struct2D,
                        top3D,
                        top2D,
                        col,
                        row,
                        tile.Landmark,
                        _visualSkin.UseRichCityDetails,
                        models,
                        _models3D,
                        badges2D,
                        _badges2D);
                }
            }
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
        if (_emissive3DMesh is not null) _emissive3DMesh.Visible = is3D;
        if (_models3D is not null) _models3D.Visible = is3D;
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

    private static void AddRoadGeometry(
        SurfaceTool surface,
        Vector3 tileTop,
        HexEdgeMask connections,
        float elevationOffset,
        float thickness,
        bool withCurb)
    {
        float y = tileTop.Y + elevationOffset;
        var hub = new Vector3(tileTop.X, y, tileTop.Z);

        if (withCurb)
        {
            Color curbTop = Color.FromHtml("#94A3B8");
            Color curbSide = Color.FromHtml("#64748B");
            HexMeshBuilder.AddHexCap(surface, hub, radius: 0.285f, y - 0.006f, y + (thickness * 0.65f), curbTop, curbSide);
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!connections.HasEdge(dir))
                {
                    continue;
                }

                Vector3 edgeMid = tileTop + HexGridLayout.GetEdgeMidpointOffset(dir, CityHexRadius);
                HexMeshBuilder.AddRibbonSegment(surface, hub with { Y = y - 0.006f }, new Vector3(edgeMid.X, y - 0.006f, edgeMid.Z), halfWidth: 0.245f, thickness * 0.65f, curbTop, curbSide);
            }
        }

        HexMeshBuilder.AddHexCap(surface, hub, radius: 0.25f, y, y + thickness, AsphaltTop, AsphaltSide);
        HexMeshBuilder.AddFlatRing(surface, hub, 0.07f, 0.12f, y + thickness + 0.003f, 12, RoadStripeColor);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            Vector3 edgeMid = tileTop + HexGridLayout.GetEdgeMidpointOffset(dir, CityHexRadius);
            var end = new Vector3(edgeMid.X, y, edgeMid.Z);
            HexMeshBuilder.AddRibbonSegment(surface, hub, end, halfWidth: 0.21f, thickness, AsphaltTop, AsphaltSide);

            Vector3 stripeStart = hub.Lerp(end, 0.20f);
            Vector3 stripeEnd = hub.Lerp(end, 0.94f);
            HexMeshBuilder.AddRibbonSegment(
                surface,
                new Vector3(stripeStart.X, y + thickness + 0.002f, stripeStart.Z),
                new Vector3(stripeEnd.X, y + thickness + 0.002f, stripeEnd.Z),
                halfWidth: 0.026f,
                thickness: 0.003f,
                RoadStripeColor,
                RoadStripeColor);
        }
    }

    private static void AddZonePad3D(SurfaceTool surface, Vector3 tileTop, CityZoneKind zone)
    {
        (Color top, Color side) = zone switch
        {
            CityZoneKind.Residential => (ResidentialTop, ResidentialSide),
            CityZoneKind.Commercial => (CommercialTop, CommercialSide),
            _ => (IndustrialTop, IndustrialSide),
        };

        HexMeshBuilder.AddHexCap(
            surface,
            tileTop,
            radius: CityHexRadius * 0.84f,
            yBottom: tileTop.Y,
            yTop: tileTop.Y + 0.026f,
            topColor: top,
            sideColor: side);
    }

    private static void AddZoneBuildings3D(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 tileTop,
        CityZoneKind zone,
        int level,
        int seed)
    {
        float baseY = tileTop.Y + 0.026f;
        var basePos = new Vector3(tileTop.X, baseY, tileTop.Z);

        if (level == 0)
        {
            Color stake = Color.FromHtml("#E2E8F0");
            ReadOnlySpan<(float Dx, float Dz)> stakes = [(-0.42f, -0.32f), (0.42f, -0.32f), (-0.42f, 0.32f), (0.42f, 0.32f)];
            foreach ((float sx, float sz) in stakes)
            {
                HexMeshBuilder.AddBox(shaded, basePos + new Vector3(sx, 0.045f, sz), new Vector3(0.05f, 0.09f, 0.05f), stake, stake);
            }

            return;
        }

        if (zone == CityZoneKind.Residential)
        {
            AddResidentialBuildings3D(shaded, emissive, basePos, level, seed);
        }
        else if (zone == CityZoneKind.Commercial)
        {
            AddCommercialBuildings3D(shaded, emissive, basePos, level, seed);
        }
        else
        {
            AddIndustrialBuildings3D(shaded, emissive, basePos, level, seed);
        }
    }

    private static void AddResidentialBuildings3D(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 basePos,
        int level,
        int seed)
    {
        Color wallLight = Color.FromHtml("#F4EFE6");
        Color wallShade = Color.FromHtml("#D6CFC2");
        Color roofTerra = Color.FromHtml("#C85A3A");
        Color towerGlass = Color.FromHtml("#9AD8A5");
        Color windowGlow = Color.FromHtml("#FFE89E");

        if (level == 1)
        {
            ReadOnlySpan<(float Dx, float Dz)> cottages = [(-0.24f, -0.14f), (0.22f, 0.16f)];
            foreach ((float dx, float dz) in cottages)
            {
                Vector3 pos = basePos + new Vector3(dx, 0.0f, dz);
                HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.09f, 0.0f), new Vector3(0.24f, 0.18f, 0.22f), wallLight, wallShade);
                HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.0f, 0.18f, 0.0f), 0.19f, 0.14f, 4, roofTerra);
                HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.0f, 0.09f, 0.0f), new Vector3(0.25f, 0.05f, 0.10f), windowGlow, windowGlow);
            }

            HexMeshBuilder.AddPineCluster(shaded, basePos + new Vector3(0.22f, 0.0f, -0.22f), seed, leaveCenterCorridorClear: true);
        }
        else if (level == 2)
        {
            ReadOnlySpan<(float Dx, float Dz, float H)> blocks = [(-0.22f, -0.10f, 0.38f), (0.24f, 0.12f, 0.30f)];
            foreach ((float dx, float dz, float h) in blocks)
            {
                Vector3 pos = basePos + new Vector3(dx, 0.0f, dz);
                HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, h * 0.5f, 0.0f), new Vector3(0.28f, h, 0.26f), wallLight, wallShade);
                HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, h + 0.025f, 0.0f), new Vector3(0.30f, 0.05f, 0.28f), roofTerra, roofTerra);
                HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.0f, h * 0.55f, 0.0f), new Vector3(0.29f, 0.05f, 0.16f), windowGlow, windowGlow);
            }
        }
        else
        {
            float mainH = 0.86f + (((seed & 3) * 0.05f));
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.08f, mainH * 0.5f, -0.04f), new Vector3(0.34f, mainH, 0.34f), wallLight, wallShade);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.08f, mainH + 0.08f, -0.04f), new Vector3(0.24f, 0.16f, 0.24f), towerGlass, wallShade);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(-0.08f, mainH * 0.45f, -0.04f), new Vector3(0.35f, 0.06f, 0.26f), windowGlow, windowGlow);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(-0.08f, mainH * 0.72f, -0.04f), new Vector3(0.35f, 0.06f, 0.26f), windowGlow, windowGlow);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.28f, 0.26f, 0.20f), new Vector3(0.22f, 0.52f, 0.22f), wallLight, wallShade);
        }
    }

    private static void AddCommercialBuildings3D(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 basePos,
        int level,
        int seed)
    {
        Color facade = Color.FromHtml("#D8E6F5");
        Color steel = Color.FromHtml("#4A698A");
        Color glass = Color.FromHtml("#38BDF8");
        Color neon = Color.FromHtml("#67E8F9");

        if (level == 1)
        {
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.16f, 0.10f, -0.10f), new Vector3(0.28f, 0.20f, 0.24f), facade, steel);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(-0.16f, 0.22f, -0.10f), new Vector3(0.22f, 0.04f, 0.18f), neon, neon);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.22f, 0.09f, 0.18f), new Vector3(0.22f, 0.18f, 0.22f), facade, steel);
        }
        else if (level == 2)
        {
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.38f, 0.48f, 0.34f), glass, steel);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, 0.52f, 0.0f), new Vector3(0.28f, 0.08f, 0.24f), facade, steel);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(0.0f, 0.30f, 0.0f), new Vector3(0.39f, 0.05f, 0.26f), neon, neon);
        }
        else
        {
            float spireH = 1.02f + (((seed & 3) * 0.06f));
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, spireH * 0.42f, 0.0f), new Vector3(0.40f, spireH * 0.84f, 0.40f), glass, steel);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, spireH * 0.90f, 0.0f), new Vector3(0.24f, spireH * 0.16f, 0.24f), facade, steel);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(0.0f, spireH + 0.14f, 0.0f), new Vector3(0.04f, 0.28f, 0.04f), neon, neon);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(0.0f, spireH * 0.56f, 0.0f), new Vector3(0.41f, 0.06f, 0.30f), neon, neon);
        }
    }

    private static void AddIndustrialBuildings3D(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 basePos,
        int level,
        int seed)
    {
        Color brick = Color.FromHtml("#9A5B3A");
        Color iron = Color.FromHtml("#4B5563");
        Color steelRoof = Color.FromHtml("#94A3B8");
        Color furnace = Color.FromHtml("#FB923C");

        if (level == 1)
        {
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.08f, 0.10f, 0.04f), new Vector3(0.38f, 0.20f, 0.28f), steelRoof, brick);
            HexMeshBuilder.AddPrism(shaded, basePos + new Vector3(0.24f, 0.0f, -0.18f), 0.05f, 0.32f, 6, iron, iron);
        }
        else if (level == 2)
        {
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.14f, 0.14f, 0.08f), new Vector3(0.34f, 0.28f, 0.30f), steelRoof, iron);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.22f, 0.12f, -0.06f), new Vector3(0.26f, 0.24f, 0.28f), steelRoof, brick);
            HexMeshBuilder.AddPrism(shaded, basePos + new Vector3(-0.24f, 0.0f, -0.22f), 0.06f, 0.46f, 6, iron, iron);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(-0.14f, 0.14f, 0.24f), new Vector3(0.14f, 0.07f, 0.03f), furnace, furnace);
        }
        else
        {
            float stackH = 0.66f + (((seed & 3) * 0.05f));
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, 0.20f, 0.10f), new Vector3(0.56f, 0.40f, 0.34f), steelRoof, iron);
            HexMeshBuilder.AddPrism(shaded, basePos + new Vector3(-0.22f, 0.0f, -0.22f), 0.13f, stackH, 8, steelRoof, brick);
            HexMeshBuilder.AddPrism(shaded, basePos + new Vector3(0.22f, 0.0f, -0.22f), 0.13f, stackH * 0.92f, 8, steelRoof, brick);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(0.0f, 0.18f, 0.28f), new Vector3(0.28f, 0.10f, 0.03f), furnace, furnace);
        }
    }

    private static void AddZoneBuildings2D(SurfaceTool surface, Vector3 tileTop, CityZoneKind zone, int level)
    {
        if (level == 0)
        {
            return;
        }

        Color roofColor = zone switch
        {
            CityZoneKind.Residential => Color.FromHtml("#E9F7EF"),
            CityZoneKind.Commercial => Color.FromHtml("#EBF5FB"),
            _ => Color.FromHtml("#FEF9E7"),
        };

        float y = tileTop.Y + 0.015f;
        float size = 0.24f + (level * 0.08f);
        HexMeshBuilder.AddBox(surface, new Vector3(tileTop.X, y, tileTop.Z), new Vector3(size, 0.012f, size * 0.84f), roofColor, roofColor);

        Color pipColor = Color.FromHtml("#0F172A");
        for (int i = 0; i < level; i++)
        {
            float px = tileTop.X - 0.14f + (i * 0.14f);
            HexMeshBuilder.AddBox(surface, new Vector3(px, y + 0.010f, tileTop.Z + 0.32f), new Vector3(0.09f, 0.008f, 0.07f), pipColor, pipColor);
        }
    }

    private static void AddCityParkTrees3D(SurfaceTool shaded, Vector3 tileTop, int seed)
    {
        Color trunk = Color.FromHtml("#6B4226");
        Color canopyA = Color.FromHtml("#2E8B32");
        Color canopyB = Color.FromHtml("#3CA33F");

        uint hash = unchecked((uint)seed);
        int treeCount = 1 + (int)(hash & 1);
        for (int i = 0; i < treeCount; i++)
        {
            float ox = ((((hash >> (i * 4)) & 0x0F) / 15.0f) - 0.5f) * 0.72f;
            float oz = ((((hash >> ((i * 4) + 8)) & 0x0F) / 15.0f) - 0.5f) * 0.72f;
            float scale = 0.75f + (((hash >> (i + 16)) & 0x07) / 7.0f * 0.35f);
            Vector3 p = tileTop + new Vector3(ox, 0.0f, oz);
            HexMeshBuilder.AddPrism(shaded, p, 0.035f * scale, 0.10f * scale, 5, trunk, trunk);
            if (((hash >> (i + 20)) & 1) == 0)
            {
                HexMeshBuilder.AddCone(shaded, p + new Vector3(0.0f, 0.08f * scale, 0.0f), 0.14f * scale, 0.28f * scale, 6, canopyA);
                HexMeshBuilder.AddCone(shaded, p + new Vector3(0.0f, 0.22f * scale, 0.0f), 0.10f * scale, 0.22f * scale, 6, canopyB);
            }
            else
            {
                HexMeshBuilder.AddFacetedCloudSphere(shaded, p + new Vector3(0.0f, 0.20f * scale, 0.0f), new Vector3(0.14f, 0.13f, 0.14f) * scale, 1, canopyB, canopyA);
            }
        }
    }

    private static void AddLandmarkVisuals(
        SurfaceTool shaded3D,
        SurfaceTool emissive3D,
        SurfaceTool flat2D,
        Vector3 top3D,
        Vector3 top2D,
        int col,
        int row,
        CityLandmarkKind landmark,
        bool richDetails,
        CivitasModelLibrary models,
        Node3D modelsParent,
        Symbolic2DBadgeLibrary badges2D,
        Node3D badgesParent)
    {
        switch (landmark)
        {
            case CityLandmarkKind.TownHall:
                {
                    Color marble = Color.FromHtml("#F8FAFC");
                    Color stone = Color.FromHtml("#94A3B8");
                    Color brass = Color.FromHtml("#D6A84E");
                    Color warmGlow = Color.FromHtml("#FFE89E");
                    HexMeshBuilder.AddHexCap(shaded3D, top3D, 0.72f, top3D.Y, top3D.Y + 0.06f, stone, AsphaltSide);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.58f, 0.32f, 0.48f), marble, stone);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(0.0f, 0.38f, 0.0f), 0.22f, 0.16f, 8, brass, brass);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.0f, 0.54f, 0.0f), 0.18f, 0.28f, 8, brass);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.60f, 0.07f, 0.32f), warmGlow, warmGlow);
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.84f, 0.0f), new Vector3(0.06f, 0.08f, 0.06f), SelectionCyan, SelectionCyan);
                    }

                    HexMeshBuilder.AddFlatRing(emissive3D, top3D, 0.74f, 0.82f, top3D.Y + 0.03f, 24, SelectionCyan);
                    break;
                }
            case CityLandmarkKind.Granary:
                {
                    Color siloWall = Color.FromHtml("#F1E7D2");
                    Color siloCap = Color.FromHtml("#D9A441");
                    Color barnWood = Color.FromHtml("#8C4A2B");
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(-0.22f, 0.0f, -0.10f), 0.16f, 0.44f, 10, siloCap, siloWall);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(0.22f, 0.0f, -0.10f), 0.16f, 0.44f, 10, siloCap, siloWall);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.14f, 0.18f), new Vector3(0.42f, 0.28f, 0.26f), siloCap, barnWood);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.14f, 0.32f), new Vector3(0.12f, 0.10f, 0.02f), Color.FromHtml("#FFE89E"), Color.FromHtml("#FFE89E"));
                    }

                    break;
                }
            case CityLandmarkKind.Marketplace:
                {
                    Color pavilion = Color.FromHtml("#F59E0B");
                    Color canopy = Color.FromHtml("#38BDF8");
                    Color baseStone = Color.FromHtml("#CBD5E1");
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.76f, 0.12f, 0.66f), baseStone, AsphaltSide);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(-0.18f, 0.22f, -0.10f), new Vector3(0.26f, 0.18f, 0.24f), pavilion, baseStone);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.18f, 0.22f, 0.12f), new Vector3(0.26f, 0.18f, 0.24f), canopy, baseStone);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.0f, 0.24f, 0.0f), 0.22f, 0.26f, 4, pavilion);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(-0.18f, 0.33f, -0.10f), new Vector3(0.10f, 0.04f, 0.10f), Color.FromHtml("#FDE68A"), Color.FromHtml("#FDE68A"));
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.18f, 0.33f, 0.12f), new Vector3(0.10f, 0.04f, 0.10f), SelectionCyan, SelectionCyan);
                    }

                    break;
                }
            case CityLandmarkKind.Barracks:
                {
                    Color wall = Color.FromHtml("#64748B");
                    Color dark = Color.FromHtml("#475569");
                    Color banner = Color.FromHtml("#EF4444");
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.56f, 0.32f, 0.56f), wall, dark);
                    ReadOnlySpan<(float Dx, float Dz)> towers = [(-0.26f, -0.26f), (0.26f, -0.26f), (-0.26f, 0.26f), (0.26f, 0.26f)];
                    foreach ((float tx, float tz) in towers)
                    {
                        HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(tx, 0.25f, tz), new Vector3(0.14f, 0.50f, 0.14f), wall, dark);
                    }

                    HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.44f, 0.0f), new Vector3(0.16f, 0.12f, 0.04f), banner, banner);
                    break;
                }
            case CityLandmarkKind.University:
                {
                    Color cream = Color.FromHtml("#F8FAFC");
                    Color copper = Color.FromHtml("#14B8A6");
                    Color stone = Color.FromHtml("#94A3B8");
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.68f, 0.28f, 0.54f), cream, stone);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.0f, 0.28f, 0.0f), 0.24f, 0.24f, 8, copper);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.28f, 0.34f, -0.20f), new Vector3(0.12f, 0.68f, 0.12f), cream, stone);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.28f, 0.68f, -0.20f), 0.09f, 0.16f, 4, copper);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.28f, 0.58f, -0.20f), new Vector3(0.13f, 0.07f, 0.13f), SelectionCyan, SelectionCyan);
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.15f, 0.0f), new Vector3(0.70f, 0.05f, 0.34f), Color.FromHtml("#FFE89E"), Color.FromHtml("#FFE89E"));
                    }

                    break;
                }
            case CityLandmarkKind.PowerPlant:
                {
                    Color concrete = Color.FromHtml("#94A3B8");
                    Color shadow = Color.FromHtml("#475569");
                    Color coil = Color.FromHtml("#22D3EE");
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.14f, 0.18f), new Vector3(0.62f, 0.28f, 0.28f), concrete, shadow);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(-0.20f, 0.0f, -0.18f), 0.18f, 0.62f, 10, concrete, shadow);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(0.20f, 0.0f, -0.18f), 0.18f, 0.62f, 10, concrete, shadow);
                    HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.30f, 0.18f), new Vector3(0.36f, 0.06f, 0.08f), coil, coil);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddFlatRing(emissive3D, top3D + new Vector3(-0.20f, 0.0f, -0.18f), 0.10f, 0.16f, top3D.Y + 0.625f, 10, coil);
                        HexMeshBuilder.AddFlatRing(emissive3D, top3D + new Vector3(0.20f, 0.0f, -0.18f), 0.10f, 0.16f, top3D.Y + 0.625f, 10, coil);
                    }

                    break;
                }
            case CityLandmarkKind.Spaceport:
                {
                    HexMeshBuilder.AddFlatRing(emissive3D, top3D, 0.64f, 0.76f, top3D.Y + 0.03f, 24, SelectionCyan);
                    Node3D? portModel = models.Instantiate(
                        CivitasModelKind.Spaceport,
                        string.Create(CultureInfo.InvariantCulture, $"CitySpaceport_{col}_{row}"),
                        top3D,
                        scale: 0.72f);
                    if (portModel is null)
                    {
                        Color pad = Color.FromHtml("#CBD5E1");
                        Color gantry = Color.FromHtml("#334155");
                        HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.78f, 0.12f, 0.78f), pad, gantry);
                        HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(-0.22f, 0.40f, -0.22f), new Vector3(0.12f, 0.70f, 0.12f), pad, gantry);
                        HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.05f, 0.12f, 0.05f), 0.14f, 0.68f, 8, pad);
                    }
                    else
                    {
                        modelsParent.AddChild(portModel);
                    }

                    break;
                }
        }

        // 2D flat pad + symbolic badge medallion
        Color pad2DColor = landmark == CityLandmarkKind.TownHall
            ? Color.FromHtml("#D6A84E")
            : Color.FromHtml("#334155");
        HexMeshBuilder.AddFlat2DHexTile(flat2D, top2D, CityHexRadius * 0.72f, top2D.Y + 0.015f, pad2DColor, (col * 31) ^ row);

        SymbolicBadgeKind badgeKind = landmark switch
        {
            CityLandmarkKind.TownHall => SymbolicBadgeKind.CityTownHall,
            CityLandmarkKind.Granary => SymbolicBadgeKind.CityGranary,
            CityLandmarkKind.Marketplace => SymbolicBadgeKind.CityMarketplace,
            CityLandmarkKind.Barracks => SymbolicBadgeKind.CityBarracks,
            CityLandmarkKind.University => SymbolicBadgeKind.CityUniversity,
            CityLandmarkKind.PowerPlant => SymbolicBadgeKind.CityPowerPlant,
            CityLandmarkKind.Spaceport => SymbolicBadgeKind.Spaceport,
            _ => SymbolicBadgeKind.AncientCity,
        };

        Sprite3D? badge = badges2D.CreateMedallionSprite(
            badgeKind,
            string.Create(CultureInfo.InvariantCulture, $"CityBadge_{landmark}_{col}_{row}"),
            new Vector3(top2D.X, top2D.Y + 0.28f, top2D.Z),
            pixelSize: 0.0062f,
            renderPriority: 9);
        if (badge is not null)
        {
            badgesParent.AddChild(badge);
        }
    }

    public void Dispose()
    {
        _terrain3DMesh = null;
        _terrain2DMesh = null;
        _grid3DLines = null;
        _grid2DLines = null;
        _structures3DMesh = null;
        _structures2DMesh = null;
        _emissive3DMesh = null;
        _emissive3DMaterial = null;
        _highlightsMesh = null;
        _models3D = null;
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
