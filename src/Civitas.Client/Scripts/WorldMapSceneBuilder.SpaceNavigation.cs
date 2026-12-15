using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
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

    public bool TryPickSpaceHex(
        MapScale scale,
        Camera3D camera,
        Vector2 mousePosition,
        out HexCoord pickedCoord,
        bool preferBodySpheres = false)
    {
        ArgumentNullException.ThrowIfNull(camera);
        pickedCoord = default;
        if (scale is not (MapScale.StarSystem or MapScale.Galaxy))
        {
            return false;
        }

        Vector3 layerOffset = GetLayerOffset(scale);
        float layerScale = GetLayerScaleFactor(scale);

        if (preferBodySpheres && !_isSymbolic2DMode)
        {
            if (scale == MapScale.StarSystem &&
                TryPickSpaceBodySphere(
                    camera,
                    mousePosition,
                    layerOffset,
                    layerScale,
                    StarSystemDimensions,
                    StarSystemMap.Fog,
                    colRow => StarSystemMap.GetObject(colRow.Col, colRow.Row) switch
                    {
                        SpaceObjectKind.Sun => 0.48f,
                        SpaceObjectKind.Earth => 0.36f,
                        SpaceObjectKind.Planet => 0.30f,
                        SpaceObjectKind.Moon => 0.26f,
                        SpaceObjectKind.JumpGate => 0.24f,
                        _ => -1.0f,
                    },
                    pickRadiusLocal: 0.72f,
                    out HexCoord starBodyHit,
                    ignoreFog: !_isFogEnabled))
            {
                pickedCoord = starBodyHit;
                return true;
            }

            if (scale == MapScale.Galaxy &&
                TryPickSpaceBodySphere(
                    camera,
                    mousePosition,
                    layerOffset,
                    layerScale,
                    GalaxyDimensions,
                    GalaxyMap.Fog,
                    colRow => GalaxyMap.GetObject(colRow.Col, colRow.Row) switch
                    {
                        SpaceObjectKind.StarSystem => 0.38f,
                        SpaceObjectKind.JumpGate => 0.22f,
                        _ => -1.0f,
                    },
                    pickRadiusLocal: 0.78f,
                    out HexCoord galaxyBodyHit,
                    ignoreFog: !_isFogEnabled))
            {
                pickedCoord = galaxyBodyHit;
                return true;
            }
        }

        Vector3 rayOrigin = camera.ProjectRayOrigin(mousePosition);
        Vector3 rayDir = camera.ProjectRayNormal(mousePosition);
        if (MathF.Abs(rayDir.Y) < 0.0001f)
        {
            return false;
        }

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

    private void RenderSpaceUnitsAndSelection(
        MapScale scale,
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
        using var anchorRingSurface = new SurfaceTool();
        anchorRingSurface.Begin(Mesh.PrimitiveType.Triangles);
        bool hasAnchorRings = false;

        foreach (SpaceUnitState unit in units)
        {
            int stackIndex = countAtCoord.GetValueOrDefault(unit.Position);
            countAtCoord[unit.Position] = stackIndex + 1;

            Vector3 hexCenter = HexGridLayout.GetHexCenter(unit.Position, SpaceHexRadius, 0.28f);
            float angle = 0.65f + (stackIndex * 1.45f);
            Vector3 unitOffset = new(MathF.Cos(angle) * 0.44f, 0.14f, MathF.Sin(angle) * 0.44f);
            Vector3 unitPos3D = hexCenter + unitOffset;
            Vector3 badgePos2D = hexCenter + new Vector3(MathF.Cos(angle) * 0.56f, 0.30f, MathF.Sin(angle) * 0.56f);

            SymbolicBadgeKind badgeKind = Symbolic2DBadgeLibrary.ToSpaceUnitBadgeKind(unit.Kind);
            bool usesProceduralPbr = unit.Kind is SpaceUnitKind.SensorBuoy or SpaceUnitKind.MiningVessel;

            Node3D? model = null;
            if (usesProceduralPbr)
            {
                model = new MeshInstance3D
                {
                    Name = string.Create(CultureInfo.InvariantCulture, $"SpaceUnitBody_{unit.Id}_{unit.Kind}"),
                    Mesh = UnitFigureMeshBuilder.GetSpaceUnitMesh(unit.Kind, unit.IsDeployed),
                    Rotation = new Vector3(0.0f, unit.Kind == SpaceUnitKind.MiningVessel ? 0.55f : 0.25f, 0.0f),
                    Scale = Vector3.One * (unit.Kind == SpaceUnitKind.SensorBuoy ? 0.88f : 0.96f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
                };
            }
            else
            {
                CivitasModelKind modelKind = unit.Kind == SpaceUnitKind.SpaceProbe
                    ? CivitasModelKind.SpaceProbe
                    : CivitasModelKind.ColonyShip;
                float modelScale = unit.Kind == SpaceUnitKind.Freighter ? 0.36f : 0.46f;
                model = _models.Instantiate(
                    modelKind,
                    string.Create(CultureInfo.InvariantCulture, $"SpaceUnitBody_{unit.Id}_{unit.Kind}"),
                    Vector3.Zero,
                    yawRadians: 0.65f,
                    scale: modelScale);
            }

            if (model is not null)
            {
                var unitRoot = new Node3D
                {
                    Name = string.Create(CultureInfo.InvariantCulture, $"SpaceUnit_{unit.Id}_{unit.Kind}"),
                    Position = unitPos3D,
                };
                unitRoot.AddChild(UnitPbrMaterialLibrary.CreateContactShadowNode($"SpaceUnitShadow_{unit.Id}", radius: 0.24f, yOffset: 0.062f - unitPos3D.Y));
                unitRoot.AddChild(model);
                models3D.AddChild(unitRoot);

                _unitIdleAnimator.RegisterUnit(
                    model,
                    scale,
                    UnitIdleMotionKind.SpaceFloat,
                    ComputeUnitPhaseOffset(unit.Id, unit.Position));

                Color anchorColor = unit.Kind switch
                {
                    SpaceUnitKind.SpaceProbe => new Color(0.24f, 0.92f, 0.96f, 0.55f),
                    SpaceUnitKind.Freighter => new Color(0.95f, 0.72f, 0.28f, 0.58f),
                    SpaceUnitKind.SensorBuoy when unit.IsDeployed => new Color(0.20f, 0.92f, 0.62f, 0.78f),
                    SpaceUnitKind.SensorBuoy => new Color(0.22f, 0.85f, 0.98f, 0.65f),
                    SpaceUnitKind.MiningVessel => new Color(0.98f, 0.58f, 0.22f, 0.68f),
                    _ => new Color(0.42f, 0.86f, 0.98f, 0.55f),
                };
                float outerAnchor = unit.IsDeployed ? 0.34f : 0.22f;
                HexMeshBuilder.AddFlatRing(anchorRingSurface, new Vector3(unitPos3D.X, 0.06f, unitPos3D.Z), 0.16f, outerAnchor, 0.06f, 16, anchorColor);
                hasAnchorRings = true;
            }
            else
            {
                HexMeshBuilder.AddFlatRing(anchorRingSurface, new Vector3(unitPos3D.X, 0.08f, unitPos3D.Z), 0.14f, 0.26f, 0.08f, 16, new Color(0.24f, 0.96f, 0.90f));
                hasAnchorRings = true;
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

        if (hasAnchorRings)
        {
            _spaceAnchorRingMaterial ??= HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true);
            models3D.AddChild(new MeshInstance3D
            {
                Name = "SpaceUnitAnchorRings",
                Mesh = anchorRingSurface.Commit(),
                MaterialOverride = _spaceAnchorRingMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        if (selectedUnit is not null)
        {
            Vector3 selCenter = HexGridLayout.GetHexCenter(selectedUnit.Position, SpaceHexRadius, 0.07f);
            HexMeshBuilder.AddHexHighlightRing(selectionSurface, selCenter, SpaceHexRadius * 0.96f, SpaceHexRadius * 0.90f, selCenter.Y, new Color(0.36f, 0.96f, 0.94f, 0.66f));

            if (selectedUnit.MovementPoints > 0)
            {
                var validMoveColor = new Color(0.18f, 0.90f, 1.00f, 0.44f);
                foreach (HexCoord target in validTargetsResolver(selectedUnit.Id))
                {
                    Vector3 targetPos = HexGridLayout.GetHexCenter(target, SpaceHexRadius, 0.06f);
                    HexMeshBuilder.AddHexHighlightRing(markerSurface, targetPos, SpaceHexRadius * 0.90f, SpaceHexRadius * 0.85f, targetPos.Y, validMoveColor);
                }
            }
        }
        else if (selectedCoord.HasValue)
        {
            (int sCol, int sRow) = selectedCoord.Value.ToOffset();
            if (dimensions.IsOffsetInBounds(sCol, sRow))
            {
                Vector3 selCenter = HexGridLayout.GetHexCenter(selectedCoord.Value, SpaceHexRadius, 0.07f);
                HexMeshBuilder.AddHexHighlightRing(selectionSurface, selCenter, SpaceHexRadius * 0.96f, SpaceHexRadius * 0.90f, selCenter.Y, new Color(0.60f, 0.92f, 0.98f, 0.52f));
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

    public bool IsValidSpaceToolboxDropTarget(
        FigureToolboxEntry entry,
        MapScale scale,
        HexCoord coord,
        out bool willReplaceExisting,
        out string? existingFigureLabel)
    {
        ArgumentNullException.ThrowIfNull(entry);
        willReplaceExisting = false;
        existingFigureLabel = null;
        if (entry.SpaceUnitKind is null || scale is not (MapScale.StarSystem or MapScale.Galaxy))
        {
            return false;
        }

        HexMapDimensions dims = scale == MapScale.StarSystem ? StarSystemDimensions : GalaxyDimensions;
        (int col, int row) = coord.ToOffset();
        if (!dims.IsOffsetInBounds(col, row))
        {
            return false;
        }

        HexCoord canonical = HexCoord.FromOffset(col, row);

        SpaceObjectKind obj = scale == MapScale.StarSystem
            ? StarSystemMap.GetObject(canonical)
            : GalaxyMap.GetObject(canonical);
        if (!entry.CanPlaceOnSpaceObject(obj))
        {
            return false;
        }

        if (TryPickSpaceUnitAt(scale, canonical, currentSelectedUnitId: null, out SpaceUnitState? existing) &&
            existing is not null)
        {
            willReplaceExisting = true;
            existingFigureLabel = _localization.Get($"enum.space_unit.{existing.Kind}");
        }

        return true;
    }

    public bool PlaceOrReplaceToolboxSpaceUnit(
        MapScale scale,
        HexCoord coord,
        SpaceUnitKind kind,
        out SpaceUnitState? placedUnit)
    {
        placedUnit = null;
        if (scale == MapScale.StarSystem)
        {
            return StarSystemSession.TryPlaceOrReplaceToolboxUnit(kind, coord, out placedUnit);
        }

        if (scale == MapScale.Galaxy)
        {
            return GalaxySession.TryPlaceOrReplaceToolboxUnit(kind, coord, out placedUnit);
        }

        return false;
    }

    public void UpdateSpaceToolboxDropPreview(MapScale scale, HexCoord? hoveredCoord, ToolboxDropHighlightState state)
    {
        if (scale is not (MapScale.StarSystem or MapScale.Galaxy) ||
            !hoveredCoord.HasValue ||
            state == ToolboxDropHighlightState.None)
        {
            ClearSpacePathPreview();
            return;
        }

        MeshInstance3D? meshNode = scale == MapScale.StarSystem ? _starSystemPathPreviewMesh : _galaxyPathPreviewMesh;
        ArrayMesh? arrayMesh = scale == MapScale.StarSystem ? _starSystemPathMesh : _galaxyPathMesh;
        if (meshNode is null || arrayMesh is null || _spacePathPreviewMaterial is null)
        {
            return;
        }

        HexMapDimensions dims = scale == MapScale.StarSystem ? StarSystemDimensions : GalaxyDimensions;
        (int col, int row) = hoveredCoord.Value.ToOffset();
        if (!dims.IsOffsetInBounds(col, row))
        {
            ClearSpacePathPreview();
            return;
        }

        (Color ringColor, Color emissionColor, float emissionEnergy) = state switch
        {
            ToolboxDropHighlightState.ValidEmpty => (new Color(0.20f, 0.90f, 0.56f, 0.94f), new Color(0.18f, 0.92f, 0.54f), 1.75f),
            ToolboxDropHighlightState.ValidReplace => (new Color(0.98f, 0.72f, 0.18f, 0.96f), new Color(0.98f, 0.68f, 0.14f), 1.90f),
            _ => (new Color(0.96f, 0.30f, 0.24f, 0.90f), new Color(0.96f, 0.26f, 0.20f), 1.55f),
        };

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 center = HexGridLayout.GetHexCenter(hoveredCoord.Value, SpaceHexRadius, 0.14f);
        HexMeshBuilder.AddHexHighlightRing(surface, center, SpaceHexRadius * 0.94f, SpaceHexRadius * 0.83f, center.Y, ringColor);

        _spacePathPreviewMaterial.Emission = emissionColor;
        _spacePathPreviewMaterial.EmissionEnergyMultiplier = emissionEnergy;
        arrayMesh.ClearSurfaces();
        surface.Commit(arrayMesh);
        meshNode.Visible = true;
    }
}
