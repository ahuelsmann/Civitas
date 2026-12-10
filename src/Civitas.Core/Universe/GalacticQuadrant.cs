using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// Spatial galactic quadrants dividing the <see cref="Generation.GalaxyMap"/> around the galactic core.
/// </summary>
public enum GalacticQuadrant
{
    Alpha = 0,
    Beta = 1,
    Gamma = 2,
    Delta = 3,
}

/// <summary>
/// Display and spatial mapping helpers for <see cref="GalacticQuadrant"/>.
/// </summary>
public static class GalacticQuadrantExtensions
{
    /// <summary>
    /// Returns a human-readable display name for <paramref name="quadrant"/>.
    /// </summary>
    public static string GetDisplayName(this GalacticQuadrant quadrant) =>
        quadrant switch
        {
            GalacticQuadrant.Alpha => "Alpha Quadrant",
            GalacticQuadrant.Beta => "Beta Quadrant",
            GalacticQuadrant.Gamma => "Gamma Quadrant",
            GalacticQuadrant.Delta => "Delta Quadrant",
            _ => throw new ArgumentOutOfRangeException(nameof(quadrant), quadrant, "GalacticQuadrant must be a defined enum value."),
        };

    /// <summary>
    /// Resolves the <see cref="GalacticQuadrant"/> for axial <paramref name="coord"/> within <paramref name="dimensions"/>.
    /// Northern sectors map to <see cref="GalacticQuadrant.Gamma"/> (West) and <see cref="GalacticQuadrant.Delta"/> (East);
    /// southern sectors map to <see cref="GalacticQuadrant.Alpha"/> (West) and <see cref="GalacticQuadrant.Beta"/> (East).
    /// </summary>
    public static GalacticQuadrant FromGalaxyCoord(HexMapDimensions dimensions, HexCoord coord)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        (int col, int row) = coord.ToOffset();
        if (!dimensions.IsOffsetInBounds(col, row))
        {
            throw new ArgumentOutOfRangeException(
                nameof(coord),
                coord,
                $"Galaxy coordinate ({col},{row}) is outside {dimensions.Width}x{dimensions.Height}.");
        }

        return FromOffset(dimensions, col, row);
    }

    /// <summary>
    /// Resolves the <see cref="GalacticQuadrant"/> for canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public static GalacticQuadrant FromOffset(HexMapDimensions dimensions, int col, int row)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        if (!dimensions.IsOffsetInBounds(col, row))
        {
            throw new ArgumentOutOfRangeException(
                nameof(col),
                $"Galaxy offset ({col},{row}) is outside {dimensions.Width}x{dimensions.Height}.");
        }

        bool isEast = ((2 * col) + (row & 1)) >= dimensions.Width;
        bool isNorth = (2 * row) < dimensions.Height;
        return (isNorth, isEast) switch
        {
            (false, false) => GalacticQuadrant.Alpha,
            (false, true) => GalacticQuadrant.Beta,
            (true, false) => GalacticQuadrant.Gamma,
            (true, true) => GalacticQuadrant.Delta,
        };
    }
}
