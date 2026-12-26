using System.Globalization;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    private void AddForestFeature(
        SurfaceTool fallbackSurface,
        Node3D propModels,
        Vector3 tileTop,
        int col,
        int row,
        int seed,
        bool leaveCenterCorridorClear,
        HexEdgeMask borderMask,
        TerrainVariant variant)
    {
        if (variant != TerrainVariant.Standard)
        {
            HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear, variant);
            return;
        }

        uint hash = unchecked((uint)seed);
        float baseYaw = (hash & 0xFF) / 256.0f * MathF.Tau;
        float baseScale = 0.92f + (((hash >> 8) & 0x3F) / 63.0f * 0.20f);

        if (leaveCenterCorridorClear)
        {
            (Vector3 offsetA, Vector3 offsetB) = ResolveClearForestOffsets(borderMask);
            const float corridorScale = 0.38f;
            Node3D? westCluster = _models.Instantiate(
                CivitasModelKind.PineCluster,
                string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}_A"),
                tileTop + offsetA,
                baseYaw,
                corridorScale);
            Node3D? eastCluster = westCluster is not null
                ? _models.Instantiate(
                    CivitasModelKind.PineCluster,
                    string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}_B"),
                    tileTop + offsetB,
                    baseYaw + 1.85f,
                    corridorScale)
                : null;

            if (westCluster is not null && eastCluster is not null)
            {
                Node3D chunk = PlanetSceneryRoot.PlacementParentForTile(propModels, col, row);
                chunk.AddChild(westCluster);
                chunk.AddChild(eastCluster);
                return;
            }

            westCluster?.Free();
            eastCluster?.Free();
            HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: true, variant);
            return;
        }

        Node3D? clusterA = _models.Instantiate(
            CivitasModelKind.PineCluster,
            string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}_A"),
            tileTop + new Vector3(-0.22f, 0.0f, -0.14f),
            baseYaw,
            baseScale * 0.88f);
        Node3D? clusterB = _models.Instantiate(
            CivitasModelKind.PineCluster,
            string.Create(CultureInfo.InvariantCulture, $"PineCluster_{col}_{row}_B"),
            tileTop + new Vector3(0.24f, 0.0f, 0.18f),
            baseYaw + 2.15f,
            baseScale * 0.78f);
        if (clusterA is not null && clusterB is not null)
        {
            Node3D chunk = PlanetSceneryRoot.PlacementParentForTile(propModels, col, row);
            chunk.AddChild(clusterA);
            chunk.AddChild(clusterB);
            HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: false, variant);
            return;
        }

        clusterA?.Free();
        clusterB?.Free();
        HexMeshBuilder.AddPineCluster(fallbackSurface, tileTop, seed, leaveCenterCorridorClear: false, variant);
    }

    private static (Vector3 OffsetA, Vector3 OffsetB) ResolveClearForestOffsets(HexEdgeMask borderMask)
    {
        ReadOnlySpan<(HexDirection A, HexDirection B)> oppositePairs =
        [
            (HexDirection.NorthEast, HexDirection.SouthWest),
            (HexDirection.NorthWest, HexDirection.SouthEast),
            (HexDirection.East, HexDirection.West),
        ];

        foreach ((HexDirection a, HexDirection b) in oppositePairs)
        {
            if (!borderMask.HasEdge(a) && !borderMask.HasEdge(b))
            {
                Vector3 dirA = HexGridLayout.GetEdgeMidpointOffset(a, PlanetHexRadius).Normalized() * 0.48f;
                Vector3 dirB = HexGridLayout.GetEdgeMidpointOffset(b, PlanetHexRadius).Normalized() * 0.48f;
                return (dirA, dirB);
            }
        }

        return (new Vector3(0.0f, 0.0f, -0.48f), new Vector3(0.0f, 0.0f, 0.48f));
    }

    private void AddMountainFeature(
        SurfaceTool fallbackSurface,
        Node3D propModels,
        Vector3 tileTop,
        int col,
        int row,
        int seed,
        TerrainVariant variant,
        PlanetBodyKind bodyKind)
    {
        BiomePropMeshBuilder.AddMountainFoothills(fallbackSurface, tileTop, seed, bodyKind);

        if (variant != TerrainVariant.Standard || bodyKind is PlanetBodyKind.DesertWorld or PlanetBodyKind.Moon)
        {
            HexMeshBuilder.AddMountainPeaks(fallbackSurface, tileTop, seed, variant, bodyKind);
            return;
        }

        uint hash = unchecked((uint)seed);
        float yaw = (hash & 0xFF) / 256.0f * MathF.Tau;
        float scale = 0.88f + (((hash >> 8) & 0x3F) / 63.0f * 0.18f);

        Node3D? mountain = _models.Instantiate(
            CivitasModelKind.MountainPeak,
            string.Create(CultureInfo.InvariantCulture, $"MountainPeak_{col}_{row}"),
            tileTop + new Vector3(0.0f, 0.04f, 0.0f),
            yaw,
            scale);
        if (mountain is not null)
        {
            PlanetSceneryRoot.PlacementParentForTile(propModels, col, row).AddChild(mountain);
            return;
        }

        HexMeshBuilder.AddMountainPeaks(fallbackSurface, tileTop, seed, variant, bodyKind);
    }
}
