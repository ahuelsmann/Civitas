using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Pure occupancy visibility policy preventing ground- and water-level planetary wonders from
/// intersecting settlements, specialized sites, or units on the same hex tile or within reach
/// of neighboring hex tiles.
/// </summary>
[CLSCompliant(false)]
public static class AlienWonderOccupancyPolicy
{
    private const float Sqrt3 = 1.7320508075688772f;

    /// <summary>Maximum horizontal footprint radius of a neighbor tile occupant (LargeCity ring outer radius).</summary>
    public const float MaxNeighborOccupantRadius = 0.60f;

    /// <summary>Computes the flat-edge inradius (apothem) of a hex with <paramref name="hexRadius"/>.</summary>
    public static float ComputeHexInradius(float hexRadius = AlienWonderExtentCatalog.DefaultPlanetHexRadius) =>
        hexRadius * (Sqrt3 * 0.5f);

    /// <summary>Computes the center-to-center distance between adjacent hex tiles.</summary>
    public static float ComputeHexCenterSpacing(float hexRadius = AlienWonderExtentCatalog.DefaultPlanetHexRadius) =>
        hexRadius * Sqrt3;

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="worldHorizontalRadius"/> reaches beyond
    /// the wonder's own hex inradius (<c>hexRadius * sqrt(3) / 2</c>).
    /// </summary>
    public static bool ExceedsOwnHex(
        float worldHorizontalRadius,
        float hexRadius = AlienWonderExtentCatalog.DefaultPlanetHexRadius) =>
        worldHorizontalRadius > ComputeHexInradius(hexRadius);

    /// <summary>
    /// Returns <see langword="true"/> when a planetary wonder should be visible: the tile must
    /// be revealed by fog-of-war, and ground/water wonders must yield when occupied on their own
    /// tile or when a neighboring tile within footprint reach is occupied, while high-altitude
    /// sky wonders remain visible overhead.
    /// </summary>
    public static bool ShouldRenderWonder(
        bool isVisibleByFog,
        bool isSkyBorne,
        bool isTileOccupied,
        bool hasOccupiedNeighborInReach = false) =>
        isVisibleByFog && (isSkyBorne || (!isTileOccupied && !hasOccupiedNeighborInReach));

    /// <summary>
    /// Returns <see langword="true"/> when a non-sky wonder's world-space horizontal radius
    /// extends past its own hex boundary and reaches any occupied neighbor tile.
    /// </summary>
    public static bool HasOccupiedNeighborInReach(
        HexMapDimensions dimensions,
        HexCoord wonderCoord,
        AlienWonderKind kind,
        float scale,
        IReadOnlySet<HexCoord>? occupiedCoords,
        float hexRadius = AlienWonderExtentCatalog.DefaultPlanetHexRadius)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        if (occupiedCoords is null || occupiedCoords.Count == 0 || AlienWonderExtentCatalog.IsSkyBorne(kind))
        {
            return false;
        }

        float worldRadius = AlienWonderExtentCatalog.ComputeWorldHorizontalRadius(kind, scale);
        if (!ExceedsOwnHex(worldRadius, hexRadius))
        {
            return false;
        }

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(wonderCoord, dir, out HexCoord neighbor) &&
                occupiedCoords.Contains(neighbor))
            {
                return true;
            }
        }

        float centerSpacing = ComputeHexCenterSpacing(hexRadius);
        if (worldRadius + MaxNeighborOccupantRadius > centerSpacing * 1.5f)
        {
            foreach (HexCoord occupied in occupiedCoords)
            {
                int dist = AlienWonderPlacementPlanner.WrappedDistance(dimensions, wonderCoord, occupied);
                if (dist > 0 && (dist * centerSpacing) < (worldRadius + MaxNeighborOccupantRadius))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Returns <see langword="true"/> when placing or rendering <paramref name="kind"/> at
    /// <paramref name="wonderCoord"/> would overlap an occupied tile on its own hex or on any
    /// neighboring tile within its horizontal footprint.
    /// </summary>
    public static bool IsFootprintBlockedByOccupancy(
        HexMapDimensions dimensions,
        HexCoord wonderCoord,
        AlienWonderKind kind,
        float scale,
        IReadOnlySet<HexCoord>? occupiedCoords,
        float hexRadius = AlienWonderExtentCatalog.DefaultPlanetHexRadius)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        if (occupiedCoords is null || occupiedCoords.Count == 0 || AlienWonderExtentCatalog.IsSkyBorne(kind))
        {
            return false;
        }

        return occupiedCoords.Contains(wonderCoord) ||
               HasOccupiedNeighborInReach(dimensions, wonderCoord, kind, scale, occupiedCoords, hexRadius);
    }
}
