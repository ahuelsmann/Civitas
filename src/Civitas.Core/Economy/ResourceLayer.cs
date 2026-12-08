namespace Civitas.Core.Economy;

/// <summary>
/// Distinguishes planetary surface resources from space and galactic resources across map scales.
/// </summary>
public enum ResourceLayer
{
    /// <summary>
    /// Surface resources gathered and used on planetary maps from the Ancient Era onward.
    /// </summary>
    Planet = 0,

    /// <summary>
    /// Orbital, star-system, and deep-space resources unlocked in the Space Age.
    /// </summary>
    Space = 1,
}
