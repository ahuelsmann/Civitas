using System.Globalization;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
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

        PlanetBodyKind activeBodyKind = Campaign.Universe
            .FindPlanetBySeed(Campaign.ActivePlanetDescriptor.PlanetSeed)?.BodyKind
            ?? PlanetBodyKind.Terrestrial;

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -PlanetWrapMarginCols; col < PlanetDimensions.Width + PlanetWrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapOffsetColumn(col);
                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                TerrainKind terrain = Session.GetTerrain(canonicalCol, row);
                TerrainVariant variant = TerrainVariantCatalog.ResolveEffectiveVariant(
                    activeBodyKind,
                    terrain,
                    PlanetMap.GetTerrainVariant(canonicalCol, row));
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
                        seed,
                        variant);
                }
                else
                {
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
                            seed,
                            variant);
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
                            seed,
                            variant);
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

                Color gridColor3D = terrain.IsWaterTerrain()
                    ? (_visualSkin.UseOrganicPlanetTerrain ? new Color(0.24f, 0.66f, 0.94f, 0.36f) : new Color(0.32f, 0.72f, 0.90f, 0.32f))
                    : (_visualSkin.UseOrganicPlanetTerrain ? new Color(0.06f, 0.16f, 0.08f, 0.36f) : new Color(0.10f, 0.22f, 0.10f, 0.30f));
                HexMeshBuilder.AddHexOutline(line3DSurface, center, PlanetHexRadius * 0.998f, height + 0.020f, gridColor3D);

                Color gridColor2D = terrain.IsWaterTerrain()
                    ? new Color(0.08f, 0.28f, 0.40f, 0.34f)
                    : new Color(0.12f, 0.22f, 0.16f, 0.32f);
                HexMeshBuilder.AddHexOutline(line2DSurface, center, PlanetHexRadius * 0.998f, 0.062f, gridColor2D);

                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);
                Vector3 tileTop = new(center.X, height, center.Z);
                if (terrain == TerrainKind.Forest)
                {
                    HexEdgeMask borderMask = borderState.IsBorderTile
                        ? PlanetBorderGrid.GetConnectionMask(canonicalCoord)
                        : HexEdgeMask.None;
                    AddForestFeature(terrain3DSurface, propModels, tileTop, col, row, seed, borderState.IsBorderTile, borderMask, variant);
                }
                else if (terrain == TerrainKind.Hills)
                {
                    HexMeshBuilder.AddHillsMounds(terrain3DSurface, tileTop, seed, variant);
                }
                else if (terrain == TerrainKind.Mountain)
                {
                    AddMountainFeature(terrain3DSurface, propModels, tileTop, col, row, seed, variant);
                }
                else
                {
                    BiomePropMeshBuilder.AddBiomeProps(
                        terrain3DSurface,
                        biomeEmissiveSurface,
                        terrain,
                        tileTop,
                        seed,
                        leaveCenterClear: borderState.IsBorderTile,
                        variant: variant);
                }

                if (Symbolic2DBadgeLibrary.ToTerrainDecalBadgeKind(terrain) is { } decalKind)
                {
                    TryAdd2DTerrainDecal(terrain2DDecals, decalKind, $"Decal_{terrain}_{col}_{row}", center);
                }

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

    private void AddForestFeature(
        SurfaceTool fallbackSurface,
        Node3D propModels,
        Vector3 tileTop,
        int col,
        int row,
        int seed,
        bool leaveCenterCorridorClear,
        HexEdgeMask borderMask,
        TerrainVariant variant)
    {
        if (variant != TerrainVariant.Standard)
        {
            HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear, variant);
            return;
        }

        uint hash = unchecked((uint)seed);
        float baseYaw = (hash & 0xFF) / 256.0f * MathF.Tau;
        float baseScale = 0.92f + (((hash >> 8) & 0x3F) / 63.0f * 0.20f);

        if (leaveCenterCorridorClear)
        {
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
            HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: true, variant);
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
            HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: false, variant);
            return;
        }

        clusterA?.Free();
        clusterB?.Free();
        HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: false, variant);
    }

    private static (Vector3 OffsetA, Vector3 OffsetB) ResolveClearForestOffsets(HexEdgeMask borderMask)
    {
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
        int seed,
        TerrainVariant variant)
    {
        BiomePropMeshBuilder.AddMountainFoothills(fallbackSurface, tileTop, seed);

        if (variant != TerrainVariant.Standard)
        {
            HexMeshBuilder.AddMountainPeaks(fallbackSurface, tileTop, seed, variant);
            return;
        }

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

        HexMeshBuilder.AddMountainPeaks(fallbackSurface, tileTop, seed, variant);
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
}
