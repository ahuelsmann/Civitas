using Civitas.Application.Presentation;
using Civitas.Application.UndoRedo;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private void UpdateMovePathDragPreview(Vector2 screenPosition, bool forceRecompute = false)
    {
        MapScale activeScale = _cameraRig.ActiveScale;
        if (activeScale == MapScale.Planet)
        {
            PlanetaryUnitState? planetUnit = ResolveSelectedPlanetUnit();
            if (planetUnit is null)
            {
                ResetDragPreviewState();
                return;
            }

            if (_sceneBuilder.TryPickPlanetHex(_cameraRig.Camera, screenPosition, out HexCoord hoveredCoord))
            {
                int currentMp = planetUnit.MovementPoints;
                HexCoord currentStart = planetUnit.Position;
                if (forceRecompute ||
                    _dragHoveredCoord != hoveredCoord ||
                    _dragPreviewMovementPoints != currentMp ||
                    _dragPreviewStartCoord != currentStart)
                {
                    _dragHoveredCoord = hoveredCoord;
                    _dragPreviewMovementPoints = currentMp;
                    _dragPreviewStartCoord = currentStart;
                    _sceneBuilder.UpdateUnitPathPreview(planetUnit.Id, hoveredCoord, out _dragPreviewPath);
                }
            }
            else if (_dragHoveredCoord.HasValue)
            {
                ResetDragPreviewState();
            }

            return;
        }

        SpaceUnitState? selectedUnit = ResolveSelectedSpaceUnit(activeScale);
        if (selectedUnit is null)
        {
            ResetDragPreviewState();
            return;
        }

        if (_sceneBuilder.TryPickSpaceHex(activeScale, _cameraRig.Camera, screenPosition, out HexCoord spaceHovered))
        {
            int currentMp = selectedUnit.MovementPoints;
            HexCoord currentStart = selectedUnit.Position;
            if (forceRecompute ||
                _dragHoveredCoord != spaceHovered ||
                _dragPreviewMovementPoints != currentMp ||
                _dragPreviewStartCoord != currentStart)
            {
                _dragHoveredCoord = spaceHovered;
                _dragPreviewMovementPoints = currentMp;
                _dragPreviewStartCoord = currentStart;
                _sceneBuilder.UpdateSpacePathPreview(activeScale, selectedUnit.Id, spaceHovered, out _dragPreviewPath);
            }
        }
        else if (_dragHoveredCoord.HasValue)
        {
            ResetDragPreviewState();
        }
    }

    private void CommitOrCancelMovePathDrag(Vector2 screenPosition)
    {
        UpdateMovePathDragPreview(screenPosition, forceRecompute: true);
        MapScale activeScale = _cameraRig.ActiveScale;

        if (_dragPreviewPath.IsReachable && _dragPreviewPath.Steps.Count > 0)
        {
            if (activeScale == MapScale.Planet && ResolveSelectedPlanetUnit() is { } selectedUnit)
            {
                var passablePrefix = new List<HexCoord>(_dragPreviewPath.Steps.Count);
                UnitDomain domain = selectedUnit.Spec.Domain;
                int remainingMp = selectedUnit.MovementPoints;
                bool strideReady = domain == UnitDomain.Land && selectedUnit.HasRoadStrideBonus;
                foreach (HexCoord step in _dragPreviewPath.Steps)
                {
                    TerrainKind stepTerrain = _sceneBuilder.Session.GetTerrain(step);
                    if (!GameContentCatalog.IsTerrainPassableForUnit(_sceneBuilder.Session.ContentCatalog, domain, stepTerrain) ||
                        !_sceneBuilder.Session.CanUnitCrossBorder(selectedUnit, step))
                    {
                        break;
                    }

                    bool isRoad = domain == UnitDomain.Land && _sceneBuilder.Session.RoadTiles.Contains(step);
                    int rawCost = GameContentCatalog.GetTerrainMovementCostForUnit(_sceneBuilder.Session.ContentCatalog, domain, stepTerrain);
                    int stepCost;
                    if (isRoad && strideReady)
                    {
                        stepCost = 0;
                        strideReady = false;
                    }
                    else if (isRoad)
                    {
                        stepCost = rawCost;
                        strideReady = true;
                    }
                    else
                    {
                        stepCost = rawCost;
                        strideReady = false;
                    }

                    if (remainingMp < stepCost)
                    {
                        break;
                    }

                    passablePrefix.Add(step);
                    remainingMp -= stepCost;
                }

                if (passablePrefix.Count > 0)
                {
                    _ = ExecuteUndoableCommand(
                        new MoveUnitCommand(_sceneBuilder.Session, selectedUnit.Id, passablePrefix),
                        () =>
                        {
                            _selectedCoord = selectedUnit.Position;
                            _isSettlerSelected = selectedUnit.Kind == UnitKind.Settler && selectedUnit.IsAlive;
                            _unitActionStatusMessage = null;
                        });
                }
            }
            else if (ResolveSelectedSpaceUnit(activeScale) is { } spaceUnit)
            {
                HexMapDimensions dims = activeScale == MapScale.StarSystem
                    ? _sceneBuilder.StarSystemDimensions
                    : _sceneBuilder.GalaxyDimensions;

                var passablePrefix = new List<HexCoord>(_dragPreviewPath.Steps.Count);
                int remainingMp = spaceUnit.MovementPoints;
                foreach (HexCoord step in _dragPreviewPath.Steps)
                {
                    (int sCol, int sRow) = step.ToOffset();
                    if (remainingMp < 1 || !dims.IsOffsetInBounds(sCol, sRow))
                    {
                        break;
                    }

                    SpaceObjectKind obj = activeScale == MapScale.StarSystem
                        ? _sceneBuilder.StarSystemMap.GetObject(sCol, sRow)
                        : _sceneBuilder.GalaxyMap.GetObject(sCol, sRow);
                    if (!obj.IsPassableBySpaceUnit())
                    {
                        break;
                    }

                    passablePrefix.Add(step);
                    remainingMp--;
                }

                bool moved = passablePrefix.Count > 0 && (activeScale == MapScale.StarSystem
                    ? _sceneBuilder.StarSystemSession.TryMoveUnitAlongPath(spaceUnit.Id, passablePrefix)
                    : _sceneBuilder.GalaxySession.TryMoveUnitAlongPath(spaceUnit.Id, passablePrefix));

                if (moved && ResolveSelectedSpaceUnit(activeScale) is { } updated)
                {
                    PlayUnitMoveCue();
                    _compositionRoot.UndoRedoService.Clear("space_action");
                    LogLiveTelemetryEvent("unit_moved", $"{spaceUnit.Kind}#{spaceUnit.Id} -> ({updated.Position.Q},{updated.Position.R}) mp={updated.MovementPoints}");
                    if (activeScale == MapScale.StarSystem)
                    {
                        _starSystemSelectedCoord = updated.Position;
                    }
                    else if (activeScale == MapScale.Galaxy)
                    {
                        _galaxySelectedCoord = updated.Position;
                    }
                }
            }
        }

        CancelMovePathDrag();
        RefreshHudAndWorld();
    }

    private void ResetDragPreviewState()
    {
        _dragHoveredCoord = null;
        _dragPreviewMovementPoints = -1;
        _dragPreviewPath = HexPathResult.Unreachable;
        _sceneBuilder.ClearPathPreview();
        _sceneBuilder.ClearSpacePathPreview();
    }

    private void CancelMovePathDrag()
    {
        _isDraggingMovePath = false;
        ResetDragPreviewState();
    }
}
