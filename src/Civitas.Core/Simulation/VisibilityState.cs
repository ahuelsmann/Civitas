namespace Civitas.Core.Simulation;

/// <summary>
/// Three-state fog-of-war visibility level for a planetary hex tile.
/// </summary>
public enum VisibilityState
{
    Unexplored = 0,
    Explored = 1,
    Visible = 2,
}
