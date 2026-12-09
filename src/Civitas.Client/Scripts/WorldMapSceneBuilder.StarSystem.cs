using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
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
}
