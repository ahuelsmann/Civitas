using System.Globalization;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    public void RefreshPlanetBorders()
    {
        if (_planetBorder3DMesh is null || _planetBorder2DMesh is null)
        {
            return;
        }

        using var border3DSurface = new SurfaceTool();
        border3DSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var border2DSurface = new SurfaceTool();
        border2DSurface.Begin(Mesh.PrimitiveType.Triangles);

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -PlanetWrapMarginCols; col < PlanetDimensions.Width + PlanetWrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapOffsetColumn(col);
                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                float height = GetTerrainStyle(Session.GetTerrain(canonicalCol, row)).Height;
                HexEdgeMask connections = PlanetBorderGrid.GetConnectionMask(canonicalCoord);

                if (borderState.IsCrossing)
                {
                    foreach (HexDirection dir in HexDirectionExtensions.All)
                    {
                        if (!connections.HasEdge(dir))
                        {
                            continue;
                        }

                        float edgeY = GetSharedBorderEdgeHeight(canonicalCoord, dir, height);
                        Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
                        Vector3 stubStart = center.Lerp(edgeMid, 0.56f);
                        float stubY = Mathf.Lerp(height + 0.025f, edgeY, 0.56f);
                        HexMeshBuilder.AddRibbonSegment(
                            border3DSurface,
                            new Vector3(stubStart.X, stubY, stubStart.Z),
                            new Vector3(edgeMid.X, edgeY, edgeMid.Z),
                            0.068f,
                            0.030f,
                            CivilizationBorderColor,
                            CivilizationBorderSideColor);
                    }

                    Add2DCivilizationBorderCrossingStubs(border2DSurface, center, connections);
                }
                else
                {
                    AddCivilizationBorderLine(border3DSurface, canonicalCoord, center, height, borderState.Kind, connections);
                    Add2DCivilizationBorderLine(border2DSurface, center, connections);
                }
            }
        }

        _planetBorder3DMesh.Mesh = border3DSurface.Commit();
        _planetBorder2DMesh.Mesh = border2DSurface.Commit();
    }

    public bool TryPickPlanetHex(Camera3D camera, Vector2 mousePosition, out HexCoord pickedCoord)
    {
        ArgumentNullException.ThrowIfNull(camera);
        pickedCoord = default;

        Vector3 rayOrigin = camera.ProjectRayOrigin(mousePosition);
        Vector3 rayDir = camera.ProjectRayNormal(mousePosition);
        if (MathF.Abs(rayDir.Y) < 0.0001f)
        {
            return false;
        }

        float tZero = -rayOrigin.Y / rayDir.Y;
        if (tZero < 0.0f)
        {
            return false;
        }

        Vector3 hitZero = rayOrigin + (rayDir * tZero);
        HexCoord baseCandidate = HexGridLayout.WorldToHex(hitZero, PlanetHexRadius);

        HexCoord bestCoord = baseCandidate;
        float bestRayT = float.MaxValue;
        bool matchedTile = false;

        var candidateSet = new List<HexCoord>(14);
        AddCandidateNeighborhood(candidateSet, baseCandidate);

        float cloudPlaneY = _isSymbolic2DMode ? 0.85f : 1.48f;
        float tCloud = (cloudPlaneY - rayOrigin.Y) / rayDir.Y;
        if (tCloud >= 0.0f)
        {
            Vector3 hitCloud = rayOrigin + (rayDir * tCloud);
            HexCoord cloudCandidate = HexGridLayout.WorldToHex(hitCloud, PlanetHexRadius);
            AddCandidateNeighborhood(candidateSet, cloudCandidate);
        }

        foreach (HexCoord candidate in candidateSet)
        {
            if (!TryResolveCanonicalCoord(candidate, out HexCoord canonical, out int cCol, out int cRow, enforceVisualWrapBounds: true))
            {
                continue;
            }

            VisibilityState vis = GetVisualVisibility(Session.Fog, cCol, cRow);
            float topY;
            if (vis == VisibilityState.Unexplored)
            {
                topY = cloudPlaneY;
            }
            else
            {
                topY = _isSymbolic2DMode
                    ? 0.04f
                    : GetTerrainStyle(Session.GetTerrain(cCol, cRow)).Height;
            }

            Vector3 center = HexGridLayout.GetHexCenter(candidate, PlanetHexRadius);
            var innerCenter = new Vector3(center.X, topY, center.Z);

            for (int i = 0; i < 6; i++)
            {
                Vector3 outer0 = HexGridLayout.GetCornerOffset(i, PlanetHexRadius);
                Vector3 outer1 = HexGridLayout.GetCornerOffset((i + 1) % 6, PlanetHexRadius);

                var o0 = new Vector3(center.X + outer0.X, topY, center.Z + outer0.Z);
                var o1 = new Vector3(center.X + outer1.X, topY, center.Z + outer1.Z);

                UpdateNearestHit(rayOrigin, rayDir, innerCenter, o0, o1, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                if (!_isSymbolic2DMode && vis != VisibilityState.Unexplored && topY > 0.02f)
                {
                    var b0 = new Vector3(center.X + outer0.X, 0.0f, center.Z + outer0.Z);
                    var b1 = new Vector3(center.X + outer1.X, 0.0f, center.Z + outer1.Z);
                    UpdateNearestHit(rayOrigin, rayDir, o1, o0, b0, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                    UpdateNearestHit(rayOrigin, rayDir, o1, b0, b1, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                }
            }
        }

        if (!matchedTile)
        {
            return false;
        }

        pickedCoord = bestCoord;
        return true;
    }

    public bool TryUpgradeSelectedOrActiveCamp(HexCoord? selectedCoord, out HexCoord upgradedCoord)
    {
        if (selectedCoord.HasValue && Session.TryUpgradeSpecializedSite(selectedCoord.Value))
        {
            upgradedCoord = selectedCoord.Value;
            return true;
        }

        if (selectedCoord.HasValue &&
            Session.GetSettlementStage(selectedCoord.Value) == SettlementStage.PioneerCamp &&
            Session.TryUpgradeCampToCity(selectedCoord.Value))
        {
            upgradedCoord = selectedCoord.Value;
            return true;
        }

        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            if (stage != SettlementStage.PioneerCamp)
            {
                continue;
            }

            HexCoord campCoord = HexCoord.FromOffset(
                tileIndex % PlanetDimensions.Width,
                tileIndex / PlanetDimensions.Width);
            if (Session.TryUpgradeCampToCity(campCoord))
            {
                upgradedCoord = campCoord;
                return true;
            }
        }

        foreach (SpecializedSiteState site in Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            if (Session.TryUpgradeSpecializedSite(site.Position))
            {
                upgradedCoord = site.Position;
                return true;
            }
        }

        upgradedCoord = default;
        return false;
    }

    private Vector3 GetTileTopPosition(HexCoord coord) =>
        GetActiveTileTopPosition(coord);

    private Vector3 GetTileTopPosition3D(HexCoord coord)
    {
        if (!TryResolveCanonicalCoord(coord, out _, out int col, out int row))
        {
            return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, 0.24f);
        }

        float height = GetTerrainStyle(Session.GetTerrain(col, row)).Height;
        return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, height);
    }

    private static void AddCandidateNeighborhood(List<HexCoord> target, HexCoord center)
    {
        if (!target.Contains(center))
        {
            target.Add(center);
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            HexCoord n = center.Neighbor(dir);
            if (!target.Contains(n))
            {
                target.Add(n);
            }
        }
    }

    private bool TryResolveCanonicalCoord(
        HexCoord coord,
        out HexCoord canonical,
        out int col,
        out int row,
        bool enforceVisualWrapBounds = false)
    {
        (int rawCol, int rawRow) = coord.ToOffset();
        if (!PlanetDimensions.IsRowInBounds(rawRow))
        {
            canonical = default;
            col = 0;
            row = 0;
            return false;
        }

        if (PlanetDimensions.WrapsEastWest)
        {
            if (enforceVisualWrapBounds &&
                (rawCol < -PlanetWrapMarginCols || rawCol >= PlanetDimensions.Width + PlanetWrapMarginCols))
            {
                canonical = default;
                col = 0;
                row = 0;
                return false;
            }

            col = PlanetDimensions.WrapOffsetColumn(rawCol);
            row = rawRow;
            canonical = HexCoord.FromOffset(col, row);
            return true;
        }

        if (!PlanetDimensions.IsOffsetInBounds(rawCol, rawRow))
        {
            canonical = default;
            col = 0;
            row = 0;
            return false;
        }

        col = rawCol;
        row = rawRow;
        canonical = coord;
        return true;
    }

    private Vector3 GetActiveTileTopPosition(HexCoord coord)
    {
        if (_isSymbolic2DMode)
        {
            return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, 0.04f);
        }

        return GetTileTopPosition3D(coord);
    }

    private void AddCivilizationBorderLine(
        SurfaceTool borderSurface,
        HexCoord coord,
        Vector3 center,
        float elevation,
        BorderTileKind kind,
        HexEdgeMask connections)
    {
        float halfWidth = kind switch
        {
            BorderTileKind.Fence => 0.025f,
            BorderTileKind.Wall => 0.029f,
            _ => 0.032f,
        };

        float y = elevation + 0.022f;
        Vector3 hub = new(center.X, y, center.Z);
        HexMeshBuilder.AddHexCap(
            borderSurface,
            hub,
            halfWidth * 1.15f,
            y,
            y + 0.018f,
            CivilizationBorderColor,
            CivilizationBorderSideColor);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            float edgeY = GetSharedBorderEdgeHeight(coord, dir, elevation);
            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            var end = new Vector3(edgeMid.X, edgeY, edgeMid.Z);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                hub,
                end,
                halfWidth,
                0.018f,
                CivilizationBorderColor,
                CivilizationBorderSideColor);
        }
    }

    private void AddBorderCrossingOverlay(
        SurfaceTool borderSurface,
        SurfaceTool propSurface,
        SurfaceTool beaconSurface,
        Node3D propModels,
        HexCoord coord,
        Vector3 center,
        float elevation,
        HexEdgeMask connections,
        int visualCol)
    {
        float y = elevation + 0.025f;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            float edgeY = GetSharedBorderEdgeHeight(coord, dir, elevation);
            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            Vector3 stubStart = center.Lerp(edgeMid, 0.56f);
            float stubY = Mathf.Lerp(y, edgeY, 0.56f);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                new Vector3(stubStart.X, stubY, stubStart.Z),
                new Vector3(edgeMid.X, edgeY, edgeMid.Z),
                0.029f,
                0.018f,
                CivilizationBorderColor,
                CivilizationBorderSideColor);
        }

        Node3D? crossingModel = _models.Instantiate(
            CivitasModelKind.BorderCrossing,
            string.Create(CultureInfo.InvariantCulture, $"BorderCrossing_{visualCol}_{coord.R}"),
            new Vector3(center.X, elevation, center.Z));
        if (crossingModel is not null)
        {
            propModels.AddChild(crossingModel);
            return;
        }

        var pylonBody = new Color(0.20f, 0.30f, 0.42f);
        var pylonCap = new Color(0.22f, 0.88f, 0.96f);
        Vector3 northPylon = new(center.X, elevation + 0.22f, center.Z - 0.34f);
        Vector3 southPylon = new(center.X, elevation + 0.22f, center.Z + 0.34f);

        HexMeshBuilder.AddBox(propSurface, northPylon, new Vector3(0.15f, 0.44f, 0.15f), pylonCap, pylonBody);
        HexMeshBuilder.AddBox(propSurface, southPylon, new Vector3(0.15f, 0.44f, 0.15f), pylonCap, pylonBody);
        HexMeshBuilder.AddBox(propSurface, new Vector3(center.X, elevation + 0.47f, center.Z), new Vector3(0.12f, 0.09f, 0.84f), pylonCap, pylonBody);

        HexMeshBuilder.AddBox(beaconSurface, northPylon + new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.11f, 0.08f, 0.11f), PassageBeaconColor, PassageBeaconColor);
        HexMeshBuilder.AddBox(beaconSurface, southPylon + new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.11f, 0.08f, 0.11f), PassageBeaconColor, PassageBeaconColor);
        HexMeshBuilder.AddBox(beaconSurface, new Vector3(center.X, elevation + 0.525f, center.Z), new Vector3(0.07f, 0.04f, 0.68f), PassageBeaconColor, PassageBeaconColor);
        HexMeshBuilder.AddRibbonSegment(
            beaconSurface,
            new Vector3(center.X - 0.26f, elevation + 0.032f, center.Z),
            new Vector3(center.X + 0.26f, elevation + 0.032f, center.Z),
            0.055f,
            0.015f,
            PassageBeaconColor,
            PassageBeaconColor);
    }

    private void AddRoadCorridor(SurfaceTool surface)
    {
        if (!CrossingCoord.HasValue || IsTileBlockedForRoad(CrossingCoord.Value))
        {
            return;
        }

        HexCoord crossing = CrossingCoord.Value;
        var roadTiles = new List<HexCoord>();

        HexCoord current = crossing;
        for (int step = 0; step < 2; step++)
        {
            if (!TryStepAcrossCorridor(current, HexDirection.West, HexDirection.SouthWest, out HexCoord westStep))
            {
                break;
            }

            roadTiles.Insert(0, westStep);
            current = westStep;
        }

        roadTiles.Add(crossing);

        current = crossing;
        for (int step = 0; step < 2; step++)
        {
            if (!TryStepAcrossCorridor(current, HexDirection.East, HexDirection.SouthEast, out HexCoord eastStep))
            {
                break;
            }

            roadTiles.Add(eastStep);
            current = eastStep;
        }

        var roadTop = new Color(0.86f, 0.76f, 0.56f);
        var roadSide = new Color(0.64f, 0.54f, 0.37f);

        Span<int> wrapShifts = PlanetDimensions.WrapsEastWest
            ? [-PlanetDimensions.Width, 0, PlanetDimensions.Width]
            : [0];

        int halfWidth = PlanetDimensions.Width / 2;
        for (int i = 0; i < roadTiles.Count - 1; i++)
        {
            HexCoord cFrom = roadTiles[i];
            HexCoord cTo = roadTiles[i + 1];
            if (IsTileBlockedForRoad(cFrom) || IsTileBlockedForRoad(cTo))
            {
                continue;
            }

            if (_isFogEnabled &&
                (!TryGetVisualVisibility(Session.Fog, cFrom, out VisibilityState visA) || visA == VisibilityState.Unexplored) &&
                (!TryGetVisualVisibility(Session.Fog, cTo, out VisibilityState visB) || visB == VisibilityState.Unexplored))
            {
                continue;
            }

            (int c0, int r0) = cFrom.ToOffset();
            (int c1, int r1) = cTo.ToOffset();

            float h0 = GetTerrainStyle(Session.GetTerrain(c0, r0)).Height + 0.016f;
            float h1 = GetTerrainStyle(Session.GetTerrain(c1, r1)).Height + 0.016f;

            int unwrappedC1 = c1;
            if (PlanetDimensions.WrapsEastWest)
            {
                if (unwrappedC1 - c0 > halfWidth)
                {
                    unwrappedC1 -= PlanetDimensions.Width;
                }
                else if (c0 - unwrappedC1 > halfWidth)
                {
                    unwrappedC1 += PlanetDimensions.Width;
                }
            }

            foreach (int shift in wrapShifts)
            {
                int vc0 = c0 + shift;
                int vc1 = unwrappedC1 + shift;
                if ((vc0 < -PlanetWrapMarginCols && vc1 < -PlanetWrapMarginCols) ||
                    (vc0 >= PlanetDimensions.Width + PlanetWrapMarginCols && vc1 >= PlanetDimensions.Width + PlanetWrapMarginCols))
                {
                    continue;
                }

                Vector3 p0 = HexGridLayout.GetHexCenter(vc0, r0, PlanetHexRadius, h0);
                Vector3 p1 = HexGridLayout.GetHexCenter(vc1, r1, PlanetHexRadius, h1);
                HexMeshBuilder.AddRibbonSegment(surface, p0, p1, 0.095f, 0.016f, roadTop, roadSide);
            }
        }
    }

    private bool TryStepAcrossCorridor(
        HexCoord origin,
        HexDirection primary,
        HexDirection fallback,
        out HexCoord next)
    {
        (int origCol, _) = origin.ToOffset();
        foreach (HexDirection dir in new[] { primary, fallback })
        {
            if (PlanetDimensions.TryResolveNeighbor(origin, dir, out HexCoord candidate))
            {
                (int nCol, int nRow) = candidate.ToOffset();
                if (Math.Abs(nCol - origCol) <= 2 &&
                    Session.GetTerrain(nCol, nRow).IsPassableByLandUnit() &&
                    !IsTileBlockedForRoad(candidate))
                {
                    next = candidate;
                    return true;
                }
            }
        }

        next = default;
        return false;
    }

    private float GetSharedBorderEdgeHeight(HexCoord coord, HexDirection direction, float centerElevation)
    {
        if (!PlanetDimensions.TryResolveNeighbor(coord, direction, out HexCoord neighbor))
        {
            return centerElevation + 0.025f;
        }

        (int nCol, int nRow) = neighbor.ToOffset();
        float neighborElevation = GetTerrainStyle(Session.GetTerrain(nCol, nRow)).Height;
        return ((centerElevation + neighborElevation) * 0.5f) + 0.025f;
    }

    private IEnumerable<HexCoord> EnumerateWrappedPlanetCoords(HexCoord canonicalCoord)
    {
        yield return canonicalCoord;

        if (!PlanetDimensions.WrapsEastWest)
        {
            yield break;
        }

        (int col, int row) = canonicalCoord.ToOffset();
        if (col < PlanetWrapMarginCols)
        {
            yield return HexCoord.FromOffset(col + PlanetDimensions.Width, row);
        }

        if (col >= PlanetDimensions.Width - PlanetWrapMarginCols)
        {
            yield return HexCoord.FromOffset(col - PlanetDimensions.Width, row);
        }
    }

    private static void Add2DCivilizationBorderLine(SurfaceTool borderSurface, Vector3 center, HexEdgeMask connections)
    {
        const float glowY = 0.068f;
        const float coreY = 0.072f;
        var hubGlow = new Vector3(center.X, glowY, center.Z);
        var hubCore = new Vector3(center.X, coreY, center.Z);

        HexMeshBuilder.AddFlatRing(borderSurface, hubGlow, 0.0f, 0.125f, glowY, 16, CivilizationBorder2DGlowColor);
        HexMeshBuilder.AddFlatRing(borderSurface, hubCore, 0.0f, 0.070f, coreY, 16, CivilizationBorder2DCoreColor);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            var endGlow = new Vector3(edgeMid.X, glowY, edgeMid.Z);
            var endCore = new Vector3(edgeMid.X, coreY, edgeMid.Z);
            HexMeshBuilder.AddRibbonSegment(borderSurface, hubGlow, endGlow, 0.125f, 0.0f, CivilizationBorder2DGlowColor, CivilizationBorder2DGlowColor);
            HexMeshBuilder.AddRibbonSegment(borderSurface, hubCore, endCore, 0.066f, 0.0f, CivilizationBorder2DCoreColor, CivilizationBorder2DCoreColor);
        }
    }

    private static void Add2DCivilizationBorderCrossingStubs(SurfaceTool borderSurface, Vector3 center, HexEdgeMask connections)
    {
        const float glowY = 0.068f;
        const float coreY = 0.072f;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            Vector3 stubStart = center.Lerp(edgeMid, 0.58f);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                new Vector3(stubStart.X, glowY, stubStart.Z),
                new Vector3(edgeMid.X, glowY, edgeMid.Z),
                0.125f,
                0.0f,
                CivilizationBorder2DGlowColor,
                CivilizationBorder2DGlowColor);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                new Vector3(stubStart.X, coreY, stubStart.Z),
                new Vector3(edgeMid.X, coreY, edgeMid.Z),
                0.066f,
                0.0f,
                CivilizationBorder2DCoreColor,
                CivilizationBorder2DCoreColor);
        }
    }

    private static void ClearNodeChildren(Node3D? parent)
    {
        if (parent is null)
        {
            return;
        }

        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static void UpdateNearestHit(
        Vector3 rayOrigin,
        Vector3 rayDir,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        HexCoord candidate,
        ref float bestRayT,
        ref HexCoord bestCoord,
        ref bool matchedTile)
    {
        Variant hit = Geometry3D.RayIntersectsTriangle(rayOrigin, rayDir, v0, v1, v2);
        if (hit.VariantType != Variant.Type.Vector3)
        {
            return;
        }

        Vector3 hitPoint = hit.AsVector3();
        float t = (hitPoint - rayOrigin).Dot(rayDir);
        if (t >= 0.0f && t < bestRayT)
        {
            bestRayT = t;
            bestCoord = candidate;
            matchedTile = true;
        }
    }
}
