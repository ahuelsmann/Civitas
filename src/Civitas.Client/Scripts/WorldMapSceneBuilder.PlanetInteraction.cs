using Civitas.Core.AI;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    public void UpdateSelectionVisualPulse(double elapsedSeconds, bool isUnitSelected)
    {
        float wave = 0.5f + (0.5f * MathF.Sin((float)elapsedSeconds * 4.5f));
        Color emission = isUnitSelected ? new Color(0.24f, 0.98f, 0.92f) : new Color(0.16f, 0.88f, 0.98f);
        float energy = isUnitSelected ? 1.45f + (wave * 0.95f) : 0.85f;

        if (_selectionRingMaterial is not null)
        {
            _selectionRingMaterial.Emission = emission;
            _selectionRingMaterial.EmissionEnergyMultiplier = energy;
        }

        if (_spaceSelectionRingMaterial is not null)
        {
            _spaceSelectionRingMaterial.Emission = emission;
            _spaceSelectionRingMaterial.EmissionEnergyMultiplier = energy;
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
        if (Session.Settler.IsAlive)
        {
            foreach (PlanetaryUnitState unit in Session.Units)
            {
                if (unit.IsAlive && unit.Kind == UnitKind.Settler && unit.Position == Session.Settler.Position)
                {
                    UpdateUnitPathPreview(unit.Id, hoveredCoord, out previewResult);
                    return;
                }
            }
        }

        previewResult = HexPathResult.Unreachable;
        ClearPathPreview();
    }

    public bool TryPickPlanetUnitAt(HexCoord coord, int? currentSelectedUnitId, out PlanetaryUnitState? pickedUnit)
    {
        var matches = new List<PlanetaryUnitState>();
        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (unit.IsAlive &&
                unit.Position == coord &&
                string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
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

    public bool ResolveBuildImprovementTarget(
        PlanetaryUnitState unit,
        out HexCoord targetCoord,
        out TileImprovementKind improvementKind) =>
        ResolveBuildImprovementTarget(Session, unit, out targetCoord, out improvementKind);

    internal static bool ResolveBuildImprovementTarget(
        PlanetTurnSession session,
        PlanetaryUnitState unit,
        out HexCoord targetCoord,
        out TileImprovementKind improvementKind)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(unit);

        TileImprovementKind onTile = session.ResolveAvailableTileImprovement(unit.Position);
        if (onTile != TileImprovementKind.None)
        {
            targetCoord = unit.Position;
            improvementKind = onTile;
            return true;
        }

        HexCoord? fallbackCoord = null;
        TileImprovementKind fallbackKind = TileImprovementKind.None;

        int maxRange = Math.Max(1, unit.VisionRadius);
        for (int distance = 1; distance <= maxRange; distance++)
        {
            for (int dr = -distance; dr <= distance; dr++)
            {
                int dqMin = Math.Max(-distance, -dr - distance);
                int dqMax = Math.Min(distance, -dr + distance);
                for (int dq = dqMin; dq <= dqMax; dq++)
                {
                    var candidate = new HexCoord(unit.Position.Q + dq, unit.Position.R + dr);
                    (int rawCol, int row) = candidate.ToOffset();
                    if (!session.Dimensions.IsRowInBounds(row))
                    {
                        continue;
                    }

                    int col = session.Dimensions.WrapsEastWest
                        ? session.Dimensions.WrapOffsetColumn(rawCol)
                        : rawCol;
                    if (!session.Dimensions.IsOffsetInBounds(col, row))
                    {
                        continue;
                    }

                    HexCoord canonicalCandidate = HexCoord.FromOffset(col, row);

                    if (PlanetaryUnitActionResolver.GetWrappedDistance(session.Dimensions, unit.Position, canonicalCandidate) != distance)
                    {
                        continue;
                    }

                    if (!session.GetTerrain(canonicalCandidate).IsWaterTerrain())
                    {
                        continue;
                    }

                    TileImprovementKind marineKind = session.ResolveAvailableTileImprovement(canonicalCandidate);
                    if (marineKind != TileImprovementKind.None &&
                        TileImprovementCatalog.GetSpec(marineKind).AllowsWaterDeposit)
                    {
                        if (session.CanBuildTileImprovement(canonicalCandidate, marineKind, checkCost: true))
                        {
                            targetCoord = canonicalCandidate;
                            improvementKind = marineKind;
                            return true;
                        }

                        if (!fallbackCoord.HasValue)
                        {
                            fallbackCoord = canonicalCandidate;
                            fallbackKind = marineKind;
                        }
                    }
                }
            }
        }

        if (fallbackCoord.HasValue)
        {
            targetCoord = fallbackCoord.Value;
            improvementKind = fallbackKind;
            return true;
        }

        targetCoord = unit.Position;
        improvementKind = TileImprovementKind.None;
        return false;
    }

    public void UpdateUnitPathPreview(int unitId, HexCoord? hoveredCoord, out HexPathResult previewResult)
    {
        previewResult = HexPathResult.Unreachable;
        if (_planetPathPreviewMesh is null || _pathPreviewMesh is null || _pathPreviewMaterial is null)
        {
            return;
        }

        if (!hoveredCoord.HasValue ||
            !Session.TryGetUnit(unitId, out PlanetaryUnitState? unit) ||
            !unit.IsAlive)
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

        if (hoveredCoord.Value == unit.Position)
        {
            previewResult = new HexPathResult(isReachable: true, steps: Array.AsReadOnly(Array.Empty<HexCoord>()), totalCost: 0);
            ClearPathPreview();
            return;
        }

        previewResult = Session.FindUnitPath(unitId, hoveredCoord.Value, maskUnexplored: true);

        using var pathSurface = new SurfaceTool();
        pathSurface.Begin(Mesh.PrimitiveType.Triangles);

        if (previewResult.IsReachable && previewResult.Steps.Count > 0)
        {
            BuildValidPathArrowGeometry(pathSurface, unit.Position, previewResult.Steps);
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
        if (GetVisualVisibility(Session.Fog, col, row) == VisibilityState.Unexplored)
        {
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

    private void AddPlanet2DBadge(
        SymbolicBadgeKind kind,
        string name,
        Vector3 position,
        float pixelSize,
        int renderPriority,
        Color? factionColor = null,
        bool isStealthed = false)
    {
        if (_planet2DDynamicBadges is null)
        {
            return;
        }

        Sprite3D? sprite = _badges2D.CreateMedallionSprite(kind, name, position, pixelSize, renderPriority, factionColor, isStealthed);
        if (sprite is not null)
        {
            _planet2DDynamicBadges.AddChild(sprite);
        }
    }

    private void TryAdd2DTerrainDecal(
        Node3D decalsRoot,
        SymbolicBadgeKind kind,
        string name,
        Vector3 center,
        Civitas.Core.Universe.PlanetBodyKind bodyKind)
    {
        Sprite3D? decal = _badges2D.CreateFlatTerrainDecal(
            kind,
            name,
            new Vector3(center.X, 0.052f, center.Z),
            pixelSize: kind == SymbolicBadgeKind.TerrainHills ? 0.0080f : 0.0086f,
            renderPriority: 1,
            bodyKind: bodyKind);
        if (decal is not null)
        {
            decalsRoot.AddChild(decal);
        }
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

    private bool IsTileBlockedForRoad(HexCoord canonicalCoord)
    {
        if (Session.GetSettlementStage(canonicalCoord) != SettlementStage.None ||
            Session.Sites.TryGetSiteAt(canonicalCoord, out _))
        {
            return true;
        }

        foreach (RivalNationState rival in Session.RivalNations)
        {
            foreach (HexCoord camp in rival.CampPositions)
            {
                if (camp == canonicalCoord)
                {
                    return true;
                }
            }

            foreach (HexCoord city in rival.CityPositions)
            {
                if (city == canonicalCoord)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void RenderConstructedPlanetRoads(SurfaceTool surface)
    {
        if (Session.RoadTiles.Count == 0)
        {
            return;
        }

        var roadTop = new Color(0.88f, 0.78f, 0.56f);
        var roadSide = new Color(0.64f, 0.54f, 0.37f);

        foreach (HexCoord roadCoord in Session.RoadTiles)
        {
            if (IsTileBlockedForRoad(roadCoord))
            {
                continue;
            }

            (int col, int row) = roadCoord.ToOffset();
            if (!TryGetVisualVisibility(Session.Fog, roadCoord, out VisibilityState vis) || vis == VisibilityState.Unexplored)
            {
                continue;
            }

            float baseH = GetTerrainStyle(Session.GetTerrain(col, row)).Height + 0.015f;
            foreach (HexCoord visualCoord in EnumerateWrappedPlanetCoords(roadCoord))
            {
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius, baseH);
                HexMeshBuilder.AddHexCap(surface, center, 0.14f, baseH, baseH + 0.016f, roadTop, roadSide);

                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (!PlanetDimensions.TryResolveNeighbor(roadCoord, dir, out HexCoord neighbor))
                    {
                        continue;
                    }

                    bool connects = Session.RoadTiles.Contains(neighbor) || Session.GetSettlementStage(neighbor) != SettlementStage.None;
                    if (!connects)
                    {
                        continue;
                    }

                    Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
                    (int nCol, int nRow) = neighbor.ToOffset();
                    float nHeight = GetTerrainStyle(Session.GetTerrain(nCol, nRow)).Height + 0.015f;
                    float edgeY = (baseH + nHeight) * 0.5f;
                    HexMeshBuilder.AddRibbonSegment(
                        surface,
                        center,
                        new Vector3(edgeMid.X, edgeY, edgeMid.Z),
                        0.095f,
                        0.016f,
                        roadTop,
                        roadSide);
                }
            }
        }
    }

    private static void AddSpecializedUnitMarker3D(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        PlanetaryUnitState unit,
        Vector3 basePos,
        bool isPlayerUnit)
    {
        Color ringColor = isPlayerUnit
            ? new Color(0.16f, 0.90f, 1.00f)
            : new Color(0.96f, 0.30f, 0.24f);
        Color ringDark = isPlayerUnit
            ? new Color(0.06f, 0.38f, 0.48f)
            : new Color(0.45f, 0.12f, 0.10f);

        HexMeshBuilder.AddFlatRing(emissiveSurface, basePos, 0.28f, 0.38f, basePos.Y + 0.022f, 18, ringColor);
        HexMeshBuilder.AddFlatRing(shadedSurface, basePos, 0.24f, 0.28f, basePos.Y + 0.022f, 18, ringDark);

        switch (unit.Kind)
        {
            case UnitKind.Warrior:
                {
                    var steelTop = new Color(0.84f, 0.88f, 0.94f);
                    var crimsonSide = new Color(0.78f, 0.22f, 0.20f);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.24f, 0.28f, 0.24f), steelTop, crimsonSide);
                    HexMeshBuilder.AddCone(shadedSurface, basePos + new Vector3(0.0f, 0.28f, 0.0f), 0.16f, 0.28f, sides: 4, steelTop);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(0.0f, 0.58f, 0.0f), new Vector3(0.06f, 0.10f, 0.06f), ringColor, ringColor);
                    break;
                }
            case UnitKind.SecretAgent:
                {
                    var cloakTop = new Color(0.22f, 0.18f, 0.36f);
                    var cloakDark = new Color(0.12f, 0.10f, 0.22f);
                    var visor = new Color(0.66f, 0.44f, 0.98f);
                    HexMeshBuilder.AddCone(shadedSurface, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.20f, 0.46f, sides: 6, cloakTop);
                    HexMeshBuilder.AddPrism(shadedSurface, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.14f, 0.14f, sides: 6, cloakTop, cloakDark);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.14f, 0.05f, 0.14f), visor, visor);
                    break;
                }
            case UnitKind.SecretPolice:
                {
                    var coatTop = new Color(0.18f, 0.24f, 0.32f);
                    var brass = new Color(0.92f, 0.72f, 0.24f);
                    HexMeshBuilder.AddPrism(shadedSurface, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.20f, 0.30f, sides: 6, coatTop, coatTop);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.36f, 0.0f), new Vector3(0.24f, 0.08f, 0.24f), brass, coatTop);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(0.0f, 0.45f, 0.0f), new Vector3(0.10f, 0.08f, 0.10f), brass, brass);
                    break;
                }
            case UnitKind.BorderGuard:
                {
                    var stoneTop = new Color(0.76f, 0.80f, 0.84f);
                    var stoneSide = new Color(0.46f, 0.52f, 0.58f);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.20f, 0.0f), new Vector3(0.28f, 0.40f, 0.28f), stoneTop, stoneSide);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.43f, 0.0f), new Vector3(0.32f, 0.06f, 0.32f), stoneTop, stoneSide);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(0.0f, 0.50f, 0.0f), new Vector3(0.14f, 0.08f, 0.14f), ringColor, ringColor);
                    break;
                }
            case UnitKind.RoadBuilder:
                {
                    var brass = new Color(0.92f, 0.66f, 0.20f);
                    var darkIron = new Color(0.30f, 0.26f, 0.22f);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.0f, 0.12f, 0.0f), new Vector3(0.32f, 0.16f, 0.20f), brass, darkIron);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(0.14f, 0.10f, 0.0f), new Vector3(0.12f, 0.14f, 0.26f), darkIron, darkIron);
                    HexMeshBuilder.AddBox(shadedSurface, basePos + new Vector3(-0.08f, 0.26f, 0.0f), new Vector3(0.14f, 0.14f, 0.16f), brass, darkIron);
                    HexMeshBuilder.AddBox(emissiveSurface, basePos + new Vector3(-0.08f, 0.36f, 0.0f), new Vector3(0.08f, 0.06f, 0.08f), new Color(1.0f, 0.82f, 0.28f), brass);
                    break;
                }
            default:
                HexMeshBuilder.AddSettlerWagon(shadedSurface, emissiveSurface, basePos);
                break;
        }
    }
}
