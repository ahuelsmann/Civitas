using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static void Add2DWaterBathymetryContours(
        SurfaceTool overlaySurface,
        Vector3 center,
        float radius,
        float y,
        TerrainKind terrain,
        ReadOnlySpan<TerrainKind> neighborTerrains,
        string? planetArchetypeId = null)
    {
        ArgumentNullException.ThrowIfNull(overlaySurface);

        if (!terrain.IsWaterTerrain())
        {
            return;
        }

        bool isLava = planetArchetypeId is "planet.lava_world" or "planet.volcanic_moon";
        bool isIce = planetArchetypeId is "planet.cryo_world";
        Color shoreRimColor = isLava
            ? new Color(0.18f, 0.11f, 0.12f, 0.94f)
            : isIce
                ? new Color(0.75f, 0.94f, 1.00f, 0.85f)
                : terrain == TerrainKind.CoralReef
                    ? new Color(0.36f, 0.94f, 0.92f, 0.88f)
                    : new Color(0.40f, 0.91f, 0.98f, 0.85f);
        Color shallowBathymetryColor = isLava
            ? new Color(0.98f, 0.44f, 0.10f, 0.78f)
            : new Color(0.18f, 0.72f, 0.88f, 0.56f);
        Color midBathymetryColor = isLava
            ? new Color(0.65f, 0.16f, 0.04f, 0.48f)
            : new Color(0.12f, 0.48f, 0.68f, 0.44f);
        Color shelfBathymetryColor = isLava
            ? new Color(0.55f, 0.14f, 0.04f, 0.50f)
            : new Color(0.11f, 0.39f, 0.58f, 0.50f);

        for (int d = 0; d < 6; d++)
        {
            TerrainKind neighbor = neighborTerrains[d];
            Vector3 c0 = HexGridLayout.GetCornerOffset(d, radius);
            Vector3 c1 = HexGridLayout.GetCornerOffset((d + 1) % 6, radius);

            if (!neighbor.IsWaterTerrain())
            {
                // Crisp glowing shoreline edge + two calm parallel bathymetry contour lines
                AddInsetEdgeBand(overlaySurface, center, c0, c1, y + 0.002f, 0.000f, 0.068f, shoreRimColor);
                AddInsetEdgeBand(overlaySurface, center, c0, c1, y + 0.001f, 0.210f, 0.242f, shallowBathymetryColor);
                AddInsetEdgeBand(overlaySurface, center, c0, c1, y, 0.420f, 0.448f, midBathymetryColor);
            }
            else if (terrain == TerrainKind.Ocean &&
                     neighbor is TerrainKind.Coast or TerrainKind.CoralReef)
            {
                // Subtle ocean-to-coastal-shelf bathymetry contour
                AddInsetEdgeBand(overlaySurface, center, c0, c1, y, 0.145f, 0.175f, shelfBathymetryColor);
            }
        }
    }

    private static void AddInsetEdgeBand(
        SurfaceTool surface,
        Vector3 center,
        Vector3 corner0,
        Vector3 corner1,
        float y,
        float outerInset,
        float innerInset,
        Color color)
    {
        float outerScale = 1.0f - outerInset;
        float innerScale = 1.0f - innerInset;

        var o0 = new Vector3(center.X + (corner0.X * outerScale), y, center.Z + (corner0.Z * outerScale));
        var o1 = new Vector3(center.X + (corner1.X * outerScale), y, center.Z + (corner1.Z * outerScale));
        var i0 = new Vector3(center.X + (corner0.X * innerScale), y, center.Z + (corner0.Z * innerScale));
        var i1 = new Vector3(center.X + (corner1.X * innerScale), y, center.Z + (corner1.Z * innerScale));

        AddFlatQuad(surface, i1, i0, o0, o1, color);
    }
}
