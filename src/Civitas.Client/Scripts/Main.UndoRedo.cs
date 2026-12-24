using Civitas.Application.Events;
using Civitas.Application.UndoRedo;
using Civitas.Core.AI;
using Civitas.Core.Events;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private readonly record struct ClientSelectionMemento(
        HexCoord? SelectedCoord,
        int? SelectedPlanetUnitId,
        bool IsSettlerSelected,
        int? PendingAttackUnitId,
        HexCoord? CitySelectedCoord,
        HexCoord? ActiveCityPlanetCoord,
        CityBuildTool ActiveCityTool);

    private sealed class ClientUndoCommand : IGameCommand
    {
        private readonly IGameCommand _inner;
        private readonly Func<ClientSelectionMemento> _captureSelection;
        private readonly Action<ClientSelectionMemento> _applySelection;
        private readonly Action? _onAfterFirstExecute;
        private readonly Func<IReadOnlyList<IDomainEvent>> _drainEmittedEvents;
        private readonly Action<IReadOnlyList<IDomainEvent>> _republishRedoEvents;
        private readonly Action<IReadOnlyList<long>> _revertUndoEvents;

        private bool _hasExecutedOnce;
        private ClientSelectionMemento _beforeSelection;
        private ClientSelectionMemento _afterSelection;
        private IReadOnlyList<IDomainEvent> _emittedEvents = [];
        private long[] _emittedSequenceNumbers = [];

        public ClientUndoCommand(
            IGameCommand inner,
            Func<ClientSelectionMemento> captureSelection,
            Action<ClientSelectionMemento> applySelection,
            Func<IReadOnlyList<IDomainEvent>> drainEmittedEvents,
            Action<IReadOnlyList<IDomainEvent>> republishRedoEvents,
            Action<IReadOnlyList<long>> revertUndoEvents,
            Action? onAfterFirstExecute = null)
        {
            _inner = inner;
            _captureSelection = captureSelection;
            _applySelection = applySelection;
            _drainEmittedEvents = drainEmittedEvents;
            _republishRedoEvents = republishRedoEvents;
            _revertUndoEvents = revertUndoEvents;
            _onAfterFirstExecute = onAfterFirstExecute;
        }

        public string ActionKey => _inner.ActionKey;

        public IReadOnlyList<object> ActionArgs => _inner.ActionArgs;

        public bool Execute()
        {
            if (_hasExecutedOnce)
            {
                if (!_inner.Execute())
                {
                    return false;
                }

                _applySelection(_afterSelection);
                _republishRedoEvents(_emittedEvents);
                return true;
            }

            ClientSelectionMemento before = _captureSelection();
            if (!_inner.Execute())
            {
                return false;
            }

            _onAfterFirstExecute?.Invoke();
            _beforeSelection = before;
            _afterSelection = _captureSelection();
            _emittedEvents = _drainEmittedEvents();
            _emittedSequenceNumbers = _emittedEvents.Count == 0
                ? []
                : _emittedEvents.Select(static e => e.SequenceNumber).ToArray();
            _hasExecutedOnce = true;
            return true;
        }

        public void Undo()
        {
            _inner.Undo();
            _applySelection(_beforeSelection);
            if (_emittedSequenceNumbers.Length > 0)
            {
                _revertUndoEvents(_emittedSequenceNumbers);
            }
        }
    }

    private void ConfigureUndoRedoService()
    {
        if (_compositionRoot.UndoRedoService is UndoRedoService concrete)
        {
            concrete.SetFogIntelObservationProvider(() => CapturePlanetFogIntel(_sceneBuilder.Session));
        }

        _compositionRoot.UndoRedoService.ClearOnFogReveal = _sceneBuilder.IsFogEnabled;
    }

    private static FogIntelObservation CapturePlanetFogIntel(PlanetTurnSession session)
    {
        int unexplored = session.Fog.CountStates(VisibilityState.Unexplored);
        var visibleHostiles = new HashSet<long>();

        foreach (PlanetaryUnitState unit in session.Units)
        {
            if (!unit.IsAlive ||
                unit.IsStealthed ||
                string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                continue;
            }

            if (session.Fog.TryGetVisibility(unit.Position, out VisibilityState vis) &&
                vis == VisibilityState.Visible)
            {
                visibleHostiles.Add((1L << 48) | (uint)unit.Id);
            }
        }

        for (int i = 0; i < session.RivalNations.Count; i++)
        {
            RivalNationState rival = session.RivalNations[i];
            if (rival.SettlerPosition is { } settlerPos &&
                session.Fog.TryGetVisibility(settlerPos, out VisibilityState vis) &&
                vis == VisibilityState.Visible)
            {
                visibleHostiles.Add((2L << 48) | (uint)i);
            }

            foreach (HexCoord camp in rival.CampPositions)
            {
                if (session.Fog.TryGetVisibility(camp, out VisibilityState campVis) &&
                    campVis == VisibilityState.Visible)
                {
                    visibleHostiles.Add((3L << 48) | PackCanonicalCoordKey(session.Dimensions, camp));
                }
            }

            foreach (HexCoord city in rival.CityPositions)
            {
                if (session.Fog.TryGetVisibility(city, out VisibilityState cityVis) &&
                    cityVis == VisibilityState.Visible)
                {
                    visibleHostiles.Add((4L << 48) | PackCanonicalCoordKey(session.Dimensions, city));
                }
            }
        }

        return new FogIntelObservation(unexplored, visibleHostiles);
    }

    private static long PackCanonicalCoordKey(HexMapDimensions dimensions, HexCoord coord)
    {
        (int col, int row) = coord.ToOffset();
        if (dimensions.WrapsEastWest)
        {
            col = dimensions.WrapOffsetColumn(col);
        }

        return ((long)(uint)col << 24) | (uint)row;
    }

    private ClientSelectionMemento CaptureSelectionMemento() =>
        new(
            _selectedCoord,
            _selectedPlanetUnitId,
            _isSettlerSelected,
            _pendingAttackUnitId,
            _citySelectedCoord,
            _sceneBuilder.ActiveCityPlanetCoord,
            _activeCityTool);

    private void ApplySelectionMemento(ClientSelectionMemento memento)
    {
        _selectedCoord = memento.SelectedCoord;
        _selectedPlanetUnitId = memento.SelectedPlanetUnitId;
        _isSettlerSelected = memento.IsSettlerSelected;
        _pendingAttackUnitId = memento.PendingAttackUnitId;
        _citySelectedCoord = memento.CitySelectedCoord;
        _activeCityTool = memento.ActiveCityTool;

        if (memento.ActiveCityPlanetCoord is { } cityPlanetCoord &&
            _sceneBuilder.HasSettlementAt(cityPlanetCoord))
        {
            _ = _sceneBuilder.TrySelectActiveCity(cityPlanetCoord);
        }
        else
        {
            _sceneBuilder.ClearActiveCitySelection();
        }

        SyncCityBatchToolMode();
    }

    private bool ExecuteUndoableCommand(IGameCommand innerCommand, Action? onAfterFirstExecute = null)
    {
        var wrapped = new ClientUndoCommand(
            innerCommand,
            CaptureSelectionMemento,
            ApplySelectionMemento,
            () =>
            {
                try
                {
                    IReadOnlyList<CampaignEventLogEntry> logged = _compositionRoot.CampaignEventLog.DrainAndPublish(_sceneBuilder.Campaign);
                    return logged.Count == 0
                        ? Array.Empty<IDomainEvent>()
                        : logged.Select(static entry => entry.DomainEvent).ToArray();
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    GD.PushError($"Failed to drain/publish domain events: {ex.Message}");
                    return Array.Empty<IDomainEvent>();
                }
            },
            redoEvents =>
            {
                try
                {
                    foreach (IDomainEvent evt in redoEvents)
                    {
                        _ = _compositionRoot.CampaignEventLog.RecordAndPublish(evt);
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    GD.PushError($"Failed to republish redo domain events: {ex.Message}");
                }
            },
            sequenceNumbers =>
            {
                try
                {
                    _ = _compositionRoot.CampaignEventLog.RemoveEntriesBySequence(sequenceNumbers);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    GD.PushError($"Failed to revert undo chronicle entries: {ex.Message}");
                }
            },
            onAfterFirstExecute);
        return _compositionRoot.UndoRedoService.Execute(wrapped);
    }

    private bool TryHandleUndoRedoShortcut(InputEventKey keyEvent)
    {
        if (!keyEvent.CtrlPressed || keyEvent.AltPressed || keyEvent.MetaPressed)
        {
            return false;
        }

        if (keyEvent.Keycode == Key.Z)
        {
            if (keyEvent.ShiftPressed)
            {
                TryRedoFromAction();
            }
            else
            {
                TryUndoFromAction();
            }

            return true;
        }

        if (keyEvent.Keycode == Key.Y && !keyEvent.ShiftPressed)
        {
            TryRedoFromAction();
            return true;
        }

        return false;
    }

    private bool CanExecuteUndoRedoAction()
    {
        if (_pauseMenu.IsOpen ||
            _isDraggingMovePath ||
            _isDraggingCityBatch ||
            _saveLoadCts is not null ||
            _regenerationCts is not null)
        {
            return false;
        }

#if DEBUG
        if (_figureToolbox is { IsDragging: true })
        {
            return false;
        }
#endif

        return true;
    }

    private void TryUndoFromAction()
    {
        if (!CanExecuteUndoRedoAction())
        {
            return;
        }

        CancelCityBatchPreview();
        string? label = _compositionRoot.UndoRedoService.NextUndoLabel;
        if (!_compositionRoot.UndoRedoService.Undo())
        {
            return;
        }

        SyncScaleAfterUndoRedo();
        ApplyUndoRedoStatusNotice("undo.status.undone", label);
        SyncWorldAfterUndoRedo();
    }

    private void TryRedoFromAction()
    {
        if (!CanExecuteUndoRedoAction())
        {
            return;
        }

        CancelCityBatchPreview();
        string? label = _compositionRoot.UndoRedoService.NextRedoLabel;
        if (!_compositionRoot.UndoRedoService.Redo())
        {
            return;
        }

        SyncScaleAfterUndoRedo();
        ApplyUndoRedoStatusNotice("undo.status.redone", label);
        SyncWorldAfterUndoRedo();
    }

    private void SyncScaleAfterUndoRedo()
    {
        if (_cameraRig.ActiveScale is MapScale.StarSystem or MapScale.Galaxy)
        {
            MapScale targetScale = _sceneBuilder.ActiveCityPlanetCoord.HasValue && _citySelectedCoord.HasValue
                ? MapScale.City
                : MapScale.Planet;
            _cameraRig.JumpToScale(targetScale);
        }
    }

    private void ApplyUndoRedoStatusNotice(string statusKey, string? actionLabel)
    {
        if (string.IsNullOrWhiteSpace(actionLabel))
        {
            return;
        }

        string notice = _compositionRoot.LocalizationService.Format(statusKey, actionLabel);
        if (_cameraRig.ActiveScale == MapScale.City)
        {
            _cityStatusMessage = notice;
        }
        else
        {
            _unitActionStatusMessage = notice;
        }
    }

    private void SyncWorldAfterUndoRedo()
    {
        CancelMovePathDrag();
        _pendingAttackUnitId = null;

        if (_sceneBuilder.ActiveCityPlanetCoord is { } cityPlanetCoord &&
            !_sceneBuilder.HasSettlementAt(cityPlanetCoord))
        {
            _sceneBuilder.ClearActiveCitySelection();
            _citySelectedCoord = null;
            if (_cameraRig.ActiveScale == MapScale.City)
            {
                _cameraRig.JumpToScale(MapScale.Planet);
            }
        }

        if (_sceneBuilder.IsActivePlanetStaticLayerDirty())
        {
            RebuildActivePlanetLayer();
        }
        else
        {
            _sceneBuilder.RefreshPlanetBorders();
        }

        RefreshHudAndWorld();
    }
}
