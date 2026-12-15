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
        if (rayDir.Y >= -0.0001f)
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

        foreach (HexCoord candidate in candidateSet)
        {
            if (!TryResolveCanonicalCoord(candidate, out HexCoord canonical, out int cCol, out int cRow, enforceVisualWrapBounds: true))
            {
                continue;
            }

            VisibilityState vis = GetVisualVisibility(Session.Fog, cCol, cRow);
            if (_isFogEnabled && vis == VisibilityState.Unexplored)
            {
                continue;
            }

            float topY = _isSymbolic2DMode
                ? 0.04f
                : GetTerrainStyle(Session.GetTerrain(cCol, cRow)).Height;

            Vector3 center = HexGridLayout.GetHexCenter(candidate, PlanetHexRadius);
            var innerCenter = new Vector3(center.X, topY, center.Z);

            for (int i = 0; i < 6; i++)
            {
                Vector3 outer0 = HexGridLayout.GetCornerOffset(i, PlanetHexRadius);
                Vector3 outer1 = HexGridLayout.GetCornerOffset((i + 1) % 6, PlanetHexRadius);

                var o0 = new Vector3(center.X + outer0.X, topY, center.Z + outer0.Z);
                var o1 = new Vector3(center.X + outer1.X, topY, center.Z + outer1.Z);

                UpdateNearestHit(rayOrigin, rayDir, innerCenter, o0, o1, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                if (!_isSymbolic2DMode && topY > 0.02f)
                {
                    var b0 = new Vector3(center.X + outer0.X, 0.0f, center.Z + outer0.Z);
                    var b1 = new Vector3(center.X + outer1.X, 0.0f, center.Z + outer1.Z);
                    UpdateNearestHit(rayOrigin, rayDir, o1, o0, b0, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                    UpdateNearestHit(rayOrigin, rayDir, o1, b0, b1, canonical, ref bestRayT, ref bestCoord, ref matchedTile);
                }
            }
        }

        if (_isFogEnabled &&
            TryPickUnexploredFogSurface(
                rayOrigin,
                rayDir,
                isFlat2D: _isSymbolic2DMode,
                out bool hasOpaqueFogHit,
                out float tOpaqueFogHit,
                out HexCoord opaqueFogCanonical,
                out bool hasAnyFogHit,
                out float tAnyFogHit,
                out HexCoord anyFogCanonical))
        {
            if (_isSymbolic2DMode)
            {
                if (hasAnyFogHit && (!matchedTile || tAnyFogHit < bestRayT))
                {
                    pickedCoord = anyFogCanonical;
                    return true;
                }
            }
            else if (hasOpaqueFogHit && (!matchedTile || tOpaqueFogHit < bestRayT))
            {
                pickedCoord = opaqueFogCanonical;
                return true;
            }
            else if (!matchedTile && hasAnyFogHit)
            {
                pickedCoord = anyFogCanonical;
                return true;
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

        bool hasOpaqueFogHit = false;
        float tOpaqueFogHit = float.MaxValue;
        HexCoord opaqueFogCanonical = default;
        bool hasAnyFogHit = false;
        float tAnyFogHit = float.MaxValue;
        HexCoord anyFogCanonical = default;
        if (_isFogEnabled)
        {
            TryPickUnexploredFogSurface(
                rayOrigin,
                rayDir,
                isFlat2D: false,
                out hasOpaqueFogHit,
                out tOpaqueFogHit,
                out opaqueFogCanonical,
                out hasAnyFogHit,
                out tAnyFogHit,
                out anyFogCanonical);
        }

        float tStart = MathF.Max(0.0f, (HexMeshBuilder.UnexploredFogDeckY + 1.25f - rayOrigin.Y) / rayDir.Y);
        float tEnd = (-0.25f - rayOrigin.Y) / rayDir.Y;
        if (tEnd <= tStart)
        {
            if (hasOpaqueFogHit)
            {
                pickedCoord = opaqueFogCanonical;
                return true;
            }

            if (hasAnyFogHit)
            {
                pickedCoord = anyFogCanonical;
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
                if (hasOpaqueFogHit && tOpaqueFogHit < tHit)
                {
                    pickedCoord = opaqueFogCanonical;
                    return true;
                }

                if (terrainIsUnexplored && hasAnyFogHit)
                {
                    pickedCoord = tAnyFogHit < tHit ? anyFogCanonical : terrainCanonical;
                    return true;
                }

                pickedCoord = terrainCanonical;
                return true;
            }
        }

        if (hasOpaqueFogHit)
        {
            pickedCoord = opaqueFogCanonical;
            return true;
        }

        if (hasAnyFogHit)
        {
            pickedCoord = anyFogCanonical;
            return true;
        }

        return false;
    }

    private bool TryPickUnexploredFogSurface(
        Vector3 rayOrigin,
        Vector3 rayDir,
        bool isFlat2D,
        out bool hasOpaqueFogHit,
        out float tOpaqueFogHit,
        out HexCoord opaqueFogCanonical,
        out bool hasAnyFogHit,
        out float tAnyFogHit,
        out HexCoord anyFogCanonical)
    {
        const float OpaqueUnexploredMaskThreshold = 0.88f;
        hasOpaqueFogHit = false;
        tOpaqueFogHit = float.MaxValue;
        opaqueFogCanonical = default;
        hasAnyFogHit = false;
        tAnyFogHit = float.MaxValue;
        anyFogCanonical = default;

        float baseDeckY = isFlat2D ? HexMeshBuilder.Symbolic2DFogDeckY : HexMeshBuilder.UnexploredFogDeckY;
        var fogCandidates = new List<HexCoord>(32);
        float tFogDeck = (baseDeckY - rayOrigin.Y) / rayDir.Y;
        if (tFogDeck >= 0.0f)
        {
            AddCandidateNeighborhood(fogCandidates, HexGridLayout.WorldToHex(rayOrigin + (rayDir * tFogDeck), PlanetHexRadius));
        }

        if (!isFlat2D)
        {
            float tFogLow = (MathF.Max(0.5f, baseDeckY * 0.5f) - rayOrigin.Y) / rayDir.Y;
            if (tFogLow >= 0.0f)
            {
                AddCandidateNeighborhood(fogCandidates, HexGridLayout.WorldToHex(rayOrigin + (rayDir * tFogLow), PlanetHexRadius));
            }

            float tFogHigh = MathF.Max(0.0f, (baseDeckY + 1.0f - rayOrigin.Y) / rayDir.Y);
            AddCandidateNeighborhood(fogCandidates, HexGridLayout.WorldToHex(rayOrigin + (rayDir * tFogHigh), PlanetHexRadius));
        }

        Span<float> cornerY = stackalloc float[6];
        Span<float> cornerUnexp = stackalloc float[6];
        foreach (HexCoord candidate in fogCandidates)
        {
            if (!TryResolveCanonicalCoord(candidate, out HexCoord resolvedSelf, out int fCol, out int fRow, enforceVisualWrapBounds: true) ||
                GetVisualVisibility(Session.Fog, fCol, fRow) != VisibilityState.Unexplored)
            {
                continue;
            }

            float selfFogY = SampleFogMistNodeHeight(candidate, isFlat2D, out _);
            Vector3 center = HexGridLayout.GetHexCenter(candidate, PlanetHexRadius, selfFogY);

            for (int k = 0; k < 6; k++)
            {
                if (isFlat2D)
                {
                    cornerY[k] = HexMeshBuilder.Symbolic2DFogDeckY;
                    cornerUnexp[k] = 1.0f;
                    continue;
                }

                int prevIdx = (k + 5) % 6;
                HexCoord prevNeighbor = candidate.Neighbor((HexDirection)prevIdx);
                HexCoord nextNeighbor = candidate.Neighbor((HexDirection)k);
                float hPrev = SampleFogMistNodeHeight(prevNeighbor, isFlat2D: false, out bool prevUnexp);
                float hNext = SampleFogMistNodeHeight(nextNeighbor, isFlat2D: false, out bool nextUnexp);
                cornerUnexp[k] = (1 + (prevUnexp ? 1 : 0) + (nextUnexp ? 1 : 0)) / 3.0f;

                Vector3 off = HexGridLayout.GetCornerOffset(k, PlanetHexRadius);
                float avgCornerH = _planetTerrainField is not null
                    ? _planetTerrainField.SampleSurfaceHeight(center.X + off.X, center.Z + off.Z) + 0.24f
                    : (selfFogY + hPrev + hNext) / 3.0f;
                float maxUnexpH = MathF.Max(selfFogY, MathF.Max(hPrev, hNext));
                cornerY[k] = MathF.Max(avgCornerH, maxUnexpH);
            }

            for (int i = 0; i < 6; i++)
            {
                int nextIdx = (i + 1) % 6;
                Vector3 off0 = HexGridLayout.GetCornerOffset(i, PlanetHexRadius);
                Vector3 off1 = HexGridLayout.GetCornerOffset(nextIdx, PlanetHexRadius);
                var v0 = new Vector3(center.X + off0.X, cornerY[i], center.Z + off0.Z);
                var v1 = new Vector3(center.X + off1.X, cornerY[nextIdx], center.Z + off1.Z);
                Variant hit = Geometry3D.RayIntersectsTriangle(rayOrigin, rayDir, center, v0, v1);
                if (hit.VariantType != Variant.Type.Vector3)
                {
                    continue;
                }

                Vector3 hitPoint = hit.AsVector3();
                float t = (hitPoint - rayOrigin).Dot(rayDir);
                if (t < 0.0f)
                {
                    continue;
                }

                if (t < tAnyFogHit)
                {
                    hasAnyFogHit = true;
                    tAnyFogHit = t;
                    anyFogCanonical = resolvedSelf;
                }

                if (isFlat2D)
                {
                    continue;
                }

                (float w0, float w1, float w2) = ComputeBarycentricWeights(hitPoint, center, v0, v1);
                float hitUnexp = w0 + (w1 * cornerUnexp[i]) + (w2 * cornerUnexp[nextIdx]);
                if (hitUnexp >= OpaqueUnexploredMaskThreshold && t < tOpaqueFogHit)
                {
                    hasOpaqueFogHit = true;
                    tOpaqueFogHit = t;
                    opaqueFogCanonical = resolvedSelf;
                }
            }
        }

        return hasAnyFogHit;
    }

    private float SampleFogMistNodeHeight(HexCoord coord, bool isFlat2D, out bool isUnexplored)
    {
        if (isFlat2D)
        {
            isUnexplored = true;
            return HexMeshBuilder.Symbolic2DFogDeckY;
        }

        (int rawCol, int rawRow) = coord.ToOffset();
        if (rawRow < 0 || rawRow >= PlanetDimensions.Height)
        {
            isUnexplored = true;
            return HexMeshBuilder.UnexploredFogDeckY;
        }

        int canonCol = PlanetDimensions.WrapsEastWest
            ? PlanetDimensions.WrapOffsetColumn(rawCol)
            : rawCol;
        if (!PlanetDimensions.IsOffsetInBounds(canonCol, rawRow))
        {
            isUnexplored = true;
            return HexMeshBuilder.UnexploredFogDeckY;
        }

        VisibilityState vis = GetVisualVisibility(Session.Fog, canonCol, rawRow);
        isUnexplored = vis == VisibilityState.Unexplored;
        float baseH = _planetTerrainField is not null
            ? _planetTerrainField.SampleTilePeakHeight(canonCol, rawRow)
            : GetTerrainStyle(Session.GetTerrain(canonCol, rawRow)).Height;
        return isUnexplored
            ? HexMeshBuilder.ComputeUnexploredFogSurfaceY(baseH)
            : baseH + 0.22f;
    }

    private static (float W0, float W1, float W2) ComputeBarycentricWeights(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 v0 = b - a;
        Vector3 v1 = c - a;
        Vector3 v2 = p - a;
        float d00 = v0.Dot(v0);
        float d01 = v0.Dot(v1);
        float d11 = v1.Dot(v1);
        float d20 = v2.Dot(v0);
        float d21 = v2.Dot(v1);
        float denom = (d00 * d11) - (d01 * d01);
        if (MathF.Abs(denom) <= 1e-6f)
        {
            return (1.0f, 0.0f, 0.0f);
        }

        float w1 = Math.Clamp(((d11 * d20) - (d01 * d21)) / denom, 0.0f, 1.0f);
        float w2 = Math.Clamp(((d00 * d21) - (d01 * d20)) / denom, 0.0f, 1.0f);
        float w0 = Math.Clamp(1.0f - w1 - w2, 0.0f, 1.0f);
        return (w0, w1, w2);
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
