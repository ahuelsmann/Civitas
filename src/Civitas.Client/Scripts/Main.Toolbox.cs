#if DEBUG
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Application.UndoRedo;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private void ToggleFigureToolboxFromAction()
    {
        _compositionRoot.DeveloperToolsPolicy.TryExecute(
            DeveloperToolAction.ToggleFigureToolbox,
            () =>
            {
                if (_cameraRig.ActiveScale == MapScale.City || _hud.IsLedgerOpen || _pauseMenu.IsOpen)
                {
                    return;
                }

                _figureToolbox.SetAvailable(true, _cameraRig.ActiveScale);
                SyncOverlayDockLayouts();
                _figureToolbox.Toggle();
                SyncOverlayDockLayouts();
            });
    }

    private void OnToolboxDragStarted(FigureToolboxEntry entry)
    {
        _ = entry;
        CancelMovePathDrag();
        _hasPendingLeftClick = false;
        _pendingLeftDoubleClick = false;
        _pendingAttackUnitId = null;
    }

    private void OnToolboxDragMoved(FigureToolboxEntry entry, Vector2 screenPosition)
    {
        bool valid = EvaluateToolboxDropTarget(
            entry,
            screenPosition,
            out HexCoord? hoveredCoord,
            out ToolboxDropHighlightState highlightState,
            out string feedbackText);

        _ = valid;
        if (_cameraRig.ActiveScale is MapScale.StarSystem or MapScale.Galaxy)
        {
            _sceneBuilder.UpdateSpaceToolboxDropPreview(_cameraRig.ActiveScale, hoveredCoord, highlightState);
        }
        else
        {
            _sceneBuilder.UpdateToolboxDropPreview(hoveredCoord, highlightState);
        }

        _figureToolbox.UpdateDragGhostFeedback(screenPosition, highlightState, feedbackText);
    }

    private void OnToolboxDragEnded(FigureToolboxEntry entry, Vector2 screenPosition)
    {
        bool valid = EvaluateToolboxDropTarget(
            entry,
            screenPosition,
            out HexCoord? hoveredCoord,
            out _,
            out _);

        _sceneBuilder.ClearToolboxDropPreview();
        _sceneBuilder.ClearSpacePathPreview();
        if (!valid || hoveredCoord is not { } targetCoord)
        {
            return;
        }

        ILocalizationService loc = _compositionRoot.LocalizationService;
        string figureName = loc.Get(entry.LocalizationNameKey);
        (int col, int row) = targetCoord.ToOffset();

        if (entry.SpaceUnitKind is { } spaceKind &&
            _cameraRig.ActiveScale is MapScale.StarSystem or MapScale.Galaxy)
        {
            if (_sceneBuilder.PlaceOrReplaceToolboxSpaceUnit(_cameraRig.ActiveScale, targetCoord, spaceKind, out SpaceUnitState? placedSpaceUnit) &&
                placedSpaceUnit is not null)
            {
                _compositionRoot.UndoRedoService.Clear("space_toolbox");
                _selectedSpaceUnitId = placedSpaceUnit.Id;
                if (_cameraRig.ActiveScale == MapScale.StarSystem)
                {
                    _starSystemSelectedCoord = placedSpaceUnit.Position;
                }
                else
                {
                    _galaxySelectedCoord = placedSpaceUnit.Position;
                }

                RefreshHudAndWorld();
            }

            return;
        }

        bool willReplace = _sceneBuilder.TryDescribeOccupyingFigureAt(targetCoord, out string? replacedLabel);
        string actionKey = willReplace ? "undo.action.toolbox_replace" : "undo.action.toolbox_place";

        if (entry.UnitKind is { } unitKind)
        {
            PlanetaryUnitState? placedUnit = null;
            var command = new ToolboxPlanetActionCommand(
                _sceneBuilder.Session,
                () => _sceneBuilder.PlaceOrReplaceToolboxUnit(targetCoord, unitKind, out placedUnit, out _, out _),
                _sceneBuilder.CaptureShowcaseFiguresForActiveSession,
                entries => _sceneBuilder.RestoreShowcaseFiguresForActiveSession(entries),
                actionKey,
                unitKind);

            if (ExecuteUndoableCommand(
                    command,
                    () =>
                    {
                        if (placedUnit is not null)
                        {
                            _selectedCoord = placedUnit.Position;
                            _selectedPlanetUnitId = placedUnit.Id;
                            _isSettlerSelected = placedUnit.Kind == UnitKind.Settler;
                            _pendingAttackUnitId = null;
                            _unitActionStatusMessage = FormatToolboxPlacementMessage(loc, figureName, replacedLabel, col, row);
                        }
                    }))
            {
                RefreshHudAndWorld();
            }

            return;
        }

        if (entry.ShowcaseKind is { } showcaseKind &&
            _sceneBuilder.TryResolvePlanetCoord(targetCoord, out HexCoord canonicalCoord))
        {
            var command = new ToolboxPlanetActionCommand(
                _sceneBuilder.Session,
                () => _sceneBuilder.PlaceOrReplaceShowcaseFigure(canonicalCoord, showcaseKind, out _, out _),
                _sceneBuilder.CaptureShowcaseFiguresForActiveSession,
                entries => _sceneBuilder.RestoreShowcaseFiguresForActiveSession(entries),
                actionKey,
                new LocalizedKeyArg(FigureToolboxCatalog.GetShowcaseNameKey(showcaseKind)));

            if (ExecuteUndoableCommand(
                    command,
                    () =>
                    {
                        _selectedCoord = canonicalCoord;
                        _selectedPlanetUnitId = null;
                        _isSettlerSelected = false;
                        _pendingAttackUnitId = null;
                        _unitActionStatusMessage = FormatToolboxPlacementMessage(loc, figureName, replacedLabel, col, row);
                    }))
            {
                RefreshHudAndWorld();
            }
        }
    }

    private void OnToolboxDragCancelled()
    {
        _sceneBuilder.ClearToolboxDropPreview();
        _sceneBuilder.ClearSpacePathPreview();
    }

    private bool EvaluateToolboxDropTarget(
        FigureToolboxEntry entry,
        Vector2 screenPosition,
        out HexCoord? hoveredCoord,
        out ToolboxDropHighlightState highlightState,
        out string feedbackText)
    {
        ILocalizationService loc = _compositionRoot.LocalizationService;
        hoveredCoord = null;

        if (_cameraRig.ActiveScale == MapScale.City ||
            _hud.IsLedgerOpen ||
            _pauseMenu.IsOpen ||
            _figureToolbox.ContainsPoint(screenPosition) ||
            _developerTools.ContainsPoint(screenPosition) ||
            _spaceHud.ContainsPoint(screenPosition) ||
            _hud.IsPointOverBlockingHud(screenPosition))
        {
            highlightState = ToolboxDropHighlightState.None;
            feedbackText = loc.Get("toolbox.drag.cancel");
            return false;
        }

        if (_cameraRig.ActiveScale is MapScale.StarSystem or MapScale.Galaxy)
        {
            if (!_sceneBuilder.TryPickSpaceHex(_cameraRig.ActiveScale, _cameraRig.Camera, screenPosition, out HexCoord spacePicked))
            {
                highlightState = ToolboxDropHighlightState.None;
                feedbackText = loc.Get("toolbox.drag.cancel");
                return false;
            }

            hoveredCoord = spacePicked;
            if (!_sceneBuilder.IsValidSpaceToolboxDropTarget(entry, _cameraRig.ActiveScale, spacePicked, out bool spaceReplace, out string? spaceExisting))
            {
                highlightState = ToolboxDropHighlightState.Invalid;
                feedbackText = loc.Format("toolbox.drag.invalid_terrain", loc.Get($"scale.{_cameraRig.ActiveScale}"));
                return false;
            }

            if (spaceReplace)
            {
                highlightState = ToolboxDropHighlightState.ValidReplace;
                feedbackText = loc.Format("toolbox.drag.replace", spaceExisting ?? string.Empty);
                return true;
            }

            (int sCol, int sRow) = spacePicked.ToOffset();
            highlightState = ToolboxDropHighlightState.ValidEmpty;
            feedbackText = loc.Format("toolbox.drag.place", sCol, sRow);
            return true;
        }

        if (!_sceneBuilder.TryPickPlanetHex(_cameraRig.Camera, screenPosition, out HexCoord pickedCoord))
        {
            highlightState = ToolboxDropHighlightState.None;
            feedbackText = loc.Get("toolbox.drag.cancel");
            return false;
        }

        if (!_sceneBuilder.TryResolvePlanetCoord(pickedCoord, out HexCoord canonicalCoord))
        {
            highlightState = ToolboxDropHighlightState.None;
            feedbackText = loc.Get("toolbox.drag.cancel");
            return false;
        }

        hoveredCoord = canonicalCoord;
        bool isUnexplored = _sceneBuilder.IsFogEnabled &&
                            _sceneBuilder.Session.Fog.TryGetVisibility(canonicalCoord, out VisibilityState vis) &&
                            vis == VisibilityState.Unexplored;

        if (!_sceneBuilder.IsValidToolboxDropTarget(entry, canonicalCoord, out bool willReplace, out string? existingLabel))
        {
            highlightState = ToolboxDropHighlightState.Invalid;
            string terrainName = isUnexplored
                ? loc.Get("inspector.planet.unexplored_val")
                : loc.GetTerrainName(_sceneBuilder.Session.GetTerrain(canonicalCoord));
            feedbackText = loc.Format("toolbox.drag.invalid_terrain", terrainName);
            return false;
        }

        if (willReplace)
        {
            highlightState = ToolboxDropHighlightState.ValidReplace;
            feedbackText = loc.Format("toolbox.drag.replace", existingLabel ?? string.Empty);
            return true;
        }

        (int col, int row) = canonicalCoord.ToOffset();
        highlightState = ToolboxDropHighlightState.ValidEmpty;
        feedbackText = loc.Format("toolbox.drag.place", col, row);
        return true;
    }

    private static string FormatToolboxPlacementMessage(
        ILocalizationService loc,
        string figureName,
        string? replacedLabel,
        int col,
        int row) =>
        !string.IsNullOrWhiteSpace(replacedLabel)
            ? loc.Format("toolbox.status.replaced", replacedLabel, figureName, col, row)
            : loc.Format("toolbox.status.placed", figureName, col, row);
}
#endif
