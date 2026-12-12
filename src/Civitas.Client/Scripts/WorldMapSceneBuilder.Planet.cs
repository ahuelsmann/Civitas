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

        using var terrain2DOverlaySurface = new SurfaceTool();
        terrain2DOverlaySurface.Begin(Mesh.PrimitiveType.Triangles);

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

        int wrapMarginCols = GetEffectiveWrapMarginCols();
        PlanetBodyKind activeBodyKind = GetActivePlanetBodyKind();
        _planetTerrainField = _visualSkin.UseOrganicPlanetTerrain
            ? new ContinuousTerrainField(Session, PlanetMap, activeBodyKind, _visualSkin, PlanetHexRadius)
            : null;

        Material terrainMaterial = _visualSkin.UseOrganicPlanetTerrain
            ? TerrainDetailShaderFactory.CreatePlanetTerrainMaterial(activeBodyKind, wrapPeriodX)
            : HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.86f);
        Material waterMaterial = WaterShaderFactory.CreatePlanetWaterMaterial(_visualSkin, wrapPeriodX);

        _planetTerrain3DRoot = new Node3D { Name = "PlanetTerrain" };
        _planetWater3DRoot = new Node3D { Name = "PlanetWater" };

        if (_planetTerrainField is not null)
        {
            ContinuousTerrainMeshBuilder.BuildPlanetChunkedSurfaces(
                _planetTerrainField,
                _visualSkin,
                wrapMarginCols,
                _planetTerrain3DRoot,
                _planetWater3DRoot,
                terrainMaterial,
                waterMaterial);
        }

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -wrapMarginCols; col < PlanetDimensions.Width + wrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapsEastWest ? PlanetDimensions.WrapOffsetColumn(col) : col;
                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                TerrainKind terrain = Session.GetTerrain(canonicalCol, row);
                TerrainVariant variant = TerrainVariantCatalog.ResolveEffectiveVariant(
                    activeBodyKind,
                    terrain,
                    PlanetMap.GetTerrainVariant(canonicalCol, row));
                (float height, _, Color topCol, Color bevelCol, Color skirtCol) = GetTerrainStyle(terrain, variant);
                Color map2DColor = GetTerrain2DColor(terrain, activeBodyKind);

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
                        neighborHeights[d] = float.NaN;
                    }
                }

                int seed = (canonicalCol * 73856093) ^ (row * 19349663);

                if (_planetTerrainField is null)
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

                if (terrain.IsWaterTerrain())
                {
                    HexMeshBuilder.Add2DWaterBathymetryContours(
                        terrain2DOverlaySurface,
                        center,
                        PlanetHexRadius,
                        y: 0.045f,
                        terrain,
                        neighborTerrains);
                }

                Color gridColor3D = terrain.IsWaterTerrain()
                    ? new Color(0.20f, 0.56f, 0.76f, 0.36f)
                    : activeBodyKind switch
                    {
                        PlanetBodyKind.Moon => new Color(0.16f, 0.20f, 0.26f, 0.34f),
                        PlanetBodyKind.Volcanic => new Color(0.28f, 0.14f, 0.06f, 0.36f),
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
                    HexMeshBuilder.AddHexOutline(line3DSurface, center, PlanetHexRadius * 0.998f, height + 0.020f, gridColor3D);
                }

                Color gridColor2D = terrain.IsWaterTerrain()
                    ? new Color(0.03f, 0.08f, 0.15f, 0.56f)
                    : activeBodyKind switch
                    {
                        PlanetBodyKind.DesertWorld => new Color(0.14f, 0.06f, 0.04f, 0.52f),
                        PlanetBodyKind.Volcanic => new Color(0.22f, 0.10f, 0.04f, 0.54f),
                        PlanetBodyKind.Moon => new Color(0.10f, 0.13f, 0.18f, 0.54f),
                        _ => new Color(0.04f, 0.08f, 0.14f, 0.58f),
                    };
                HexMeshBuilder.AddHexOutline(line2DSurface, center, PlanetHexRadius * 0.998f, 0.062f, gridColor2D);

                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);
                float continuousHeight = _planetTerrainField is not null
                    ? _planetTerrainField.SampleSurfaceHeight(center.X, center.Z)
                    : height;
                Vector3 tileTop = new(center.X, continuousHeight, center.Z);
                if (_planetTerrainField is not null)
                {
                    if (terrain == TerrainKind.Volcano)
                    {
                        BiomePropMeshBuilder.AddOrganicVolcanoDetails(
                            terrain3DSurface,
                            biomeEmissiveSurface,
                            _planetTerrainField,
                            center,
                            seed,
                            isDormant: activeBodyKind == PlanetBodyKind.DesertWorld);
                    }
                    else if (terrain is not (TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Hills or TerrainKind.Mountain))
                    {
                        BiomePropMeshBuilder.AddBiomeProps(
                            terrain3DSurface,
                            biomeEmissiveSurface,
                            terrain,
                            tileTop,
                            seed,
                            leaveCenterClear: borderState.IsBorderTile,
                            variant: variant,
                            bodyKind: activeBodyKind,
                            isOrganicContinuous: true);
                    }
                }
                else if (terrain == TerrainKind.Forest)
                {
                    HexEdgeMask borderMask = borderState.IsBorderTile
                        ? PlanetBorderGrid.GetConnectionMask(canonicalCoord)
                        : HexEdgeMask.None;
                    AddForestFeature(terrain3DSurface, propModels, tileTop, col, row, seed, borderState.IsBorderTile, borderMask, variant);
                }
                else if (terrain == TerrainKind.Hills)
                {
                    HexMeshBuilder.AddHillsMounds(terrain3DSurface, tileTop, seed, variant, activeBodyKind);
                }
                else if (terrain == TerrainKind.Mountain)
                {
                    AddMountainFeature(terrain3DSurface, propModels, tileTop, col, row, seed, variant, activeBodyKind);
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
                        variant: variant,
                        bodyKind: activeBodyKind);
                }

                if (Symbolic2DBadgeLibrary.ToTerrainDecalBadgeKind(terrain) is { } decalKind)
                {
                    TryAdd2DTerrainDecal(terrain2DDecals, decalKind, $"Decal_{terrain}_{col}_{row}", center, activeBodyKind);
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
                            continuousHeight,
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
                            continuousHeight,
                            borderState.Kind,
                            connections);

                        Add2DCivilizationBorderLine(border2DSurface, center, connections);
                    }
                }
            }
        }

        if (_planetTerrainField is not null)
        {
            BiomePropMeshBuilder.AddContinuousWoodlandMultiMeshes(
                propModels,
                Session,
                PlanetMap,
                _planetTerrainField,
                PlanetBorderGrid,
                activeBodyKind,
                wrapMarginCols);
        }

        if (_planetTerrainField is not null)
        {
            ArrayMesh propTerrainMesh = terrain3DSurface.Commit();
            if (propTerrainMesh.GetSurfaceCount() > 0)
            {
                _planetTerrain3DRoot.AddChild(CreateMeshNode(
                    "PlanetTerrainProps",
                    propTerrainMesh,
                    HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.86f)));
            }
        }
        else
        {
            _planetTerrain3DRoot.AddChild(CreateMeshNode("PlanetTerrainMesh", terrain3DSurface.Commit(), terrainMaterial));
            _planetWater3DRoot.AddChild(CreateMeshNode("PlanetWaterMesh", water3DSurface.Commit(), waterMaterial));
        }

        layer.AddChild(_planetTerrain3DRoot);
        layer.AddChild(_planetWater3DRoot);

        _planetRiver3DMesh = CreateMeshNode(
            "PlanetRivers3D",
            new ArrayMesh(),
            WaterShaderFactory.CreatePlanetRiverMaterial(_visualSkin));
        _planetRiver3DMesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        layer.AddChild(_planetRiver3DMesh);

        _planetCoastGlowMesh = CreateMeshNode(
            "PlanetCoastGlow",
            coastGlowSurface.Commit(),
            WaterShaderFactory.CreatePlanetSurfFoamMaterial(_visualSkin, wrapPeriodX));
        layer.AddChild(_planetCoastGlowMesh);

        _planetBiomeEmissiveMesh = CreateMeshNode(
            "PlanetBiomeEmissiveProps",
            biomeEmissiveSurface.Commit(),
            WaterShaderFactory.CreateVertexEmissiveMaterial(1.32f));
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

        _planetTerrain2DOverlayMesh = CreateMeshNode(
            "PlanetTerrain2DOverlay",
            terrain2DOverlaySurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_planetTerrain2DOverlayMesh);

        StandardMaterial3D river2DMaterial = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true);
        river2DMaterial.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _planetRiver2DMesh = CreateMeshNode(
            "PlanetRivers2D",
            new ArrayMesh(),
            river2DMaterial);
        _planetRiver2DMesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        layer.AddChild(_planetRiver2DMesh);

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

        StandardMaterial3D entityMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.84f);
        entityMaterial.MetallicSpecular = 0.12f;
        _planetEntitiesMesh = CreateMeshNode(
            "PlanetUnitsAndSettlements",
            new ArrayMesh(),
            entityMaterial);
        layer.AddChild(_planetEntitiesMesh);

        _planetResourceEmissiveMesh = CreateMeshNode(
            "PlanetResourceEmissives",
            new ArrayMesh(),
            WaterShaderFactory.CreateVertexEmissiveMaterial(1.26f));
        layer.AddChild(_planetResourceEmissiveMesh);

        _planetDynamicModels = new Node3D { Name = "PlanetDynamicModels" };
        layer.AddChild(_planetDynamicModels);

        _planetWildlifeRoot = new Node3D { Name = "PlanetWildlife3D" };
        layer.AddChild(_planetWildlifeRoot);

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

        _planetFog3DMistMesh = CreateMeshNode(
            "PlanetFogMist",
            new ArrayMesh(),
            PlanetFogShaderFactory.CreatePlanetMistMaterial(activeBodyKind, wrapPeriodX));
        layer.AddChild(_planetFog3DMistMesh);

        _planetFog2DMistMesh = CreateMeshNode(
            "PlanetFog2DMist",
            new ArrayMesh(),
            PlanetFogShaderFactory.CreatePlanetMistMaterial(activeBodyKind, wrapPeriodX));
        layer.AddChild(_planetFog2DMistMesh);

        _dayNightWeather.AttachPlanetRoots(layer, wrapPeriodX);

        _wildlifeController.InvalidateCache();
        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedUnitId);
        ApplyPresentationVisibility();

        return layer;
    }

    private void RefreshPlanetRivers()
    {
        if (_planetRiver3DMesh is null || _planetRiver2DMesh is null)
        {
            return;
        }

        using var river3DSurface = new SurfaceTool();
        river3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var river2DSurface = new SurfaceTool();
        river2DSurface.Begin(Mesh.PrimitiveType.Triangles);

        ContinuousTerrainMeshBuilder.BuildPlanetRiverSurfaces(
            PlanetMap,
            _planetTerrainField,
            GetActivePlanetBodyKind(),
            GetEffectiveWrapMarginCols(),
            river3DSurface,
            river2DSurface,
            (col, row) => GetVisualVisibility(Session.Fog, col, row));

        _planetRiver3DMesh.Mesh = river3DSurface.Commit();
        _planetRiver2DMesh.Mesh = river2DSurface.Commit();
    }

    private void AddCoastShorelineRims(SurfaceTool surface, HexCoord coord, Vector3 center, float coastHeight)
    {
        Color rimColor = Color.FromHtml("#84C0C6");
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
        TerrainVariant variant,
        PlanetBodyKind bodyKind)
    {
        BiomePropMeshBuilder.AddMountainFoothills(fallbackSurface, tileTop, seed, bodyKind);

        if (variant != TerrainVariant.Standard || bodyKind is PlanetBodyKind.DesertWorld or PlanetBodyKind.Moon)
        {
            HexMeshBuilder.AddMountainPeaks(fallbackSurface, tileTop, seed, variant, bodyKind);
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

        HexMeshBuilder.AddMountainPeaks(fallbackSurface, tileTop, seed, variant, bodyKind);
    }

    private static MeshInstance3D CreateMeshNode(string name, ArrayMesh mesh, Material material)
    {
        return new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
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
}
