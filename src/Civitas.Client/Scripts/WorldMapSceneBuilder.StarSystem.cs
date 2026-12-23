using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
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

        Vector3 sysCenter = HexGridLayout.GetMapCenter(StarSystemDimensions, SpaceHexRadius);
        float halfSysX = MathF.Sqrt(3.0f) * StarSystemDimensions.Width * SpaceHexRadius * 0.5f;
        float halfSysZ = 1.5f * StarSystemDimensions.Height * SpaceHexRadius * 0.5f;
        float starMarginX = halfSysX + 85.0f;
        float starMarginZ = halfSysZ + 85.0f;
        var minCorner = new Vector3(sysCenter.X - starMarginX, 0.0f, sysCenter.Z - starMarginZ);
        var maxCorner = new Vector3(sysCenter.X + starMarginX, 0.0f, sysCenter.Z + starMarginZ);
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

        _starSystemDynamicVisualsSignature = null;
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

        long dynamicSig = ComputeStarSystemDynamicSignature(selectedCoord, selectedUnitId);
        if (PlanetTransitionCachePolicy.CanReuseDynamicVisuals(_starSystemDynamicVisualsSignature, dynamicSig))
        {
            _starSystemOrbitRingsMesh.Visible = _isOrbitsVisible;
            return;
        }

        _spaceAnimator.ClearStarSystem();
        _unitIdleAnimator.ClearStarSystem();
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
        Vector3? revealedMarsPos = null;
        var revealedBodyById = new Dictionary<int, (HexCoord Coord, Vector3 Pos)>();
        var revealedMoons = new List<(HexCoord Coord, Vector3 Pos, int? ParentPlanetId)>();
        var discoveredPlanetOrbits = new List<(Vector3 Pos, int Archetype)>();
        int outerPlanetIndex = 0;

        StarSystemMap sysMap = StarSystemMap;
        StarSystem? domainSystem = Campaign.Universe.FindStarSystem(Campaign.ActiveStarSystemCoord);
        bool isHomeSystem = ReferenceEquals(StarSystemSession, Campaign.HomeStarSystemSession);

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
                            Sun? domainSun = FindSunAt(domainSystem, coord);
                            SunSpectralClass spectralClass = domainSun?.SpectralClass ?? SunSpectralClass.ClassG;
                            float sunElev = spectralClass == SunSpectralClass.RedSupergiant ? 0.68f : 0.48f;
                            Vector3 sunPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, sunElev);
                            bool isPrimarySun = domainSystem is null
                                ? coord == sysMap.SunCoord
                                : domainSystem.PrimarySun.Coord == coord;
                            if (isPrimarySun || !revealedSunPos.HasValue)
                            {
                                revealedSunPos = sunPos;
                            }

                            StarColor starColor = domainSun?.Color ?? StarColor.Yellow;
                            float sunRadius = domainSun is not null
                                ? ResolveStarSystemSunRadius(spectralClass, isHomeSystem)
                                : 0.72f;
                            string sunNodeName = domainSun?.Name ?? string.Create(CultureInfo.InvariantCulture, $"Sun_{col}_{row}");

                            if (_visualSkin.UseDetailedCelestialBodies)
                            {
                                Node3D sunNode = HexMeshBuilder.CreateDetailedSunNode(
                                    sunPos,
                                    sunRadius,
                                    unchecked((int)ActiveSeed.Value) ^ (col * 31 + row),
                                    starColor,
                                    sunNodeName,
                                    spectralClass);
                                _starSystemCelestialBodies.AddChild(sunNode);
                                _spaceAnimator.RegisterSun(sunNode, MapScale.StarSystem, phaseOffset: (col * 0.37f) + (row * 0.53f));
                            }
                            else
                            {
                                Color starAlbedo = GetStarColorAlbedo(starColor);
                                _starSystemCelestialBodies.AddChild(CreateCelestialBody(sunNodeName, sunPos, sunRadius * 0.94f, starAlbedo, emissiveStrength: 2.20f));
                            }

                            break;
                        }
                    case SpaceObjectKind.Earth:
                        {
                            Vector3 earthPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.36f);
                            revealedEarthPos = earthPos;
                            revealedBodyById[0] = (coord, earthPos);
                            if (isHomeSystem)
                            {
                                if (_visualSkin.UseDetailedCelestialBodies)
                                {
                                    Node3D earthNode = HexMeshBuilder.CreateDetailedEarthNode("Earth", earthPos, 0.44f, unchecked((int)ActiveSeed.Value) ^ (col * 31 + row));
                                    _starSystemCelestialBodies.AddChild(earthNode);
                                    _spaceAnimator.RegisterEarth(earthNode);
                                }
                                else
                                {
                                    _starSystemCelestialBodies.AddChild(CreateCelestialBody("Earth", earthPos, 0.40f, new Color(0.18f, 0.64f, 0.94f), emissiveStrength: 0.38f));
                                }

                                Sprite3D? earthBadge = _badges2D.CreateMedallionSprite(
                                    SymbolicBadgeKind.PlanetEarth,
                                    string.Create(CultureInfo.InvariantCulture, $"StarEarth2D_{col}_{row}"),
                                    new Vector3(earthPos.X, 1.12f, earthPos.Z),
                                    pixelSize: 0.0062f,
                                    renderPriority: 10);
                                if (earthBadge is not null)
                                {
                                    _starSystem2DBadges.AddChild(earthBadge);
                                }
                            }
                            else
                            {
                                Planet? innerDomainPlanet = domainSystem?.FindPlanetAt(coord);
                                PlanetDescriptor? innerDesc = sysMap.FindPlanetAt(coord);
                                PlanetVisualTheme innerTheme = PlanetVisualArchetypeCatalog.Resolve(
                                    innerDomainPlanet?.PlanetArchetypeId ?? innerDesc?.ArchetypeId,
                                    innerDomainPlanet?.GenerationKind ?? innerDesc?.Kind ?? PlanetKind.EarthLike,
                                    innerDomainPlanet?.BodyKind ?? innerDesc?.BodyKind ?? PlanetBodyKind.Terrestrial,
                                    planetName: "InnerWorld",
                                    isHomeSystem: false);
                                if (_visualSkin.UseDetailedCelestialBodies)
                                {
                                    Node3D innerNode = HexMeshBuilder.CreateExoticPlanetNode(
                                        "InnerWorld",
                                        earthPos,
                                        MathF.Max(innerTheme.DefaultRadius, 0.42f),
                                        innerTheme,
                                        unchecked((int)ActiveSeed.Value) ^ (col * 31 + row));
                                    _starSystemCelestialBodies.AddChild(innerNode);
                                    _spaceAnimator.RegisterOuterPlanet(innerNode, (int)innerTheme.Archetype);
                                }
                                else
                                {
                                    _starSystemCelestialBodies.AddChild(CreateCelestialBody("InnerWorld", earthPos, 0.38f, innerTheme.SpherePrimary, emissiveStrength: 0.38f));
                                }
                            }

                            break;
                        }
                    case SpaceObjectKind.Moon:
                        {
                            Vector3 moonPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.26f);
                            Planet? domainMoon = domainSystem?.FindPlanetAt(coord);
                            PlanetDescriptor? moonDesc = sysMap.FindMoonAt(coord) ?? (coord == sysMap.MoonCoord ? sysMap.MoonDescriptor : null);
                            string moonName = domainMoon?.Name ?? moonDesc?.Name ?? (isHomeSystem && coord == sysMap.MoonCoord ? "Luna" : "Moon");
                            int? parentPlanetId = domainMoon?.ParentPlanetId ?? moonDesc?.ParentPlanetId ?? (coord == sysMap.MoonCoord ? 0 : null);
                            revealedMoons.Add((coord, moonPos, parentPlanetId));

                            if (isHomeSystem && coord == sysMap.MoonCoord)
                            {
                                if (_visualSkin.UseDetailedCelestialBodies)
                                {
                                    Node3D moonNode = HexMeshBuilder.CreateDetailedMoonNode("Luna", moonPos, 0.22f, unchecked((int)ActiveSeed.Value));
                                    _starSystemCelestialBodies.AddChild(moonNode);
                                    _spaceAnimator.RegisterMoon(moonNode);
                                }
                                else
                                {
                                    _starSystemCelestialBodies.AddChild(CreateCelestialBody("Luna", moonPos, 0.20f, new Color(0.82f, 0.85f, 0.90f), emissiveStrength: 0.15f));
                                }
                            }
                            else
                            {
                                string? moonArchId = domainMoon?.PlanetArchetypeId ?? moonDesc?.ArchetypeId;
                                PlanetKind moonKind = domainMoon?.GenerationKind ?? moonDesc?.Kind ?? PlanetKind.AridMars;
                                PlanetVisualTheme moonTheme = PlanetVisualArchetypeCatalog.Resolve(
                                    moonArchId,
                                    moonKind,
                                    PlanetBodyKind.Moon,
                                    planetName: moonName,
                                    isHomeSystem: isHomeSystem);
                                if (_visualSkin.UseDetailedCelestialBodies)
                                {
                                    Node3D moonNode = HexMeshBuilder.CreateExoticPlanetNode(
                                        moonName,
                                        moonPos,
                                        moonTheme.DefaultRadius,
                                        moonTheme,
                                        unchecked((int)ActiveSeed.Value) ^ (col * 31 + row));
                                    _starSystemCelestialBodies.AddChild(moonNode);
                                    _spaceAnimator.RegisterMoon(moonNode, phaseOffset: 0.7f + (((col * 17) + row) % 7) * 0.45f);
                                }
                                else
                                {
                                    _starSystemCelestialBodies.AddChild(CreateCelestialBody(moonName, moonPos, moonTheme.DefaultRadius, moonTheme.SpherePrimary, emissiveStrength: 0.18f));
                                }
                            }

                            break;
                        }
                    case SpaceObjectKind.Planet:
                        {
                            Vector3 planetPos = HexGridLayout.GetHexCenter(coord, SpaceHexRadius, 0.30f);
                            Planet? domainPlanet = domainSystem?.FindPlanetAt(coord);
                            PlanetDescriptor? descriptor = sysMap.FindPlanetAt(coord);
                            bool isMars = isHomeSystem && sysMap.MarsCoord == coord;
                            string planetDisplayKey = domainPlanet?.Name ?? descriptor?.Name ?? string.Empty;
                            if ((domainPlanet?.Id ?? descriptor?.Id) is int bodyId)
                            {
                                revealedBodyById[bodyId] = (coord, planetPos);
                            }

                            (int archetype, float planetRadius, bool hasRings, Color fallbackColor) =
                                ResolvePlanetVisualProfile(domainPlanet, descriptor, planetDisplayKey, isHomeSystem, isMars, ref outerPlanetIndex);
                            if (isMars)
                            {
                                revealedMarsPos = planetPos;
                            }
                            else
                            {
                                discoveredPlanetOrbits.Add((planetPos, archetype));
                            }

                            string planetNodeName = !string.IsNullOrEmpty(planetDisplayKey)
                                ? planetDisplayKey
                                : string.Create(CultureInfo.InvariantCulture, $"OuterPlanet_{col}_{row}");
                            if (_visualSkin.UseDetailedCelestialBodies)
                            {
                                PlanetVisualTheme theme = PlanetVisualArchetypeCatalog.Resolve(
                                    domainPlanet?.PlanetArchetypeId ?? descriptor?.ArchetypeId,
                                    domainPlanet?.GenerationKind ?? descriptor?.Kind ?? PlanetKind.AridMars,
                                    domainPlanet?.BodyKind ?? descriptor?.BodyKind ?? PlanetBodyKind.DesertWorld,
                                    planetDisplayKey,
                                    isHomeSystem: isHomeSystem);
                                bool? ringsOverride = (domainPlanet is not null || descriptor is not null)
                                    ? (domainPlanet?.HasRings ?? descriptor!.HasRings)
                                    : hasRings;
                                float nodeRadius = isHomeSystem ? MathF.Max(planetRadius, theme.DefaultRadius) : theme.DefaultRadius;
                                Node3D outerNode = HexMeshBuilder.CreateExoticPlanetNode(
                                    planetNodeName,
                                    planetPos,
                                    nodeRadius,
                                    theme,
                                    unchecked((int)ActiveSeed.Value) ^ (col * 31 + row),
                                    ringsOverride);

                                _starSystemCelestialBodies.AddChild(outerNode);
                                _spaceAnimator.RegisterOuterPlanet(outerNode, archetype);
                            }
                            else
                            {
                                _starSystemCelestialBodies.AddChild(CreateCelestialBody(planetNodeName, planetPos, planetRadius * 0.90f, fallbackColor, emissiveStrength: 0.22f));
                            }

                            if (isMars)
                            {
                                Sprite3D? marsBadge = _badges2D.CreateMedallionSprite(
                                    SymbolicBadgeKind.PlanetMars,
                                    string.Create(CultureInfo.InvariantCulture, $"StarMars2D_{col}_{row}"),
                                    new Vector3(planetPos.X, 0.90f, planetPos.Z),
                                    pixelSize: 0.0056f,
                                    renderPriority: 10);
                                if (marsBadge is not null)
                                {
                                    _starSystem2DBadges.AddChild(marsBadge);
                                }
                            }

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
                                new Vector3(gatePos.X, 0.88f, gatePos.Z),
                                pixelSize: 0.0062f,
                                renderPriority: 10);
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
            // Muted cool blue-grey (#7A94B0) hairline planetary orbits with low alpha and zero bright glow.
            var planetOrbitColor = new Color(0.478f, 0.580f, 0.690f, 0.21f);
            var moonOrbitColor = new Color(0.478f, 0.580f, 0.690f, 0.16f);
            const float orbitHalfWidth = 0.0085f;
            const float moonOrbitHalfWidth = 0.0065f;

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
                        earthRadius - orbitHalfWidth,
                        earthRadius + orbitHalfWidth,
                        0.028f,
                        96,
                        planetOrbitColor);
                }
            }

            var drawnMoonOrbits = new HashSet<(HexCoord ParentCoord, int OrbitMilli)>();
            foreach ((HexCoord mCoord, Vector3 moonCenter, int? parentPlanetId) in revealedMoons)
            {
                (HexCoord ParentCoord, Vector3 ParentPos)? parent = null;
                if (parentPlanetId.HasValue)
                {
                    if (revealedBodyById.TryGetValue(parentPlanetId.Value, out (HexCoord Coord, Vector3 Pos) byId))
                    {
                        parent = byId;
                    }
                }
                else
                {
                    foreach ((HexCoord Coord, Vector3 Pos) body in revealedBodyById.Values)
                    {
                        if (body.Coord.DistanceTo(mCoord) == 1)
                        {
                            parent = body;
                            break;
                        }
                    }
                }

                if (parent is { } p)
                {
                    float moonOrbitR = MathF.Sqrt(
                        MathF.Pow(moonCenter.X - p.ParentPos.X, 2.0f) +
                        MathF.Pow(moonCenter.Z - p.ParentPos.Z, 2.0f));
                    int orbitMilli = (int)MathF.Round(moonOrbitR * 100.0f);
                    if (moonOrbitR > 0.7f && drawnMoonOrbits.Add((p.ParentCoord, orbitMilli)))
                    {
                        HexMeshBuilder.AddFlatRing(
                            orbitRingSurface,
                            new Vector3(p.ParentPos.X, 0.028f, p.ParentPos.Z),
                            moonOrbitR - moonOrbitHalfWidth,
                            moonOrbitR + moonOrbitHalfWidth,
                            0.028f,
                            48,
                            moonOrbitColor);
                    }
                }
            }

            if (revealedMarsPos is { } marsCenter)
            {
                float marsRadius = MathF.Sqrt(
                    MathF.Pow(marsCenter.X - sunCenter.X, 2.0f) +
                    MathF.Pow(marsCenter.Z - sunCenter.Z, 2.0f));
                if (marsRadius > 1.2f)
                {
                    HexMeshBuilder.AddFlatRing(
                        orbitRingSurface,
                        sunFlat,
                        marsRadius - orbitHalfWidth,
                        marsRadius + orbitHalfWidth,
                        0.028f,
                        96,
                        planetOrbitColor);
                }
            }

            foreach ((Vector3 planetCenter, _) in discoveredPlanetOrbits)
            {
                float pRadius = MathF.Sqrt(
                    MathF.Pow(planetCenter.X - sunCenter.X, 2.0f) +
                    MathF.Pow(planetCenter.Z - sunCenter.Z, 2.0f));
                if (pRadius > 1.2f)
                {
                    HexMeshBuilder.AddFlatRing(
                        orbitRingSurface,
                        sunFlat,
                        pRadius - orbitHalfWidth,
                        pRadius + orbitHalfWidth,
                        0.028f,
                        112,
                        planetOrbitColor);
                }
            }
        }

        RenderSpaceUnitsAndSelection(
            MapScale.StarSystem,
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
        _starSystemOrbitRingsMesh.Visible = _isOrbitsVisible;
        _starSystemMarkersMesh.Mesh = ringSurface.Commit();
        _starSystemSelectionMesh.ClearSurfaces();
        selectionSurface.Commit(_starSystemSelectionMesh);
        _starSystemDynamicVisualsSignature = dynamicSig;
    }

    private static (int Archetype, float Radius, bool HasRings, Color FallbackColor) ResolvePlanetVisualProfile(
        Planet? domainPlanet,
        PlanetDescriptor? descriptor,
        string planetName,
        bool isHomeSystem,
        bool isMars,
        ref int outerPlanetIndex)
    {
        if (isMars)
        {
            return (1, 0.31f, false, new Color(0.86f, 0.38f, 0.22f));
        }

        if (isHomeSystem)
        {
            if (string.Equals(planetName, "Mercury", StringComparison.Ordinal))
            {
                return (3, 0.21f, false, new Color(0.56f, 0.60f, 0.67f));
            }

            if (string.Equals(planetName, "Venus", StringComparison.Ordinal))
            {
                return (4, 0.38f, false, new Color(0.95f, 0.68f, 0.22f));
            }

            if (string.Equals(planetName, "Jupiter", StringComparison.Ordinal))
            {
                return (0, 0.68f, false, new Color(0.88f, 0.64f, 0.34f));
            }

            if (string.Equals(planetName, "Saturn", StringComparison.Ordinal))
            {
                return (0, 0.60f, true, new Color(0.92f, 0.78f, 0.44f));
            }

            if (string.Equals(planetName, "Uranus", StringComparison.Ordinal))
            {
                return (2, 0.52f, true, new Color(0.45f, 0.88f, 0.94f));
            }

            if (string.Equals(planetName, "Neptune", StringComparison.Ordinal))
            {
                return (5, 0.50f, false, new Color(0.24f, 0.46f, 0.92f));
            }
        }

        PlanetBodyKind bodyKind = domainPlanet?.BodyKind ?? descriptor?.BodyKind ?? descriptor?.Kind switch
        {
            PlanetKind.Mars or PlanetKind.AridMars => PlanetBodyKind.DesertWorld,
            PlanetKind.IceWorld => PlanetBodyKind.IceWorld,
            PlanetKind.VolcanicToxic => PlanetBodyKind.Volcanic,
            _ => PlanetBodyKind.Barren,
        };

        bool? modelHasRings = domainPlanet?.HasRings ?? descriptor?.HasRings;
        return bodyKind switch
        {
            PlanetBodyKind.GasGiant => (0, 0.62f, modelHasRings ?? ((domainPlanet?.Id ?? descriptor?.Id ?? outerPlanetIndex++) % 2 == 1), new Color(0.88f, 0.64f, 0.34f)),
            PlanetBodyKind.DesertWorld => (1, 0.31f, modelHasRings ?? false, new Color(0.86f, 0.38f, 0.22f)),
            PlanetBodyKind.IceWorld => (outerPlanetIndex++ % 2 == 0 ? 2 : 5, 0.46f, modelHasRings ?? false, new Color(0.42f, 0.82f, 0.96f)),
            PlanetBodyKind.Volcanic => (4, 0.38f, modelHasRings ?? false, new Color(0.94f, 0.62f, 0.20f)),
            PlanetBodyKind.Barren => (3, 0.22f, modelHasRings ?? false, new Color(0.58f, 0.62f, 0.68f)),
            _ => (outerPlanetIndex++ % 6, 0.42f, modelHasRings ?? false, new Color(0.42f, 0.78f, 0.64f)),
        };
    }

    private static float ResolveStarSystemSunRadius(SunSpectralClass spectralClass, bool isHomeSystem) =>
        spectralClass switch
        {
            SunSpectralClass.RedSupergiant => 1.65f,
            SunSpectralClass.BlueHypergiant => 0.94f,
            SunSpectralClass.ClassO => 0.86f,
            SunSpectralClass.ClassB or SunSpectralClass.ClassK => 0.80f,
            SunSpectralClass.ClassA or SunSpectralClass.ClassF => 0.74f,
            SunSpectralClass.ClassG => isHomeSystem ? 0.68f : 0.64f,
            SunSpectralClass.OrangeDwarf or SunSpectralClass.ClassM => 0.48f,
            SunSpectralClass.WhiteDwarf or SunSpectralClass.NeutronStar or SunSpectralClass.Pulsar => 0.34f,
            _ => 0.68f,
        };

    private static Sun? FindSunAt(StarSystem? system, HexCoord coord)
    {
        if (system is null)
        {
            return null;
        }

        foreach (Sun sun in system.Suns)
        {
            if (sun.Coord == coord)
            {
                return sun;
            }
        }

        return null;
    }

    private static Color GetStarColorAlbedo(StarColor color) => color switch
    {
        StarColor.Blue => new Color(0.50f, 0.84f, 1.00f),
        StarColor.Red => new Color(0.98f, 0.34f, 0.24f),
        StarColor.Orange => new Color(1.00f, 0.62f, 0.22f),
        StarColor.White => new Color(0.96f, 0.98f, 1.00f),
        StarColor.Cyan => new Color(0.28f, 0.94f, 1.00f),
        _ => new Color(1.00f, 0.84f, 0.26f),
    };
}
