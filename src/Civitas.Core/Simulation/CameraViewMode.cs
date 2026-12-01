namespace Civitas.Core.Simulation;

/// <summary>
/// Dual orthographic camera modes shared across the tactical map and 2.5D isometric diorama (<c>Tab</c> toggle).
/// </summary>
public enum CameraViewMode
{
    /// <summary>
    /// Classic <c>90°</c> planimetric top-down tactical projection (Civ I style).
    /// </summary>
    TopDown2D = 0,

    /// <summary>
    /// Tilted <c>30°–35°</c> orthographic 2.5D diorama projection (Civ II style).
    /// </summary>
    Isometric25D = 1,
}
