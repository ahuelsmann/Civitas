using System.Globalization;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    public Node3D BuildPlanetLayer(
        HexCoord? selectedCoord = null,
        bool isSettlerSelected = false,
        int? selectedUnitId = null,
        PreparedPlanetSceneData? prepared = null)
    {
        var profiler = new ScaleTransitionProfiler("BuildPlanetLayer " + PlanetMap.Kind.ToString());
        var layer = new Node3D { Name = "PlanetLayer" };

        using var terrain3DSurface = new SurfaceTool();
        terrain3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var water3DSurface = new SurfaceTool();
        water3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var biomeEmissiveSurface = new SurfaceTool();
        biomeEmissiveSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var coastGlowSurface = new SurfaceTool();
        coastGlowSurface.Begin(Mesh.PrimitiveType.Triangles);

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
        PlanetVisualTheme visualTheme = PlanetVisualArchetypeCatalog.Resolve(
            PlanetMap.PlanetArchetypeId,
            PlanetMap.Kind,
            activeBodyKind);
        TerrainKind[] liveTerrainSnapshot = ContinuousTerrainField.SnapshotTerrain(Session);
        bool hasMatchingPrepared = prepared is not null &&
            prepared.SkinId == _visualSkin.Id &&
            Equals(prepared.Map.Dimensions, PlanetDimensions) &&
            IsWarmSnapshotStillValid(
                prepared,
                PlanetMap,
                liveTerrainSnapshot,
                BiomePropMeshBuilder.SnapshotBorderTiles(PlanetBorderGrid));
        _planetTerrainField = _visualSkin.UseOrganicPlanetTerrain
            ? (hasMatchingPrepared && prepared!.TerrainField is not null
                ? prepared.TerrainField
                : new ContinuousTerrainField(Session, PlanetMap, activeBodyKind, _visualSkin, PlanetHexRadius))
            : null;
        profiler.Mark("terrainField");

        _activePlanetBodyKind = activeBodyKind;
        _activePlanetVisualTheme = visualTheme;
        ShaderMaterial? shaderTerrainMaterial = _visualSkin.UseOrganicPlanetTerrain
            ? TerrainDetailShaderFactory.CreatePlanetTerrainMaterial(activeBodyKind, wrapPeriodX, visualTheme, _terrainSurfaceStyle)
            : null;
        _planetTerrainMaterial = shaderTerrainMaterial;
        Material terrainMaterial = (Material?)shaderTerrainMaterial
            ?? HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.86f);
        Material waterMaterial = WaterShaderFactory.CreatePlanetWaterMaterial(_visualSkin, wrapPeriodX, visualTheme);

        _planetTerrain3DRoot = new Node3D { Name = "PlanetTerrain" };
        _planetWater3DRoot = new Node3D { Name = "PlanetWater" };

        if (_planetTerrainField is not null)
        {
            if (hasMatchingPrepared && prepared!.ChunkBuffers is not null)
            {
                ContinuousTerrainMeshBuilder.AttachChunkedSurfacesFromBuffers(
                    prepared.ChunkBuffers,
                    _planetTerrain3DRoot,
                    _planetWater3DRoot,
                    terrainMaterial,
                    waterMaterial);
            }
            else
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
        }

        profiler.Mark("terrainChunks");
        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -wrapMarginCols; col < PlanetDimensions.Width + wrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapsEastWest ? PlanetDimensions.WrapOffsetColumn(col) : col;
                TerrainKind terrain = Session.GetTerrain(canonicalCol, row);
                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);

                bool allowExoticHillsForestProps = visualTheme.Archetype is PlanetVisualArchetype.LavaWorld or
                    PlanetVisualArchetype.VolcanicMoon or
                    PlanetVisualArchetype.CrystalWorld or
                    PlanetVisualArchetype.BioAlienWorld or
                    PlanetVisualArchetype.GasGiant or
                    PlanetVisualArchetype.RingedIceGiant or
                    PlanetVisualArchetype.CryoWorld or
                    PlanetVisualArchetype.IceMoon or
                    PlanetVisualArchetype.BasaltMoon or
                    PlanetVisualArchetype.DesertMoon;
                if (_planetTerrainField is not null &&
                    !borderState.IsBorderTile &&
                    (terrain is TerrainKind.Ocean or TerrainKind.Coast ||
                     (!allowExoticHillsForestProps && terrain is TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Hills or TerrainKind.Mountain)))
                {
                    continue;
                }

                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                TerrainVariant variant = TerrainVariantCatalog.ResolveEffectiveVariant(
                    activeBodyKind,
                    terrain,
                    PlanetMap.GetTerrainVariant(canonicalCol, row));
                int seed = (canonicalCol * 73856093) ^ (row * 19349663);
                float height = 0.0f;

                if (_planetTerrainField is null)
                {
                    (height, _, Color topCol, Color bevelCol, Color skirtCol) = GetTerrainStyle(terrain, variant);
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

                float continuousHeight = _planetTerrainField is not null
                    ? _planetTerrainField.SampleSurfaceHeight(center.X, center.Z)
                    : height;
                Vector3 tileTop = new(center.X, continuousHeight, center.Z);
                if (_planetTerrainField is not null)
                {
                    if (visualTheme.Archetype is PlanetVisualArchetype.GasGiant or PlanetVisualArchetype.RingedIceGiant)
                    {
                        // Gas and ice giants have continuous atmospheric cloud bands without rocky volcanoes or solid surface props.
                    }
                    else if (terrain == TerrainKind.Volcano)
                    {
                        BiomePropMeshBuilder.AddOrganicVolcanoDetails(
                            terrain3DSurface,
                            biomeEmissiveSurface,
                            _planetTerrainField,
                            center,
                            seed,
                            isDormant: visualTheme.Archetype == PlanetVisualArchetype.Mars ||
                                (visualTheme.Archetype == PlanetVisualArchetype.AridFrontier && PlanetMap.Kind == Civitas.Core.Generation.PlanetKind.Mars));
                    }
                    else if (terrain is not (TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Hills or TerrainKind.Mountain) ||
                             visualTheme.Archetype is PlanetVisualArchetype.CrystalWorld or PlanetVisualArchetype.LavaWorld or PlanetVisualArchetype.VolcanicMoon or PlanetVisualArchetype.CryoWorld or PlanetVisualArchetype.IceMoon or PlanetVisualArchetype.BioAlienWorld or PlanetVisualArchetype.BasaltMoon or PlanetVisualArchetype.DesertMoon)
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
                            isOrganicContinuous: true,
                            omitOasisPalms: activeBodyKind == PlanetBodyKind.Terrestrial && visualTheme.Archetype == PlanetVisualArchetype.Earth,
                            planetArchetypeId: PlanetMap.PlanetArchetypeId);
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
                        bodyKind: activeBodyKind,
                        omitOasisPalms: activeBodyKind == PlanetBodyKind.Terrestrial && visualTheme.Archetype == PlanetVisualArchetype.Earth,
                        planetArchetypeId: PlanetMap.PlanetArchetypeId);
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

        profiler.Mark("tileLoop");
        if (_planetTerrainField is not null)
        {
            ShaderMaterial propMat = _propLodController.GetPropMaterial();
            ShaderMaterial microMat = _propLodController.GetMicroScatterMaterial();
            ShaderMaterial foliageCardMat = _propLodController.GetFoliageCardMaterial();
            ShaderMaterial jungleFoliageMat = _propLodController.GetJungleFoliageMaterial();
            ShaderMaterial jungleBarkMat = _propLodController.GetJungleBarkMaterial();
            ShaderMaterial crystalIceMat = _propLodController.GetCrystalIceMaterial();

            if (hasMatchingPrepared)
            {
                BiomePropMeshBuilder.AttachContinuousWoodlandMultiMeshes(
                    propModels,
                    prepared!.WoodlandPlacements,
                    propMat,
                    microMat,
                    jungleFoliageMat,
                    jungleBarkMat,
                    foliageCardMat);
                BiomePropMeshBuilder.AttachContinuousExoticAndTerrainClusterMultiMeshes(
                    propModels,
                    prepared.ExoticClusterPlacements,
                    propMat,
                    microMat,
                    foliageCardMat,
                    crystalIceMat);
            }
            else
            {
                BiomePropMeshBuilder.AddContinuousWoodlandMultiMeshes(
                    propModels,
                    Session,
                    PlanetMap,
                    _planetTerrainField,
                    PlanetBorderGrid,
                    activeBodyKind,
                    wrapMarginCols,
                    propMat,
                    microMat,
                    jungleFoliageMat,
                    jungleBarkMat,
                    foliageCardMat);

                BiomePropMeshBuilder.AddContinuousExoticAndTerrainClusterMultiMeshes(
                    propModels,
                    Session,
                    PlanetMap,
                    _planetTerrainField,
                    PlanetBorderGrid,
                    activeBodyKind,
                    wrapMarginCols,
                    propMat,
                    microMat,
                    foliageCardMat,
                    crystalIceMat);
            }
        }

        if (_planetTerrainField is not null)
        {
            ArrayMesh propTerrainMesh = terrain3DSurface.Commit();
            if (propTerrainMesh.GetSurfaceCount() > 0)
            {
                MeshInstance3D propTerrainNode = CreateMeshNode(
                    "PlanetTerrainProps",
                    propTerrainMesh,
                    HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.86f));
                propTerrainNode.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
                _planetTerrain3DRoot.AddChild(propTerrainNode);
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
            WaterShaderFactory.CreatePlanetRiverMaterial(_visualSkin, visualTheme));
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
        _propLodController.InvalidateRoot(_planetPropModels);
        layer.AddChild(_planetPropModels);

        _planetMarsFlagCoord = TurkeyEasterEggBuilder.AttachPlanet3DEasterEggs(
            _planetTerrain3DRoot,
            _planetPropModels,
            Session,
            PlanetMap,
            Campaign.ActivePlanetDescriptor,
            activeBodyKind,
            _planetTerrainField,
            terrain => GetTerrainStyle(terrain).Height,
            wrapMarginCols,
            PlanetHexRadius);

        // Grid lines are hidden by default; they are built lazily on first reveal (see EnsurePlanetGridLinesBuilt).
        _planetGridLinesBuilt = false;
        _planetGrid3DLines = CreateMeshNode(
            "PlanetGridLines",
            new ArrayMesh(),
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

        // 2D planet terrain + decals are hidden in 3D mode and built lazily on first 2D switch (EnsurePlanet2DLayerBuilt).
        _planet2DTerrainBuilt = false;
        _planetMist3DSignature = null;
        _planetMist2DSignature = null;
        _planetRiversSignature = null;

        _planetTerrain2DMesh = CreateMeshNode(
            "PlanetTerrain2D",
            new ArrayMesh(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true));
        layer.AddChild(_planetTerrain2DMesh);

        _planetTerrain2DOverlayMesh = CreateMeshNode(
            "PlanetTerrain2DOverlay",
            new ArrayMesh(),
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
            new ArrayMesh(),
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

        _planetResourcePropsMesh = CreateMeshNode(
            "PlanetResourceProps",
            new ArrayMesh(),
            _propLodController.GetPropMaterial());
        layer.AddChild(_planetResourcePropsMesh);

        _planetResourceEmissiveMesh = CreateMeshNode(
            "PlanetResourceEmissives",
            new ArrayMesh(),
            ResourceLandmarkShaderFactory.CreateResourceEmissivePulseMaterial(1.12f));
        layer.AddChild(_planetResourceEmissiveMesh);

        _planetDynamicModels = new Node3D { Name = "PlanetDynamicModels" };
        layer.AddChild(_planetDynamicModels);

        _planetWildlifeRoot = new Node3D { Name = "PlanetWildlife3D" };
        layer.AddChild(_planetWildlifeRoot);

        _planetLivingResourcesRoot = new Node3D { Name = "PlanetLivingResources3D" };
        layer.AddChild(_planetLivingResourcesRoot);

        _planetWondersRoot = AlienWonderBuilder.AttachPlanetWonders(
            PlanetMap,
            activeBodyKind,
            visualTheme,
            _planetTerrainField,
            terrain => GetTerrainStyle(terrain).Height,
            wrapMarginCols,
            PlanetHexRadius,
            _alienWonderAnimator,
            hasMatchingPrepared ? prepared!.AlienWonders : null,
            liveTerrainSnapshot);
        layer.AddChild(_planetWondersRoot);

        _planetAlienAtmosphereRoot = _alienAtmosphere.BuildPlanetAtmosphereRoot(
            visualTheme,
            PlanetDimensions,
            PlanetHexRadius,
            wrapPeriodX);
        layer.AddChild(_planetAlienAtmosphereRoot);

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
        _pathPreviewMaterial.RenderPriority = 3;
        _pathPreviewMesh = new ArrayMesh();
        _planetPathPreviewMesh = CreateMeshNode(
            "PlanetPathPreview",
            _pathPreviewMesh,
            _pathPreviewMaterial);
        _planetPathPreviewMesh.Visible = false;
        layer.AddChild(_planetPathPreviewMesh);

        _toolboxDropHighlightMaterial = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true, emissionEnergy: 1.75f);
        _toolboxDropHighlightMesh = new ArrayMesh();
        _planetToolboxDropHighlightMesh = CreateMeshNode(
            "PlanetToolboxDropHighlight",
            _toolboxDropHighlightMesh,
            _toolboxDropHighlightMaterial);
        _planetToolboxDropHighlightMesh.Visible = false;
        layer.AddChild(_planetToolboxDropHighlightMesh);

        ShaderMaterial fog3DMaterial = PlanetFogShaderFactory.CreatePlanetMistMaterial(activeBodyKind, wrapPeriodX, visualTheme);
        _planetFog3DMistMesh = CreateMeshNode(
            "PlanetFogMist",
            new ArrayMesh(),
            fog3DMaterial);
        layer.AddChild(_planetFog3DMistMesh);

        ShaderMaterial fog2DMaterial = PlanetFogShaderFactory.CreatePlanetMistMaterial(activeBodyKind, wrapPeriodX, visualTheme);
        _planetFog2DMistMesh = CreateMeshNode(
            "PlanetFog2DMist",
            new ArrayMesh(),
            fog2DMaterial);
        layer.AddChild(_planetFog2DMistMesh);

        _dayNightWeather.AttachPlanetRoots(layer, wrapPeriodX, activeBodyKind, fog3DMaterial, fog2DMaterial, visualTheme);
        profiler.Mark("woodlandAndNodes");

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
        profiler.Mark("dynamicVisuals");
        profiler.Report();

        return layer;
    }

    private void RefreshPlanetRivers()
    {
        if (_planetRiver3DMesh is null || _planetRiver2DMesh is null)
        {
            return;
        }

        if (PlanetMap.RiverPaths.Count == 0 &&
            _planetRiver3DMesh.Mesh.GetSurfaceCount() == 0 &&
            _planetRiver2DMesh.Mesh.GetSurfaceCount() == 0)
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
