namespace Civitas.Application.Audio;

/// <summary>
/// High-level UI and client interaction actions mapped to typed <see cref="AudioCue"/>s
/// by <see cref="IAudioCueDispatcher"/>.
/// </summary>
public enum UiAudioAction
{
    ButtonClick = 0,
    ScaleTransition = 1,
    UnitSelect = 2,
    SpaceUnitMove = 3,
}

/// <summary>
/// Maps both domain events and client UI actions to typed <see cref="AudioCue"/> calls on <see cref="IAudioService"/>.
/// </summary>
public interface IAudioCueDispatcher : IDisposable
{
    /// <summary>Dispatches a client UI or interaction action to the underlying audio service.</summary>
    void DispatchUiAction(UiAudioAction action);
}
