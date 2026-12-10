using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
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

        if (!_isSymbolic2DMode && _planetTerrainField is not null)
        {
            return TryPickContinuousPlanetHex(rayOrigin, rayDir, out pickedCoord);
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

        float cloudPlaneY = _isSymbolic2DMode ? 0.85f : 1.95f;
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

    private bool TryPickContinuousPlanetHex(Vector3 rayOrigin, Vector3 rayDir, out HexCoord pickedCoord)
    {
        pickedCoord = default;
        if (_planetTerrainField is null)
        {
            return false;
        }

        if (rayDir.Y >= -0.0001f)
        {
            return false;
        }

        const float cloudPlaneY = 1.95f;
        bool hasFogHit = false;
        float tFogHit = float.MaxValue;
        HexCoord fogCanonical = default;

        if (_isFogEnabled)
        {
            float tCloud = (cloudPlaneY - rayOrigin.Y) / rayDir.Y;
            if (tCloud >= 0.0f)
            {
                Vector3 hitCloud = rayOrigin + (rayDir * tCloud);
                HexCoord cloudCandidate = HexGridLayout.WorldToHex(hitCloud, PlanetHexRadius);
                if (TryResolveCanonicalCoord(cloudCandidate, out HexCoord resolvedFog, out int fCol, out int fRow, enforceVisualWrapBounds: true) &&
                    GetVisualVisibility(Session.Fog, fCol, fRow) == VisibilityState.Unexplored)
                {
                    hasFogHit = true;
                    tFogHit = tCloud;
                    fogCanonical = resolvedFog;
                }
            }
        }

        float tStart = MathF.Max(0.0f, (2.75f - rayOrigin.Y) / rayDir.Y);
        float tEnd = (-0.25f - rayOrigin.Y) / rayDir.Y;
        if (tEnd <= tStart)
        {
            if (hasFogHit)
            {
                pickedCoord = fogCanonical;
                return true;
            }

            return false;
        }

        const int steps = 72;
        float dt = (tEnd - tStart) / steps;
        float tPrev = tStart;
        bool hitFound = false;
        float tHit = tEnd;

        for (int i = 1; i <= steps; i++)
        {
            float tCurr = tStart + (i * dt);
            Vector3 p = rayOrigin + (rayDir * tCurr);
            float surfaceY = _planetTerrainField.SampleSurfaceHeight(p.X, p.Z);
            if (p.Y <= surfaceY)
            {
                float lo = tPrev;
                float hi = tCurr;
                for (int b = 0; b < 6; b++)
                {
                    float mid = (lo + hi) * 0.5f;
                    Vector3 pm = rayOrigin + (rayDir * mid);
                    if (pm.Y <= _planetTerrainField.SampleSurfaceHeight(pm.X, pm.Z))
                    {
                        hi = mid;
                    }
                    else
                    {
                        lo = mid;
                    }
                }

                tHit = hi;
                hitFound = true;
                break;
            }

            tPrev = tCurr;
        }

        if (hitFound)
        {
            Vector3 hitWorld = rayOrigin + (rayDir * tHit);
            HexCoord rawCandidate = HexGridLayout.WorldToHex(hitWorld, PlanetHexRadius);
            if (TryResolveCanonicalCoord(rawCandidate, out HexCoord terrainCanonical, out int tCol, out int tRow, enforceVisualWrapBounds: true))
            {
                bool terrainIsUnexplored = _isFogEnabled && GetVisualVisibility(Session.Fog, tCol, tRow) == VisibilityState.Unexplored;
                if (hasFogHit && (terrainIsUnexplored || tFogHit < tHit))
                {
                    pickedCoord = fogCanonical;
                    return true;
                }

                pickedCoord = terrainCanonical;
                return true;
            }
        }

        if (hasFogHit)
        {
            pickedCoord = fogCanonical;
            return true;
        }

        return false;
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
