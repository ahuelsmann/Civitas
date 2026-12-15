namespace Civitas.Application.Audio;

/// <summary>
/// Typed UI and gameplay sound-effect cues decoupled from the audio backend.
/// </summary>
public enum AudioCue
{
    UiClick = 0,
    ScaleTransition = 1,
    UnitSelect = 2,
    UnitMove = 3,
    Settle = 4,
    EndTurn = 5,
    Build = 6,
    TechUnlock = 7,
}
