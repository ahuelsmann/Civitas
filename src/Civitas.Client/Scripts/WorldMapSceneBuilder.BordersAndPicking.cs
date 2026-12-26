using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Catalogs;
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

        int wrapMarginCols = GetEffectiveWrapMarginCols();
        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = -wrapMarginCols; col < PlanetDimensions.Width + wrapMarginCols; col++)
            {
                int canonicalCol = PlanetDimensions.WrapsEastWest ? PlanetDimensions.WrapOffsetColumn(col) : col;
                TileBorderState borderState = PlanetBorderGrid.GetTile(canonicalCol, row);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                HexCoord visualCoord = HexCoord.FromOffset(col, row);
                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, PlanetHexRadius);
                float height = _planetTerrainField is not null
                    ? _planetTerrainField.SampleSurfaceHeight(center.X, center.Z)
                    : GetTerrainStyle(Session.GetTerrain(canonicalCol, row)).Height;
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
        _planetDynamicVisualsSignature = null;
        _isActivePlanetStaticDirty = true;
    }

    public bool TryResolveUpgradeTarget(HexCoord? selectedCoord, out HexCoord targetCoord, out bool isSpecializedSite)
    {
        if (selectedCoord.HasValue && CanUpgradeSpecializedSite(selectedCoord.Value))
        {
            targetCoord = selectedCoord.Value;
            isSpecializedSite = true;
            return true;
        }

        if (selectedCoord.HasValue && Session.GetSettlementStage(selectedCoord.Value) is SettlementStage.PioneerCamp or SettlementStage.Outpost)
        {
            targetCoord = selectedCoord.Value;
            isSpecializedSite = false;
            return true;
        }

        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            if (stage is not (SettlementStage.PioneerCamp or SettlementStage.Outpost))
            {
                continue;
            }

            targetCoord = HexCoord.FromOffset(
                tileIndex % PlanetDimensions.Width,
                tileIndex / PlanetDimensions.Width);
            isSpecializedSite = false;
            return true;
        }

        foreach (SpecializedSiteState site in Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            if (CanUpgradeSpecializedSite(site.Position))
            {
                targetCoord = site.Position;
                isSpecializedSite = true;
                return true;
            }
        }

        targetCoord = default;
        isSpecializedSite = false;
        return false;
    }

    private bool CanUpgradeSpecializedSite(HexCoord coord) =>
        Session.CanUpgradeSpecializedSite(coord, checkCost: true);

    private Vector3 GetTileTopPosition(HexCoord coord) =>
        GetActiveTileTopPosition(coord);

    private Vector3 GetTileTopPosition3D(HexCoord coord)
    {
        if (!TryResolveCanonicalCoord(coord, out _, out int col, out int row))
        {
            return HexGridLayout.GetHexCenter(coord, PlanetHexRadius, 0.24f);
        }

        Vector3 center = HexGridLayout.GetHexCenter(coord, PlanetHexRadius);
        float height = _planetTerrainField is not null
            ? _planetTerrainField.SampleSurfaceHeight(center.X, center.Z)
            : GetTerrainStyle(Session.GetTerrain(col, row)).Height;
        return new Vector3(center.X, height, center.Z);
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
            int wrapMarginCols = GetEffectiveWrapMarginCols();
            if (enforceVisualWrapBounds &&
                (rawCol < -wrapMarginCols || rawCol >= PlanetDimensions.Width + wrapMarginCols))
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
            PlanetSceneryRoot.PlacementParentForTile(propModels, visualCol, coord.R).AddChild(crossingModel);
            return;
        }

        Color pylonBody = Color.FromHtml("#5B6068");
        Color pylonCap = Color.FromHtml("#4B949F");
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

        Color roadTop = Color.FromHtml("#A5967B");
        Color roadSide = Color.FromHtml("#786B55");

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

            int wrapMarginCols = GetEffectiveWrapMarginCols();
            foreach (int shift in wrapShifts)
            {
                int vc0 = c0 + shift;
                int vc1 = unwrappedC1 + shift;
                if ((vc0 < -wrapMarginCols && vc1 < -wrapMarginCols) ||
                    (vc0 >= PlanetDimensions.Width + wrapMarginCols && vc1 >= PlanetDimensions.Width + wrapMarginCols))
                {
                    continue;
                }

                Vector3 cFromPos = HexGridLayout.GetHexCenter(vc0, r0, PlanetHexRadius);
                Vector3 cToPos = HexGridLayout.GetHexCenter(vc1, r1, PlanetHexRadius);
                float h0 = _planetTerrainField is not null
                    ? _planetTerrainField.SampleSurfaceHeight(cFromPos.X, cFromPos.Z) + 0.022f
                    : GetTerrainStyle(Session.GetTerrain(c0, r0)).Height + 0.016f;
                float h1 = _planetTerrainField is not null
                    ? _planetTerrainField.SampleSurfaceHeight(cToPos.X, cToPos.Z) + 0.022f
                    : GetTerrainStyle(Session.GetTerrain(c1, r1)).Height + 0.016f;
                Vector3 p0 = new(cFromPos.X, h0, cFromPos.Z);
                Vector3 p1 = new(cToPos.X, h1, cToPos.Z);
                AddConformingRoadRibbon(surface, p0, p1, 0.095f, 0.016f, 0.022f, roadTop, roadSide);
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
                    GameContentCatalog.IsTerrainPassable(Session.ContentCatalog, Session.GetTerrain(nCol, nRow)) &&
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

        if (_planetTerrainField is not null)
        {
            Vector3 edgePos = HexGridLayout.GetHexCenter(coord, PlanetHexRadius) + HexGridLayout.GetEdgeMidpointOffset(direction, PlanetHexRadius);
            return _planetTerrainField.SampleSurfaceHeight(edgePos.X, edgePos.Z) + 0.025f;
        }

        (int nCol, int nRow) = neighbor.ToOffset();
        float neighborElevation = GetTerrainStyle(Session.GetTerrain(nCol, nRow)).Height;
        return ((centerElevation + neighborElevation) * 0.5f) + 0.025f;
    }

    // One shared wrap margin for terrain, fog, overlays and picking so zoomed-out seam copies never reveal
    // unexplored terrain across the full East-West period (0..Width columns on each side).
    private int GetEffectiveWrapMarginCols() => GetEffectiveWrapMarginCols(PlanetDimensions);

    private static int GetEffectiveWrapMarginCols(HexMapDimensions dimensions) =>
        PlanetWrapCoverageCalculator.ComputeEffectiveWrapMarginCols(dimensions);

    internal float GetPlanetWrapMaxOrthoSize(
        float aspectRatio,
        float worstCasePitchRadians,
        float requestedMaxOrthoSize,
        float minOrthoSize) =>
        PlanetWrapCoverageCalculator.ComputeMaxSafePlanetOrthoSize(
            PlanetDimensions,
            PlanetHexRadius,
            GetEffectiveWrapMarginCols(),
            aspectRatio,
            worstCasePitchRadians,
            requestedMaxOrthoSize,
            minOrthoSize);

    private void AddConformingRoadRibbon(
        SurfaceTool surface,
        Vector3 p0,
        Vector3 p1,
        float halfWidth,
        float thickness,
        float yOffset,
        Color roadTop,
        Color roadSide,
        int steps = 6)
    {
        if (_planetTerrainField is null)
        {
            HexMeshBuilder.AddRibbonSegment(surface, p0, p1, halfWidth, thickness, roadTop, roadSide);
            return;
        }

        Vector3 prev = new(p0.X, _planetTerrainField.SampleSurfaceHeight(p0.X, p0.Z) + yOffset, p0.Z);
        for (int s = 1; s <= steps; s++)
        {
            float t = s / (float)steps;
            float x = Mathf.Lerp(p0.X, p1.X, t);
            float z = Mathf.Lerp(p0.Z, p1.Z, t);
            Vector3 next = new(x, _planetTerrainField.SampleSurfaceHeight(x, z) + yOffset, z);
            HexMeshBuilder.AddRibbonSegment(surface, prev, next, halfWidth, thickness, roadTop, roadSide);
            prev = next;
        }
    }

    private IEnumerable<HexCoord> EnumerateWrappedPlanetCoords(HexCoord canonicalCoord)
    {
        yield return canonicalCoord;

        if (!PlanetDimensions.WrapsEastWest)
        {
            yield break;
        }

        int wrapMarginCols = GetEffectiveWrapMarginCols();
        (int col, int row) = canonicalCoord.ToOffset();
        if (col < wrapMarginCols)
        {
            yield return HexCoord.FromOffset(col + PlanetDimensions.Width, row);
        }

        if (col >= PlanetDimensions.Width - wrapMarginCols)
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
}
