namespace Civitas.Core.World;

/// <summary>
/// Defines the physical border structure built directly on a Pointy-Top hex tile.
/// Borders and checkpoints are tile-owned rather than placed between hex edges.
/// </summary>
public enum BorderTileKind
{
    /// <summary>
    /// No border structure occupies the tile.
    /// </summary>
    None = 0,

    /// <summary>
    /// Light frontier fence delineating territory and hindering unauthorized civilian crossings.
    /// </summary>
    Fence = 1,

    /// <summary>
    /// Solid border wall blocking unauthorized ground movement across the tile.
    /// </summary>
    Wall = 2,

    /// <summary>
    /// Heavily garrisoned defensive line with reinforced bastions and watchtowers.
    /// </summary>
    FortifiedLine = 3,

    /// <summary>
    /// Dedicated border crossing / checkpoint hex tile embedded in a border line.
    /// </summary>
    BorderCrossing = 4,
}
