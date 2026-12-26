using Civitas.Core.Catalogs;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    private PlanetSelectionSignature? _planetSelectionSignature;

    private readonly record struct PlanetSelectionSignature(HexCoord? Coordinate, bool IsSettlerSelected, int? UnitId);

    private void RefreshPlanetSelectionVisuals(PlanetSelectionSignature selection)
    {
        if (_selectionRingMesh is null || _planetSelectionSignature == selection)
        {
            return;
        }

        PlanetaryUnitState? activeSelectedUnit = ResolvePlanetSelectionUnit(selection);
        bool tacticalNordic = _activePlanetBodyKind == PlanetBodyKind.Terrestrial && !Session.HasSpaceEraUnlocked();
        using var selectionSurface = new SurfaceTool();
        selectionSurface.Begin(Mesh.PrimitiveType.Triangles);
        AddPlanetMoveTargetRings(selectionSurface, activeSelectedUnit, tacticalNordic);
        AddPlanetSelectionRing(selectionSurface, activeSelectedUnit, selection.Coordinate, tacticalNordic);
        _selectionRingMesh.ClearSurfaces();
        selectionSurface.Commit(_selectionRingMesh);
        _planetSelectionSignature = selection;
    }

    private PlanetaryUnitState? ResolvePlanetSelectionUnit(PlanetSelectionSignature selection)
    {
        if (selection.UnitId is null && !selection.IsSettlerSelected)
        {
            return null;
        }

        PlanetaryUnitState? selected = null;
        foreach (PlanetaryUnitState unit in Session.Units)
        {
            if (!unit.IsAlive ||
                (!_activePlanetBodyKind.SupportsTerrestrialSettler() && unit.Spec.Domain != UnitDomain.Air) ||
                !string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                continue;
            }

            if (selection.UnitId == unit.Id)
            {
                return unit;
            }

            if (selection.UnitId is null && unit.Kind == UnitKind.Settler && unit.Position == Session.Settler.Position)
            {
                selected = unit;
            }
        }

        return selected;
    }

    private void AddPlanetMoveTargetRings(SurfaceTool selectionSurface, PlanetaryUnitState? activeSelectedUnit, bool tacticalNordic)
    {
        if (activeSelectedUnit is not null && activeSelectedUnit.MovementPoints > 0)
        {
            Color validMoveColor = tacticalNordic
                ? new Color(0.36f, 0.72f, 0.82f, 0.28f)
                : new Color(0.26f, 0.74f, 0.82f, 0.52f);
            float outerMoveScale = tacticalNordic ? 0.935f : 0.90f;
            float innerMoveScale = tacticalNordic ? 0.912f : 0.83f;
            foreach (HexCoord moveTarget in Session.GetValidMoveTargets(activeSelectedUnit.Id))
            {
                foreach (HexCoord visualTarget in EnumerateWrappedPlanetCoords(moveTarget))
                {
                    Vector3 targetPos = GetActiveTileTopPosition(visualTarget);
                    if (!_isSymbolic2DMode && _planetTerrainField is not null)
                    {
                        ContinuousTerrainMeshBuilder.AddConformingHexHighlightRing(
                            selectionSurface,
                            targetPos,
                            PlanetHexRadius * outerMoveScale,
                            PlanetHexRadius * innerMoveScale,
                            validMoveColor,
                            _planetTerrainField.SampleSurfaceHeight,
                            yOffset: tacticalNordic ? 0.018f : 0.024f);
                    }
                    else
                    {
                        HexMeshBuilder.AddHexHighlightRing(
                            selectionSurface,
                            targetPos,
                            PlanetHexRadius * outerMoveScale,
                            PlanetHexRadius * innerMoveScale,
                            targetPos.Y + 0.022f,
                            validMoveColor);
                    }
                }
            }
        }
    }

    private void AddPlanetSelectionRing(SurfaceTool selectionSurface, PlanetaryUnitState? activeSelectedUnit, HexCoord? selectedCoord, bool tacticalNordic)
    {
        if (activeSelectedUnit is not null)
        {
            Color brightUnitRing = tacticalNordic
                ? new Color(0.92f, 0.78f, 0.42f, 0.72f)
                : new Color(0.32f, 0.84f, 0.82f, 0.95f);
            float outerRingScale = tacticalNordic ? 0.965f : 0.98f;
            float innerRingScale = tacticalNordic ? 0.930f : 0.87f;

            foreach (HexCoord visualSel in EnumerateWrappedPlanetCoords(activeSelectedUnit.Position))
            {
                Vector3 selPos = GetActiveTileTopPosition(visualSel);
                if (!_isSymbolic2DMode && _planetTerrainField is not null)
                {
                    ContinuousTerrainMeshBuilder.AddConformingHexHighlightRing(
                        selectionSurface,
                        selPos,
                        PlanetHexRadius * outerRingScale,
                        PlanetHexRadius * innerRingScale,
                        brightUnitRing,
                        _planetTerrainField.SampleSurfaceHeight,
                        yOffset: tacticalNordic ? 0.022f : 0.034f);
                }
                else
                {
                    HexMeshBuilder.AddHexHighlightRing(
                        selectionSurface,
                        selPos,
                        PlanetHexRadius * outerRingScale,
                        PlanetHexRadius * innerRingScale,
                        selPos.Y + 0.034f,
                        brightUnitRing);
                }

                if (!tacticalNordic)
                {
                    var innerUnitRing = new Color(0.56f, 0.88f, 0.88f, 0.90f);
                    HexMeshBuilder.AddFlatRing(
                        selectionSurface,
                        selPos,
                        innerRadius: 0.45f,
                        outerRadius: 0.56f,
                        selPos.Y + 0.034f,
                        segments: 24,
                        innerUnitRing);
                }
            }
        }
        else if (selectedCoord.HasValue)
        {
            (int sCol, int sRow) = selectedCoord.Value.ToOffset();
            if (PlanetDimensions.IsOffsetInBounds(sCol, sRow))
            {
                Color selColor = tacticalNordic
                    ? new Color(0.86f, 0.80f, 0.62f, 0.56f)
                    : new Color(0.56f, 0.84f, 0.88f, 0.68f);
                float outerSelScale = tacticalNordic ? 0.955f : 0.95f;
                float innerSelScale = tacticalNordic ? 0.928f : 0.90f;
                foreach (HexCoord visualSel in EnumerateWrappedPlanetCoords(selectedCoord.Value))
                {
                    Vector3 selPos = GetActiveTileTopPosition(visualSel);
                    if (!_isSymbolic2DMode && _planetTerrainField is not null)
                    {
                        ContinuousTerrainMeshBuilder.AddConformingHexHighlightRing(
                            selectionSurface,
                            selPos,
                            PlanetHexRadius * outerSelScale,
                            PlanetHexRadius * innerSelScale,
                            selColor,
                            _planetTerrainField.SampleSurfaceHeight,
                            yOffset: tacticalNordic ? 0.020f : 0.030f);
                    }
                    else
                    {
                        HexMeshBuilder.AddHexHighlightRing(
                            selectionSurface,
                            selPos,
                            PlanetHexRadius * outerSelScale,
                            PlanetHexRadius * innerSelScale,
                            selPos.Y + 0.030f,
                            selColor);
                    }
                }
            }
        }
    }
}
