using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    public bool TryResolveDrillDownTarget(
        MapScale scale,
        Camera3D camera,
        Vector2? screenPosition,
        Vector3? worldPosition,
        out HexCoord targetCoord)
    {
        ArgumentNullException.ThrowIfNull(camera);
        targetCoord = default;

        return scale switch
        {
            MapScale.Galaxy => TryResolveGalaxyDrillDownTarget(camera, screenPosition, worldPosition, out targetCoord),
            MapScale.StarSystem => TryResolveStarSystemDrillDownTarget(camera, screenPosition, worldPosition, out targetCoord),
            MapScale.Planet => TryResolvePlanetDrillDownTarget(camera, screenPosition, worldPosition, out targetCoord),
            _ => false,
        };
    }

    private bool TryResolveGalaxyDrillDownTarget(
        Camera3D camera,
        Vector2? screenPosition,
        Vector3? worldPosition,
        out HexCoord targetCoord)
    {
        targetCoord = default;
        Vector3 layerOffset = GetLayerOffset(MapScale.Galaxy);
        float layerScale = GetLayerScaleFactor(MapScale.Galaxy);

        if (screenPosition.HasValue &&
            TryPickGalaxyBodySphere(
                camera,
                screenPosition.Value,
                layerOffset,
                layerScale,
                includeJumpGates: false,
                out HexCoord sphereHit,
                ignoreFog: !_isFogEnabled))
        {
            targetCoord = sphereHit;
            return true;
        }

        HexCoord candidate;
        if (screenPosition.HasValue)
        {
            if (!TryPickSpaceHex(MapScale.Galaxy, camera, screenPosition.Value, out candidate))
            {
                return false;
            }
        }
        else if (worldPosition.HasValue)
        {
            Vector3 localPos = (worldPosition.Value - layerOffset) / layerScale;
            candidate = HexGridLayout.WorldToHex(localPos, SpaceHexRadius);
        }
        else
        {
            return false;
        }

        if (!GalaxyMap.TryResolveStarSystemAnchor(candidate, out HexCoord anchor))
        {
            return false;
        }

        if (_isFogEnabled && !IsGalaxyFootprintRevealed(anchor))
        {
            return false;
        }

        targetCoord = anchor;
        return true;
    }

    private bool IsGalaxyFootprintRevealed(HexCoord anchor)
    {
        foreach (HexCoord tile in GalaxyMap.GetStarSystemFootprint(anchor))
        {
            if (GalaxyMap.Fog.GetVisibility(tile) != VisibilityState.Unexplored)
            {
                return true;
            }
        }

        return false;
    }

    private float ResolveClosestSpaceBodyFrontT(MapScale scale, Camera3D camera, Vector2 screenPosition)
    {
        Vector3 layerOffset = GetLayerOffset(scale);
        float layerScale = GetLayerScaleFactor(scale);
        if (scale == MapScale.Galaxy &&
            TryPickGalaxyBodySphere(camera, screenPosition, layerOffset, layerScale, includeJumpGates: false, out _, out float gProj, out float gRadius, ignoreFog: !_isFogEnabled, useCoreRadii: true))
        {
            return gProj - gRadius;
        }

        if (scale == MapScale.StarSystem &&
            TryPickSpaceBodySphere(camera, screenPosition, layerOffset, layerScale, StarSystemDimensions, StarSystemMap.Fog, ResolveStarSystemPickSpec, out _, out float sProj, out float sRadius, ignoreFog: !_isFogEnabled))
        {
            return sProj - sRadius;
        }

        return float.MaxValue;
    }

    private bool TryPickGalaxyBodySphere(
        Camera3D camera,
        Vector2 screenPosition,
        Vector3 layerOffset,
        float layerScale,
        bool includeJumpGates,
        out HexCoord pickedCoord,
        bool ignoreFog = false) =>
        TryPickGalaxyBodySphere(camera, screenPosition, layerOffset, layerScale, includeJumpGates, out pickedCoord, out _, out _, ignoreFog, useCoreRadii: false);

    private bool TryPickGalaxyBodySphere(
        Camera3D camera,
        Vector2 screenPosition,
        Vector3 layerOffset,
        float layerScale,
        bool includeJumpGates,
        out HexCoord pickedCoord,
        out float bestProj,
        out float bestRadius,
        bool ignoreFog = false,
        bool useCoreRadii = false)
    {
        pickedCoord = default;
        bestProj = float.MaxValue;
        bestRadius = 0.0f;
        Vector3 rayOriginLocal = (camera.ProjectRayOrigin(screenPosition) - layerOffset) / layerScale;
        Vector3 rayDir = camera.ProjectRayNormal(screenPosition);
        if (rayDir.LengthSquared() < 1e-6f)
        {
            return false;
        }

        rayDir = rayDir.Normalized();
        float standardRadius = useCoreRadii ? 0.42f : 0.78f;
        float supergiantRadius = useCoreRadii ? 1.08f : 1.35f;
        float bestT = float.MaxValue;
        bool matched = false;
        var seenAnchors = new HashSet<HexCoord>();

        for (int row = 0; row < GalaxyDimensions.Height; row++)
        {
            for (int col = 0; col < GalaxyDimensions.Width; col++)
            {
                SpaceObjectKind obj = GalaxyMap.GetObject(col, row);
                if (obj == SpaceObjectKind.StarSystem)
                {
                    HexCoord coord = HexCoord.FromOffset(col, row);
                    HexCoord anchor = GalaxyMap.TryResolveStarSystemAnchor(coord, out HexCoord resolvedAnchor)
                        ? resolvedAnchor
                        : coord;
                    if (!seenAnchors.Add(anchor))
                    {
                        continue;
                    }

                    if (!ignoreFog && !IsGalaxyFootprintRevealed(anchor))
                    {
                        continue;
                    }

                    IReadOnlyList<HexCoord> footprint = GalaxyMap.GetStarSystemFootprint(anchor);
                    bool isMultiTile = footprint.Count > 1;
                    (float cx, float cz) = ScaleFocusCalculator.GetFootprintCenterXZ(footprint, SpaceHexRadius);
                    Vector3 centerLocal = new(cx, isMultiTile ? 0.56f : 0.38f, cz);
                    float hitRadius = isMultiTile ? supergiantRadius : standardRadius;

                    Vector3 toCenter = centerLocal - rayOriginLocal;
                    float proj = toCenter.Dot(rayDir);
                    if (proj < 0.0f)
                    {
                        continue;
                    }

                    Vector3 closest = rayOriginLocal + (rayDir * proj);
                    if (closest.DistanceSquaredTo(centerLocal) <= hitRadius * hitRadius && proj < bestT)
                    {
                        bestT = proj;
                        bestProj = proj;
                        bestRadius = hitRadius;
                        pickedCoord = anchor;
                        matched = true;
                    }
                }
                else if (includeJumpGates && obj == SpaceObjectKind.JumpGate)
                {
                    if (!ignoreFog && GalaxyMap.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                    {
                        continue;
                    }

                    Vector3 centerLocal = HexGridLayout.GetHexCenter(col, row, SpaceHexRadius, 0.22f);
                    Vector3 toCenter = centerLocal - rayOriginLocal;
                    float proj = toCenter.Dot(rayDir);
                    if (proj < 0.0f)
                    {
                        continue;
                    }

                    Vector3 closest = rayOriginLocal + (rayDir * proj);
                    if (closest.DistanceSquaredTo(centerLocal) <= standardRadius * standardRadius && proj < bestT)
                    {
                        bestT = proj;
                        bestProj = proj;
                        bestRadius = standardRadius;
                        pickedCoord = HexCoord.FromOffset(col, row);
                        matched = true;
                    }
                }
            }
        }

        return matched;
    }

    private bool TryResolveStarSystemDrillDownTarget(
        Camera3D camera,
        Vector2? screenPosition,
        Vector3? worldPosition,
        out HexCoord targetCoord)
    {
        targetCoord = default;
        Vector3 layerOffset = GetLayerOffset(MapScale.StarSystem);
        float layerScale = GetLayerScaleFactor(MapScale.StarSystem);

        if (screenPosition.HasValue &&
            TryPickSpaceBodySphere(
                camera,
                screenPosition.Value,
                layerOffset,
                layerScale,
                StarSystemDimensions,
                StarSystemMap.Fog,
                colRow => StarSystemMap.GetObject(colRow.Col, colRow.Row) switch
                {
                    SpaceObjectKind.Earth => (0.36f, 0.68f),
                    SpaceObjectKind.Planet => (0.30f, 0.68f),
                    SpaceObjectKind.Moon => (0.26f, 0.68f),
                    _ => (-1.0f, 0.0f),
                },
                out HexCoord sphereHit,
                ignoreFog: !_isFogEnabled))
        {
            targetCoord = sphereHit;
            return true;
        }

        HexCoord candidate;
        if (screenPosition.HasValue)
        {
            if (!TryPickSpaceHex(MapScale.StarSystem, camera, screenPosition.Value, out candidate))
            {
                return false;
            }
        }
        else if (worldPosition.HasValue)
        {
            Vector3 localPos = (worldPosition.Value - layerOffset) / layerScale;
            candidate = HexGridLayout.WorldToHex(localPos, SpaceHexRadius);
        }
        else
        {
            return false;
        }

        (int col, int row) = candidate.ToOffset();
        if (!StarSystemDimensions.IsOffsetInBounds(col, row))
        {
            return false;
        }

        if (_isFogEnabled && StarSystemMap.Fog.GetVisibility(col, row) == VisibilityState.Unexplored)
        {
            return false;
        }

        SpaceObjectKind obj = StarSystemMap.GetObject(col, row);
        if (obj is not (SpaceObjectKind.Earth or SpaceObjectKind.Planet or SpaceObjectKind.Moon))
        {
            return false;
        }

        targetCoord = HexCoord.FromOffset(col, row);
        return true;
    }

    private bool TryResolvePlanetDrillDownTarget(
        Camera3D camera,
        Vector2? screenPosition,
        Vector3? worldPosition,
        out HexCoord targetCoord)
    {
        targetCoord = default;
        HexCoord candidate;
        if (screenPosition.HasValue)
        {
            if (!TryPickPlanetHex(camera, screenPosition.Value, out candidate))
            {
                return false;
            }
        }
        else if (worldPosition.HasValue)
        {
            HexCoord raw = HexGridLayout.WorldToHex(worldPosition.Value, PlanetHexRadius);
            if (!TryResolveCanonicalCoord(raw, out candidate, out _, out _))
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        if (!IsUrbanSettlementTile(candidate))
        {
            return false;
        }

        targetCoord = candidate;
        return true;
    }

    private static bool TryPickSpaceBodySphere(
        Camera3D camera,
        Vector2 screenPosition,
        Vector3 layerOffset,
        float layerScale,
        HexMapDimensions dimensions,
        FogGrid fog,
        Func<(int Col, int Row), (float BodyY, float PickRadius)> bodySpecResolver,
        out HexCoord pickedCoord,
        bool ignoreFog = false) =>
        TryPickSpaceBodySphere(camera, screenPosition, layerOffset, layerScale, dimensions, fog, bodySpecResolver, out pickedCoord, out _, out _, ignoreFog);

    private static bool TryPickSpaceBodySphere(
        Camera3D camera,
        Vector2 screenPosition,
        Vector3 layerOffset,
        float layerScale,
        HexMapDimensions dimensions,
        FogGrid fog,
        Func<(int Col, int Row), (float BodyY, float PickRadius)> bodySpecResolver,
        out HexCoord pickedCoord,
        out float bestProj,
        out float bestRadius,
        bool ignoreFog = false)
    {
        pickedCoord = default;
        bestProj = float.MaxValue;
        bestRadius = 0.0f;
        Vector3 rayOriginLocal = (camera.ProjectRayOrigin(screenPosition) - layerOffset) / layerScale;
        Vector3 rayDir = camera.ProjectRayNormal(screenPosition);
        if (rayDir.LengthSquared() < 1e-6f)
        {
            return false;
        }

        rayDir = rayDir.Normalized();
        float bestT = float.MaxValue;
        bool matched = false;

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                if (!ignoreFog && fog.GetVisibility(col, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                (float bodyY, float pickRadiusLocal) = bodySpecResolver((col, row));
                if (bodyY < 0.0f || pickRadiusLocal <= 0.0f)
                {
                    continue;
                }

                Vector3 centerLocal = HexGridLayout.GetHexCenter(col, row, SpaceHexRadius, bodyY);
                Vector3 toCenter = centerLocal - rayOriginLocal;
                float proj = toCenter.Dot(rayDir);
                if (proj < 0.0f)
                {
                    continue;
                }

                Vector3 closest = rayOriginLocal + (rayDir * proj);
                float distSq = closest.DistanceSquaredTo(centerLocal);
                if (distSq <= pickRadiusLocal * pickRadiusLocal && proj < bestT)
                {
                    bestT = proj;
                    bestProj = proj;
                    bestRadius = pickRadiusLocal;
                    pickedCoord = HexCoord.FromOffset(col, row);
                    matched = true;
                }
            }
        }

        return matched;
    }
}
