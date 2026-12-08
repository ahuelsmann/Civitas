using Civitas.Core.World;

namespace Civitas.Core.Simulation;

/// <summary>
/// Immutable snapshot of the active player Settler unit's location, movement allowance, and lifecycle state.
/// </summary>
/// <param name="Position">Current canonical axial coordinate when alive, or last occupied tile when consumed.</param>
/// <param name="MovementPoints">Remaining land movement points in the current turn.</param>
/// <param name="MaxMovementPoints">Maximum movement points restored at the start of each turn.</param>
/// <param name="IsAlive">Whether the Settler is still active on the map (false once settled into a Pioneer Camp).</param>
public readonly record struct SettlerUnit(
    HexCoord Position,
    int MovementPoints,
    int MaxMovementPoints,
    bool IsAlive)
{
    /// <summary>
    /// Default starting and per-turn maximum land movement allowance for a Settler unit.
    /// </summary>
    public const int DefaultMaxMovementPoints = 24;
}
