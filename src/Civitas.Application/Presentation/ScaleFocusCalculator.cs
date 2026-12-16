using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Pure, engine-free spatial focus calculator aligning multi-scale layers and computing
/// exact world-space XZ center targets when zooming out between City, Planet, StarSystem, and Galaxy.
/// </summary>
public static class ScaleFocusCalculator
{
    private const float Sqrt3 = 1.7320508075688772f;

    /// <summary>
    /// Computes the pointy-top odd-r local XZ center of <paramref name="coord"/>.
    /// </summary>
    public static (float X, float Z) GetHexCenterXZ(HexCoord coord, float hexRadius) =>
        (hexRadius * Sqrt3 * (coord.Q + (0.5f * coord.R)), hexRadius * 1.5f * coord.R);

    /// <summary>
    /// Computes the local XZ centroid across all hexes in <paramref name="footprint"/> (for example a 4-tile Red Supergiant).
    /// </summary>
    public static (float X, float Z) GetFootprintCenterXZ(IReadOnlyList<HexCoord> footprint, float hexRadius)
    {
        ArgumentNullException.ThrowIfNull(footprint);
        if (footprint.Count == 0)
        {
            return (0.0f, 0.0f);
        }

        float sumX = 0.0f;
        float sumZ = 0.0f;
        foreach (HexCoord tile in footprint)
        {
            (float x, float z) = GetHexCenterXZ(tile, hexRadius);
            sumX += x;
            sumZ += z;
        }

        float inv = 1.0f / footprint.Count;
        return (sumX * inv, sumZ * inv);
    }

    /// <summary>
    /// Computes the local XZ geometric center of a map with <paramref name="dimensions"/>.
    /// </summary>
    public static (float X, float Z) GetMapCenterXZ(HexMapDimensions dimensions, float hexRadius)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        (float x0, float z0) = GetHexCenterXZ(HexCoord.FromOffset(0, 0), hexRadius);
        (float x1, float z1) = GetHexCenterXZ(HexCoord.FromOffset(dimensions.Width - 1, dimensions.Height - 1), hexRadius);
        return ((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
    }

    /// <summary>
    /// Computes the world-space XZ layer offset aligning a scaled space layer's center with the planet layer's center.
    /// </summary>
    public static (float X, float Z) GetLayerOffsetXZ(
        HexMapDimensions planetDimensions,
        float planetHexRadius,
        HexMapDimensions layerDimensions,
        float layerHexRadius,
        float layerScaleFactor)
    {
        (float px, float pz) = GetMapCenterXZ(planetDimensions, planetHexRadius);
        (float lx, float lz) = GetMapCenterXZ(layerDimensions, layerHexRadius);
        return (px - (lx * layerScaleFactor), pz - (lz * layerScaleFactor));
    }

    /// <summary>
    /// Computes the exact world-space XZ position of <paramref name="coordInLayer"/> inside a scaled space layer.
    /// </summary>
    public static (float X, float Z) GetWorldSpaceCoordCenterXZ(
        HexMapDimensions planetDimensions,
        float planetHexRadius,
        HexMapDimensions layerDimensions,
        float layerHexRadius,
        float layerScaleFactor,
        HexCoord coordInLayer)
    {
        (float offX, float offZ) = GetLayerOffsetXZ(
            planetDimensions,
            planetHexRadius,
            layerDimensions,
            layerHexRadius,
            layerScaleFactor);
        (float localX, float localZ) = GetHexCenterXZ(coordInLayer, layerHexRadius);
        return (offX + (localX * layerScaleFactor), offZ + (localZ * layerScaleFactor));
    }

    /// <summary>
    /// Computes the exact world-space XZ centroid of <paramref name="footprintInLayer"/> inside a scaled space layer.
    /// </summary>
    public static (float X, float Z) GetWorldSpaceFootprintCenterXZ(
        HexMapDimensions planetDimensions,
        float planetHexRadius,
        HexMapDimensions layerDimensions,
        float layerHexRadius,
        float layerScaleFactor,
        IReadOnlyList<HexCoord> footprintInLayer)
    {
        (float offX, float offZ) = GetLayerOffsetXZ(
            planetDimensions,
            planetHexRadius,
            layerDimensions,
            layerHexRadius,
            layerScaleFactor);
        (float localX, float localZ) = GetFootprintCenterXZ(footprintInLayer, layerHexRadius);
        return (offX + (localX * layerScaleFactor), offZ + (localZ * layerScaleFactor));
    }

    /// <summary>
    /// Resolves which child scale provides the parent focus anchor when zooming out directly from
    /// <paramref name="fromScale"/> to <paramref name="toScale"/>, or <c>null</c> when zooming in or staying put.
    /// </summary>
    public static MapScale? ResolveZoomOutParentSource(MapScale fromScale, MapScale toScale) =>
        toScale switch
        {
            MapScale.Planet when fromScale == MapScale.City => MapScale.City,
            MapScale.StarSystem when fromScale is MapScale.City or MapScale.Planet => MapScale.Planet,
            MapScale.Galaxy when fromScale is MapScale.City or MapScale.Planet or MapScale.StarSystem => MapScale.StarSystem,
            _ => null,
        };
}
