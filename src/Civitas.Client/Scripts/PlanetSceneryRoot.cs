using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Owns visibility of existing scenery batches without changing their meshes or zoom LOD.
/// </summary>
internal sealed partial class PlanetSceneryRoot : Node3D
{
    internal const int ChunkSize = 16;

    private readonly Dictionary<(int Col, int Row), Node3D> _chunks = [];
    private ulong? _lastFogSignature;

    internal static Node3D PlacementParent(Node3D root, int chunkCol, int chunkRow) =>
        root is PlanetSceneryRoot scenery ? scenery.GetChunk(chunkCol, chunkRow) : root;

    internal static Node3D PlacementParentForTile(Node3D root, int col, int row) =>
        PlacementParent(root, (int)MathF.Floor(col / (float)ChunkSize), row / ChunkSize);

    internal IEnumerable<Node> GetSceneryBatches()
    {
        foreach (Node child in GetChildren())
        {
            if (child is MultiMeshInstance3D)
            {
                yield return child;
            }
        }

        foreach (Node3D chunk in _chunks.Values)
        {
            foreach (Node batch in chunk.GetChildren())
            {
                yield return batch;
            }
        }
    }

    internal void UpdateFog(
        bool fogEnabled,
        ulong fogSignature,
        HexMapDimensions dimensions,
        int wrapMargin,
        Func<int, int, VisibilityState> getVisibility)
    {
        if (_lastFogSignature == fogSignature)
        {
            return;
        }

        foreach (((int col, int row), Node3D chunk) in _chunks)
        {
            chunk.Visible = !fogEnabled || HasExploredTile(col, row, dimensions, wrapMargin, getVisibility);
        }

        _lastFogSignature = fogSignature;
    }

    private Node3D GetChunk(int col, int row)
    {
        if (_chunks.TryGetValue((col, row), out Node3D? chunk))
        {
            return chunk;
        }

        chunk = new Node3D { Name = $"SceneryChunk_{col}_{row}" };
        _chunks.Add((col, row), chunk);
        AddChild(chunk);
        return chunk;
    }

    private static bool HasExploredTile(
        int chunkCol,
        int chunkRow,
        HexMapDimensions dimensions,
        int wrapMargin,
        Func<int, int, VisibilityState> getVisibility)
    {
        int col = chunkCol * ChunkSize;
        int row = chunkRow * ChunkSize;
        int margin = dimensions.WrapsEastWest ? Math.Min(wrapMargin, dimensions.Width) : 0;
        // Keep a one-tile perimeter at a chunk edge so adjacent visible scenery does not pop.
        int firstCol = Math.Max(col - 1, -margin);
        int lastCol = Math.Min(col + ChunkSize + 1, dimensions.Width + margin);
        int lastRow = Math.Min(row + ChunkSize + 1, dimensions.Height);
        for (int tileRow = Math.Max(row - 1, 0); tileRow < lastRow; tileRow++)
        {
            for (int tileCol = firstCol; tileCol < lastCol; tileCol++)
            {
                int canonicalCol = tileCol % dimensions.Width;
                if (canonicalCol < 0)
                {
                    canonicalCol += dimensions.Width;
                }

                if (getVisibility(canonicalCol, tileRow) != VisibilityState.Unexplored)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
