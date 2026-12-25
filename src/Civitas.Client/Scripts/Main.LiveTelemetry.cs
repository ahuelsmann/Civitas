using Civitas.Core.Events;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private void InitializeLiveTelemetry()
    {
        _isLiveTelemetryInitialized = true;
        _lastTelemetryPlanetKey = (_sceneBuilder.Campaign.ActiveStarSystemCoord, _sceneBuilder.Campaign.ActivePlanetCoord);
        LogLiveTelemetryEvent("session_start", $"seed={_activeSeed}");
        WriteLiveTelemetryState();
    }

    private void SubscribeTelemetryDomainEvents()
    {
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<TurnAdvancedEvent>(
            evt => LogLiveTelemetryEvent("turn_ended", $"turn={evt.PreviousTurnNumber}->{evt.TurnNumber}")));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<UnitMovedEvent>(
            evt => LogLiveTelemetryEvent("unit_moved", $"{evt.UnitKind}#{evt.UnitId} -> ({evt.To.Q},{evt.To.R}) mp={evt.RemainingMovementPoints}")));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<SettlementFoundedEvent>(
            evt => LogLiveTelemetryEvent("settlement_founded", $"{evt.Stage} at ({evt.Coordinate.Q},{evt.Coordinate.R})")));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<PlanetColonizedEvent>(
            evt => LogLiveTelemetryEvent("planet_colonized", $"{evt.PlanetName} ({evt.BodyKind}) at ({evt.SystemCoord.Q},{evt.SystemCoord.R})")));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<TechUnlockedEvent>(
            evt => LogLiveTelemetryEvent("tech_unlocked", $"{evt.NodeId} ({evt.Era})")));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<ImprovementBuiltEvent>(
            evt => LogLiveTelemetryEvent("improvement_built", $"{evt.ImprovementKind} at ({evt.Coordinate.Q},{evt.Coordinate.R})")));
        _eventBusSubscriptions.Add(_compositionRoot.DomainEventBus.Subscribe<RoadBuiltEvent>(
            evt => LogLiveTelemetryEvent("road_built", $"at ({evt.Coordinate.Q},{evt.Coordinate.R})")));
    }

    private void NotifyLiveTelemetryPlanetSwitched()
    {
        if (!_isLiveTelemetryInitialized || _sceneBuilder is null || _cameraRig is null)
        {
            return;
        }

        (HexCoord SystemCoord, HexCoord PlanetCoord) currentKey = (
            _sceneBuilder.Campaign.ActiveStarSystemCoord,
            _sceneBuilder.Campaign.ActivePlanetCoord);
        if (_lastTelemetryPlanetKey != currentKey)
        {
            _lastTelemetryPlanetKey = currentKey;
            LogLiveTelemetryEvent("planet_switched", _sceneBuilder.Campaign.ActivePlanetDescriptor.Name);
        }

        WriteLiveTelemetryState();
    }

    private void WriteLiveTelemetryState()
    {
        if (!_isLiveTelemetryInitialized || _sceneBuilder is null || _cameraRig is null)
        {
            return;
        }

        _liveTelemetry.WriteState(BuildLiveTelemetryInput());
    }

    private void LogLiveTelemetryEvent(string eventType, string? detail = null)
    {
        if (!_isLiveTelemetryInitialized || _sceneBuilder is null || _cameraRig is null)
        {
            return;
        }

        _liveTelemetry.AppendEvent(
            eventType,
            _sceneBuilder.Campaign.TurnNumber,
            _cameraRig.ActiveScale,
            _sceneBuilder.Campaign.ActivePlanetDescriptor.Name,
            detail);
    }

    private void CaptureLiveTelemetrySnapshot()
    {
        if (!_isLiveTelemetryInitialized || _sceneBuilder is null || _cameraRig is null)
        {
            return;
        }

        using Image? viewportImage = GetViewport()?.GetTexture()?.GetImage();
        bool saved = _liveTelemetry.TrySaveSnapshotImage(viewportImage);
        WriteLiveTelemetryState();
        LogLiveTelemetryEvent("snapshot_captured", saved ? "latest-view.png" : "state_only");

        string notice = saved
            ? "Live snapshot saved (latest-view.png)."
            : "Live telemetry state refreshed (snapshot unavailable).";
        if (_cameraRig.ActiveScale == MapScale.City)
        {
            _cityStatusMessage = notice;
        }
        else
        {
            _unitActionStatusMessage = notice;
        }

        GD.Print($"Live companion snapshot -> {_liveTelemetry.SnapshotFilePath} (imageSaved={saved})");
    }

    private LiveTelemetrySnapshotInput BuildLiveTelemetryInput()
    {
        MapScale activeScale = _cameraRig.ActiveScale;
        PlanetTurnSession session = _sceneBuilder.Session;
        PlanetaryUnitState? selectedPlanetUnit = ResolveSelectedPlanetUnit();
        HexCoord? selectedCoord = ResolveSelectedCoordForScale(activeScale);
        int? selectedUnitId = activeScale is MapScale.Planet or MapScale.City
            ? _selectedPlanetUnitId
            : _selectedSpaceUnitId;
        HexCoord nearbyAnchor = selectedPlanetUnit?.Position
            ?? (activeScale is MapScale.Planet or MapScale.City && _selectedCoord.HasValue
                ? _selectedCoord.Value
                : session.Settler.Position);

        return new LiveTelemetrySnapshotInput(
            Seed: _activeSeed,
            Campaign: _sceneBuilder.Campaign,
            ActiveScale: activeScale,
            CameraTarget: _cameraRig.TargetPosition,
            CameraOrthoSize: _cameraRig.OrthoSize,
            SelectedCoord: selectedCoord,
            SelectedUnitId: selectedUnitId,
            NearbyAnchorCoord: nearbyAnchor,
            IsFogEnabled: _sceneBuilder.IsFogEnabled);
    }
}
