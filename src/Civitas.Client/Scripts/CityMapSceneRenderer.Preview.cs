using Civitas.Core.City;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class CityMapSceneRenderer
{
    private static readonly Color PreviewRoadCyan = new(0.18f, 0.90f, 1.00f, 0.78f);
    private static readonly Color PreviewRoadFill = new(0.18f, 0.90f, 1.00f, 0.22f);
    private static readonly Color PreviewJunctionGold = new(0.98f, 0.80f, 0.22f, 0.95f);
    private static readonly Color PreviewBlockedRed = new(0.96f, 0.24f, 0.22f, 0.92f);
    private static readonly Color PreviewBlockedFill = new(0.96f, 0.24f, 0.22f, 0.24f);

    public void RefreshCityBatchPreview(
        CityMap? cityMap,
        CityRoadPreview? roadPreview,
        CityZonePreview? zonePreview,
        bool isSymbolic2DMode)
    {
        if (_batchPreviewMesh is null)
        {
            return;
        }

        if (ReferenceEquals(cityMap, _lastPreviewCityMap) &&
            ReferenceEquals(roadPreview, _lastPreviewRoad) &&
            ReferenceEquals(zonePreview, _lastPreviewZone) &&
            isSymbolic2DMode == _lastPreviewSymbolic2D)
        {
            return;
        }

        _lastPreviewCityMap = cityMap;
        _lastPreviewRoad = roadPreview;
        _lastPreviewZone = zonePreview;
        _lastPreviewSymbolic2D = isSymbolic2DMode;

        if (cityMap is null || (roadPreview is null && zonePreview is null))
        {
            if (_batchPreviewMesh.Visible)
            {
                _batchPreviewMesh.Mesh = new ArrayMesh();
                _batchPreviewMesh.Visible = false;
            }

            return;
        }

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        float fillY = isSymbolic2DMode ? GroundElevation2D + 0.022f : GroundElevation3D + 0.024f;
        float ribbonY = isSymbolic2DMode ? GroundElevation2D + 0.028f : GroundElevation3D + 0.032f;
        float ringY = isSymbolic2DMode ? GroundElevation2D + 0.036f : GroundElevation3D + 0.038f;

        if (roadPreview is not null)
        {
            RenderRoadBatchPreview(surface, cityMap, roadPreview, fillY, ribbonY, ringY);
        }
        else if (zonePreview is not null)
        {
            RenderZoneBatchPreview(surface, cityMap, zonePreview, fillY, ringY);
        }

        _batchPreviewMesh.Mesh = surface.Commit();
        _batchPreviewMesh.Visible = true;
    }

    private static void RenderRoadBatchPreview(
        SurfaceTool surface,
        CityMap cityMap,
        CityRoadPreview preview,
        float fillY,
        float ribbonY,
        float ringY)
    {
        var plannedSet = new HashSet<HexCoord>(preview.PlannedCoords);
        Color roadColor = preview.CanConfirm ? PreviewRoadCyan : PreviewBlockedRed;
        Color fillColor = preview.CanConfirm ? PreviewRoadFill : PreviewBlockedFill;
        Color ringColor = preview.CanConfirm ? SelectionCyan : PreviewBlockedRed;

        foreach (HexCoord coord in preview.PlannedCoords)
        {
            Vector3 center = HexGridLayout.GetHexCenter(coord, CityHexRadius);
            HexMeshBuilder.AddHexCap(surface, center, CityHexRadius * 0.88f, fillY, fillY + 0.006f, fillColor, fillColor);
            HexMeshBuilder.AddHexHighlightRing(surface, new Vector3(center.X, ringY, center.Z), CityHexRadius * 0.94f, CityHexRadius * 0.82f, ringY, ringColor);

            var hub = new Vector3(center.X, ribbonY, center.Z);
            HexMeshBuilder.AddHexCap(surface, hub, radius: 0.24f, ribbonY, ribbonY + 0.010f, roadColor, roadColor);

            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!cityMap.Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) ||
                    !cityMap.TryGetTile(neighbor, out CityTileState neighborTile))
                {
                    continue;
                }

                if (plannedSet.Contains(neighborTile.Coord) || neighborTile.HasRoad)
                {
                    Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, CityHexRadius);
                    HexMeshBuilder.AddRibbonSegment(
                        surface,
                        hub,
                        new Vector3(edgeMid.X, ribbonY, edgeMid.Z),
                        halfWidth: 0.18f,
                        thickness: 0.010f,
                        roadColor,
                        roadColor);

                    // Draw reciprocal stub from an existing road center to the shared edge so junctions preview seamlessly.
                    if (neighborTile.HasRoad && !plannedSet.Contains(neighborTile.Coord))
                    {
                        Vector3 neighborCenter = HexGridLayout.GetHexCenter(neighborTile.Coord, CityHexRadius);
                        var neighborHub = new Vector3(neighborCenter.X, ribbonY, neighborCenter.Z);
                        HexMeshBuilder.AddRibbonSegment(
                            surface,
                            neighborHub,
                            new Vector3(edgeMid.X, ribbonY, edgeMid.Z),
                            halfWidth: 0.18f,
                            thickness: 0.010f,
                            roadColor,
                            roadColor);
                    }
                }
            }
        }

        foreach (HexCoord existing in preview.ExistingRoadCoords)
        {
            Vector3 center = HexGridLayout.GetHexCenter(existing, CityHexRadius);
            HexMeshBuilder.AddHexHighlightRing(
                surface,
                new Vector3(center.X, ringY, center.Z),
                CityHexRadius * 0.90f,
                CityHexRadius * 0.80f,
                ringY,
                new Color(0.32f, 0.86f, 1.00f, 0.65f));
        }

        if (preview.FormsJunction)
        {
            RenderJunctionPreviewRings(surface, cityMap, preview, plannedSet, ringY + 0.004f);
        }

        RenderBlockedPreviewHexes(surface, cityMap, preview.BlockedCoords, fillY, ringY);
    }

    private static void RenderJunctionPreviewRings(
        SurfaceTool surface,
        CityMap cityMap,
        CityRoadPreview preview,
        HashSet<HexCoord> plannedSet,
        float junctionRingY)
    {
        var candidates = new HashSet<HexCoord>(preview.PlannedCoords);
        foreach (HexCoord coord in preview.PlannedCoords)
        {
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (cityMap.Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                    cityMap.TryGetTile(neighbor, out CityTileState neighborTile) &&
                    neighborTile.HasRoad)
                {
                    candidates.Add(neighborTile.Coord);
                }
            }
        }

        foreach (HexCoord candidate in candidates)
        {
            int roadDegree = 0;
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!cityMap.Dimensions.TryResolveNeighbor(candidate, dir, out HexCoord neighbor) ||
                    !cityMap.TryGetTile(neighbor, out CityTileState neighborTile))
                {
                    continue;
                }

                if (neighborTile.HasRoad || plannedSet.Contains(neighborTile.Coord))
                {
                    roadDegree++;
                }
            }

            if (roadDegree >= 3)
            {
                Vector3 center = HexGridLayout.GetHexCenter(candidate, CityHexRadius);
                HexMeshBuilder.AddHexHighlightRing(
                    surface,
                    new Vector3(center.X, junctionRingY, center.Z),
                    CityHexRadius * 0.78f,
                    CityHexRadius * 0.65f,
                    junctionRingY,
                    PreviewJunctionGold);
            }
        }
    }

    private static void RenderZoneBatchPreview(
        SurfaceTool surface,
        CityMap cityMap,
        CityZonePreview preview,
        float fillY,
        float ringY)
    {
        Color districtBase = preview.Zone switch
        {
            CityZoneKind.Residential => Residential2D,
            CityZoneKind.Commercial => Commercial2D,
            CityZoneKind.Industrial => Industrial2D,
            _ => SelectionCyan,
        };

        Color fillColor = preview.CanAfford
            ? new Color(districtBase.R, districtBase.G, districtBase.B, 0.30f)
            : PreviewBlockedFill;
        var unconnectedSet = new HashSet<HexCoord>(preview.UnconnectedCoords);

        foreach (HexCoord coord in preview.PlannedCoords)
        {
            Vector3 center = HexGridLayout.GetHexCenter(coord, CityHexRadius);
            HexMeshBuilder.AddHexCap(surface, center, CityHexRadius * 0.88f, fillY, fillY + 0.008f, fillColor, fillColor);

            Color ringColor = !preview.CanAfford
                ? PreviewBlockedRed
                : unconnectedSet.Contains(coord)
                    ? DisconnectedAmber
                    : new Color(districtBase.R, districtBase.G, districtBase.B, 0.94f);

            HexMeshBuilder.AddHexHighlightRing(
                surface,
                new Vector3(center.X, ringY, center.Z),
                CityHexRadius * 0.94f,
                CityHexRadius * 0.82f,
                ringY,
                ringColor);
        }

        RenderBlockedPreviewHexes(surface, cityMap, preview.BlockedCoords, fillY, ringY);
    }

    private static void RenderBlockedPreviewHexes(
        SurfaceTool surface,
        CityMap cityMap,
        IReadOnlyList<HexCoord> blockedCoords,
        float fillY,
        float ringY)
    {
        foreach (HexCoord coord in blockedCoords)
        {
            if (!cityMap.TryGetTile(coord, out CityTileState tile))
            {
                continue;
            }

            Vector3 center = HexGridLayout.GetHexCenter(tile.Coord, CityHexRadius);
            HexMeshBuilder.AddHexCap(surface, center, CityHexRadius * 0.84f, fillY, fillY + 0.005f, PreviewBlockedFill, PreviewBlockedFill);
            HexMeshBuilder.AddHexHighlightRing(
                surface,
                new Vector3(center.X, ringY, center.Z),
                CityHexRadius * 0.92f,
                CityHexRadius * 0.82f,
                ringY,
                PreviewBlockedRed);
        }
    }
}
