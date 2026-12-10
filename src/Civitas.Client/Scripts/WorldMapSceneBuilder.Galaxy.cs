using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    public Node3D BuildGalaxyLayer(HexCoord? selectedCoord = null, int? selectedUnitId = null)
    {
        var layer = new Node3D { Name = "GalaxyLayer" };

        using var starfieldSurface = new SurfaceTool();
        starfieldSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        float maxGalaxyLocalX = MathF.Sqrt(3.0f) * ((GalaxyDimensions.Width - 1) + (GalaxyDimensions.Height > 1 ? 0.5f : 0.0f)) * SpaceHexRadius;
        float maxGalaxyLocalZ = 1.5f * (GalaxyDimensions.Height - 1) * SpaceHexRadius;
        float halfGalaxyX = MathF.Max(1.0f, maxGalaxyLocalX * 0.5f);
        float halfGalaxyZ = MathF.Max(1.0f, maxGalaxyLocalZ * 0.5f);
        var galaxyCenter = new Vector3(halfGalaxyX, 0.0f, halfGalaxyZ);

        float starMarginX = halfGalaxyX + 90.0f;
        float starMarginZ = halfGalaxyZ + 90.0f;
        var starMinCorner = new Vector3(galaxyCenter.X - starMarginX, 0.0f, galaxyCenter.Z - starMarginZ);
        var starMaxCorner = new Vector3(galaxyCenter.X + starMarginX, 0.0f, galaxyCenter.Z + starMarginZ);
        HexMeshBuilder.AddStarfield(starfieldSurface, starMinCorner, starMaxCorner, y: -0.22f, starCount: _visualSkin.GalaxyStarCount, seed: unchecked((int)(ActiveSeed.Value >> 16)) ^ 0x47414C58, galacticDustBand: _visualSkin.UseDetailedCelestialBodies);

        for (int row = 0; row < GalaxyDimensions.Height; row++)
        {
            for (int col = 0; col < GalaxyDimensions.Width; col++)
            {
                Vector3 center = HexGridLayout.GetHexCenter(col, row, SpaceHexRadius);
                HexMeshBuilder.AddHexOutline(lineSurface, center, SpaceHexRadius * 0.995f, 0.02f, new Color(0.36f, 0.28f, 0.60f, 0.34f));
            }
        }

        // Elliptical UV normalization matches GalaxyGenerator.PickHomeSystemCoord so Sol aligns with the outer spiral arm,
        // while keeping quad bounds > 1.05x uvRadius so radial edge fade reaches 0.0 well inside the quad.
        float spiralUvRadiusX = halfGalaxyX;
        float spiralUvRadiusZ = halfGalaxyZ;
        var spiralMinCorner = new Vector3(galaxyCenter.X - (spiralUvRadiusX * 1.12f), 0.0f, galaxyCenter.Z - (spiralUvRadiusZ * 1.12f));
        var spiralMaxCorner = new Vector3(galaxyCenter.X + (spiralUvRadiusX * 1.12f), 0.0f, galaxyCenter.Z + (spiralUvRadiusZ * 1.12f));
        _galaxySpiralBackdropMesh = CreateMeshNode(
            "GalaxySpiralBackdrop",
            HexMeshBuilder.CreateCenteredUvQuadMesh(spiralMinCorner, spiralMaxCorner, y: -0.24f, galaxyCenter, spiralUvRadiusX, spiralUvRadiusZ),
            SpaceNebulaShaderFactory.CreateSpiralGalaxyBackdropMaterial());
        layer.AddChild(_galaxySpiralBackdropMesh);

        layer.AddChild(CreateMeshNode("GalaxyStarfield", starfieldSurface.Commit(), SpaceNebulaShaderFactory.CreateStarfieldMaterial()));

        _galaxyGridLines = CreateMeshNode(
            "GalaxyGrid",
            lineSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        layer.AddChild(_galaxyGridLines);

        layer.AddChild(BuildGalaxyQuadrantOverlay(galaxyCenter, halfGalaxyX, halfGalaxyZ));

        _galaxyCelestialBodies = new Node3D { Name = "GalaxyCelestialBodies" };
        layer.AddChild(_galaxyCelestialBodies);

        _galaxy3DModels = new Node3D { Name = "Galaxy3DModels" };
        layer.AddChild(_galaxy3DModels);

        _galaxy2DBadges = new Node3D { Name = "Galaxy2DBadges" };
        layer.AddChild(_galaxy2DBadges);

        _galaxyStarHalosMesh = CreateMeshNode("GalaxyStarHalos", new ArrayMesh(), SpaceNebulaShaderFactory.CreateStarGlowHaloMaterial());
        layer.AddChild(_galaxyStarHalosMesh);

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

        using var markerSurface = new SurfaceTool();
        markerSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var selectionSurface = new SurfaceTool();
        selectionSurface.Begin(Mesh.PrimitiveType.Triangles);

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
                    int sysSeed = unchecked((int)ActiveSeed.Value) ^ (col * 131 + row * 977);
                    float twinklePhase = (Math.Abs(col * 37 + row * 73) % 100) / 100.0f;

                    if (_visualSkin.UseDetailedCelestialBodies)
                    {
                        if (isHome)
                        {
                            Node3D homeSun = HexMeshBuilder.CreateDetailedSunNode(sysPos, 0.38f, unchecked((int)ActiveSeed.Value));
                            _galaxyCelestialBodies.AddChild(homeSun);
                            _spaceAnimator.RegisterSun(homeSun, MapScale.Galaxy, twinklePhase);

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
                            Sun? primarySun = Campaign.Universe.FindStarSystem(coord)?.PrimarySun;
                            (Color starAlbedo, float starEmissive) = primarySun?.Color switch
                            {
                                StarColor.Blue => (new Color(0.50f, 0.84f, 1.00f), 0.85f),
                                StarColor.Red => (new Color(0.98f, 0.34f, 0.24f), 0.82f),
                                _ => (new Color(1.00f, 0.84f, 0.26f), 0.78f),
                            };
                            float starRadius = primarySun?.Size == StarSize.Large ? 0.34f : 0.24f;
                            Node3D starNode = HexMeshBuilder.CreateGalaxyStarSystemNode(
                                string.Create(CultureInfo.InvariantCulture, $"StarSystem_{col}_{row}"),
                                sysPos,
                                starAlbedo,
                                starEmissive,
                                radius: starRadius,
                                seed: sysSeed);
                            _galaxyCelestialBodies.AddChild(starNode);
                            RegisterGalaxyNodeOrbits(starNode);

                            HexMeshBuilder.AddStarGlowQuad(
                                starHaloSurface,
                                new Vector3(sysPos.X, 0.055f, sysPos.Z),
                                primarySun?.Size == StarSize.Large ? 0.88f : 0.68f,
                                starAlbedo with { A = twinklePhase });
                            HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(sysPos.X, 0.052f, sysPos.Z), starRadius + 0.08f, starRadius + 0.17f, 0.052f, 20, starAlbedo with { A = 0.28f });
                        }
                    }
                    else
                    {
                        Sun? primarySun = Campaign.Universe.FindStarSystem(coord)?.PrimarySun;
                        Color starAlbedo = isHome
                            ? new Color(1.0f, 0.88f, 0.44f)
                            : GetStarColorAlbedo(primarySun?.Color ?? StarColor.Yellow);
                        float starRadius = isHome
                            ? 0.42f
                            : (primarySun?.Size == StarSize.Large ? 0.38f : 0.26f);
                        _galaxyCelestialBodies.AddChild(CreateCelestialBody(
                            isHome ? "HomeStarSystem" : string.Create(CultureInfo.InvariantCulture, $"StarSystem_{col}_{row}"),
                            sysPos,
                            starRadius,
                            starAlbedo,
                            emissiveStrength: isHome ? 2.10f : 1.55f));
                    }

                    if (isHome || isVisited)
                    {
                        HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(sysPos.X, 0.05f, sysPos.Z), 0.56f, 0.66f, 0.05f, 28, new Color(0.20f, 0.90f, 1.00f));
                    }

                    if (isHome)
                    {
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
        _galaxyMarkersMesh.Mesh = markerSurface.Commit();
        _galaxySelectionMesh.ClearSurfaces();
        selectionSurface.Commit(_galaxySelectionMesh);
    }

    private Node3D BuildGalaxyQuadrantOverlay(Vector3 galaxyCenter, float halfGalaxyX, float halfGalaxyZ)
    {
        var overlay = new Node3D { Name = "GalaxyQuadrantOverlay" };

        using var axisSurface = new SurfaceTool();
        axisSurface.Begin(Mesh.PrimitiveType.Triangles);

        Color axisCenterCol = new(0.32f, 0.78f, 0.92f, 0.24f);
        Color axisTipCol = new(0.22f, 0.62f, 0.80f, 0.03f);
        float spanX = halfGalaxyX * 1.06f;
        float spanZ = halfGalaxyZ * 1.06f;
        const float axisY = 0.018f;

        // Horizontal (East-West) and Vertical (North-South) holographic quadrant dividers.
        HexMeshBuilder.AddRibbonSegment(
            axisSurface,
            new Vector3(galaxyCenter.X, axisY, galaxyCenter.Z),
            new Vector3(galaxyCenter.X - spanX, axisY, galaxyCenter.Z),
            0.055f,
            0.0f,
            axisCenterCol,
            axisTipCol);
        HexMeshBuilder.AddRibbonSegment(
            axisSurface,
            new Vector3(galaxyCenter.X, axisY, galaxyCenter.Z),
            new Vector3(galaxyCenter.X + spanX, axisY, galaxyCenter.Z),
            0.055f,
            0.0f,
            axisCenterCol,
            axisTipCol);
        HexMeshBuilder.AddRibbonSegment(
            axisSurface,
            new Vector3(galaxyCenter.X, axisY, galaxyCenter.Z),
            new Vector3(galaxyCenter.X, axisY, galaxyCenter.Z - spanZ),
            0.055f,
            0.0f,
            axisCenterCol,
            axisTipCol);
        HexMeshBuilder.AddRibbonSegment(
            axisSurface,
            new Vector3(galaxyCenter.X, axisY, galaxyCenter.Z),
            new Vector3(galaxyCenter.X, axisY, galaxyCenter.Z + spanZ),
            0.055f,
            0.0f,
            axisCenterCol,
            axisTipCol);

        // Subtle galactic core intersection ring.
        HexMeshBuilder.AddFlatRing(
            axisSurface,
            new Vector3(galaxyCenter.X, axisY, galaxyCenter.Z),
            innerRadius: 1.32f,
            outerRadius: 1.44f,
            axisY,
            segments: 36,
            new Color(0.34f, 0.78f, 0.92f, 0.20f));

        MeshInstance3D axisMesh = CreateMeshNode(
            "GalaxyQuadrantAxes",
            axisSurface.Commit(),
            HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true));
        axisMesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        overlay.AddChild(axisMesh);

        // Understated outer-sector quadrant labels oriented cleanly flat across the XZ galactic plane.
        ReadOnlySpan<(GalacticQuadrant Quadrant, string NodeName, float OffsetX, float OffsetZ)> quadrantLabels =
        [
            (GalacticQuadrant.Alpha, "QuadrantLabel_Alpha", -halfGalaxyX * 0.62f, halfGalaxyZ * 0.68f),
            (GalacticQuadrant.Beta, "QuadrantLabel_Beta", halfGalaxyX * 0.62f, halfGalaxyZ * 0.68f),
            (GalacticQuadrant.Gamma, "QuadrantLabel_Gamma", -halfGalaxyX * 0.62f, -halfGalaxyZ * 0.68f),
            (GalacticQuadrant.Delta, "QuadrantLabel_Delta", halfGalaxyX * 0.62f, -halfGalaxyZ * 0.68f),
        ];

        Color labelTint = new(0.56f, 0.84f, 0.94f, 0.50f);
        Color outlineTint = new(0.03f, 0.06f, 0.12f, 0.70f);
        for (int i = 0; i < quadrantLabels.Length; i++)
        {
            (GalacticQuadrant quadrant, string nodeName, float ox, float oz) = quadrantLabels[i];
            var label = new Label3D
            {
                Name = nodeName,
                Text = _localization.GetQuadrantName(quadrant),
                Position = new Vector3(galaxyCenter.X + ox, 0.045f, galaxyCenter.Z + oz),
                RotationDegrees = new Vector3(-90.0f, 0.0f, 0.0f),
                FontSize = 36,
                PixelSize = 0.036f,
                Modulate = labelTint,
                OutlineModulate = outlineTint,
                OutlineSize = 6,
                Shaded = false,
                DoubleSided = false,
                RenderPriority = 5,
                Billboard = BaseMaterial3D.BillboardModeEnum.Disabled,
            };
            _galaxyQuadrantLabels[i] = (quadrant, label);
            overlay.AddChild(label);
        }

        return overlay;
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
}
