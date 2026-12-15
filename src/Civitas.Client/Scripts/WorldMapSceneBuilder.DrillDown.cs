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
            TryPickSpaceBodySphere(
                camera,
                screenPosition.Value,
                layerOffset,
                layerScale,
                GalaxyDimensions,
                GalaxyMap.Fog,
                colRow =>
                {
                    SpaceObjectKind obj = GalaxyMap.GetObject(colRow.Col, colRow.Row);
                    return obj == SpaceObjectKind.StarSystem ? 0.38f : -1.0f;
                },
                pickRadiusLocal: 0.78f,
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

        (int col, int row) = candidate.ToOffset();
        if (!GalaxyDimensions.IsOffsetInBounds(col, row))
        {
            return false;
        }

        HexCoord canonical = HexCoord.FromOffset(col, row);
        if ((_isFogEnabled && GalaxyMap.Fog.GetVisibility(col, row) == VisibilityState.Unexplored) ||
            GalaxyMap.GetObject(col, row) != SpaceObjectKind.StarSystem)
        {
            return false;
        }

        targetCoord = canonical;
        return true;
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
                    SpaceObjectKind.Earth => 0.36f,
                    SpaceObjectKind.Planet => 0.30f,
                    SpaceObjectKind.Moon => 0.26f,
                    _ => -1.0f,
                },
                pickRadiusLocal: 0.68f,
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
        Func<(int Col, int Row), float> bodyHeightResolver,
        float pickRadiusLocal,
        out HexCoord pickedCoord,
        bool ignoreFog = false)
    {
        pickedCoord = default;
        Vector3 rayOriginLocal = (camera.ProjectRayOrigin(screenPosition) - layerOffset) / layerScale;
        Vector3 rayDir = camera.ProjectRayNormal(screenPosition);
        if (rayDir.LengthSquared() < 1e-6f)
        {
            return false;
        }

        rayDir = rayDir.Normalized();
        float radiusSq = pickRadiusLocal * pickRadiusLocal;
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

                float bodyY = bodyHeightResolver((col, row));
                if (bodyY < 0.0f)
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
                if (distSq <= radiusSq && proj < bestT)
                {
                    bestT = proj;
                    pickedCoord = HexCoord.FromOffset(col, row);
                    matched = true;
                }
            }
        }

        return matched;
    }
}
