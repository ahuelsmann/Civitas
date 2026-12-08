namespace Civitas.Core.World;

/// <summary>
/// Identifies the spatial scale of a unified Pointy-Top hex map ("Map ist Map").
/// </summary>
public enum MapScale
{
    /// <summary>
    /// Planetary surface theater with East-West cylindrical wrapping and North-South polar bounds.
    /// </summary>
    Planet = 0,

    /// <summary>
    /// Solar or star system theater (planets, moons, asteroid mining, surveillance, and checkpoints).
    /// </summary>
    StarSystem = 1,

    /// <summary>
    /// Interstellar galaxy theater (star systems, deep-space routes, and jump gates).
    /// </summary>
    Galaxy = 2,

    /// <summary>
    /// Local settlement interior theater (SimCity-inspired hex grid of roads, R/C/I zones, and landmarks).
    /// </summary>
    City = 3,
}
