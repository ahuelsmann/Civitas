namespace Civitas.Application.Presentation;

/// <summary>
/// Pure occupancy visibility policy preventing ground- and water-level planetary wonders from
/// intersecting settlements, specialized sites, or units on the same hex tile.
/// </summary>
public static class AlienWonderOccupancyPolicy
{
    /// <summary>
    /// Returns <see langword="true"/> when a planetary wonder should be visible: the tile must
    /// be revealed by fog-of-war, and ground/water wonders must yield when occupied by a city,
    /// camp, site, or unit while high-altitude sky wonders remain visible overhead.
    /// </summary>
    public static bool ShouldRenderWonder(
        bool isVisibleByFog,
        bool isSkyBorne,
        bool isTileOccupied) =>
        isVisibleByFog && (isSkyBorne || !isTileOccupied);
}
