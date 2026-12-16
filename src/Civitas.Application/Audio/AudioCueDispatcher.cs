using Civitas.Application.Events;
using Civitas.Core.Events;
using Civitas.Core.Simulation;

namespace Civitas.Application.Audio;

/// <summary>
/// Subscribes to <see cref="IDomainEventBus"/> and translates player-visible simulation events
/// and UI actions into typed <see cref="AudioCue"/> calls on <see cref="IAudioService"/>.
/// </summary>
public sealed class AudioCueDispatcher : IAudioCueDispatcher
{
    private readonly IAudioService _audioService;
    private readonly List<IDisposable> _subscriptions = [];
    private bool _disposed;

    /// <summary>
    /// Initializes a new <see cref="AudioCueDispatcher"/> bound to <paramref name="eventBus"/> and <paramref name="audioService"/>.
    /// </summary>
    public AudioCueDispatcher(IDomainEventBus eventBus, IAudioService audioService)
    {
        ArgumentNullException.ThrowIfNull(eventBus);
        ArgumentNullException.ThrowIfNull(audioService);
        _audioService = audioService;

        _subscriptions.Add(eventBus.Subscribe<UnitMovedEvent>(OnUnitMoved));
        _subscriptions.Add(eventBus.Subscribe<SettlementFoundedEvent>(OnSettlementFounded));
        _subscriptions.Add(eventBus.Subscribe<RoadBuiltEvent>(OnRoadBuilt));
        _subscriptions.Add(eventBus.Subscribe<ImprovementBuiltEvent>(OnImprovementBuilt));
        _subscriptions.Add(eventBus.Subscribe<TechUnlockedEvent>(_ => _audioService.PlayCue(AudioCue.TechUnlock)));
        _subscriptions.Add(eventBus.Subscribe<PlanetColonizedEvent>(_ => _audioService.PlayCue(AudioCue.Settle)));
        _subscriptions.Add(eventBus.Subscribe<TurnAdvancedEvent>(_ => _audioService.PlayCue(AudioCue.EndTurn)));
        _subscriptions.Add(eventBus.Subscribe<CityBuildingQueuedEvent>(_ => _audioService.PlayCue(AudioCue.Build)));
        _subscriptions.Add(eventBus.Subscribe<CityBuildingCompletedEvent>(_ => _audioService.PlayCue(AudioCue.Build)));
    }

    /// <inheritdoc />
    public void DispatchUiAction(UiAudioAction action)
    {
        if (_disposed)
        {
            return;
        }

        AudioCue cue = action switch
        {
            UiAudioAction.ButtonClick => AudioCue.UiClick,
            UiAudioAction.ScaleTransition => AudioCue.ScaleTransition,
            UiAudioAction.UnitSelect => AudioCue.UnitSelect,
            UiAudioAction.SpaceUnitMove => AudioCue.UnitMove,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unsupported UI audio action."),
        };
        _audioService.PlayCue(cue);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (IDisposable subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
    }

    private void OnUnitMoved(UnitMovedEvent evt)
    {
        if (IsPlayerCiv(evt.OwnerCivId))
        {
            _audioService.PlayCue(AudioCue.UnitMove);
        }
    }

    private void OnSettlementFounded(SettlementFoundedEvent evt)
    {
        if (IsPlayerCiv(evt.OwnerCivId))
        {
            _audioService.PlayCue(AudioCue.Settle);
        }
    }

    private void OnRoadBuilt(RoadBuiltEvent evt)
    {
        if (IsPlayerCiv(evt.OwnerCivId))
        {
            _audioService.PlayCue(AudioCue.Build);
        }
    }

    private void OnImprovementBuilt(ImprovementBuiltEvent evt)
    {
        if (IsPlayerCiv(evt.OwnerCivId))
        {
            _audioService.PlayCue(AudioCue.Build);
        }
    }

    private static bool IsPlayerCiv(string? ownerCivId) =>
        string.Equals(ownerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal);
}
